using System.Security.Cryptography;
using System.Text;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Transport;
using Kunio.Game.Server;
using Kunio.Game.Update;
using Human = Kunio.Game.Net.Tests.Server.ServerCoreTests.Client;
using Harness = Kunio.Game.Net.Tests.Server.ServerCoreTests;
using Room = Kunio.Game.Net.Tests.Server.ServerCoreTests.Room;
using NetUpdateStore = Kunio.Game.Net.Update.UpdateStore;

namespace Kunio.Game.Net.Tests.Update;

/// <summary>E30.k: the closing smoke of E30 (docs/UPDATES.md). A server of version B (<see cref="Harness.Version"/>, 0.9.0) started with
/// the dedicated server's <c>--update &lt;release&gt;</c> (HostOptions → UpdateRelease → ServerCore) and bots of version A (0.8.0, a
/// test-only game version; one with another <see cref="Kunio.Game.Core.SimulationVersion"/>): one declines and watches fully, one
/// declines and watches the room's info (RoomInfo), one accepts, downloads with the client's PackageDownloader, stages into
/// <c>versions/0.9.0/.staging/</c> and installs; spectators move to the list only when they could play.</summary>
public sealed class UpdateSmokeTests : IDisposable
{
    private const string OldVersion = "0.8.0";
    private static readonly ushort OtherSimulation = (ushort)(Kunio.Game.Core.SimulationVersion.Current + 1);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kunio-update-smoke-" + Guid.NewGuid().ToString("N"));
    private readonly List<IDisposable> _owned = new();

    public UpdateSmokeTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        foreach (IDisposable d in _owned) d.Dispose();
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    /// <summary>A client of its own versions (as the Godot client's NetSession would be built from another release): it records every
    /// message after the handshake and feeds PackageChunks to its downloader.</summary>
    private sealed class Bot
    {
        public readonly string Name;
        public readonly MemoryTransport Transport;
        public readonly ClientHandshake Handshake;
        public readonly int Server;
        public readonly List<Message> Received = new();
        public PackageDownloader? Download;
        public bool Disconnected;

        public Bot(Room room, string name, string version, ushort simulation, HelloRole role, byte[]? packHash)
        {
            Name = name;
            Transport = room.Network.CreateEndpoint();
            Server = room.Network.Connect(Transport, room.ServerEnd);
            Handshake = new ClientHandshake(Transport, Server, RoomKey.FromText(Harness.Key), version, name, () => room.Network.Now, null,
                role, simulation, "windows-x64");
            Transport.Connected += _ => Handshake.Begin();
            if (packHash != null) Handshake.Finished += _ => Send(new PeerInfo(packHash, "classic"));
            Transport.Disconnected += (_, _) => Disconnected = true;
            Transport.Received += (peer, _, data) =>
            {
                if (Handshake.OnReceived(peer, data.Span)) return;
                Message m = MessageCodec.Read(data.Span);
                Received.Add(m);
                if (m is PackageChunk c) Download?.OnChunk(c.Package, c.File, c.Offset, c.Data);
            };
        }

        public byte PlayerId => Handshake.PlayerId;
        public void Send(Message m) => Transport.Send(Server, m.Channel, MessageCodec.ToBytes(m));
        public IEnumerable<T> Got<T>() where T : Message => Received.OfType<T>();
        public UpdateOffer Offer => Assert.Single(Got<UpdateOffer>());

        /// <summary>Скачать with the ticked components (as UpdateFlow.Accept): UpdateChoice with the mask, then the downloader.</summary>
        public void Accept(InstallLayout layout, params string[] components)
        {
            UpdateOffer offer = Offer;
            int mask = 0;
            var chosen = new List<OfferedPackage>();
            for (int i = 0; i < offer.Packages.Count; i++)
            {
                PackageOffer p = offer.Packages[i];
                if (!components.Contains(p.Name)) continue;
                mask |= 1 << i;
                chosen.Add(new OfferedPackage(i, p.Name, p.Version, p.Platform, (long)p.Size, p.ManifestSha256));
            }
            Send(new UpdateChoice(mask));
            Download = new PackageDownloader(layout, offer.GameVersion, chosen, (package, file, offset) => Send(new PackageRequest(package, file, offset)));
            Download.Start();
        }
    }

    /// <summary>Advances the room: the players (human numbers 1, 2) send an input every 50 ms and a Ping every 250 ms while a match
    /// runs (as ServerCoreTests.Play); the bots poll.</summary>
    private static void Run(Room room, int ms, Human[] players, params Bot[] bots)
    {
        int t = 0;
        room.Pump(ms, () =>
        {
            t++;
            if (room.Core.Match != null)
            {
                int step = room.Core.NextStep + 1;
                for (int i = 0; i < players.Length; i++)
                {
                    if (t % 50 == 0) Harness.SendInput(players[i], i + 1, step, 0);
                    if (t % 250 == 0) players[i].Send(new Ping((uint)room.Network.Now, 0, step));
                }
            }
            foreach (Bot b in bots) b.Transport.Poll();
        });
    }

    private static Bot Join(Room room, Human[] players, Bot[] others, Bot bot)
    {
        Bot[] all = others.Append(bot).ToArray();
        for (int i = 0; i < 500 && bot.Handshake.State != HandshakeState.Welcomed; i++) Run(room, 1, players, all);
        Assert.Equal(HandshakeState.Welcomed, bot.Handshake.State);
        Run(room, 20, players, all);
        return bot;
    }

    private static byte[] Noise(int length, int seed)
    {
        var b = new byte[length];
        new Random(seed).NextBytes(b);
        return b;
    }

    private static byte[] Text(int size, int seed)
    {
        var random = new Random(seed);
        var words = new[] { "kunio", "riki", "goal", "ball", "shot", "pass", "keeper", "nekketsu", "soccer", "league" };
        var s = new StringBuilder(size + 16);
        while (s.Length < size) s.Append(words[random.Next(words.Length)]).Append(random.Next().ToString("x")).Append(' ');
        return Encoding.ASCII.GetBytes(s.ToString(0, size));
    }

    /// <summary>An unpacked release of version B as Build-Release.ps1 lays it out (E30.f): <c>game/</c> with the client's and the
    /// editor's manifests (the editor's exe is the client's bytes), <c>server/</c> with the Windows server's.</summary>
    private (string Dir, PackageManifest Client, PackageManifest Editor) Release()
    {
        string dir = Path.Combine(_dir, "release");
        byte[] exe = Noise(400_000, 1);
        var game = new Dictionary<string, byte[]>
        {
            ["Kunio.exe"] = exe,
            ["Kunio.pck"] = Text(120_000, 2),
            ["Kunio.Updater.exe"] = Noise(30_000, 3),
            ["data_Kunio.Client_windows_x86_64/Kunio.Game.Core.dll"] = Text(60_000, 4),
            ["KunioTeamEditor.exe"] = exe,
            ["KunioTeamEditor.pck"] = Text(8_000, 5),
        };
        var server = new Dictionary<string, byte[]> { ["Kunio.Game.Server.exe"] = Noise(50_000, 6) };
        foreach ((string folder, Dictionary<string, byte[]> files) in new[] { ("game", game), ("server", server) })
            foreach ((string path, byte[] bytes) in files)
            {
                string full = Path.Combine(dir, folder, path.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllBytes(full, bytes);
            }
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string keys = Directory.CreateDirectory(Path.Combine(_dir, "install-of-taker", PublisherTrust.DirectoryName)).FullName;
        File.WriteAllText(Path.Combine(keys, PublisherTrust.Fingerprint(key) + ".pem"), key.ExportSubjectPublicKeyInfoPem());
        PackageManifest Write(string folder, string component, string entry, IEnumerable<string> paths)
        {
            string root = Path.Combine(dir, folder);
            PackageManifest m = PackageManifest.FromFolder(root, component, Harness.Version, Hello.CurrentProtocol,
                Kunio.Game.Core.SimulationVersion.Current, "windows-x64", entry, paths);
            m = PublisherTrust.Sign(m, key);
            File.WriteAllBytes(Path.Combine(root, PackageManifest.FileName(component)), m.ToBytes());
            return m;
        }
        PackageManifest client = Write("game", PackageManifest.Client, "Kunio.exe", game.Keys.Where(p => !p.StartsWith("KunioTeamEditor", StringComparison.Ordinal)));
        PackageManifest editor = Write("game", PackageManifest.Editor, "KunioTeamEditor.exe", new[] { "KunioTeamEditor.exe", "KunioTeamEditor.pck" });
        Write("server", PackageManifest.ServerWindowsX64, "Kunio.Game.Server.exe", server.Keys);
        return (dir, client, editor);
    }

    /// <summary>The dedicated server's path: <c>--update &lt;dir&gt;</c> parsed by HostOptions, the store loaded by UpdateRelease (files
    /// checked and deflated into a cache folder), given to ServerCore as HostCommand does.</summary>
    private Room Server(string release, List<string> log)
    {
        Assert.True(HostOptions.TryParse(new[] { "--update", release }, out HostOptions host, out string error), error);
        NetUpdateStore? store = UpdateRelease.Load(host.UpdateDir!, log.Add, Path.Combine(_dir, "server-cache"));
        Assert.NotNull(store);
        _owned.Add(store!);
        Assert.Empty(store!.Warnings);
        Assert.Equal(new[] { "client", "editor", "server-windows-x64" }, store.Packages.Select(p => p.Name));
        return new Room(setup: o => { o.Updates = store; o.UpdateRate = host.UpdateRate; });
    }

    private static string Sha(string file)
    {
        using FileStream s = File.OpenRead(file);
        return PackageManifest.Hex(SHA256.HashData(s));
    }

    [Fact]
    public void UpdateSmoke_NextProtocolGetsOnlyCompatibleOffers()
    {
        Room room = Server(Release().Dir, new List<string>());
        var peer = UpdateTransferTests.Join(room, new UpdateTransferTests.Peer(room, "future",
            protocol: checked((ushort)(Hello.CurrentProtocol + 1)), platform: "windows-x64"));
        Assert.Equal(1, room.Core.FloorOnlyCount);
        var offer = Assert.Single(peer.Got<UpdateOffer>());
        Assert.False(offer.CanWatchFully);
        Assert.Equal(new[] { "client", "editor", "server-windows-x64" }, offer.Packages.Select(p => p.Name));
        Assert.All(peer.Received, m => Assert.Contains(m.Type, UpdateTransferTests.Floor));
    }

    [Fact]
    public void UpdateSmoke_RejectsAnUntrustedPublisherBeforeDownload()
    {
        Room room = Server(Release().Dir, new List<string>());
        (Human a, Human b) = room.Started();
        Human[] players = { a, b };
        Bot bot = Join(room, players, Array.Empty<Bot>(), new Bot(room, "other", OldVersion, OtherSimulation, HelloRole.Play, null));
        var layout = new InstallLayout(Path.Combine(_dir, "untrusted"));
        bot.Accept(layout, PackageManifest.Client);
        var download = bot.Download!;
        _owned.Add(download);
        for (int i = 0; i < 100 && download.State == DownloadState.Running; i++) Run(room, 50, players, bot);
        Assert.Equal(PackageDownloader.PublisherError, download.Error);
        Assert.Empty(layout.Installed());
    }

    [Fact]
    public void UpdateSmoke_OldBotsDeclineAndWatchWhileAnotherStagesAndInstallsTheServersVersionDuringAMatch()
    {
        (string release, PackageManifest clientManifest, PackageManifest editorManifest) = Release();
        var serverLog = new List<string>();
        Room room = Server(release, serverLog);
        Assert.Contains(serverLog, l => l.Contains("3 packages ready"));
        (Human a, Human b) = room.Started();
        Human[] players = { a, b };
        Run(room, 600, players);
        Assert.True(room.Core.NextStep > 0);

        // Bot 1: version A, same protocol, simulation and content → a full spectator, offered the update optionally; declines, watches.
        Bot watcher = Join(room, players, Array.Empty<Bot>(), new Bot(room, "watcher", OldVersion, Kunio.Game.Core.SimulationVersion.Current,
            HelloRole.Watch, Harness.PackHash));
        Assert.True(room.Core.Lobby.IsSpectator(watcher.PlayerId));
        Assert.True(watcher.Offer.CanWatchFully);
        Assert.Equal(Harness.Version, watcher.Offer.GameVersion);
        watcher.Send(new UpdateChoice(0));

        // Bot 2: version A with another simulation → floor-only, offered the update (info only); declines, watches the room's info.
        Bot info = Join(room, players, new[] { watcher }, new Bot(room, "info", OldVersion, OtherSimulation, HelloRole.Watch, null));
        Assert.False(info.Offer.CanWatchFully);
        Assert.Equal(new[] { "client", "editor", "server-windows-x64" }, info.Offer.Packages.Select(p => p.Name));
        Assert.All(info.Offer.Packages, p => Assert.Equal(Harness.Version, p.Version));
        info.Send(new UpdateChoice(0));

        // Bot 3: version A with another simulation, takes the client and the editor (not the server: the player ticks what to take).
        Bot taker = Join(room, players, new[] { watcher, info }, new Bot(room, "taker", OldVersion, OtherSimulation, HelloRole.Play, null));
        Bot[] bots = { watcher, info, taker };
        Assert.Equal(2, room.Core.FloorOnlyCount);
        var layout = new InstallLayout(Path.Combine(_dir, "install-of-taker"));
        taker.Accept(layout, PackageManifest.Client, PackageManifest.Editor);
        long started = room.Network.Now;
        for (int i = 0; i < 600 && taker.Download!.State == DownloadState.Running; i++) Run(room, 50, players, bots);
        long elapsed = room.Network.Now - started;
        PackageDownloader d = taker.Download!;
        _owned.Add(d);

        // Staged and verified: every file's SHA-256 is the release manifest's; the markers hold the manifests' SHA-256; the server
        // package was not taken; the editor's exe (the client's bytes) never travelled.
        Assert.Null(d.Error);
        Assert.Equal(DownloadState.Staged, d.State);
        string staging = layout.StagingDir(Harness.Version);
        Assert.Equal(Path.Combine(layout.Root, "versions", Harness.Version, ".staging"), staging);
        foreach (PackageManifest m in new[] { clientManifest, editorManifest })
        {
            foreach (PackageFile f in m.Files)
            {
                string file = Path.Combine(staging, "game", f.Path.Replace('/', Path.DirectorySeparatorChar));
                Assert.Equal(f.Size, new FileInfo(file).Length);
                Assert.Equal(PackageManifest.Hex(f.Sha256), Sha(file));
            }
            Assert.Equal(m.ToBytes(), File.ReadAllBytes(Path.Combine(staging, "game", PackageManifest.FileName(m.Component))));
            Assert.Equal(m.Sha256Hex, File.ReadAllText(layout.CompleteMarker(Harness.Version, m.Component)).Trim());
            Assert.True(layout.IsComplete(Harness.Version, m));
        }
        Assert.False(Directory.Exists(Path.Combine(staging, "server")));
        Assert.False(Directory.Exists(layout.PartsDir(Harness.Version)));
        int editorExe = 1 + editorManifest.Files.ToList().FindIndex(f => f.Path == "KunioTeamEditor.exe");
        Assert.DoesNotContain(taker.Got<PackageChunk>(), c => c.Package == 1 && c.File == editorExe);
        Assert.DoesNotContain(taker.Got<PackageChunk>(), c => c.Package == 2);
        Assert.Contains(room.Log, l => l.Contains("(taker) takes the update: client, editor"));
        // The match is played: a quarter of the default 4 MB/s (bursts of 50 ms aside).
        Assert.True(elapsed * (ServerOptions.DefaultUpdateRate / 4) / 1000 + ServerOptions.DefaultUpdateRate / 4 / 20 + 2 * PackageChunk.MaxData
            >= d.Received, $"{d.Received} bytes in {elapsed} ms");

        // Installed side by side as Kunio.Updater does (E30.i): versions/0.9.0/game/, found by the offer's manifest SHA-256.
        InstallResult installed = UpdateInstaller.Install(staging, layout.VersionDir(Harness.Version), null);
        Assert.Equal(new[] { PackageManifest.Client, PackageManifest.Editor }, installed.Moved);
        Assert.True(clientManifest.Verify(Path.Combine(layout.VersionDir(Harness.Version), "game")).Complete);
        InstalledPackage? found = layout.Find(PackageManifest.Client, Harness.Version, taker.Offer.Packages[0].ManifestSha256,
            Hello.CurrentProtocol, Kunio.Game.Core.SimulationVersion.Current);
        Assert.NotNull(found);
        Assert.False(found!.Staged);

        // The decliners stayed: the full spectator renders the match, the info spectator gets RoomInfo, and both floor-only bots heard
        // nothing but frozen-floor messages.
        Run(room, 1200, players, bots);
        Assert.Contains(room.Log, l => l.Contains($"player {watcher.PlayerId} declines the update: keeps its role"));
        Assert.Contains(room.Log, l => l.Contains("(info) declines the update: stays floor-only"));
        Assert.Single(watcher.Got<Start>());
        Assert.Single(watcher.Got<State>());
        Assert.NotEmpty(watcher.Got<Confirmed>());
        Assert.True(room.Core.Lobby.IsSpectator(watcher.PlayerId));
        Assert.True(a.Got<Players>().Last().Entries.Single(e => e.PlayerId == watcher.PlayerId).Spectator);
        Assert.DoesNotContain(a.Got<Players>().Last().Entries, e => e.Name is "info" or "taker");
        foreach (Bot floor in new[] { info, taker })
        {
            Assert.All(floor.Received, m => Assert.Contains(m.Type, UpdateTransferTests.Floor));
            Assert.False(floor.Disconnected);
        }
        RoomInfoRecord r = RoomInfoRecord.Read(info.Got<RoomInfo>().Last());
        Assert.Equal("test", r.RoomName);
        Assert.Equal(LobbyPhase.Match, r.Phase);
        Assert.Equal(Harness.Version, r.GameVersion);
        Assert.Equal(new[] { 3, 5 }, r.Teams);
        Assert.Equal(3, r.Spectators);                                                     // the watcher and the two floor-only bots
        Assert.Contains(r.Players!, p => p.Name == "watcher" && p.Side == RoomInfoPlayer.SpectatorSide);
        Assert.Contains(r.Players!, p => p.Name == "a" && p.Side == 0);
        Assert.Contains(r.Players!, p => p.Name == "b" && p.Side == 1);

        // The full spectator may move to the list during the match (same protocol, simulation and content; the game version differs).
        watcher.Send(new LobbyRequest(LobbyAction.ToList, 0, 0));
        Run(room, 20, players, bots);
        Assert.False(room.Core.Lobby.IsSpectator(watcher.PlayerId));
        Assert.Contains(watcher.PlayerId, room.Core.Lobby.State.Draft.List);
        Assert.False(a.Got<Players>().Last().Entries.Single(e => e.PlayerId == watcher.PlayerId).Spectator);
    }

    [Fact]
    public void UpdateSmoke_ASpectatorMovesToTheListOnlyWhenItCouldPlay()
    {
        (string release, _, _) = Release();
        Room room = Server(release, new List<string>());
        Human a = room.Join("a"), b = room.Join("b");
        Human[] players = { a, b };

        // Version A, the room's content: declines the optional update and moves to the list.
        Bot same = Join(room, players, Array.Empty<Bot>(), new Bot(room, "same", OldVersion, Kunio.Game.Core.SimulationVersion.Current,
            HelloRole.Watch, Harness.PackHash));
        // Version A, other content (another pack hash): a full spectator that cannot play.
        Bot other = Join(room, players, new[] { same }, new Bot(room, "other", OldVersion, Kunio.Game.Core.SimulationVersion.Current,
            HelloRole.Watch, new byte[32]));
        // Version A, another simulation: floor-only; its LobbyRequest is not a floor message and is ignored.
        Bot floor = Join(room, players, new[] { same, other }, new Bot(room, "floor", OldVersion, OtherSimulation, HelloRole.Watch, null));
        Bot[] bots = { same, other, floor };
        Assert.True(same.Offer.CanWatchFully && other.Offer.CanWatchFully);
        Assert.False(floor.Offer.CanWatchFully);
        same.Send(new UpdateChoice(0));
        other.Send(new UpdateChoice(0));
        floor.Send(new UpdateChoice(0));
        Run(room, 20, players, bots);

        same.Send(new LobbyRequest(LobbyAction.ToList, 0, 0));
        other.Send(new LobbyRequest(LobbyAction.ToList, 0, 0));
        floor.Send(new LobbyRequest(LobbyAction.ToList, 0, 0));
        Run(room, 20, players, bots);

        Assert.False(room.Core.Lobby.IsSpectator(same.PlayerId));
        Assert.Equal(same.PlayerId, room.Core.Lobby.State.Draft.List[^1]);
        Assert.False(a.Got<Players>().Last().Entries.Single(e => e.PlayerId == same.PlayerId).Spectator);

        Assert.True(room.Core.Lobby.IsSpectator(other.PlayerId));
        Assert.Contains(room.Log, l => l.Contains($"player {other.PlayerId}") && l.Contains("different game data"));
        Assert.DoesNotContain(other.PlayerId, room.Core.Lobby.State.Draft.List);

        Assert.Equal(1, room.Core.FloorOnlyCount);
        Assert.DoesNotContain(a.Got<Players>().Last().Entries, e => e.Name == "floor");
        Assert.All(floor.Received, m => Assert.Contains(m.Type, UpdateTransferTests.Floor));
        Assert.False(floor.Disconnected);
        Run(room, 1100, players, bots);                                                    // RoomInfo: at most once a second
        RoomInfoRecord r = RoomInfoRecord.Read(floor.Got<RoomInfo>().Last());
        Assert.Equal(LobbyPhase.Room, r.Phase);
        Assert.Equal(2, r.Spectators);                                                     // "other" and the floor-only bot itself
    }
}
