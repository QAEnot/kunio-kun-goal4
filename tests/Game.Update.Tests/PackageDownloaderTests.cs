using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Update;
using Kunio.Game.Update;

namespace Kunio.Game.Update.Tests;

/// <summary>E30.h: the client's download of offered packages (docs/UPDATES.md §3, §4, §7) against an in-memory server that answers
/// as E30.g's UpdateTransfer does (4096-byte chunks of each file's deflated stream, an empty chunk at or past the end). E30.m: the
/// downloaders run their heavy steps on the worker (background) against the server's fake clock; Tick applies them.</summary>
public sealed class PackageDownloaderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kunio-download-" + Guid.NewGuid().ToString("N"));

    public PackageDownloaderTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    // A server: (package, file) → the deflated bytes; requests wait in a queue until Deliver. E30.m: a fake clock (ms), requests
    // the server drops (Drop: true = never answered), and a silent mode (nothing is queued).
    private sealed class Server
    {
        public readonly Dictionary<(int, int), byte[]> Blobs = new();
        public readonly List<(int Package, int File, uint Offset)> Queue = new();
        public readonly List<(int Package, int File, uint Offset)> All = new();
        public long Now;
        public bool Silent;
        public Func<(int Package, int File, uint Offset), bool>? Drop;

        public long Clock() => Now;

        public void Request(int package, int file, uint offset)
        {
            All.Add((package, file, offset));
            if (Silent || Drop?.Invoke((package, file, offset)) == true) return;
            Queue.Add((package, file, offset));
        }

        public void Answer(PackageDownloader d, (int Package, int File, uint Offset) r)
        {
            byte[] blob = Blobs[(r.Package, r.File)];
            int n = r.Offset >= blob.Length ? 0 : (int)Math.Min(PackageDownloader.ChunkSize, blob.Length - r.Offset);
            d.OnChunk(r.Package, r.File, r.Offset, n == 0 ? ReadOnlySpan<byte>.Empty : blob.AsSpan((int)r.Offset, n));
        }

        /// <summary>Answers up to <paramref name="max"/> queued requests (shuffled with <paramref name="random"/>); the count answered.</summary>
        public int Deliver(PackageDownloader d, Random? random = null, int max = int.MaxValue)
        {
            var batch = Queue.Take(max).ToList();
            Queue.RemoveRange(0, batch.Count);
            if (random != null) batch = batch.OrderBy(_ => random.Next()).ToList();
            foreach (var r in batch) Answer(d, r);
            return batch.Count;
        }

        /// <summary>Ticks until the downloader asks for something or its worker is idle (its results applied).</summary>
        public void Settle(PackageDownloader d)
        {
            var limit = Stopwatch.StartNew();
            for (d.Tick(); Queue.Count == 0 && d.Busy; d.Tick())
            {
                Assert.True(limit.ElapsedMilliseconds < 60_000, "the worker never finished");
                Thread.Sleep(1);
            }
        }

        /// <summary>Delivers (and ticks) until nothing is asked and the worker is idle; the most requests seen in flight.</summary>
        public int Run(PackageDownloader d, Random? random = null)
        {
            int most = 0;
            for (Settle(d); Queue.Count > 0; Settle(d))
            {
                most = Math.Max(most, d.InFlight);
                Deliver(d, random);
            }
            return most;
        }

        /// <summary>E30.m: as Run, the clock advancing <paramref name="step"/> ms a delivery and while nothing is asked, until the
        /// download ends or <paramref name="limit"/> ms; <paramref name="each"/> runs before every delivery.</summary>
        public void RunTimed(PackageDownloader d, int step = 100, long limit = 120_000, Action? each = null)
        {
            while (d.State == DownloadState.Running && Now < limit)
            {
                Settle(d);
                each?.Invoke();
                if (Queue.Count > 0) Deliver(d);
                Now += step;
            }
            Settle(d);
        }
    }

    private static byte[] Deflate(byte[] raw, CompressionLevel level = CompressionLevel.Optimal)
    {
        using var output = new MemoryStream();
        using (var d = new DeflateStream(output, level, leaveOpen: true)) d.Write(raw);
        return output.ToArray();
    }

    // Text that deflates to about a half, so the window matters (hundreds of KB) without being slow.
    private static byte[] Text(int size, int seed)
    {
        var random = new Random(seed);
        var words = new[] { "kunio", "riki", "goal", "ball", "shot", "pass", "keeper", "nekketsu", "soccer", "league" };
        var s = new StringBuilder(size + 16);
        while (s.Length < size) s.Append(words[random.Next(words.Length)]).Append(random.Next().ToString("x")).Append(' ');
        return Encoding.ASCII.GetBytes(s.ToString(0, size));
    }

    // Writes a component's files and manifest into <root>/<folder>/ and serves it as package <index>.
    private (OfferedPackage Offer, PackageManifest Manifest) Release(Server? server, string root, int index, string component, string version,
        IReadOnlyDictionary<string, byte[]> files, string entry = "Kunio.exe")
    {
        string dir = Path.Combine(root, InstallLayout.FolderOf(component));
        foreach ((string path, byte[] bytes) in files)
        {
            string full = Path.Combine(dir, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, bytes);
        }
        PackageManifest m = PackageManifest.FromFolder(dir, component, version, 8, 1, "windows-x64", entry, files.Keys);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string keys = Directory.CreateDirectory(Path.Combine(_dir, "install", PublisherTrust.DirectoryName)).FullName;
        File.WriteAllText(Path.Combine(keys, PublisherTrust.Fingerprint(key) + ".pem"), key.ExportSubjectPublicKeyInfoPem());
        m = PublisherTrust.Sign(m, key);
        byte[] manifest = m.ToBytes();
        File.WriteAllBytes(Path.Combine(dir, PackageManifest.FileName(component)), manifest);
        long size = 0;
        var blobs = new List<byte[]> { Deflate(manifest) };
        blobs.AddRange(m.Files.Select(f => Deflate(files[f.Path])));
        for (int i = 0; i < blobs.Count; i++)
        {
            size += blobs[i].Length;
            if (server != null) server.Blobs[(index, i)] = blobs[i];
        }
        return (new OfferedPackage(index, component, version, "windows-x64", size, m.Sha256), m);
    }

    private static Dictionary<string, byte[]> ClientFiles(int seed, int exe = 1_000_000) => new()
    {
        ["Kunio.exe"] = Text(exe, seed),
        ["Kunio.pck"] = Text(20_000, seed + 1),
        ["data_Kunio.Client_windows_x86_64/Kunio.Game.Core.dll"] = Text(50_000, seed + 2),
        ["data_Kunio.Client_windows_x86_64/empty.txt"] = Array.Empty<byte>(),
    };

    private PackageDownloader Downloader(InstallLayout layout, string version, Server server, params OfferedPackage[] offers)
    {
        var d = new PackageDownloader(layout, version, offers, server.Request, clock: server.Clock, background: true);
        return d;
    }

    [Fact]
    public void PackageDownloader_StagesTheChosenPackagesVerifiedWithinTheWindow()
    {
        string release = Path.Combine(_dir, "release");
        var server = new Server();
        Dictionary<string, byte[]> client = ClientFiles(1);
        var editor = new Dictionary<string, byte[]> { ["KunioTeamEditor.exe"] = client["Kunio.exe"], ["KunioTeamEditor.pck"] = Text(3000, 9) };
        var (c, cm) = Release(server, release, 0, PackageManifest.Client, "0.2.0", client);
        var (e, em) = Release(server, release, 1, PackageManifest.Editor, "0.2.0", editor, "KunioTeamEditor.exe");
        var layout = new InstallLayout(Path.Combine(_dir, "install"));
        PackageDownloader d = Downloader(layout, "0.2.0", server, c, e);
        d.Start();
        int most = server.Run(d, new Random(5));

        Assert.Null(d.Error);
        Assert.Equal(DownloadState.Staged, d.State);
        Assert.InRange(most, DownloadWindow.First + 1, PackageDownloader.Window);           // the window grew, never past the most
        string staging = layout.StagingDir("0.2.0");
        Assert.True(cm.Verify(Path.Combine(staging, "game")).Complete);
        Assert.True(em.Verify(Path.Combine(staging, "game")).Complete);
        Assert.Equal(cm.ToBytes(), File.ReadAllBytes(Path.Combine(staging, "game", "manifest.json")));
        Assert.True(layout.IsComplete("0.2.0", cm) && layout.IsComplete("0.2.0", em));
        Assert.False(Directory.Exists(layout.PartsDir("0.2.0")));                        // parts removed
        int editorExe = em.Files.ToList().FindIndex(f => f.Path == "KunioTeamEditor.exe") + 1;
        Assert.DoesNotContain(server.All, r => r.Package == 1 && r.File == editorExe);    // the client's exe is not sent twice
        Assert.Equal(d.Progress.Total, d.Progress.Done);
        // Requests past a file's end (empty answers) stay a few per file: the estimate from the offer's ratio, then the lookahead.
        var fetched = server.Blobs.Where(b => b.Key != (1, editorExe)).ToList();
        long useful = fetched.Sum(b => b.Value.Length / PackageDownloader.ChunkSize + 1);
        Assert.True(d.Requests <= useful + 5 * fetched.Count, $"{d.Requests} requests for {useful} chunks of {fetched.Count} files");
        Assert.Equal(server.Blobs.Where(b => b.Key != (1, editorExe)).Sum(b => (long)b.Value.Length), d.Received);
        InstalledPackage staged = Assert.Single(layout.Installed(), p => p.Manifest.Component == PackageManifest.Client);
        Assert.True(staged.Staged);
        Assert.NotNull(layout.Find(PackageManifest.Client, "0.2.0", c.ManifestSha256, 8, 1));
    }

    [Fact]
    public void PackageDownloader_TakesFilesItHasByHashFromTheOwnInstallAndVersions()
    {
        string root = Path.Combine(_dir, "install");
        Dictionary<string, byte[]> old = ClientFiles(1);
        Release(null, root, 0, PackageManifest.Client, "0.1.1", old);                     // <root>/game: the own install
        var other = new Dictionary<string, byte[]> { ["KunioTeamEditor.exe"] = old["Kunio.exe"], ["KunioTeamEditor.pck"] = Text(3000, 9) };
        Release(null, Path.Combine(root, "versions", "0.1.5"), 0, PackageManifest.Editor, "0.1.5", other, "KunioTeamEditor.exe");

        var server = new Server();
        Dictionary<string, byte[]> next = ClientFiles(1);
        next["data_Kunio.Client_windows_x86_64/Kunio.Game.Core.dll"] = Text(50_000, 77);   // a day's change: one file
        next["Kunio.pck"] = other["KunioTeamEditor.pck"];                                  // found in versions/0.1.5
        var (c, cm) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", next);
        var layout = InstallLayout.FromGameFolder(Path.Combine(root, "game"))!;
        Assert.Equal(Path.GetFullPath(root), layout.Root);
        PackageDownloader d = Downloader(layout, "0.2.0", server, c);
        d.Start();
        server.Run(d);

        Assert.Equal(DownloadState.Staged, d.State);
        int dll = cm.Files.ToList().FindIndex(f => f.Path.EndsWith("Core.dll", StringComparison.Ordinal)) + 1;
        Assert.Equal(new[] { 0, dll }, server.All.Select(r => r.File).Distinct().OrderBy(f => f).ToArray());
        Assert.Equal(cm.Files.Where(f => f.Path != "data_Kunio.Client_windows_x86_64/Kunio.Game.Core.dll").Sum(f => f.Size), d.Reused);
        Assert.True(cm.Verify(Path.Combine(layout.StagingDir("0.2.0"), "game")).Complete);
        Assert.Equal(server.Blobs[(0, dll)].Length, d.Progress.Total);                    // only what travelled, deflated (E30.r)
        Assert.Equal(d.Progress.Total, d.Progress.Done);
    }

    [Fact]
    public void PackageDownloader_AsksForWhatNoDiskHasWhileItCopiesTheRest()
    {
        string root = Path.Combine(_dir, "install");
        Dictionary<string, byte[]> old = ClientFiles(1);
        Release(null, root, 0, PackageManifest.Client, "0.1.1", old);
        byte[] damaged = (byte[])old["Kunio.pck"].Clone();
        damaged[100] ^= 1;                                                                // the manifest's length, other bytes
        File.WriteAllBytes(Path.Combine(root, "game", "Kunio.pck"), damaged);

        var server = new Server();
        Dictionary<string, byte[]> next = ClientFiles(1);
        next["data_Kunio.Client_windows_x86_64/Kunio.Game.Core.dll"] = Text(50_000, 77);
        var editor = new Dictionary<string, byte[]> { ["KunioTeamEditor.exe"] = next["Kunio.exe"], ["KunioTeamEditor.pck"] = Text(3000, 9) };
        var (c, cm) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", next);
        var (e, em) = Release(server, Path.Combine(_dir, "release"), 1, PackageManifest.Editor, "0.2.0", editor, "KunioTeamEditor.exe");
        var layout = InstallLayout.FromGameFolder(Path.Combine(root, "game"))!;
        using PackageDownloader d = Downloader(layout, "0.2.0", server, c, e);
        using var gate = new ManualResetEventSlim();
        d.WorkerStep = (name, token) => { if (name == "copy") gate.Wait(60_000, token); };
        int IndexOf(PackageManifest m, string name) => m.Files.ToList().FindIndex(f => f.Path.EndsWith(name, StringComparison.Ordinal)) + 1;
        var missing = new[] { (0, IndexOf(cm, "Core.dll")), (1, IndexOf(em, "Editor.pck")) };

        d.Start();
        server.Settle(d);
        server.Queue.Reverse();                                                           // the editor's manifest comes first
        var limit = Stopwatch.StartNew();
        while (!missing.All(x => server.All.Any(r => (r.Package, r.File) == x)))
        {
            Assert.True(limit.ElapsedMilliseconds < 20_000, "the missing files wait for the copies");
            server.Deliver(d);
            d.Tick();
            Thread.Sleep(1);
        }
        Assert.Equal(0, d.Reused);                                                        // no copy has ended yet
        gate.Set();
        server.Run(d);

        Assert.Null(d.Error);
        Assert.Equal(DownloadState.Staged, d.State);
        Assert.Equal(missing.Append((0, IndexOf(cm, "Kunio.pck"))).OrderBy(x => x),          // the damaged one was downloaded after all
            server.All.Where(r => r.File != 0).Select(r => (r.Package, r.File)).Distinct().OrderBy(x => x));
        string staging = Path.Combine(layout.StagingDir("0.2.0"), "game");
        Assert.True(cm.Verify(staging).Complete && em.Verify(staging).Complete);
    }

    [Fact]
    public void PackageDownloader_ResumesFromTheStagingPartsAfterAnInterruption()
    {
        var server = new Server();
        var (c, cm) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", ClientFiles(3, exe: 2_000_000));
        var layout = new InstallLayout(Path.Combine(_dir, "install"));
        PackageDownloader first = Downloader(layout, "0.2.0", server, c);
        first.Start();
        for (int i = 0; i < 3; i++)                                                         // a few windows, then the connection drops
        {
            server.Settle(first);
            server.Deliver(first, new Random(i));
        }
        Assert.Equal(DownloadState.Running, first.State);
        long got = first.Received;
        Assert.True(got > 0);
        first.Dispose();                                                                    // closes its parts
        server.Queue.Clear();
        server.All.Clear();

        var second = Downloader(layout, "0.2.0", server, c);
        second.Start();
        server.Run(second, new Random(9));
        Assert.Equal(DownloadState.Staged, second.State);
        Assert.True(second.Resumed > 0);
        Assert.DoesNotContain(server.All, r => r.File == 0);                                 // the manifest was staged already
        long deflated = server.Blobs.Sum(b => (long)b.Value.Length);
        Assert.True(got + second.Received - deflated < got / 2, $"{got} + {second.Received} vs {deflated}");   // nearly nothing twice
        Assert.True(cm.Verify(Path.Combine(layout.StagingDir("0.2.0"), "game")).Complete);

        var third = Downloader(layout, "0.2.0", server, c);                                 // all there: staged at once
        server.All.Clear();
        third.Start();
        server.Run(third);
        Assert.Equal(DownloadState.Staged, third.State);
        Assert.Empty(server.All);
    }

    [Fact]
    public void PackageDownloader_FindsTheEndOfAFileWhoseDeflatedLengthIsAWholeNumberOfChunks()
    {
        // Stored blocks: find a size whose deflated stream is exactly two chunks, so only the empty answer ends it.
        var random = new Random(4);
        byte[] raw = Array.Empty<byte>(), deflated = Array.Empty<byte>();
        for (int n = 8000; n < 8400; n++)
        {
            raw = new byte[n];
            random.NextBytes(raw);
            deflated = Deflate(raw, CompressionLevel.NoCompression);
            if (deflated.Length == 2 * PackageDownloader.ChunkSize) break;
        }
        Assert.Equal(2 * PackageDownloader.ChunkSize, deflated.Length);
        var server = new Server();
        var (c, cm) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0",
            new Dictionary<string, byte[]> { ["Kunio.exe"] = raw });
        server.Blobs[(0, 1)] = deflated;
        var d = new PackageDownloader(new InstallLayout(Path.Combine(_dir, "install")), "0.2.0", new[] { c }, server.Request, window: 3,
            clock: server.Clock, background: true);
        d.Start();
        server.Run(d, new Random(1));
        Assert.Equal(DownloadState.Staged, d.State);
        Assert.Contains(server.All, r => r.File == 1 && r.Offset == 2 * PackageDownloader.ChunkSize);
        _ = cm;
    }

    [Fact]
    public void PackageDownloader_FailsOnAFileThatIsNotTheManifestsAndDropsItsPart()
    {
        var server = new Server();
        var (c, cm) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", ClientFiles(5));
        int pck = cm.Files.ToList().FindIndex(f => f.Path == "Kunio.pck") + 1;
        server.Blobs[(0, pck)] = Deflate(Text(20_000, 99));                                    // other bytes, same size
        var layout = new InstallLayout(Path.Combine(_dir, "install"));
        var d = Downloader(layout, "0.2.0", server, c);
        string? log = null;
        d.Log += l => log = l;
        d.Start();
        server.Run(d);
        Assert.Equal(DownloadState.Failed, d.State);
        Assert.Contains("Kunio.pck", d.Error);
        Assert.Contains("failed", log);
        Assert.False(layout.IsComplete("0.2.0", cm));
        Assert.False(File.Exists(Path.Combine(layout.StagingDir("0.2.0"), "game", "Kunio.pck")));
        Assert.DoesNotContain(Directory.GetFiles(layout.PartsDir("0.2.0")), f => f.Contains(PackageManifest.Hex(cm.Files[pck - 1].Sha256)));
    }

    [Fact]
    public void PackageDownloader_UnknownPublisherNeverFetchesFiles()
    {
        var server = new Server();
        var (offer, _) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", ClientFiles(6));
        var layout = new InstallLayout(Path.Combine(_dir, "different-install"));
        using var d = Downloader(layout, "0.2.0", server, offer);
        d.Start();
        server.Run(d);
        Assert.Equal(DownloadState.Failed, d.State);
        Assert.Equal(PackageDownloader.PublisherError, d.Error);
        Assert.All(server.All, request => Assert.Equal(0, request.File));
        Assert.False(File.Exists(layout.CompleteMarker("0.2.0", PackageManifest.Client)));
    }

    [Fact]
    public void PackageDownloader_RefusesAManifestThatIsNotTheOfferedOne()
    {
        var server = new Server();
        var (c, _) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", ClientFiles(6));
        var (_, other) = Release(null, Path.Combine(_dir, "other"), 0, PackageManifest.Client, "0.2.0", ClientFiles(7));
        server.Blobs[(0, 0)] = Deflate(other.ToBytes());
        var d = Downloader(new InstallLayout(Path.Combine(_dir, "install")), "0.2.0", server, c);
        d.Start();
        server.Run(d);
        Assert.Equal(DownloadState.Failed, d.State);
        Assert.Contains("not the offered one", d.Error);
        Assert.Equal(new[] { 0 }, server.All.Select(r => r.File).Distinct().ToArray());   // no file asked for
    }

    [Fact]
    public void PackageDownloader_DownloadsFromTheServersStoreAndTransferOverTheWireMessages()
    {
        // E30.g's server side: the store deflates each file once, the transfer answers by the rate; every message through the codec.
        string release = Path.Combine(_dir, "release");
        Dictionary<string, byte[]> client = ClientFiles(11);
        var editor = new Dictionary<string, byte[]> { ["KunioTeamEditor.exe"] = client["Kunio.exe"], ["KunioTeamEditor.pck"] = Text(3000, 12) };
        var (_, cm) = Release(null, release, 0, PackageManifest.Client, "0.2.0", client);
        var (_, em) = Release(null, release, 1, PackageManifest.Editor, "0.2.0", editor, "KunioTeamEditor.exe");
        var sources = new[] { (cm, client), (em, editor) }.Select(x => new UpdateSource(x.Item1.Component, x.Item1.Version, x.Item1.Platform,
            8, 1, x.Item1.ToBytes(), x.Item1.Files.Select(f => new UpdateSourceFile(f.Path, f.Size, f.Sha256)).ToList(),
            path => new MemoryStream(x.Item2[path]))).ToList();
        using var store = new UpdateStore(sources);
        Assert.Equal(2, store.Packages.Count);
        var offer = (UpdateOffer)MessageCodec.Read(MessageCodec.ToBytes(new UpdateOffer("0.2.0", 8, 1,
            store.Packages.Select(p => p.Offer()).ToList(), canWatchFully: true)));
        var transfer = new UpdateTransfer(store, 2_000_000);
        var layout = new InstallLayout(Path.Combine(_dir, "install"));
        var chosen = offer.Packages.Select((p, i) => new OfferedPackage(i, p.Name, p.Version, p.Platform, (long)p.Size, p.ManifestSha256)).ToList();
        int most = 0;
        long now = 0;
        PackageDownloader? d = null;
        d = new PackageDownloader(layout, "0.2.0", chosen, (package, file, offset) =>
        {
            var request = (PackageRequest)MessageCodec.Read(MessageCodec.ToBytes(new PackageRequest(package, file, offset)));
            Assert.Null(transfer.Request(1, request.Package, request.File, request.Offset));
            most = Math.Max(most, d!.InFlight);
        }, clock: () => now, background: true);
        var arrived = new List<PackageChunk>();
        d.Start();
        while (d.State == DownloadState.Running && now < 60_000)
        {
            d.Tick();
            if (d.Busy && transfer.Queued == 0) Thread.Sleep(1);                        // the worker finishes a file
            now += 10;
            transfer.Pump(now, false, (_, package) => package, (_, chunk) => arrived.Add((PackageChunk)MessageCodec.Read(MessageCodec.ToBytes(chunk))));
            foreach (PackageChunk c in arrived) d.OnChunk(c.Package, c.File, c.Offset, c.Data);
            arrived.Clear();
        }

        Assert.Null(d.Error);
        Assert.Equal(DownloadState.Staged, d.State);
        Assert.True(most <= PackageDownloader.Window);
        string game = Path.Combine(layout.StagingDir("0.2.0"), "game");
        Assert.True(cm.Verify(game).Complete && em.Verify(game).Complete);
        Assert.Equal(client["Kunio.exe"], File.ReadAllBytes(Path.Combine(game, "KunioTeamEditor.exe")));
        long deflated = store.Packages.Sum(p => p.DeflatedSize);
        Assert.Equal(deflated - store.Packages[1].DeflatedLength(1 + em.Files.ToList().FindIndex(f => f.Path == "KunioTeamEditor.exe")), d.Received);
        Assert.True(now >= d.Received * 1000 / 2_000_000 - UpdateTransfer.BurstMs - 10, $"{now} ms for {d.Received} bytes at 2 MB/s");   // the rate holds
    }

    [Fact]
    public void PackageDownloader_IgnoresChunksNobodyAskedFor()
    {
        var server = new Server();
        var (c, _) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", ClientFiles(8));
        var d = Downloader(new InstallLayout(Path.Combine(_dir, "install")), "0.2.0", server, c);
        d.Start();
        d.OnChunk(0, 3, 4096, new byte[10]);
        d.OnChunk(5, 0, 0, new byte[10]);
        Assert.Equal(DownloadState.Running, d.State);
        server.Run(d);
        Assert.Equal(DownloadState.Staged, d.State);
    }

    [Fact]
    public void PackageDownloader_LayoutFindsTheRootOfVersionsAndOnlyVerifiedStagedPackages()
    {
        string root = Path.Combine(_dir, "install");
        var (_, own) = Release(null, root, 0, PackageManifest.Client, "0.1.1", ClientFiles(1, exe: 1000));
        string v = Path.Combine(root, "versions", "0.2.0");
        var (_, newer) = Release(null, v, 0, PackageManifest.Client, "0.2.0", ClientFiles(2, exe: 1000));
        var (_, staged) = Release(null, Path.Combine(root, "versions", "0.3.0", ".staging"), 0, PackageManifest.Client, "0.3.0",
            ClientFiles(3, exe: 1000));

        Assert.Null(InstallLayout.FromGameFolder(_dir));                                          // no manifest.json: not an install
        Assert.Equal(Path.GetFullPath(root), InstallLayout.FromGameFolder(Path.Combine(root, "game"))!.Root);
        var layout = InstallLayout.FromGameFolder(Path.Combine(v, "game") + Path.DirectorySeparatorChar)!;
        Assert.Equal(Path.GetFullPath(root), layout.Root);

        Assert.Equal(new[] { "0.1.1", "0.2.0" }, layout.Installed().Select(p => p.Manifest.Version).ToArray());   // 0.3.0 unmarked
        File.WriteAllText(layout.CompleteMarker("0.3.0", PackageManifest.Client), staged.Sha256Hex + "\n");
        Assert.Contains(layout.Installed(), p => p.Manifest.Version == "0.3.0" && p.Staged);

        Assert.Equal(Path.Combine(v, "game"), layout.Find(PackageManifest.Client, "0.2.0", newer.Sha256, 8, 1)!.Dir);
        Assert.Equal(Path.Combine(root, "game"), layout.Find(PackageManifest.Client, "0.1.1", new byte[32], 8, 1)!.Dir);   // same version
        Assert.Null(layout.Find(PackageManifest.Client, "0.1.1", new byte[32], 9, 1));                  // another protocol
        Assert.EndsWith(Path.Combine("game", "Kunio.exe"), layout.Find(PackageManifest.Client, "0.1.1", own.Sha256, 8, 1)!.EntryPath);
        Assert.Throws<ArgumentException>(() => layout.VersionDir(".."));
    }
    // E30.m: request timeout, stall, background finish.

    private static int FileIndex(PackageManifest m, string path) => m.Files.ToList().FindIndex(f => f.Path == path) + 1;

    [Fact]
    public void PackageDownloader_DroppedRequestIsResent()
    {
        var server = new Server();
        var (c, cm) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", ClientFiles(21));
        int exe = FileIndex(cm, "Kunio.exe");
        bool dropped = false;
        server.Drop = r => r == (0, exe, 4096u) && !dropped && (dropped = true);           // the server drops it once
        var layout = new InstallLayout(Path.Combine(_dir, "install"));
        PackageDownloader d = Downloader(layout, "0.2.0", server, c);
        d.Start();
        server.RunTimed(d);

        Assert.Null(d.Error);
        Assert.Equal(DownloadState.Staged, d.State);
        Assert.True(dropped);
        Assert.Equal(2, server.All.Count(r => r == (0, exe, 4096u)));                         // sent again, once
        Assert.Equal(1, d.Resent);
        Assert.Equal(server.All.Count, d.Requests);
        Assert.True(server.Now >= PackageDownloader.RequestTimeout);
        Assert.True(cm.Verify(Path.Combine(layout.StagingDir("0.2.0"), "game")).Complete);
    }

    [Fact]
    public void PackageDownloader_LateDuplicateChunkIsIgnored()
    {
        var server = new Server();
        var (c, cm) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", ClientFiles(22));
        int exe = FileIndex(cm, "Kunio.exe");
        (int, int, uint) held = (0, exe, 0u);
        bool holding = false, late = false;
        server.Drop = r => r == held && !holding && (holding = true);                       // the first answer comes late
        var layout = new InstallLayout(Path.Combine(_dir, "install"));
        PackageDownloader d = Downloader(layout, "0.2.0", server, c);
        d.Start();
        server.RunTimed(d, each: () =>
        {
            if (late || d.Resent == 0 || !server.Queue.Contains(held)) return;
            server.Deliver(d);                                                                // the answer to the request sent again
            server.Answer(d, held);                                                           // then the first one, late
            late = true;
            Assert.Equal(DownloadState.Running, d.State);
        });

        Assert.True(late);
        Assert.Null(d.Error);
        Assert.Equal(DownloadState.Staged, d.State);
        Assert.Equal(1, d.Duplicates);
        Assert.Equal(server.Blobs.Sum(b => (long)b.Value.Length), d.Received);              // counted once
        Assert.True(cm.Verify(Path.Combine(layout.StagingDir("0.2.0"), "game")).Complete);
    }

    // Downloads a few windows of a 2 MB exe, then the server goes silent until the downloader gives up.
    private (Server Server, OfferedPackage Offer, PackageManifest Manifest, InstallLayout Layout, PackageDownloader D) Stall()
    {
        var server = new Server();
        var (c, cm) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", ClientFiles(23, exe: 2_000_000));
        var layout = new InstallLayout(Path.Combine(_dir, "install"));
        PackageDownloader d = Downloader(layout, "0.2.0", server, c);
        d.Start();
        int rounds = 0;
        server.RunTimed(d, each: () => { if (++rounds == 4) { server.Silent = true; server.Queue.Clear(); } });
        return (server, c, cm, layout, d);
    }

    [Fact]
    public void PackageDownloader_SilentServerFailsAndKeepsParts()
    {
        var (server, _, cm, layout, d) = Stall();

        Assert.Equal(DownloadState.Failed, d.State);
        Assert.True(d.Stalled);
        Assert.Equal(PackageDownloader.StalledError, d.Error);
        Assert.Equal("the server stopped answering", d.Error);
        Assert.True(server.Now >= PackageDownloader.StallTimeout && server.Now < PackageDownloader.StallTimeout + 1000, $"{server.Now}");
        // A silent server is probed with one request every RequestTimeout, never the whole window again.
        Assert.InRange(d.Resent, 1, PackageDownloader.StallTimeout / PackageDownloader.RequestTimeout);
        string[] parts = Directory.GetFiles(layout.PartsDir("0.2.0"));
        Assert.Contains(parts, f => Path.GetFileName(f).StartsWith(PackageManifest.Hex(cm.Files[FileIndex(cm, "Kunio.exe") - 1].Sha256))
            && new FileInfo(f).Length > 0);
        Assert.False(layout.IsComplete("0.2.0", cm));
        d.Dispose();
        Assert.Equal(PackageDownloader.StalledError, d.Error);                              // Dispose keeps the reason
    }

    [Fact]
    public void PackageDownloader_ResumeAfterStallCompletes()
    {
        var (server, c, cm, layout, stalled) = Stall();
        Assert.True(stalled.Stalled);
        long got = stalled.Received;
        stalled.Dispose();

        server.Silent = false;                                                                // retry: a new downloader
        server.Queue.Clear();
        server.All.Clear();
        PackageDownloader d = Downloader(layout, "0.2.0", server, c);
        d.Start();
        server.Run(d);
        Assert.Null(d.Error);
        Assert.Equal(DownloadState.Staged, d.State);
        Assert.True(d.Resumed > 0);
        Assert.DoesNotContain(server.All, r => r.File == 0);                                 // the manifest was staged already
        long deflated = server.Blobs.Sum(b => (long)b.Value.Length);
        Assert.True(got + d.Received - deflated < got / 2, $"{got} + {d.Received} vs {deflated}");
        Assert.True(cm.Verify(Path.Combine(layout.StagingDir("0.2.0"), "game")).Complete);
        Assert.True(layout.IsComplete("0.2.0", cm));
    }

    [Fact]
    public void PackageDownloader_FinishRunsOffTheCallerThread()
    {
        var server = new Server();
        var (c, cm) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", ClientFiles(24));
        var layout = new InstallLayout(Path.Combine(_dir, "install"));
        PackageDownloader d = Downloader(layout, "0.2.0", server, c);
        int caller = Environment.CurrentManagedThreadId;
        var threads = new ConcurrentBag<int>();
        var steps = new ConcurrentBag<string>();
        using var entered = new ManualResetEventSlim();
        using var gate = new ManualResetEventSlim();
        int planned = 0, blocked = 0;
        d.WorkerStep = (name, token) =>
        {
            threads.Add(Environment.CurrentManagedThreadId);
            steps.Add(name);
            if (name == "plan") Interlocked.Exchange(ref planned, 1);
            else if (name == "inflate" && Volatile.Read(ref planned) == 1 && Interlocked.Exchange(ref blocked, 1) == 0)
            {
                entered.Set();                                                                // a file's finish waits here
                gate.Wait(10_000, token);
            }
        };
        d.Start();
        long slowest = 0;
        var watch = new Stopwatch();
        for (int i = 0; i < 10_000 && !entered.IsSet || server.Queue.Count > 0; i++)       // everything the server has, delivered
        {
            watch.Restart();
            d.Tick();
            if (server.Queue.Count > 0) server.Deliver(d);
            else Thread.Sleep(1);
            slowest = Math.Max(slowest, watch.ElapsedMilliseconds);
        }
        Assert.True(entered.Wait(10_000));
        watch.Restart();
        d.Tick();
        slowest = Math.Max(slowest, watch.ElapsedMilliseconds);
        Assert.Equal(DownloadState.Running, d.State);                                         // the finish is not applied yet
        Assert.True(d.Busy);
        Assert.True(slowest < 2000, $"the caller waited {slowest} ms");                     // never for the blocked finish
        gate.Set();
        server.Run(d);

        Assert.Null(d.Error);
        Assert.Equal(DownloadState.Staged, d.State);
        Assert.Contains("inflate", steps);
        Assert.Contains("verify", steps);
        Assert.NotEmpty(threads);
        Assert.DoesNotContain(caller, threads);
        Assert.True(cm.Verify(Path.Combine(layout.StagingDir("0.2.0"), "game")).Complete);
    }

    [Fact]
    public void PackageDownloader_DisposeDuringFinishLeavesNoPartialFile()
    {
        var server = new Server();
        var (c, cm) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", ClientFiles(25, exe: 3_000_000));
        var layout = new InstallLayout(Path.Combine(_dir, "install"));
        PackageDownloader d = Downloader(layout, "0.2.0", server, c);
        using var entered = new ManualResetEventSlim();
        int inflates = 0;
        d.WorkerStep = (name, token) =>
        {
            if (name == "inflate" && Interlocked.Increment(ref inflates) == 20)             // well inside the exe's inflate
            {
                entered.Set();
                token.WaitHandle.WaitOne(10_000);
            }
        };
        d.Start();
        for (int i = 0; i < 100_000 && !entered.IsSet; i++)
        {
            d.Tick();
            if (server.Queue.Count > 0) server.Deliver(d);
            else Thread.Sleep(1);
        }
        Assert.True(entered.IsSet);
        string game = Path.Combine(layout.StagingDir("0.2.0"), "game");
        string exe = Path.Combine(game, "Kunio.exe");
        Assert.Contains(Directory.GetFiles(layout.PartsDir("0.2.0")), f => f.EndsWith(".raw"));   // half inflated now
        var watch = Stopwatch.StartNew();
        d.Dispose();
        Assert.True(watch.ElapsedMilliseconds < 5000, $"Dispose took {watch.ElapsedMilliseconds} ms");
        Assert.Equal(DownloadState.Failed, d.State);

        Assert.False(File.Exists(exe));
        Assert.Empty(Directory.GetFiles(_dir, "*.copy", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetFiles(layout.StagingDir("0.2.0"), "*.raw", SearchOption.AllDirectories));
        foreach (string file in Directory.GetFiles(game, "*", SearchOption.AllDirectories))   // what is there is whole
        {
            string path = Path.GetRelativePath(game, file).Replace(Path.DirectorySeparatorChar, '/');
            if (path == PackageManifest.FileName(PackageManifest.Client)) continue;
            PackageFile f = Assert.Single(cm.Files, x => x.Path == path);
            Assert.Equal(f.Sha256.ToArray(), SHA256.HashData(File.ReadAllBytes(file)));
        }
        Assert.False(layout.IsComplete("0.2.0", cm));

        server.Queue.Clear();                                                                 // the next one resumes from the parts
        var again = Downloader(layout, "0.2.0", server, c);
        again.Start();
        server.Run(again);
        Assert.Equal(DownloadState.Staged, again.State);
        Assert.True(again.Resumed > 0);
        Assert.True(cm.Verify(game).Complete);
    }

    // E30.r: feeds a DownloadEstimate from the server until nothing is asked.
    private static DownloadEstimate Estimate(InstallLayout layout, Server server, params OfferedPackage[] offers)
    {
        var e = new DownloadEstimate(layout, offers, server.Request);
        e.Start();
        while (server.Queue.Count > 0)
        {
            var r = server.Queue[0];
            server.Queue.RemoveAt(0);
            byte[] blob = server.Blobs[(r.Package, r.File)];
            int n = r.Offset >= blob.Length ? 0 : (int)Math.Min(PackageDownloader.ChunkSize, blob.Length - r.Offset);
            e.OnChunk(r.Package, r.File, r.Offset, n == 0 ? ReadOnlySpan<byte>.Empty : blob.AsSpan((int)r.Offset, n));
        }
        return e;
    }

    [Fact]
    public void DownloadEstimate_CountsOnlyTheFilesNotOnDiskAndSharedOnesOnce()
    {
        string root = Path.Combine(_dir, "install"), release = Path.Combine(_dir, "release");
        Dictionary<string, byte[]> old = ClientFiles(1);
        Release(null, root, 0, PackageManifest.Client, "0.1.1", old);
        var server = new Server();
        Dictionary<string, byte[]> next = ClientFiles(1);
        next["Kunio.exe"] = Text(600_000, 70);                                             // changed; the editor's exe is the same file
        for (int i = 0; i < 150; i++) next[$"data/{i:000}.txt"] = Text(40, 1000 + i);       // a manifest of several chunks
        var editor = new Dictionary<string, byte[]> { ["KunioTeamEditor.exe"] = next["Kunio.exe"], ["KunioTeamEditor.pck"] = Text(30_000, 9) };
        var (c, cm) = Release(server, release, 0, PackageManifest.Client, "0.2.0", next);
        var (e, em) = Release(server, release, 1, PackageManifest.Editor, "0.2.0", editor, "KunioTeamEditor.exe");
        Assert.True(server.Blobs[(0, 0)].Length > PackageDownloader.ChunkSize);
        var layout = new InstallLayout(root);
        DownloadEstimate d = Estimate(layout, server, c, e);

        Assert.Null(d.Error);
        Assert.True(d.Ready);
        Assert.All(server.All, r => Assert.Equal(0, r.File));                                // only manifests were asked for
        Assert.False(Directory.Exists(layout.VersionsDir));                                  // nothing written before the choice
        long Blob(int package, PackageManifest m, string path) => server.Blobs[(package, m.Files.ToList().FindIndex(f => f.Path == path) + 1)].Length;
        long exe = Blob(0, cm, "Kunio.exe"), pck = Blob(1, em, "KunioTeamEditor.pck");
        IReadOnlyDictionary<int, long> both = d.Sizes(new[] { 0, 1 });
        Assert.InRange(both[0], exe * 0.95, exe * 1.1);                                      // the exe and the small new files
        Assert.InRange(both[1], pck * 0.9, pck * 1.1);                                       // not the shared exe
        Assert.InRange(d.Sizes(new[] { 1 })[1], (exe + pck) * 0.95, (exe + pck) * 1.05);     // alone the editor brings it
        Assert.Equal(both[1], d.Sizes(new[] { 0 })[1]);                                      // what ticking the editor would add

        PackageDownloader all = Downloader(layout, "0.2.0", server, c, e);                   // and against the download itself
        all.Start();
        server.Run(all);
        Assert.Equal(DownloadState.Staged, all.State);
        long files = all.Received - server.Blobs[(0, 0)].Length - server.Blobs[(1, 0)].Length;
        Assert.Equal(files, all.Progress.Total);
        Assert.InRange(both[0] + both[1], files * 0.95, files * 1.05);
        Assert.Equal(0, Estimate(layout, server, c, e).Sizes(new[] { 0, 1 }).Values.Sum());   // staged now: nothing travels
    }

    [Fact]
    public void DownloadEstimate_TakesOffTheResumedPartsAndRefusesAnotherManifest()
    {
        var server = new Server();
        var (c, _) = Release(server, Path.Combine(_dir, "release"), 0, PackageManifest.Client, "0.2.0", ClientFiles(3, exe: 2_000_000));
        var layout = new InstallLayout(Path.Combine(_dir, "install"));
        long before = Estimate(layout, server, c).Sizes(new[] { 0 })[0];
        PackageDownloader first = Downloader(layout, "0.2.0", server, c);
        first.Start();
        for (int i = 0; i < 3; i++)
        {
            server.Settle(first);
            server.Deliver(first);
        }
        first.Dispose();
        server.Queue.Clear();
        long parts = new DirectoryInfo(layout.PartsDir("0.2.0")).GetFiles().Sum(f => f.Length);
        Assert.True(parts > 100_000);
        Assert.InRange(Estimate(layout, server, c).Sizes(new[] { 0 })[0], before - parts - 100, before - parts + 60_000);   // small files are whole

        server.Blobs[(0, 0)] = Deflate(Text(500, 8));
        DownloadEstimate wrong = Estimate(layout, server, c);
        Assert.False(wrong.Ready);
        Assert.Contains("not the offered one", wrong.Error);
    }
}
