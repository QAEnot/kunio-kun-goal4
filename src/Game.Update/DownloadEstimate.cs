using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Kunio.Game.Update
{
    /// <summary>
    /// E30.r (docs/UPDATES.md §4): how much of an offer will really travel, for the dialog before the player chooses. Fetches only
    /// the offered manifests (file 0 of each package; the server answers without an UpdateChoice) and writes nothing to disk. A file
    /// does not travel when the install, another version or the staging folder has it (by the manifests there and its length: not
    /// hashed here, the download checks it) or when a chosen package before it brings the same bytes. The offer has no deflated size
    /// per file, so a missing file counts as its raw size at its package's deflate ratio, less what an interrupted download left:
    /// an estimate.
    /// Single-threaded, as <see cref="PackageDownloader"/>: the owner feeds it every PackageChunk until it is <see cref="Ready"/>.
    /// </summary>
    public sealed class DownloadEstimate
    {
        private readonly InstallLayout _layout;
        private readonly Action<int, int, uint> _request;
        private readonly List<Package> _packages = new List<Package>();
        private bool _started;

        /// <param name="packages">The packages the player may choose, in the order they would be downloaded.</param>
        /// <param name="request">Sends PackageRequest(package, file, offset) to the server.</param>
        public DownloadEstimate(InstallLayout layout, IEnumerable<OfferedPackage> packages, Action<int, int, uint> request)
        {
            _layout = layout ?? throw new ArgumentNullException(nameof(layout));
            _request = request ?? throw new ArgumentNullException(nameof(request));
            foreach (OfferedPackage p in packages ?? throw new ArgumentNullException(nameof(packages)))
            {
                _layout.StagingDir(p.Version);                                          // checks the version names one folder
                _packages.Add(new Package(p));
            }
        }

        /// <summary>Every manifest arrived and was compared with the disk: <see cref="Sizes"/> answers.</summary>
        public bool Ready { get; private set; }

        /// <summary>Why there is no estimate (a manifest that is not the offered one, an unreadable disk); null: none so far.</summary>
        public string? Error { get; private set; }

        /// <summary>Asks for the manifests.</summary>
        public void Start()
        {
            if (_started) return;
            _started = true;
            foreach (Package p in _packages) _request(p.Offer.Index, 0, 0);
            if (_packages.Count == 0) Ready = true;
        }

        /// <summary>A PackageChunk from the server; anything but the next bytes of an awaited manifest is ignored.</summary>
        public void OnChunk(int package, int file, uint offset, ReadOnlySpan<byte> data)
        {
            if (!_started || Ready || Error != null || file != 0) return;
            Package? p = _packages.Find(q => q.Offer.Index == package);
            if (p == null || p.Files != null || offset != p.Deflated.Length) return;
            p.Deflated.Write(data);
            if (p.Deflated.Length > PackageDownloader.Bound(PackageManifest.MaxBytes)) { Error = $"{p.Offer.Name}: the manifest is too long"; return; }
            if (data.Length == PackageDownloader.ChunkSize)
            {
                _request(package, 0, (uint)p.Deflated.Length);
                return;
            }
            try
            {
                p.Files = Read(p);
                if (_packages.All(q => q.Files != null)) Plan();
            }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                Error = e.Message;
            }
        }

        /// <summary>The bytes that will travel when the packages <paramref name="chosen"/> (offer indices) are downloaded, per offer
        /// index: a file two of them share counts for the first. A package not chosen gets what choosing it too would add.</summary>
        public IReadOnlyDictionary<int, long> Sizes(IReadOnlyCollection<int> chosen)
        {
            if (!Ready) throw new InvalidOperationException("The estimate is not ready.");
            var sizes = new Dictionary<int, long>();
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (Package p in _packages.Where(p => chosen.Contains(p.Offer.Index)))
                sizes[p.Offer.Index] = p.Missing.Sum(f => taken.Add(f.Key) ? f.Bytes : 0);
            foreach (Package p in _packages.Where(p => !chosen.Contains(p.Offer.Index)))
                sizes[p.Offer.Index] = p.Missing.Sum(f => taken.Contains(f.Key) ? 0 : f.Bytes);
            return sizes;
        }

        private static IReadOnlyList<PackageFile> Read(Package p)
        {
            p.Deflated.Position = 0;
            using var raw = new MemoryStream();
            using (var input = new DeflateStream(p.Deflated, CompressionMode.Decompress, leaveOpen: true))
            {
                var buffer = new byte[16384];
                int n;
                while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    raw.Write(buffer, 0, n);
                    if (raw.Length > PackageManifest.MaxBytes) throw new InvalidDataException($"{p.Offer.Name}: the manifest is too long");
                }
            }
            byte[] bytes = raw.ToArray();
            if (!PackageManifest.Hash(bytes).AsSpan().SequenceEqual(p.Offer.ManifestSha256))
                throw new InvalidDataException($"{p.Offer.Name}: the manifest is not the offered one");
            if (!PackageManifest.TryParse(bytes, out PackageManifest? m, out string? error))
                throw new InvalidDataException($"{p.Offer.Name}: bad manifest: {error}");
            long total = bytes.Length + m!.Files.Sum(f => f.Size);
            p.Ratio = total == 0 ? 1 : Math.Min(1, (double)p.Offer.Size / total);
            return m.Files;
        }

        // Which files of the offer are nowhere on disk, and about how many deflated bytes each still needs.
        private void Plan()
        {
            var local = new HashSet<string>(StringComparer.Ordinal);
            foreach (InstalledPackage installed in _layout.Installed())
                foreach (PackageFile f in installed.Manifest.Files)
                    if (HasLength(Path.Combine(installed.Dir, Native(f.Path)), f.Size)) local.Add(Key(f));
            foreach (Package p in _packages)
            {
                string staging = Path.Combine(_layout.StagingDir(p.Offer.Version), InstallLayout.FolderOf(p.Offer.Name));
                string parts = _layout.PartsDir(p.Offer.Version);
                foreach (PackageFile f in p.Files!)
                {
                    string key = Key(f);
                    if (local.Contains(key) || HasLength(Path.Combine(staging, Native(f.Path)), f.Size)) continue;
                    var part = new FileInfo(Path.Combine(parts, key));
                    long bytes = PackageDownloader.Expected(f.Size, p.Ratio);
                    p.Missing.Add((key, Math.Max(0, bytes - (part.Exists ? part.Length : 0))));
                }
            }
            Ready = true;
        }

        private static string Key(PackageFile f) => f.Sha256Hex + "-" + f.Size;

        private static string Native(string path) => path.Replace('/', Path.DirectorySeparatorChar);

        private static bool HasLength(string path, long size)
        {
            var file = new FileInfo(path);
            return file.Exists && file.Length == size;
        }

        private sealed class Package
        {
            public Package(OfferedPackage offer) => Offer = offer;
            public OfferedPackage Offer { get; }
            public readonly MemoryStream Deflated = new MemoryStream();
            public readonly List<(string Key, long Bytes)> Missing = new List<(string, long)>();
            public IReadOnlyList<PackageFile>? Files;
            public double Ratio = 1;
        }
    }
}
