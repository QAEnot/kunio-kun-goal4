using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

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
    /// <see cref="OnChunk"/>, on one thread, and calls <see cref="Tick"/> every frame).
    /// <list type="bullet">
    /// <item>File 0 (the manifest, deflated) first; it must inflate to the offer's SHA-256 and be the offered component and version.</item>
    /// <item>Then every file of the manifest is taken, in this order, from: the staging folder (a resumed download), any local
    /// install (<see cref="InstallLayout.Installed"/>: the own one, <c>versions/*/</c>, by size and SHA-256), a file of this download
    /// with the same bytes (the editor's exe is the client's), else the server.</item>
    /// <item>E30.s: what no disk has (by the manifests and the files' lengths) is asked for at once; the copies and their SHA-256 run
    /// on the worker meanwhile, and a local file that turns out wrong is downloaded after all.</item>
    /// <item>Up to <see cref="Window"/> requests in flight (E30.s: as many as the link answers promptly,
    /// <see cref="DownloadWindow"/>), <see cref="ChunkSize"/> apart along each file's deflated stream; the server answers a request
    /// past the end with an empty chunk, a short chunk ends the file. Without each file's deflated length a file is requested ahead up
    /// to an estimate (its raw size at the offer's overall ratio) and from there
    /// <see cref="Lookahead"/> chunks past the last full one, never past <see cref="Bound"/>.</item>
    /// <item>Deflated bytes are appended in order to <c>.staging/.parts/&lt;sha256&gt;-&lt;size&gt;</c> (out-of-order chunks wait in
    /// memory, at most the window); an interrupted download resumes from each part's length.</item>
    /// <item>A finished file is inflated (never beyond its manifest size), checked against size and SHA-256 and moved into place; a
    /// mismatch fails the download (its part is deleted, so the next try fetches it again). When everything is there each package
    /// is verified once more and marked complete for the updater (E30.i).</item>
    /// <item>E30.m: a request unanswered for <see cref="RequestTimeout"/> is sent again (when the server already answered a later one:
    /// it serves each peer's requests in order, so this one was dropped; or, when the server is silent, the oldest one as a probe);
    /// a late or duplicate answer is ignored. No answer at all for <see cref="StallTimeout"/> with requests in flight fails the
    /// download with "the server stopped answering" (<see cref="Stalled"/>); the parts stay for a resume.</item>
    /// <item>E30.m: with <c>background</c> the heavy steps (planning a manifest: hashing staged and local files, copying them;
    /// inflating, hashing and placing a finished file; the final check) run on one worker, in order; their results are applied on
    /// the caller's thread by <see cref="Tick"/>, so every state change stays there. Without it (the default, as E30.h) each step
    /// runs inline.</item>
    /// </list>
    /// </summary>
    public sealed class PackageDownloader : IDisposable
    {
        /// <summary>The most requests in flight (<see cref="DownloadWindow"/> finds how many); a server up to 0.1.x refuses more.</summary>
        public const int Window = 128;
        /// <summary>PackageChunk's most bytes (PackageChunk.MaxData): every chunk but a file's last is this long.</summary>
        public const int ChunkSize = 4096;
        /// <summary>Chunks asked for past the last full one once a file is longer than estimated (at least; a sixteenth of what came).</summary>
        public const int Lookahead = 8;
        /// <summary>E30.m: milliseconds after which an unanswered request is sent again.</summary>
        public const int RequestTimeout = 5000;
        /// <summary>E30.m: milliseconds without any chunk (requests in flight) after which the download fails.</summary>
        public const int StallTimeout = 30000;
        public const string PublisherError = "untrusted update publisher";
        public const string StalledError = "the server stopped answering";

        private readonly InstallLayout _layout;
        private readonly Action<int, int, uint> _request;
        private readonly DownloadWindow _window;
        private readonly Func<long> _clock;
        private readonly long _requestTimeout, _stallTimeout;
        private readonly bool _background;
        private readonly List<Pkg> _packages = new List<Pkg>();
        private readonly List<Blob> _blobs = new List<Blob>();                         // download order
        private readonly Dictionary<(int Package, int File), Blob> _bySource = new Dictionary<(int, int), Blob>();
        private readonly Dictionary<string, Blob> _byKey = new Dictionary<string, Blob>(StringComparer.Ordinal);
        // The worker's own (only its steps touch them; inline: the caller's): key → a verified file, the local installs' files.
        private readonly Dictionary<string, string> _have = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> _onDisk = new HashSet<string>(StringComparer.Ordinal);    // keys with a likely file on disk
        private Dictionary<string, List<string>>? _local;
        private readonly ConcurrentQueue<Action?> _results = new ConcurrentQueue<Action?>();
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        private Task _chain = Task.CompletedTask;
        private int _jobs;                                                              // steps given to the worker, not yet applied
        private bool _started, _strayLogged, _taking, _verifying, _disposed;
        private long _tick = long.MaxValue, _tickBefore = long.MaxValue;                 // the last two Ticks (none yet: never earlier)
        private long _heard, _answeredSentAt = long.MinValue, _probed = long.MinValue / 4;  // (now - _probed must not overflow)

        /// <param name="request">Sends PackageRequest(package, file, offset) to the server.</param>
        /// <param name="window">The most requests in flight.</param>
        /// <param name="clock">Milliseconds (default a <see cref="Stopwatch"/>: <see cref="Environment.TickCount64"/> is 16 ms coarse).</param>
        /// <param name="background">Runs the heavy steps on a worker (results applied by <see cref="Tick"/>).</param>
        public PackageDownloader(InstallLayout layout, string version, IEnumerable<OfferedPackage> packages, Action<int, int, uint> request,
            int window = Window, Func<long>? clock = null, int requestTimeout = RequestTimeout, int stallTimeout = StallTimeout,
            bool background = false)
        {
            _layout = layout ?? throw new ArgumentNullException(nameof(layout));
            _request = request ?? throw new ArgumentNullException(nameof(request));
            if (window < 1) throw new ArgumentOutOfRangeException(nameof(window));
            if (requestTimeout < 1) throw new ArgumentOutOfRangeException(nameof(requestTimeout));
            if (stallTimeout < 1) throw new ArgumentOutOfRangeException(nameof(stallTimeout));
            _window = new DownloadWindow(window);
            if (clock == null)
            {
                Stopwatch watch = Stopwatch.StartNew();
                clock = () => watch.ElapsedMilliseconds;
            }
            _clock = clock;
            _requestTimeout = requestTimeout;
            _stallTimeout = stallTimeout;
            _background = background;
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

        /// <summary>E30.m: failed because the server stopped answering (<see cref="StalledError"/>); a new downloader resumes.</summary>
        public bool Stalled { get; private set; }

        /// <summary>E30.m: steps on the worker whose results <see cref="Tick"/> has not applied yet.</summary>
        public bool Busy => _jobs > 0;

        /// <summary>E30.m: called at each step of the worker (and each buffer of a long one) with its name (plan, inflate, copy, hash,
        /// verify) and the cancellation of <see cref="Dispose"/>: tests, diagnostics. Set before <see cref="Start"/>.</summary>
        public Action<string, CancellationToken>? WorkerStep { get; set; }

        /// <summary>Requests sent and not yet answered.</summary>
        public int InFlight { get; private set; }

        /// <summary>E30.s: how many may be in flight now.</summary>
        public int WindowSize => _window.Size;

        /// <summary>Deflated bytes received from the server.</summary>
        public long Received { get; private set; }

        /// <summary>Bytes of files taken from local installs instead of the server.</summary>
        public long Reused { get; private set; }

        /// <summary>Deflated bytes already in the staging folder's parts when the download started (resumed).</summary>
        public long Resumed { get; private set; }

        /// <summary>Requests sent in all (the empty answers past a file's end and the ones sent again included).</summary>
        public long Requests { get; private set; }

        /// <summary>E30.m: requests sent again after <see cref="RequestTimeout"/>.</summary>
        public long Resent { get; private set; }

        /// <summary>E30.m: answers that came again for a range already answered (ignored).</summary>
        public long Duplicates { get; private set; }

        /// <summary>The packages' manifests, once they arrived (null before).</summary>
        public IReadOnlyList<PackageManifest?> Manifests => _packages.Select(p => p.Manifest).ToList();

        /// <summary>E30.r: progress in deflated bytes, as they travel (the same measure as <see cref="DownloadEstimate"/>): done (a
        /// resumed part's included) of the expected total. A file counts by its raw size at its package's deflate ratio until its end
        /// is known, then by its real length; a package whose manifest has not come yet by its offered size. Files taken from disk
        /// are not counted.</summary>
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
                    total += b.End ?? Math.Max(b.Expected, b.Contiguous + 1);
                    done += b.Contiguous;
                }
                return (done, Math.Max(done, total));
            }
        }

        /// <summary>E30.r: about how long a file of <paramref name="size"/> bytes is deflated, at its package's ratio (deflated /
        /// raw, at most 1).</summary>
        public static long Expected(long size, double ratio) => (long)Math.Ceiling(size * Math.Min(1, ratio));

        /// <summary>A line for the log (planning, finished files, the end). Raised on the caller's thread.</summary>
        public event Action<string>? Log;

        /// <summary>Plans what it can without the server (manifests already staged) and sends the first requests (with
        /// <c>background</c>: once <see cref="Tick"/> applied the plan of a staged manifest).</summary>
        public void Start()
        {
            if (_started || _disposed) return;
            _started = true;
            _heard = _clock();
            Run(() => Dispatch(token =>
            {
                Directory.CreateDirectory(_layout.PartsDir(Version));
                var plans = new Plan?[_packages.Count];
                for (int i = 0; i < _packages.Count; i++)
                {
                    Pkg p = _packages[i];
                    string file = Path.Combine(p.Dir, PackageManifest.FileName(p.Offer.Name));
                    if (!File.Exists(file)) continue;
                    byte[] bytes = File.ReadAllBytes(file);
                    if (PackageManifest.Hash(bytes).AsSpan().SequenceEqual(p.Offer.ManifestSha256)) plans[i] = PlanManifest(p, bytes, token);
                }
                return () =>
                {
                    for (int i = 0; i < _packages.Count; i++)
                    {
                        Pkg p = _packages[i];
                        if (plans[i] is { } plan)
                        {
                            Log?.Invoke($"{p.Offer.Name}: manifest already staged");
                            TakePlan(p, plan);
                            continue;
                        }
                        var blob = new Blob(p.Offer.Index, 0, "manifest-" + p.Offer.Name, PackageManifest.MaxBytes, null, manifest: true)
                        { Estimate = ChunkSize * 2 };
                        blob.Destinations.Add(Path.Combine(p.Dir, PackageManifest.FileName(p.Offer.Name)));
                        p.Manifest0 = blob;
                        Add(blob);
                    }
                };
            }));
        }

        /// <summary>A PackageChunk from the server. Chunks for nothing requested and repeated answers are ignored.</summary>
        public void OnChunk(int package, int file, uint offset, ReadOnlySpan<byte> data)
        {
            if (State != DownloadState.Running) return;
            if (!_bySource.TryGetValue((package, file), out Blob? b) || !b.Outstanding.Remove(offset, out long sent))
            {
                if (b != null && offset < b.Next && offset % ChunkSize == 0) { Duplicates++; return; }   // a late answer to a request sent again
                if (!_strayLogged) Log?.Invoke($"a chunk nobody asked for: package {package} file {file} at {offset} (logged once)");
                _strayLogged = true;
                return;
            }

            InFlight--;
            Received += data.Length;
            _heard = _clock();
            _window.OnAnswer(sent, _heard, _tickBefore);                                // the transport is polled after or before Tick
            _answeredSentAt = Math.Max(_answeredSentAt, sent);
            if (b.Finished) { Run(Fill); return; }                                      // a request past the end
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
                Settle();
            });
        }

        /// <summary>E30.m: every frame: applies what the worker finished, sends requests that timed out again, fails a stalled
        /// download.</summary>
        public void Tick()
        {
            while (_results.TryDequeue(out Action? apply))
            {
                _jobs--;
                Apply(apply);
            }
            if (State != DownloadState.Running || !_started) return;
            long now = _clock();
            _tickBefore = _tick;
            _tick = now;
            if (!_blobs.Any(b => !b.Finished && b.Outstanding.Count > 0))               // nothing awaited (past a finished file's end
            {                                                                           // does not count): silence is no stall
                _heard = now;
                return;
            }
            if (now - _heard >= _stallTimeout)
            {
                Stalled = true;
                Fail(StalledError);
                return;
            }

            var late = new List<(Blob Blob, uint Offset)>();
            (Blob Blob, uint Offset, long Sent)? oldest = null;
            foreach (Blob b in _blobs)
                foreach (KeyValuePair<uint, long> r in b.Finished ? Enumerable.Empty<KeyValuePair<uint, long>>() : b.Outstanding)
                {
                    if (now - r.Value < _requestTimeout) continue;
                    if (r.Value < _answeredSentAt) late.Add((b, r.Key));                 // the server answered a later one: dropped
                    else if (oldest == null || r.Value < oldest.Value.Sent) oldest = (b, r.Key, r.Value);
                }
            if (late.Count == 0 && oldest is { } o && now - _heard >= _requestTimeout && now - _probed >= _requestTimeout)
            {
                late.Add((o.Blob, o.Offset));                                           // a silent server: probe with the oldest
                _probed = now;
            }
            foreach ((Blob b, uint offset) in late)
            {
                b.Outstanding[offset] = now;
                Requests++;
                Resent++;
                _request(b.Package, b.File, offset);
            }
            if (late.Count > 0) Log?.Invoke($"sent {late.Count} unanswered request(s) again ({Resent} in all)");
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

        // The part is whole: close it here, inflate, check and place it on the worker.
        private void Complete(Blob b)
        {
            b.Part?.Dispose();
            b.Part = null;
            b.Finished = true;
            b.Pending.Clear();
            string part = b.PartPath(_layout.PartsDir(Version));
            var destinations = b.Destinations.ToList();                                // later ones get a copy (TakePlan)
            if (b.Manifest)
            {
                Pkg p = _packages.Single(q => q.Manifest0 == b);
                Dispatch(token =>
                {
                    Step("inflate", token);
                    if (!File.Exists(part)) File.WriteAllBytes(part, Array.Empty<byte>());
                    byte[] raw = Inflate(part, b.Size, out bool tooLong, token);
                    if (tooLong || !PackageManifest.Hash(raw).AsSpan().SequenceEqual(p.Offer.ManifestSha256))
                    {
                        File.Delete(part);
                        throw new InvalidDataException($"{p.Offer.Name}: the manifest is not the offered one");
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(destinations[0])!);
                    File.WriteAllBytes(destinations[0], raw);
                    File.Delete(part);
                    Plan plan = PlanManifest(p, raw, token);
                    return () => TakePlan(p, plan);
                });
                return;
            }

            long size = b.Size;
            byte[] sha = b.Sha256!;
            string key = b.Key, name = b.Name;
            Dispatch(token =>
            {
                if (!File.Exists(part)) File.WriteAllBytes(part, Array.Empty<byte>()); // an empty file deflates to nothing (no write, no block)
                string tmp = part + ".raw";
                if (!InflateTo(part, tmp, size, sha, token))
                {
                    File.Delete(part);
                    File.Delete(tmp);
                    throw new InvalidDataException($"{name}: does not match its manifest (size or SHA-256)");
                }
                Place(tmp, destinations, token);
                File.Delete(part);
                _have[key] = destinations[0];
                return null;
            });
        }

        private sealed class Fetch
        {
            public Fetch(int file, string key, string dest, PackageFile f) { File = file; Key = key; Dest = dest; F = f; }
            public int File { get; }
            public string Key { get; }
            public string Dest { get; }
            public PackageFile F { get; }
        }

        private sealed class Plan
        {
            public Plan(PackageManifest manifest, long raw) { Manifest = manifest; Raw = raw; }
            public PackageManifest Manifest { get; }
            public long Raw { get; }
            public int Staged, Copied;
            public long Reused;
            public readonly List<Fetch> Fetch = new List<Fetch>();
            public readonly List<Fetch> Local = new List<Fetch>();                      // likely on disk: TakeLocal checks
        }

        // On the worker: parse a package's manifest and split its files, without reading them, into those no disk has (to fetch at
        // once) and those that seem to be on disk by name or key and length (TakeLocal).
        private Plan PlanManifest(Pkg p, byte[] bytes, CancellationToken token)
        {
            Step("plan", token);
            if (!PackageManifest.TryParse(bytes, out PackageManifest? m, out string? error))
                throw new InvalidDataException($"{p.Offer.Name}: bad manifest: {error}");
            if (m!.Component != p.Offer.Name || m.Version != p.Offer.Version)
                throw new InvalidDataException($"{p.Offer.Name}: the manifest is {m.Component} {m.Version}");
            if (m.Platform != p.Offer.Platform || !PublisherTrust.Allows(_layout.Root, m))
                throw new InvalidDataException(PublisherError);
            var plan = new Plan(m, bytes.Length + m.Files.Sum(f => f.Size));
            for (int i = 0; i < m.Files.Count; i++)
            {
                PackageFile f = m.Files[i];
                string dest = Path.Combine(p.Dir, f.Path.Replace('/', Path.DirectorySeparatorChar));
                string key = PackageManifest.Hex(f.Sha256) + "-" + f.Size;
                bool local = _onDisk.Contains(key) || HasLength(dest, f.Size) || LocalFiles(key).Any(path => HasLength(path, f.Size));
                if (local) _onDisk.Add(key);
                (local ? plan.Local : plan.Fetch).Add(new Fetch(i + 1, key, dest, f));
            }
            return plan;
        }

        // On the worker, once every package is planned: take what is on disk already (staged, a verified file of this download, a
        // local install), checking each file's SHA-256; what is not there after all is to fetch.
        private Plan TakeLocal(Plan first, CancellationToken token)
        {
            var plan = new Plan(first.Manifest, first.Raw);
            foreach (Fetch x in first.Local)
            {
                PackageFile f = x.F;
                if (Matches(x.Dest, f.Size, f.Sha256, token)) { _have[x.Key] = x.Dest; plan.Staged++; continue; }
                if (_have.TryGetValue(x.Key, out string? known) && TryCopy(known, x.Dest, f, token)) { plan.Copied++; continue; }
                if (TryLocal(x.Key, x.Dest, f, token)) { plan.Copied++; plan.Reused += f.Size; continue; }
                plan.Fetch.Add(x);
            }
            return plan;
        }

        private static bool HasLength(string path, long size)
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length == size;
        }

        // On the caller: the manifest is known; its files to fetch become blobs (or more destinations of one of this download).
        private void TakePlan(Pkg p, Plan plan)
        {
            PackageManifest m = plan.Manifest;
            p.Manifest = m;
            p.Plan ??= plan;
            Reused += plan.Reused;
            foreach (Fetch x in plan.Fetch)
            {
                if (_byKey.TryGetValue(x.Key, out Blob? same))
                {
                    if (!same.Finished) { same.Destinations.Add(x.Dest); continue; }
                    string key = x.Key, dest = x.Dest;                                  // finished on the worker, just before: copy it
                    PackageFile f = x.F;
                    Dispatch(token =>
                    {
                        if (!_have.TryGetValue(key, out string? from) || !TryCopy(from, dest, f, token))
                            throw new InvalidDataException($"{p.Offer.Name}/{f.Path}: cannot copy it from this download");
                        return null;
                    });
                    p.Shared++;
                    continue;
                }
                var blob = new Blob(p.Offer.Index, x.File, x.Key, x.F.Size, x.F.Sha256.ToArray(), manifest: false)
                {
                    Name = $"{p.Offer.Name}/{x.F.Path}",
                    Expected = PackageDownloader.Expected(x.F.Size, plan.Raw == 0 ? 1 : (double)p.Offer.Size / plan.Raw),
                    Estimate = Math.Max(ChunkSize, plan.Raw == 0 ? x.F.Size : (long)((double)x.F.Size * p.Offer.Size / plan.Raw * 1.05) + ChunkSize),
                };
                blob.Destinations.Add(x.Dest);
                string part = blob.PartPath(_layout.PartsDir(Version));
                if (File.Exists(part))
                {
                    long length = new FileInfo(part).Length;
                    if (length > Bound(x.F.Size)) File.Delete(part);
                    else { blob.Contiguous = blob.HighestFull = blob.Next = length; Resumed += length; }
                }
                Add(blob);
                p.Fetched++;
            }
            if (plan != p.Plan)
                Log?.Invoke($"{p.Offer.Name} {m.Version}: {m.Files.Count} files: {plan.Staged} staged, {plan.Copied + p.Shared} from disk, {p.Fetched} to download");
        }

        private void Add(Blob b)
        {
            _blobs.Add(b);
            _bySource[(b.Package, b.File)] = b;
            _byKey[b.Key] = b;
        }

        // Every package planned: take the local files. Every blob done and applied: verify each package and mark it complete (on the worker); else fill the window.
        private void Settle()
        {
            if (State != DownloadState.Running || _verifying) return;
            if (!_taking && _packages.All(p => p.Plan != null))
            {
                _taking = true;                                                         // in the offer's order, after every package's plan:
                foreach (Pkg p in _packages)                                            // a long copy holds up no request
                    Dispatch(token =>
                    {
                        Plan rest = TakeLocal(p.Plan!, token);
                        return () => TakePlan(p, rest);
                    });
                if (State != DownloadState.Running || _verifying) return;               // inline: all of it has run
            }
            if (_jobs == 0 && _packages.All(p => p.Manifest != null) && _blobs.All(b => b.Finished))
            {
                _verifying = true;
                Dispatch(token =>
                {
                    foreach (Pkg p in _packages)
                    {
                        Step("verify", token);
                        int missing = 0, wrong = 0;
                        foreach (PackageFile f in p.Manifest!.Files)
                        {
                            string path = Path.Combine(p.Dir, f.Path.Replace('/', Path.DirectorySeparatorChar));
                            if (!File.Exists(path)) missing++;
                            else if (!Matches(path, f.Size, f.Sha256, token)) wrong++;
                        }
                        if (missing + wrong > 0)
                            throw new InvalidDataException($"{p.Offer.Name}: after the download {missing} missing, {wrong} differ");
                    }
                    token.ThrowIfCancellationRequested();
                    foreach (Pkg p in _packages) File.WriteAllText(_layout.CompleteMarker(Version, p.Offer.Name), p.Manifest!.Sha256Hex + "\n");
                    string parts = _layout.PartsDir(Version);
                    if (Directory.Exists(parts) && !Directory.EnumerateFileSystemEntries(parts).Any()) Directory.Delete(parts);
                    return () =>
                    {
                        State = DownloadState.Staged;
                        Log?.Invoke($"staged {Version}: {string.Join(", ", _packages.Select(p => p.Offer.Name))}; {Received} bytes received, "
                            + $"{Reused} taken from disk, {Requests} requests");
                    };
                });
                return;
            }
            Fill();
        }

        private void Fill()
        {
            long now = -1;
            foreach (Blob b in _blobs)
            {
                if (InFlight >= _window.Size) return;
                if (b.Finished || b.End != null) continue;
                long limit = Math.Min(Bound(b.Size) + ChunkSize, Math.Max(b.Estimate, b.HighestFull + Math.Max((long)Lookahead * ChunkSize, b.HighestFull / 16)));
                while (InFlight < _window.Size && b.Next < limit && b.Next < b.FirstEmpty && b.Next <= uint.MaxValue)
                {
                    if (now < 0) now = _clock();
                    if (InFlight == 0) _heard = now;                                    // the silence counts from here
                    uint offset = (uint)b.Next;
                    b.Next += ChunkSize;
                    b.Outstanding[offset] = now;
                    InFlight++;
                    Requests++;
                    _request(b.Package, b.File, offset);
                }
            }
        }

        // A heavy step: on the worker (its result applied by Tick) or, inline, at once. The step returns what to apply on the
        // caller's thread (null: nothing but Settle); a disk or data error fails the download.
        private void Dispatch(Func<CancellationToken, Action?> step)
        {
            if (_disposed) return;
            _jobs++;
            if (!_background)
            {
                Action? apply = Work(step, _cancel.Token);
                _jobs--;
                Apply(apply);
                return;
            }
            CancellationToken token = _cancel.Token;
            _chain = _chain.ContinueWith(_ => _results.Enqueue(Work(step, token)), CancellationToken.None,
                TaskContinuationOptions.None, TaskScheduler.Default);
        }

        private Action? Work(Func<CancellationToken, Action?> step, CancellationToken token)
        {
            try
            {
                token.ThrowIfCancellationRequested();
                return step(token);
            }
            catch (OperationCanceledException) { return null; }
            catch (Exception e)
            {
                string error = e is IOException or UnauthorizedAccessException or InvalidDataException ? e.Message : e.GetType().Name + ": " + e.Message;
                return () => Fail(error);
            }
        }

        private void Apply(Action? apply)
        {
            if (State != DownloadState.Running || _disposed) return;
            Run(() =>
            {
                apply?.Invoke();
                Settle();
            });
        }

        private void Step(string name, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            WorkerStep?.Invoke(name, token);
            token.ThrowIfCancellationRequested();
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

        /// <summary>Stops (the connection is gone): cancels the worker and waits for it (a file being inflated or copied is dropped,
        /// never left half-written outside <c>.parts/</c>), closes the parts, so a later downloader resumes from them.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _cancel.Cancel();
            try { _chain.Wait(); }
            catch (AggregateException) { }                                              // the steps catch their own; nothing expected
            foreach (Blob b in _blobs) { b.Part?.Dispose(); b.Part = null; }
            if (State == DownloadState.Running) { State = DownloadState.Failed; Error ??= "stopped"; }
            while (_results.TryDequeue(out _)) _jobs--;
            _cancel.Dispose();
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
        private static readonly List<string> NoFiles = new List<string>();

        // The local installs' files with that key (their manifests say so; the files are not read).
        private List<string> LocalFiles(string key)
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
            return _local.TryGetValue(key, out List<string>? paths) ? paths : NoFiles;
        }

        private bool TryLocal(string key, string dest, PackageFile f, CancellationToken token)
        {
            foreach (string source in LocalFiles(key))
                if (TryCopy(source, dest, f, token)) { _have[key] = dest; return true; }
            return false;
        }

        // Copies a file, checking size and SHA-256 on the way; false (nothing left behind) when it is not the manifest's.
        private bool TryCopy(string source, string dest, PackageFile f, CancellationToken token)
        {
            if (!File.Exists(source)) return false;
            if (new FileInfo(source).Length != f.Size) return false;
            return CopyFile(source, dest, f.Sha256.ToArray(), token);
        }

        // Copies through dest.copy (deleted on a mismatch, an error or a cancel), checking the SHA-256 when given, then moves it in.
        private bool CopyFile(string source, string dest, byte[]? sha256, CancellationToken token)
        {
            string tmp = dest + ".copy";
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            bool ok = false;
            try
            {
                using (FileStream input = File.OpenRead(source))
                using (var output = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                using (IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                {
                    var buffer = new byte[81920];
                    int n;
                    while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        Step("copy", token);
                        hash.AppendData(buffer, 0, n);
                        output.Write(buffer, 0, n);
                    }
                    ok = sha256 == null || hash.GetHashAndReset().AsSpan().SequenceEqual(sha256);
                }
                if (ok) File.Move(tmp, dest, overwrite: true);
                return ok;
            }
            finally
            {
                if (!ok) TryDelete(tmp);
            }
        }

        private bool Matches(string path, long size, ReadOnlySpan<byte> sha256, CancellationToken token)
        {
            if (!File.Exists(path)) return false;
            using FileStream s = File.OpenRead(path);
            if (s.Length != size) return false;
            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[81920];
            int n;
            while ((n = s.Read(buffer, 0, buffer.Length)) > 0)
            {
                Step("hash", token);
                hash.AppendData(buffer, 0, n);
            }
            return hash.GetHashAndReset().AsSpan().SequenceEqual(sha256);
        }

        // The first destination gets the file (moved), the others a copy.
        private void Place(string tmp, List<string> destinations, CancellationToken token)
        {
            for (int i = destinations.Count - 1; i >= 1; i--) CopyFile(tmp, destinations[i], null, token);
            Directory.CreateDirectory(Path.GetDirectoryName(destinations[0])!);
            File.Move(tmp, destinations[0], overwrite: true);
        }

        private byte[] Inflate(string part, long max, out bool tooLong, CancellationToken token)
        {
            using var input = new DeflateStream(File.OpenRead(part), CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buffer = new byte[81920];
            int n;
            tooLong = false;
            while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                if (output.Length + n > max) { tooLong = true; break; }
                output.Write(buffer, 0, n);
            }
            return output.ToArray();
        }

        // Inflates into tmp, never beyond size; true when the bytes are the manifest's (size and SHA-256). A cancel deletes tmp.
        private bool InflateTo(string part, string tmp, long size, byte[] sha256, CancellationToken token)
        {
            long total = 0;
            bool written = false;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            try
            {
                using (var input = new DeflateStream(File.OpenRead(part), CompressionMode.Decompress))
                using (var output = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                {
                    var buffer = new byte[81920];
                    int n;
                    while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        Step("inflate", token);
                        total += n;
                        if (total > size) return false;
                        hash.AppendData(buffer, 0, n);
                        output.Write(buffer, 0, n);
                    }
                }
                written = true;
            }
            catch (InvalidDataException) { return false; }                             // not a deflate stream
            finally
            {
                if (!written) TryDelete(tmp);
            }
            return total == size && hash.GetHashAndReset().AsSpan().SequenceEqual(sha256);
        }

        private static void TryDelete(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private sealed class Pkg
        {
            public Pkg(OfferedPackage offer, string dir) { Offer = offer; Dir = dir; }
            public OfferedPackage Offer { get; }
            public string Dir { get; }
            public PackageManifest? Manifest;
            public Plan? Plan;                                                          // the first (PlanManifest's)
            public int Fetched, Shared;                                                 // files asked for; copied from a finished one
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
            public readonly Dictionary<uint, long> Outstanding = new Dictionary<uint, long>();   // offset → when sent
            public readonly Dictionary<long, byte[]> Pending = new Dictionary<long, byte[]>();
            public long Contiguous, Next, HighestFull, Estimate, Expected;                // Estimate: to request ahead; Expected: to show
            public long FirstEmpty = long.MaxValue;
            public long? End;
            public bool Finished;
            public FileStream? Part;

            public string PartPath(string partsDir) => Path.Combine(partsDir, Key);
        }
    }
}
