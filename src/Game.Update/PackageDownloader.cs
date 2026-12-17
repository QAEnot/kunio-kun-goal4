using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

namespace Kunio.Game.Update
{
    /// <summary>One package of the server's UpdateOffer (docs/UPDATES.md §4), as the downloader needs it: its index in the offer (the
    /// PackageRequest's package byte), name, version, platform, deflated size (the manifest's included) and manifest SHA-256.</summary>
    public sealed class OfferedPackage
    {
        private readonly byte[] _manifest;

        public OfferedPackage(int index, string name, string version, string platform, long size, ReadOnlySpan<byte> manifestSha256)
        {
            if (index < 0 || index > 7) throw new ArgumentOutOfRangeException(nameof(index));
            if (manifestSha256.Length != 32) throw new ArgumentException("A SHA-256 is 32 bytes.", nameof(manifestSha256));
            Index = index;
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Version = version ?? throw new ArgumentNullException(nameof(version));
            Platform = platform ?? throw new ArgumentNullException(nameof(platform));
            Size = size;
            _manifest = manifestSha256.ToArray();
        }

        public int Index { get; }
        public string Name { get; }
        public string Version { get; }
        public string Platform { get; }
        public long Size { get; }
        public ReadOnlySpan<byte> ManifestSha256 => _manifest;
    }

    public enum DownloadState
    {
        /// <summary>Manifests or files are still coming.</summary>
        Running,
        /// <summary>Every chosen package is in <c>versions/&lt;v&gt;/.staging/</c>, verified and marked complete.</summary>
        Staged,
        /// <summary>Stopped: <see cref="PackageDownloader.Error"/> says why (a file that does not match, a disk error, ...).</summary>
        Failed,
    }

    /// <summary>
    /// E30.h (docs/UPDATES.md §3, §4, §7): downloads the chosen packages of an offer into <c>versions/&lt;v&gt;/.staging/</c>,
    /// engine free and transport free (the caller sends each request as a PackageRequest and hands every PackageChunk to
    /// <see cref="OnChunk"/>, on one thread).
    /// <list type="bullet">
    /// <item>File 0 (the manifest, deflated) first; it must inflate to the offer's SHA-256 and be the offered component and version.</item>
    /// <item>Then every file of the manifest is taken, in this order, from: the staging folder (a resumed download), any local
    /// install (<see cref="InstallLayout.Installed"/>: the own one, <c>versions/*/</c>, by size and SHA-256), a file of this download
    /// with the same bytes (the editor's exe is the client's), else the server.</item>
    /// <item>Up to <see cref="Window"/> requests in flight, <see cref="ChunkSize"/> apart along each file's deflated stream; the
    /// server answers a request past the end with an empty chunk, a short chunk ends the file. Without each file's deflated length a
    /// file is requested ahead up to an estimate (its raw size at the offer's overall ratio) and from there
    /// <see cref="Lookahead"/> chunks past the last full one, never past <see cref="Bound"/>.</item>
    /// <item>Deflated bytes are appended in order to <c>.staging/.parts/&lt;sha256&gt;-&lt;size&gt;</c> (out-of-order chunks wait in
    /// memory, at most the window); an interrupted download resumes from each part's length.</item>
    /// <item>A finished file is inflated (never beyond its manifest size), checked against size and SHA-256 and moved into place; a
    /// mismatch fails the download (its part is deleted, so the next try fetches it again). When everything is there each package
    /// is verified once more (<see cref="PackageManifest.Verify"/>) and marked complete for the updater (E30.i).</item>
    /// </list>
    /// </summary>
    public sealed class PackageDownloader : IDisposable
    {
        public const int Window = 64;
        /// <summary>PackageChunk's most bytes (PackageChunk.MaxData): every chunk but a file's last is this long.</summary>
        public const int ChunkSize = 4096;
        public const int Lookahead = 8;

        private readonly InstallLayout _layout;
        private readonly Action<int, int, uint> _request;
        private readonly int _window;
        private readonly List<Pkg> _packages = new List<Pkg>();
        private readonly List<Blob> _blobs = new List<Blob>();                         // download order
        private readonly Dictionary<(int Package, int File), Blob> _bySource = new Dictionary<(int, int), Blob>();
        private readonly Dictionary<string, Blob> _byKey = new Dictionary<string, Blob>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _have = new Dictionary<string, string>(StringComparer.Ordinal);   // key → a verified file
        private Dictionary<string, List<string>>? _local;
        private bool _started, _strayLogged;

        /// <param name="request">Sends PackageRequest(package, file, offset) to the server.</param>
        public PackageDownloader(InstallLayout layout, string version, IEnumerable<OfferedPackage> packages, Action<int, int, uint> request,
            int window = Window)
        {
            _layout = layout ?? throw new ArgumentNullException(nameof(layout));
            _request = request ?? throw new ArgumentNullException(nameof(request));
            if (window < 1) throw new ArgumentOutOfRangeException(nameof(window));
            _window = window;
            Version = version;
            StagingDir = layout.StagingDir(version);                                    // checks the version names one folder
            foreach (OfferedPackage p in packages ?? throw new ArgumentNullException(nameof(packages)))
            {
                if (p.Version != version) throw new ArgumentException($"{p.Name} is version {p.Version}, not {version}", nameof(packages));
                if (_packages.Exists(q => q.Offer.Index == p.Index || q.Offer.Name == p.Name))
                    throw new ArgumentException($"{p.Name} is chosen twice", nameof(packages));
                _packages.Add(new Pkg(p, Path.Combine(StagingDir, InstallLayout.FolderOf(p.Name))));
            }
            if (_packages.Count == 0) throw new ArgumentException("Nothing to download.", nameof(packages));
        }

        public string Version { get; }
        public string StagingDir { get; }
        public DownloadState State { get; private set; }
        public string? Error { get; private set; }

        /// <summary>Requests sent and not yet answered.</summary>
        public int InFlight { get; private set; }

        /// <summary>Deflated bytes received from the server.</summary>
        public long Received { get; private set; }

        /// <summary>Bytes of files taken from local installs instead of the server.</summary>
        public long Reused { get; private set; }

        /// <summary>Deflated bytes already in the staging folder's parts when the download started (resumed).</summary>
        public long Resumed { get; private set; }

        /// <summary>Requests sent in all (the empty answers past a file's end included).</summary>
        public long Requests { get; private set; }

        /// <summary>The packages' manifests, once they arrived (null before).</summary>
        public IReadOnlyList<PackageManifest?> Manifests => _packages.Select(p => p.Manifest).ToList();

        /// <summary>Progress in bytes: done of total, of what travels (each file to download by its raw size, a package whose manifest
        /// has not come yet by its offered size). Files taken from disk are not counted.</summary>
        public (long Done, long Total) Progress
        {
            get
            {
                long done = 0, total = 0;
                foreach (Pkg p in _packages)
                    if (p.Manifest == null)
                    {
                        total += p.Offer.Size;
                        done += Math.Min(p.Offer.Size, p.Manifest0?.Contiguous ?? 0);
                    }
                foreach (Blob b in _blobs)
                {
                    if (b.Manifest) continue;
                    total += b.Size;
                    long of = b.End ?? Math.Max(b.Estimate, b.Contiguous + 1);
                    done += b.Finished ? b.Size : Math.Min(b.Size - 1, b.Size * b.Contiguous / Math.Max(1, of));
                }
                return (done, Math.Max(done, total));
            }
        }

        /// <summary>A line for the log (planning, finished files, the end).</summary>
        public event Action<string>? Log;

        /// <summary>Plans what it can without the server (manifests already staged) and sends the first requests.</summary>
        public void Start()
        {
            if (_started) return;
            _started = true;
            Run(() =>
            {
                Directory.CreateDirectory(_layout.PartsDir(Version));
                foreach (Pkg p in _packages)
                {
                    string file = Path.Combine(p.Dir, PackageManifest.FileName(p.Offer.Name));
                    if (File.Exists(file))
                    {
                        byte[] bytes = File.ReadAllBytes(file);
                        if (PackageManifest.Hash(bytes).AsSpan().SequenceEqual(p.Offer.ManifestSha256))
                        {
                            Log?.Invoke($"{p.Offer.Name}: manifest already staged");
                            TakeManifest(p, bytes);
                            continue;
                        }
                    }
                    var blob = new Blob(p.Offer.Index, 0, "manifest-" + p.Offer.Name, PackageManifest.MaxBytes, null, manifest: true)
                    { Estimate = ChunkSize * 2 };
                    blob.Destinations.Add(file);
                    p.Manifest0 = blob;
                    Add(blob);
                }
                Finish();
            });
        }

        /// <summary>A PackageChunk from the server. Chunks for nothing requested are ignored.</summary>
        public void OnChunk(int package, int file, uint offset, ReadOnlySpan<byte> data)
        {
            if (State != DownloadState.Running) return;
            if (!_bySource.TryGetValue((package, file), out Blob? b) || !b.Outstanding.Remove(offset))
            {
                if (!_strayLogged) Log?.Invoke($"a chunk nobody asked for: package {package} file {file} at {offset} (logged once)");
                _strayLogged = true;
                return;
            }

            InFlight--;
            Received += data.Length;
            if (b.Finished) { Fill(); return; }                                          // a request past the end
            byte[] bytes = data.ToArray();
            Run(() =>
            {
                if (bytes.Length > ChunkSize) throw new InvalidDataException($"{b.Name}: a chunk of {bytes.Length} bytes");
                if (bytes.Length == 0) b.FirstEmpty = Math.Min(b.FirstEmpty, offset);
                else
                {
                    if (offset >= b.FirstEmpty) throw new InvalidDataException($"{b.Name}: data past the end");
                    if (bytes.Length == ChunkSize) b.HighestFull = Math.Max(b.HighestFull, offset + (long)ChunkSize);
                    if (offset >= b.Contiguous) b.Pending[offset] = bytes;
                }
                Advance(b);
                Finish();
            });
        }

        // Appends the chunks that continue the part, learns the end, finishes the file.
        private void Advance(Blob b)
        {
            while (b.Pending.TryGetValue(b.Contiguous, out byte[]? chunk))
            {
                b.Pending.Remove(b.Contiguous);
                b.Part ??= new FileStream(b.PartPath(_layout.PartsDir(Version)), FileMode.Append, FileAccess.Write, FileShare.Read);
                b.Part.Write(chunk, 0, chunk.Length);
                b.Contiguous += chunk.Length;
                if (chunk.Length < ChunkSize) b.End = b.Contiguous;
            }
            if (b.End == null && b.FirstEmpty == b.Contiguous) b.End = b.Contiguous;
            if (b.End is long end && b.Contiguous >= end) Complete(b);
            else if (b.End == null && b.Contiguous > Bound(b.Size)) throw new InvalidDataException($"{b.Name}: longer deflated than it can be");
        }

        /// <summary>The longest a deflated stream of <paramref name="size"/> bytes can be (stored blocks: 5 bytes per 65535, plus the
        /// end), with margin.</summary>
        public static long Bound(long size) => size + size / 8192 + 1024;

        private void Complete(Blob b)
        {
            b.Part?.Dispose();
            b.Part = null;
            b.Finished = true;
            b.Pending.Clear();
            string part = b.PartPath(_layout.PartsDir(Version));
            if (!File.Exists(part)) File.WriteAllBytes(part, Array.Empty<byte>());     // an empty file deflates to nothing (no write, no block)
            if (b.Manifest)
            {
                byte[] raw = Inflate(part, b.Size, out bool tooLong);
                Pkg p = _packages.Single(q => q.Manifest0 == b);
                if (tooLong || !PackageManifest.Hash(raw).AsSpan().SequenceEqual(p.Offer.ManifestSha256))
                {
                    File.Delete(part);
                    throw new InvalidDataException($"{p.Offer.Name}: the manifest is not the offered one");
                }
                Directory.CreateDirectory(Path.GetDirectoryName(b.Destinations[0])!);
                File.WriteAllBytes(b.Destinations[0], raw);
                File.Delete(part);
                TakeManifest(p, raw);
                return;
            }

            string tmp = part + ".raw";
            if (!InflateTo(part, tmp, b.Size, b.Sha256!))
            {
                File.Delete(part);
                File.Delete(tmp);
                throw new InvalidDataException($"{b.Name}: does not match its manifest (size or SHA-256)");
            }
            Place(tmp, b.Destinations, move: true);
            File.Delete(part);
            _have[b.Key] = b.Destinations[0];
        }

        // The manifest of a package: parse it, then plan its files.
        private void TakeManifest(Pkg p, byte[] bytes)
        {
            if (!PackageManifest.TryParse(bytes, out PackageManifest? m, out string? error))
                throw new InvalidDataException($"{p.Offer.Name}: bad manifest: {error}");
            if (m!.Component != p.Offer.Name || m.Version != p.Offer.Version)
                throw new InvalidDataException($"{p.Offer.Name}: the manifest is {m.Component} {m.Version}");
            p.Manifest = m;
            long raw = bytes.Length + m.Files.Sum(f => f.Size);
            int staged = 0, copied = 0, fetched = 0;
            for (int i = 0; i < m.Files.Count; i++)
            {
                PackageFile f = m.Files[i];
                string dest = Path.Combine(p.Dir, f.Path.Replace('/', Path.DirectorySeparatorChar));
                string key = PackageManifest.Hex(f.Sha256) + "-" + f.Size;
                if (Matches(dest, f.Size, f.Sha256)) { _have[key] = dest; staged++; continue; }
                if (_have.TryGetValue(key, out string? known) && TryCopy(known, dest, f)) { copied++; continue; }
                if (TryLocal(key, dest, f)) { copied++; Reused += f.Size; continue; }
                if (_byKey.TryGetValue(key, out Blob? same)) { same.Destinations.Add(dest); continue; }
                var blob = new Blob(p.Offer.Index, i + 1, key, f.Size, f.Sha256.ToArray(), manifest: false)
                {
                    Name = $"{p.Offer.Name}/{f.Path}",
                    Estimate = Math.Max(ChunkSize, raw == 0 ? f.Size : (long)((double)f.Size * p.Offer.Size / raw * 1.05) + ChunkSize),
                };
                blob.Destinations.Add(dest);
                string part = blob.PartPath(_layout.PartsDir(Version));
                if (File.Exists(part))
                {
                    long length = new FileInfo(part).Length;
                    if (length > Bound(f.Size)) File.Delete(part);
                    else { blob.Contiguous = blob.HighestFull = blob.Next = length; Resumed += length; }
                }
                Add(blob);
                fetched++;
            }
            Log?.Invoke($"{p.Offer.Name} {m.Version}: {m.Files.Count} files: {staged} staged, {copied} from disk, {fetched} to download");
        }

        private void Add(Blob b)
        {
            _blobs.Add(b);
            _bySource[(b.Package, b.File)] = b;
            _byKey[b.Key] = b;
        }

        // Every blob done: verify each package, mark it complete; else fill the window.
        private void Finish()
        {
            if (State != DownloadState.Running) return;
            if (_packages.All(p => p.Manifest != null) && _blobs.All(b => b.Finished))
            {
                foreach (Pkg p in _packages)
                {
                    PackageCheck check = p.Manifest!.Verify(p.Dir);
                    if (!check.Complete)
                        throw new InvalidDataException($"{p.Offer.Name}: after the download {check.Missing.Count} missing, {check.Wrong.Count} differ");
                    File.WriteAllText(_layout.CompleteMarker(Version, p.Offer.Name), p.Manifest.Sha256Hex + "\n");
                }
                string parts = _layout.PartsDir(Version);
                if (Directory.Exists(parts) && !Directory.EnumerateFileSystemEntries(parts).Any()) Directory.Delete(parts);
                State = DownloadState.Staged;
                Log?.Invoke($"staged {Version}: {string.Join(", ", _packages.Select(p => p.Offer.Name))}; {Received} bytes received, "
                    + $"{Reused} taken from disk, {Requests} requests");
                return;
            }
            Fill();
        }

        private void Fill()
        {
            foreach (Blob b in _blobs)
            {
                if (InFlight >= _window) return;
                if (b.Finished || b.End != null) continue;
                long limit = Math.Min(Bound(b.Size) + ChunkSize, Math.Max(b.Estimate, b.HighestFull + (long)Lookahead * ChunkSize));
                while (InFlight < _window && b.Next < limit && b.Next < b.FirstEmpty && b.Next <= uint.MaxValue)
                {
                    uint offset = (uint)b.Next;
                    b.Next += ChunkSize;
                    b.Outstanding.Add(offset);
                    InFlight++;
                    Requests++;
                    _request(b.Package, b.File, offset);
                }
            }
        }

        // Runs a step; a disk or data error fails the download.
        private void Run(Action step)
        {
            try { step(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Fail(e.Message);
            }
        }

        /// <summary>Stops (the connection is gone): closes the parts, so a later downloader resumes from them.</summary>
        public void Dispose()
        {
            foreach (Blob b in _blobs) { b.Part?.Dispose(); b.Part = null; }
            if (State == DownloadState.Running) { State = DownloadState.Failed; Error ??= "stopped"; }
        }

        private void Fail(string error)
        {
            if (State != DownloadState.Running) return;
            foreach (Blob b in _blobs) { b.Part?.Dispose(); b.Part = null; }
            State = DownloadState.Failed;
            Error = error;
            Log?.Invoke("download failed: " + error);
        }

        // A file of a local install with these bytes (by the manifests; checked again while copying).
        private bool TryLocal(string key, string dest, PackageFile f)
        {
            if (_local == null)
            {
                _local = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (InstalledPackage installed in _layout.Installed())
                {
                    if (installed.Staged && installed.Manifest.Version == Version) continue;   // this download's own folder
                    foreach (PackageFile g in installed.Manifest.Files)
                    {
                        string k = PackageManifest.Hex(g.Sha256) + "-" + g.Size;
                        if (!_local.TryGetValue(k, out List<string>? list)) _local[k] = list = new List<string>();
                        list.Add(Path.Combine(installed.Dir, g.Path.Replace('/', Path.DirectorySeparatorChar)));
                    }
                }
            }
            if (!_local.TryGetValue(key, out List<string>? paths)) return false;
            foreach (string source in paths)
                if (TryCopy(source, dest, f)) { _have[key] = dest; return true; }
            return false;
        }

        // Copies a file, checking size and SHA-256 on the way; false (nothing left behind) when it is not the manifest's.
        private static bool TryCopy(string source, string dest, PackageFile f)
        {
            if (!File.Exists(source)) return false;
            string tmp = dest + ".copy";
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            bool ok;
            using (FileStream input = File.OpenRead(source))
            {
                if (input.Length != f.Size) return false;
                using var output = new FileStream(tmp, FileMode.Create, FileAccess.Write);
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[81920];
                int n;
                while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    hash.AppendData(buffer, 0, n);
                    output.Write(buffer, 0, n);
                }
                ok = hash.GetHashAndReset().AsSpan().SequenceEqual(f.Sha256);
            }
            if (!ok) { File.Delete(tmp); return false; }
            File.Move(tmp, dest, overwrite: true);
            return true;
        }

        private static bool Matches(string path, long size, ReadOnlySpan<byte> sha256)
        {
            if (!File.Exists(path)) return false;
            using FileStream s = File.OpenRead(path);
            return s.Length == size && SHA256.HashData(s).AsSpan().SequenceEqual(sha256);
        }

        // The first destination gets the file (moved), the others a copy.
        private static void Place(string tmp, List<string> destinations, bool move)
        {
            for (int i = destinations.Count - 1; i >= 0; i--)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destinations[i])!);
                if (i == 0 && move) File.Move(tmp, destinations[i], overwrite: true);
                else File.Copy(tmp, destinations[i], overwrite: true);
            }
        }

        private static byte[] Inflate(string part, long max, out bool tooLong)
        {
            using var input = new DeflateStream(File.OpenRead(part), CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buffer = new byte[81920];
            int n;
            tooLong = false;
            while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (output.Length + n > max) { tooLong = true; break; }
                output.Write(buffer, 0, n);
            }
            return output.ToArray();
        }

        // Inflates into tmp, never beyond size; true when the bytes are the manifest's (size and SHA-256).
        private static bool InflateTo(string part, string tmp, long size, byte[] sha256)
        {
            long total = 0;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            try
            {
                using var input = new DeflateStream(File.OpenRead(part), CompressionMode.Decompress);
                using var output = new FileStream(tmp, FileMode.Create, FileAccess.Write);
                var buffer = new byte[81920];
                int n;
                while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += n;
                    if (total > size) return false;
                    hash.AppendData(buffer, 0, n);
                    output.Write(buffer, 0, n);
                }
            }
            catch (InvalidDataException) { return false; }                             // not a deflate stream
            return total == size && hash.GetHashAndReset().AsSpan().SequenceEqual(sha256);
        }

        private sealed class Pkg
        {
            public Pkg(OfferedPackage offer, string dir) { Offer = offer; Dir = dir; }
            public OfferedPackage Offer { get; }
            public string Dir { get; }
            public PackageManifest? Manifest;
            public Blob? Manifest0;
        }

        // One distinct file (by SHA-256 and size) to download, from one (package, file) of the offer, to one or more places.
        private sealed class Blob
        {
            public Blob(int package, int file, string key, long size, byte[]? sha256, bool manifest)
            {
                Package = package;
                File = file;
                Key = key;
                Name = key;
                Size = size;
                Sha256 = sha256;
                Manifest = manifest;
            }

            public int Package { get; }
            public int File { get; }
            public string Key { get; }
            public string Name;
            public long Size { get; }                                                   // raw (for a manifest: the most it may be)
            public byte[]? Sha256 { get; }
            public bool Manifest { get; }
            public readonly List<string> Destinations = new List<string>();
            public readonly HashSet<uint> Outstanding = new HashSet<uint>();
            public readonly Dictionary<long, byte[]> Pending = new Dictionary<long, byte[]>();
            public long Contiguous, Next, HighestFull, Estimate;
            public long FirstEmpty = long.MaxValue;
            public long? End;
            public bool Finished;
            public FileStream? Part;

            public string PartPath(string partsDir) => Path.Combine(partsDir, Key);
        }
    }
}
