using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Update
{
    /// <summary>E30.g: one file of a package as its manifest lists it (path relative to the package's folder, size, SHA-256).</summary>
    public sealed class UpdateSourceFile
    {
        private readonly byte[] _sha256;

        public UpdateSourceFile(string path, long size, ReadOnlySpan<byte> sha256)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
            if (size < 0) throw new ArgumentOutOfRangeException(nameof(size));
            Size = size;
            _sha256 = Wire.CheckBytes(sha256, PackageOffer.HashSize, nameof(sha256));
        }

        public string Path { get; }
        public long Size { get; }
        public ReadOnlySpan<byte> Sha256 => _sha256;
    }

    /// <summary>
    /// E30.g: a package the server holds (docs/UPDATES.md §3), as read from its manifest by the owner (the dedicated server reads
    /// release manifests with <c>Kunio.Game.Update.PackageManifest</c>, which Game.Net cannot reference: it targets net8.0).
    /// <paramref name="open"/> opens a listed file by its manifest path.
    /// </summary>
    public sealed class UpdateSource
    {
        public UpdateSource(string name, string version, string platform, ushort protocol, ushort simulation, byte[] manifest,
            IReadOnlyList<UpdateSourceFile> files, Func<string, Stream> open)
        {
            Name = Wire.CheckString(name, nameof(name));
            Version = Wire.CheckString(version, nameof(version));
            Platform = Wire.CheckString(platform, nameof(platform));
            Protocol = protocol;
            Simulation = simulation;
            Manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            Files = files ?? throw new ArgumentNullException(nameof(files));
            if (files.Count > ushort.MaxValue) throw new ArgumentException("At most 65535 files (PackageRequest's U16, 0 = the manifest).", nameof(files));
            Open = open ?? throw new ArgumentNullException(nameof(open));
        }

        public string Name { get; }
        public string Version { get; }
        public string Platform { get; }
        public ushort Protocol { get; }
        public ushort Simulation { get; }

        /// <summary>The manifest's bytes as on disk (file 0; its SHA-256 is the package's identity).</summary>
        public byte[] Manifest { get; }

        public IReadOnlyList<UpdateSourceFile> Files { get; }
        public Func<string, Stream> Open { get; }
    }

    /// <summary>E30.g: a package ready to serve: what UpdateOffer says of it, and its files' deflated lengths.</summary>
    public sealed class UpdatePackage
    {
        internal UpdatePackage(UpdateSource source, byte[] manifestSha256, Blob[] files)
        {
            Name = source.Name;
            Version = source.Version;
            Platform = source.Platform;
            Protocol = source.Protocol;
            Simulation = source.Simulation;
            ManifestSha256 = manifestSha256;
            Blobs = files;
            long size = 0;
            foreach (Blob b in files) size += b.Length;
            DeflatedSize = size;
        }

        public string Name { get; }
        public string Version { get; }
        public string Platform { get; }
        public ushort Protocol { get; }
        public ushort Simulation { get; }
        public byte[] ManifestSha256 { get; }

        /// <summary>Files 0 (the manifest) .. n.</summary>
        public int FileCount => Blobs.Length;

        /// <summary>The sum of every file's deflated length, the manifest's included (UpdateOffer's size).</summary>
        public long DeflatedSize { get; }

        internal Blob[] Blobs { get; }

        /// <summary>The deflated length of file <paramref name="file"/> (0 = the manifest).</summary>
        public long DeflatedLength(int file) => Blobs[file].Length;

        public PackageOffer Offer() => new PackageOffer(Name, Version, Platform, (ulong)DeflatedSize, ManifestSha256);
    }

    /// <summary>One deflated file, shared by every package that lists the same bytes (the editor's exe is the client's).</summary>
    internal sealed class Blob
    {
        public Blob(byte[] bytes) { Bytes = bytes; Length = bytes.Length; }
        public Blob(string path, long length) { FilePath = path; Length = length; }
        public byte[]? Bytes { get; }
        public string? FilePath { get; }
        public long Length { get; }
        public FileStream? Stream;
    }

    /// <summary>
    /// E30.g (docs/UPDATES.md §3, §4): the packages a server offers. Each file is read once at build time, checked against the
    /// manifest's size and SHA-256 and deflated (RFC 1951, as State) once; equal files (same SHA-256 and size) are stored once. A
    /// package with a missing or different file is left out (<see cref="Warnings"/>). The deflated bytes live in memory, or in a
    /// cache folder when one is given (a release is ≈ 135 MB deflated: the dedicated server keeps it on disk). Chunks are read by
    /// offset into a file's deflated stream (<see cref="Read"/>). Single-threaded, as <see cref="Server.ServerCore"/>.
    /// </summary>
    public sealed class UpdateStore : IDisposable
    {
        private readonly List<UpdatePackage> _packages = new List<UpdatePackage>();
        private readonly List<string> _warnings = new List<string>();
        private readonly Dictionary<string, Blob> _blobs = new Dictionary<string, Blob>(StringComparer.Ordinal);
        private readonly string? _cache;

        /// <param name="cacheDir">A folder this store owns for the deflated files (created; deleted by <see cref="Dispose"/>);
        /// null: in memory.</param>
        public UpdateStore(IEnumerable<UpdateSource> sources, string? cacheDir = null)
        {
            if (sources is null) throw new ArgumentNullException(nameof(sources));
            _cache = cacheDir;
            if (_cache != null) Directory.CreateDirectory(_cache);
            foreach (UpdateSource source in sources)
            {
                if (_packages.Count == UpdateOffer.MaxPackages) { _warnings.Add($"{source.Name}: more than {UpdateOffer.MaxPackages} packages"); continue; }
                if (_packages.Exists(p => p.Name == source.Name && p.Platform == source.Platform))
                { _warnings.Add($"{source.Name} ({source.Platform}): listed twice"); continue; }
                try
                {
                    if (Build(source) is UpdatePackage package) _packages.Add(package);
                }
                catch (IOException e) { _warnings.Add($"{source.Name}: {e.Message}"); }
                catch (UnauthorizedAccessException e) { _warnings.Add($"{source.Name}: {e.Message}"); }
            }
        }

        /// <summary>The packages in the order given (the server offers a subset per client, by platform).</summary>
        public IReadOnlyList<UpdatePackage> Packages => _packages;

        /// <summary>Why packages were left out (for the server's log).</summary>
        public IReadOnlyList<string> Warnings => _warnings;

        /// <summary>Copies up to <c>buffer.Length</c> bytes of file <paramref name="file"/> of package <paramref name="package"/>
        /// from <paramref name="offset"/> of its deflated stream; 0 at or past the end (a client pipelines its requests without
        /// knowing each file's deflated length); −1 for a package or file outside the store.</summary>
        public int Read(int package, int file, long offset, Span<byte> buffer)
        {
            if (package < 0 || package >= _packages.Count) return -1;
            UpdatePackage p = _packages[package];
            if (file < 0 || file >= p.FileCount) return -1;
            Blob b = p.Blobs[file];
            if (offset < 0) return -1;
            if (offset >= b.Length) return 0;
            int n = (int)Math.Min(buffer.Length, b.Length - offset);
            if (b.Bytes != null)
            {
                b.Bytes.AsSpan((int)offset, n).CopyTo(buffer);
                return n;
            }

            FileStream s = b.Stream ??= new FileStream(b.FilePath!, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.RandomAccess);
            s.Position = offset;
            int read = 0;
            while (read < n)
            {
                int r = s.Read(buffer.Slice(read, n - read));
                if (r <= 0) throw new IOException($"{b.FilePath}: shorter than written");
                read += r;
            }
            return n;
        }

        public void Dispose()
        {
            foreach (Blob b in _blobs.Values) b.Stream?.Dispose();
            _blobs.Clear();
            if (_cache != null && Directory.Exists(_cache))
            {
                try { Directory.Delete(_cache, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private UpdatePackage? Build(UpdateSource source)
        {
            var blobs = new Blob[source.Files.Count + 1];
            byte[] manifestSha;
            using (var sha = SHA256.Create()) manifestSha = sha.ComputeHash(source.Manifest);
            using (var raw = new MemoryStream(source.Manifest, writable: false))
                blobs[0] = Store(raw, source.Manifest.Length, manifestSha, out _)!;      // its own hash: always matches
            for (int i = 0; i < source.Files.Count; i++)
            {
                UpdateSourceFile f = source.Files[i];
                using Stream raw = source.Open(f.Path);
                Blob? blob = Store(raw, f.Size, f.Sha256.ToArray(), out string? error);
                if (blob == null)
                {
                    _warnings.Add($"{source.Name}: {f.Path}: {error}");
                    return null;
                }
                blobs[i + 1] = blob;
            }

            return new UpdatePackage(source, manifestSha, blobs);
        }

        // Deflates one file (or takes the stored copy of the same bytes); null with the reason when it is not what the manifest says.
        private Blob? Store(Stream raw, long size, byte[] sha256, out string? error)
        {
            error = null;
            string key = Hex(sha256) + "-" + size;
            if (_blobs.TryGetValue(key, out Blob? known))
            {
                if (raw.CanSeek && raw.Length != size) { error = $"size {raw.Length}, the manifest says {size}"; return null; }
                // Same listed identity: the bytes are checked once, when first stored; a later copy is checked too (cheap enough).
                if (!Matches(raw, size, sha256, out error)) return null;
                return known;
            }

            string? path = _cache == null ? null : Path.Combine(_cache, key + ".deflate");
            using (Stream output = path == null ? (Stream)new MemoryStream() : new FileStream(path, FileMode.Create, FileAccess.ReadWrite))
            {
                long length;
                byte[]? bytes = null;
                using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                {
                    long total = 0;
                    using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true))
                    {
                        var buffer = new byte[81920];
                        int n;
                        while ((n = raw.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            hash.AppendData(buffer, 0, n);
                            deflate.Write(buffer, 0, n);
                            total += n;
                        }
                    }

                    if (total != size) error = $"size {total}, the manifest says {size}";
                    else if (!hash.GetHashAndReset().AsSpan().SequenceEqual(sha256)) error = "SHA-256 differs from the manifest";
                }

                length = output.Length;
                if (error == null && output is MemoryStream m) bytes = m.ToArray();
                if (error != null)
                {
                    output.Dispose();
                    if (path != null) File.Delete(path);
                    return null;
                }

                var blob = bytes != null ? new Blob(bytes) : new Blob(path!, length);
                _blobs[key] = blob;
                return blob;
            }
        }

        private static bool Matches(Stream raw, long size, byte[] sha256, out string? error)
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[81920];
            long total = 0;
            int n;
            while ((n = raw.Read(buffer, 0, buffer.Length)) > 0)
            {
                hash.AppendData(buffer, 0, n);
                total += n;
            }

            error = total != size ? $"size {total}, the manifest says {size}"
                : !hash.GetHashAndReset().AsSpan().SequenceEqual(sha256) ? "SHA-256 differs from the manifest" : null;
            return error == null;
        }

        private static string Hex(byte[] bytes)
        {
            var c = new char[bytes.Length * 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                c[2 * i] = "0123456789abcdef"[bytes[i] >> 4];
                c[2 * i + 1] = "0123456789abcdef"[bytes[i] & 15];
            }
            return new string(c);
        }
    }
}
