using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Transport;
using Kunio.Game.Net.Update;
using Room = Kunio.Game.Net.Tests.Server.ServerCoreTests.Room;
using Harness = Kunio.Game.Net.Tests.Server.ServerCoreTests;

namespace Kunio.Game.Net.Tests.Update;

/// <summary>E30.g (docs/UPDATES.md §2-§4): a client of another version is welcomed floor-only and offered the server's packages;
/// PackageRequest is answered with deflated PackageChunks under one rate limit; declining keeps the peer.</summary>
public sealed class UpdateTransferTests
{
    /// <summary>Every frozen-floor message type (docs/UPDATES.md §2): all a floor-only peer may ever be sent.</summary>
    internal static readonly HashSet<MessageType> Floor = new()
    {
        MessageType.Hello, MessageType.Challenge, MessageType.Auth, MessageType.Welcome, MessageType.Reject, MessageType.Leave,
        MessageType.ServerNotice, MessageType.UpdateOffer, MessageType.UpdateChoice, MessageType.PackageRequest,
        MessageType.PackageChunk, MessageType.RoomInfo,
    };

    /// <summary>A client with its own versions; it records every message after the handshake, chunks by (package, file, offset).</summary>
    internal sealed class Peer
    {
        public readonly MemoryTransport Transport;
        public readonly ClientHandshake Handshake;
        public readonly int Server;
        public readonly List<Message> Received = new();
        public readonly List<byte> Channels = new();
        public bool Disconnected;

        public Peer(Room room, string name, ushort simulation = Kunio.Game.Core.SimulationVersion.Current, string version = Harness.Version,
            string? platform = "windows-x64", ushort protocol = Hello.CurrentProtocol, bool peerInfo = false)
        {
            Transport = room.Network.CreateEndpoint();
            Server = room.Network.Connect(Transport, room.ServerEnd);
            Handshake = new ClientHandshake(Transport, Server, RoomKey.FromText(Harness.Key), version, name, () => room.Network.Now, null,
                HelloRole.Play, simulation, platform, protocol);
            Transport.Connected += _ => Handshake.Begin();
            if (peerInfo) Handshake.Finished += _ => Send(new PeerInfo(Harness.PackHash, "classic"));
            Transport.Disconnected += (_, _) => Disconnected = true;
            Transport.Received += (peer, channel, data) =>
            {
                if (Handshake.OnReceived(peer, data.Span)) return;
                Received.Add(MessageCodec.Read(data.Span));
                Channels.Add((byte)channel);
            };
        }

        public void Send(Message m) => Transport.Send(Server, m.Channel, MessageCodec.ToBytes(m));
        public IEnumerable<T> Got<T>() where T : Message => Received.OfType<T>();
    }

    internal static void Pump(Room room, int ms, params Peer[] peers) => room.Pump(ms, () => { foreach (Peer p in peers) p.Transport.Poll(); });

    internal static Peer Join(Room room, Peer p)
    {
        for (int i = 0; i < 500 && p.Handshake.State != HandshakeState.Welcomed; i++) Pump(room, 1, p);
        Assert.Equal(HandshakeState.Welcomed, p.Handshake.State);
        Pump(room, 5, p);
        return p;
    }

    private static byte[] Sha(byte[] b) => SHA256.HashData(b);

    private static byte[] Noise(int length, int seed)
    {
        var b = new byte[length];
        new Random(seed).NextBytes(b);
        return b;
    }

    /// <summary>A package source in memory: the manifest is a text naming the files (its content does not matter to the server).</summary>
    private static UpdateSource Source(string name, string platform, params (string Path, byte[] Bytes)[] files)
    {
        byte[] manifest = Encoding.UTF8.GetBytes($"{{\"component\":\"{name}\",\"files\":[{string.Join(",", files.Select(f => $"\"{f.Path}\""))}]}}\n");
        var map = files.ToDictionary(f => f.Path, f => f.Bytes);
        return new UpdateSource(name, "0.9.1", platform, Hello.CurrentProtocol, Kunio.Game.Core.SimulationVersion.Current, manifest,
            files.Select(f => new UpdateSourceFile(f.Path, f.Bytes.Length, Sha(f.Bytes))).ToList(), p => new MemoryStream(map[p], false));
    }

    private static readonly byte[] Exe = Noise(30_000, 1), Pck = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("kunio ", 5000)));

    private static UpdateStore Release() => new(new[]
    {
        Source("client", "windows-x64", ("Kunio.exe", Exe), ("Kunio.pck", Pck)),
        Source("editor", "windows-x64", ("KunioTeamEditor.exe", Exe)),
        Source("server-windows-x64", "windows-x64", ("Kunio.Game.Server.exe", Noise(5000, 2))),
        Source("server-linux-x64", "linux-x64", ("Kunio.Game.Server", Noise(6000, 3))),
    });

    private static byte[] Inflate(byte[] deflated)
    {
        using var output = new MemoryStream();
        using (var d = new DeflateStream(new MemoryStream(deflated), CompressionMode.Decompress)) d.CopyTo(output);
        return output.ToArray();
    }

    /// <summary>Downloads one file as a client does: requests from offset 0, the next offset after each chunk, up to
    /// <paramref name="inFlight"/> at once, until the end chunk (length 0). Returns the deflated stream.</summary>
    private static byte[] Download(Room room, Peer p, int package, int file, int inFlight = 64, int maxMs = 20_000)
    {
        var parts = new SortedDictionary<uint, byte[]>();
        int seen = p.Received.Count;
        uint next = 0;
        int pending = 0;
        bool end = false;
        void Fill()
        {
            while (!end && pending < inFlight)
            {
                p.Send(new PackageRequest(package, file, next));
                next += PackageChunk.MaxData;
                pending++;
            }
        }
        Fill();
        for (int t = 0; t < maxMs && !(end && pending == 0); t++)
        {
            Pump(room, 1, p);
            for (; seen < p.Received.Count; seen++)
            {
                if (p.Received[seen] is not PackageChunk c || c.Package != package || c.File != file) continue;
                pending--;
                if (c.End) end = true;
                else parts[c.Offset] = c.Data.ToArray();
            }
            Fill();
        }
        Assert.True(end, "no end chunk");
        using var all = new MemoryStream();
        foreach ((uint offset, byte[] bytes) in parts)
        {
            Assert.Equal(all.Length, offset);                                               // no gap, no overlap
            all.Write(bytes);
        }
        return all.ToArray();
    }

    [Fact]
    public void AnotherSimulationIsWelcomedFloorOnlyAndOfferedThePackagesOfItsPlatform()
    {
        using UpdateStore store = Release();
        Assert.Empty(store.Warnings);
        var room = new Room(setup: o => o.Updates = store);
        Peer p = Join(room, new Peer(room, "new", simulation: 2, platform: "linux-x64"));
        Assert.Equal(1, room.Core.FloorOnlyCount);
        Assert.DoesNotContain(p.Handshake.PlayerId, room.Core.Lobby.PlayerIds);
        UpdateOffer offer = Assert.Single(p.Got<UpdateOffer>());
        Assert.Equal(Harness.Version, offer.GameVersion);
        Assert.Equal(Hello.CurrentProtocol, offer.Protocol);
        Assert.Equal(Kunio.Game.Core.SimulationVersion.Current, offer.SimulationVersion);
        Assert.False(offer.CanWatchFully);
        Assert.Equal(new[] { "client", "editor", "server-linux-x64" }, offer.Packages.Select(o => o.Name));
        UpdatePackage linux = store.Packages[3];
        Assert.Equal((ulong)linux.DeflatedSize, offer.Packages[2].Size);
        Assert.Equal(linux.ManifestSha256, offer.Packages[2].ManifestSha256.ToArray());
        Assert.Equal("0.9.1", offer.Packages[0].Version);
        Assert.Contains(room.Log, l => l.Contains("floor-only") && l.Contains("simulation 2"));

        Peer w = Join(room, new Peer(room, "win", protocol: 9, platform: "windows-x64"));    // a newer protocol, above the floor
        Assert.Equal(new[] { "client", "editor", "server-windows-x64" }, Assert.Single(w.Got<UpdateOffer>()).Packages.Select(o => o.Name));
        Assert.Equal(2, room.Core.FloorOnlyCount);
    }

    [Fact]
    public void BelowTheFloorIsStillRejected()
    {
        var room = new Room();
        var p = new Peer(room, "old", protocol: 7);
        for (int i = 0; i < 100 && p.Handshake.State != HandshakeState.Failed; i++) Pump(room, 1, p);
        Assert.Equal(CloseReason.VersionMismatch, p.Handshake.RejectReason);
    }

    [Fact]
    public void WithoutPackagesAFloorOnlyClientGetsAnEmptyOffer()
    {
        var room = new Room();
        Peer p = Join(room, new Peer(room, "new", simulation: 2));
        UpdateOffer offer = Assert.Single(p.Got<UpdateOffer>());
        Assert.Empty(offer.Packages);
        Assert.False(offer.CanWatchFully);
    }

    [Fact]
    public void AFloorOnlyPeerIsSentOnlyFloorMessages()
    {
        using UpdateStore store = Release();
        var room = new Room(setup: o => o.Updates = store);
        Server.ServerCoreTests.Client a = room.Join("a"), b = room.Join("b");
        Peer p = Join(room, new Peer(room, "new", simulation: 2));
        room.Request(a, LobbyAction.Ready);                                                 // lobby traffic: LobbyState, Players
        room.Request(b, LobbyAction.Ready);
        room.Core.Notice(NoticeKind.Info, 0, "hello all");
        Pump(room, 20, p);
        Download(room, p, 0, 0);
        Assert.Contains(p.Received, m => m is ServerNotice);
        Assert.All(p.Received, m => Assert.Contains(m.Type, Floor));
        Assert.DoesNotContain(a.Got<Players>().Last().Entries, e => e.Name == "new");      // not listed to the room either
        Assert.Empty(a.Got<UpdateOffer>());                                                 // same versions: no offer
        room.Core.Shutdown();
        Pump(room, 20, p);
        Assert.Equal(CloseReason.ServerShutdown, Assert.Single(p.Got<Leave>()).Reason);
        Assert.All(p.Received, m => Assert.Contains(m.Type, Floor));
    }

    [Fact]
    public void ChunksReassembleToTheManifestAndFilesSha256()
    {
        using UpdateStore store = Release();
        var room = new Room(setup: o => o.Updates = store);
        Peer p = Join(room, new Peer(room, "new", simulation: 2));
        UpdateOffer offer = p.Got<UpdateOffer>().Single();
        byte[] manifest = Inflate(Download(room, p, 0, 0));
        Assert.Equal(offer.Packages[0].ManifestSha256.ToArray(), Sha(manifest));
        Assert.Equal(Sha(Exe), Sha(Inflate(Download(room, p, 0, 1))));
        Assert.Equal(Sha(Pck), Sha(Inflate(Download(room, p, 0, 2))));
        Assert.Equal(Sha(Exe), Sha(Inflate(Download(room, p, 1, 1))));                     // the editor's exe: the client's bytes
        long total = Enumerable.Range(0, 3).Sum(f => store.Packages[0].DeflatedLength(f));
        Assert.Equal((long)offer.Packages[0].Size, total);
        Assert.True(store.Packages[0].DeflatedLength(2) < Pck.Length / 10);                // deflated, not raw
        Assert.Contains(p.Channels, c => c == global::Kunio.Game.Net.Transport.Channels.Bulk);
        Assert.All(p.Received.Select((m, i) => (m, i)).Where(x => x.m is PackageChunk), x => Assert.Equal(global::Kunio.Game.Net.Transport.Channels.Bulk, p.Channels[x.i]));
    }

    [Fact]
    public void RequestsOutsideTheOfferAreRefused()
    {
        using UpdateStore store = Release();
        var room = new Room(setup: o => o.Updates = store);
        Peer p = Join(room, new Peer(room, "new", simulation: 2, platform: "windows-x64"));
        p.Send(new PackageRequest(3, 0, 0));                                                // only 3 offered (0..2)
        p.Send(new PackageRequest(0, 9, 0));                                                // no file 9
        Pump(room, 20, p);
        Assert.Empty(p.Got<PackageChunk>());
        Assert.Contains(room.Log, l => l.Contains("PackageRequest refused: package not offered"));
        Assert.False(p.Disconnected);
    }

    [Fact]
    public void TheRateLimitHoldsAndQueuedRequestsAreServedNotDropped()
    {
        var big = Noise(1_200_000, 7);                                                      // incompressible: ≈ 1.2 MB deflated
        using var store = new UpdateStore(new[] { Source("client", "windows-x64", ("Kunio.exe", big)) });
        var room = new Room(setup: o => { o.Updates = store; o.UpdateRate = 100_000; });
        Peer p = Join(room, new Peer(room, "new", simulation: 2));
        long before = room.Core.UpdateBytesSent;
        for (int i = 0; i < UpdateTransfer.MaxQueued; i++) p.Send(new PackageRequest(0, 1, (uint)(i * PackageChunk.MaxData)));
        Pump(room, 1000, p);
        long second = room.Core.UpdateBytesSent - before;
        // 1 s at 100 KB/s plus the 50 ms burst (5 KB, at least one chunk) of the start.
        Assert.InRange(second, 90_000, 100_000 + 4106 + PackageChunk.MaxData);
        Pump(room, 11_000, p);
        Assert.Equal(UpdateTransfer.MaxQueued, p.Got<PackageChunk>().Count());             // every request answered, none dropped
        Assert.Equal(UpdateTransfer.MaxQueued * PackageChunk.MaxData, p.Got<PackageChunk>().Sum(c => c.Data.Length));
        for (int i = 0; i <= UpdateTransfer.MaxQueued; i++) p.Send(new PackageRequest(0, 1, 0));   // one over the queue
        Pump(room, 10, p);
        Assert.Contains(room.Log, l => l.Contains($"more than {UpdateTransfer.MaxQueued} requests waiting"));
    }

    [Fact]
    public void AQuarterOfTheRateWhileAMatchIsPlayedSharedByThePeers()
    {
        var big = Noise(400_000, 8);
        using var store = new UpdateStore(new[] { Source("client", "windows-x64", ("Kunio.exe", big)) });
        var transfer = new UpdateTransfer(store, 400_000);
        var sent = new Dictionary<int, long>();
        for (int i = 0; i < 64; i++)
        {
            Assert.Null(transfer.Request(1, 0, 1, (uint)(i * PackageChunk.MaxData)));
            Assert.Null(transfer.Request(2, 0, 1, (uint)(i * PackageChunk.MaxData)));
        }
        void Send(int peer, PackageChunk c) => sent[peer] = sent.GetValueOrDefault(peer) + c.Data.Length;
        transfer.Pump(0, true, (_, pkg) => pkg, Send);
        long start = transfer.Sent;
        for (long t = 1; t <= 1000; t++) transfer.Pump(t, true, (_, pkg) => pkg, Send);
        Assert.InRange(transfer.Sent - start, 90_000, 100_000 + PackageChunk.MaxData);     // 400 KB/s / 4 during a match
        Assert.InRange(sent[1] - sent[2], -PackageChunk.MaxData, PackageChunk.MaxData);   // in turn: equal shares
    }

    [Fact]
    public void DeclineKeepsTheFloorOnlyPeer()
    {
        using UpdateStore store = Release();
        var room = new Room(setup: o => o.Updates = store);
        Peer p = Join(room, new Peer(room, "new", simulation: 2));
        p.Send(new UpdateChoice(0));
        Pump(room, 3000, p);
        Assert.False(p.Disconnected);
        Assert.Equal(1, room.Core.FloorOnlyCount);
        Assert.Contains(room.Log, l => l.Contains("declines the update: stays floor-only"));
        p.Send(new Leave(CloseReason.Quit));
        Pump(room, 20, p);
        Assert.Equal(0, room.Core.FloorOnlyCount);
    }

    [Fact]
    public void AnotherGameVersionPlaysAndIsOfferedTheUpdateOptionally()
    {
        using UpdateStore store = Release();
        var room = new Room(setup: o => o.Updates = store);
        Peer p = Join(room, new Peer(room, "old", version: "0.8.0", peerInfo: true));
        Assert.Equal(0, room.Core.FloorOnlyCount);
        Assert.Contains(p.Handshake.PlayerId, room.Core.Lobby.PlayerIds);                   // in the room as a player
        Assert.False(room.Core.Lobby.IsSpectator(p.Handshake.PlayerId));
        UpdateOffer offer = Assert.Single(p.Got<UpdateOffer>());
        Assert.True(offer.CanWatchFully);
        Assert.Contains(p.Received, m => m is LobbyState);
        p.Send(new UpdateChoice(0));
        Pump(room, 20, p);
        Assert.Contains(room.Log, l => l.Contains("declines the update: keeps its role"));
        Assert.False(room.Core.Lobby.IsSpectator(p.Handshake.PlayerId));
        Assert.Equal(Sha(Exe), Sha(Inflate(Download(room, p, 0, 1))));                     // it may download while it plays
    }

    [Fact]
    public void FloorOnlyPeersCountAsSpectators()
    {
        var room = new Room(setup: o => o.MaxSpectators = 1);
        Join(room, new Peer(room, "new", simulation: 2));
        var second = new Peer(room, "newer", simulation: 3);
        for (int i = 0; i < 100 && second.Handshake.State != HandshakeState.Failed; i++) Pump(room, 1, second);
        Assert.Equal(CloseReason.Full, second.Handshake.RejectReason);
    }

    [Fact]
    public void AFileThatDiffersFromItsManifestLeavesThePackageOut()
    {
        UpdateSource good = Source("client", "windows-x64", ("Kunio.exe", Exe));
        var bad = new UpdateSource("editor", "0.9.1", "windows-x64", Hello.CurrentProtocol, 1, new byte[] { 1 },
            new[] { new UpdateSourceFile("KunioTeamEditor.exe", Exe.Length, new byte[32]) }, _ => new MemoryStream(Exe));
        string dir = Path.Combine(Path.GetTempPath(), "kunio-update-test-" + Guid.NewGuid().ToString("N"));
        using (var store = new UpdateStore(new[] { good, bad }, dir))
        {
            Assert.Equal("client", Assert.Single(store.Packages).Name);
            Assert.Contains(store.Warnings, w => w.Contains("editor") && w.Contains("SHA-256"));
            var buffer = new byte[PackageChunk.MaxData];
            using var deflated = new MemoryStream();
            for (long off = 0; ; off += PackageChunk.MaxData)
            {
                int n = store.Read(0, 1, off, buffer);
                if (n == 0) break;
                deflated.Write(buffer, 0, n);
            }
            Assert.Equal(Sha(Exe), Sha(Inflate(deflated.ToArray())));                       // served from the cache folder
            Assert.Equal(0, store.Read(0, 1, store.Packages[0].DeflatedLength(1) + 1, buffer));     // past the end: the end
            Assert.Equal(-1, store.Read(0, 2, 0, buffer));
        }
        Assert.False(Directory.Exists(dir));
    }
}
