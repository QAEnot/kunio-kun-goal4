using System.Security.Cryptography;
using System.Text;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Transport;
using Kunio.Game.Net.Update;
using Peer = Kunio.Game.Net.Tests.Update.UpdateTransferTests.Peer;
using Transfer = Kunio.Game.Net.Tests.Update.UpdateTransferTests;

namespace Kunio.Game.Net.Tests.Server;

/// <summary>E30.q (docs/UPDATES.md §4): a listen server deflates its own install after the room opened and hands it to
/// <see cref="Kunio.Game.Net.Server.ServerCore.SetUpdates"/>: the peers that would have been offered it at their handshake and have
/// not answered an offer get the UpdateOffer then; new peers get it at the handshake.</summary>
public sealed class LateUpdateStoreTests
{
    private static readonly byte[] Exe = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("late exe ", 3000)));

    private static UpdateSource Source(string name, string file)
    {
        byte[] manifest = Encoding.UTF8.GetBytes($"{{\"component\":\"{name}\",\"files\":[\"{file}\"]}}\n");
        return new UpdateSource(name, "0.9.2", "windows-x64", Hello.CurrentProtocol, Kunio.Game.Core.SimulationVersion.Current, manifest,
            new[] { new UpdateSourceFile(file, Exe.Length, SHA256.HashData(Exe)) }, _ => new MemoryStream(Exe, false));
    }

    private static UpdateStore Install() => new(new[] { Source("client", "Kunio.exe"), Source("editor", "KunioTeamEditor.exe") });

    [Fact]
    public void LateUpdateStoreIsOfferedToWaitingPeers()
    {
        var room = new ServerCoreTests.Room();
        Peer floor = Transfer.Join(room, new Peer(room, "newer", simulation: 2));
        Peer other = Transfer.Join(room, new Peer(room, "older", version: "0.0.9"));   // same protocol: a player of another version
        Peer same = Transfer.Join(room, new Peer(room, "same"));
        Assert.Empty(Assert.Single(floor.Got<UpdateOffer>()).Packages);                  // the server's version only
        Assert.Empty(other.Got<UpdateOffer>());
        Assert.Contains(other.Handshake.PlayerId, room.Core.Lobby.PlayerIds);
        // Without packages a request is refused (never answered).
        floor.Send(new PackageRequest(0, 0, 0));
        Transfer.Pump(room, 20, floor, other, same);
        Assert.Empty(floor.Got<PackageChunk>());

        using UpdateStore store = Install();
        room.Core.SetUpdates(store);
        Transfer.Pump(room, 20, floor, other, same);
        UpdateOffer late = floor.Got<UpdateOffer>().Last();
        Assert.Equal(2, floor.Got<UpdateOffer>().Count());
        Assert.Equal(new[] { "client", "editor" }, late.Packages.Select(p => p.Name));
        Assert.False(late.CanWatchFully);
        Assert.Equal(store.Packages[0].ManifestSha256, late.Packages[0].ManifestSha256.ToArray());
        UpdateOffer played = Assert.Single(other.Got<UpdateOffer>());
        Assert.True(played.CanWatchFully);
        Assert.Equal(new[] { "client", "editor" }, played.Packages.Select(p => p.Name));
        Assert.Empty(same.Got<UpdateOffer>());                                            // the same version: nothing to offer
        Assert.Contains(room.Log, l => l.Contains("offered to 2 waiting peers"));

        // The transfer runs: the client's manifest (file 0) and the exe come from the late store.
        floor.Send(new PackageRequest(0, 0, 0));
        other.Send(new PackageRequest(1, 1, 0));
        Transfer.Pump(room, 50, floor, other, same);
        Assert.Contains(floor.Got<PackageChunk>(), c => c.Package == 0 && c.File == 0 && c.Offset == 0 && !c.End);
        Assert.Contains(other.Got<PackageChunk>(), c => c.Package == 1 && c.File == 1 && c.Offset == 0 && !c.End);

        // A peer that comes now is offered at its handshake, once.
        Peer next = Transfer.Join(room, new Peer(room, "later", simulation: 2));
        Assert.Equal(new[] { "client", "editor" }, Assert.Single(next.Got<UpdateOffer>()).Packages.Select(p => p.Name));
        Assert.Throws<InvalidOperationException>(() => room.Core.SetUpdates(store));    // once
    }

    [Fact]
    public void LateUpdateStoreSkipsPeersThatChose()
    {
        var room = new ServerCoreTests.Room();
        Peer declined = Transfer.Join(room, new Peer(room, "declined", simulation: 2));
        Peer waiting = Transfer.Join(room, new Peer(room, "waiting", simulation: 2));
        Peer gone = Transfer.Join(room, new Peer(room, "gone", version: "0.0.9"));
        declined.Send(new UpdateChoice(0));                                               // watches without the update
        gone.Transport.Disconnect(gone.Server);                                           // gone before the store came
        Transfer.Pump(room, 20, declined, waiting, gone);
        Assert.Contains(room.Log, l => l.Contains("declined") && l.Contains("declines the update"));

        using UpdateStore store = Install();
        room.Core.SetUpdates(store);
        Transfer.Pump(room, 20, declined, waiting, gone);
        Assert.Single(declined.Got<UpdateOffer>());                                       // only the empty one of its handshake
        Assert.Equal(2, waiting.Got<UpdateOffer>().Count());
        Assert.NotEmpty(waiting.Got<UpdateOffer>().Last().Packages);
        Assert.Empty(gone.Got<UpdateOffer>());
        Assert.Contains(room.Log, l => l.Contains("offered to 1 waiting peers"));
        Assert.Equal(2, room.Core.FloorOnlyCount);                                        // both floor peers stay
    }

    /// <summary>The listen server's path: <see cref="ServerThread.SetUpdates"/> from another thread, applied on the server thread;
    /// a floor-only client over loopback UDP gets the late offer, the host's log has the given lines.</summary>
    [Fact]
    public void LateUpdateStoreReachesAServerThread()
    {
        using UpdateStore store = Install();
        using ServerThread host = ServerThread.Start(0, clock => new ServerOptions(RoomKey.FromText(ServerCoreTests.Key),
            ServerCoreTests.Version, ServerCoreTests.PackHash, clock, (_, _) => new ServerCoreTests.FakeMatch()));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        using LiteNetTransport transport = LiteNetTransport.Connect("127.0.0.1", host.Port, RoomKey.FromText(ServerCoreTests.Key));
        ClientHandshake? handshake = null;
        var offers = new List<UpdateOffer>();
        transport.Connected += peer =>
        {
            handshake = new ClientHandshake(transport, peer, RoomKey.FromText(ServerCoreTests.Key), ServerCoreTests.Version, "newer",
                () => watch.ElapsedMilliseconds, null, HelloRole.Play, simulationVersion: 2, platform: "windows-x64");
            handshake.Begin();
        };
        transport.Received += (peer, _, data) =>
        {
            if (handshake!.OnReceived(peer, data.Span)) return;
            if (MessageCodec.Read(data.Span) is UpdateOffer o) offers.Add(o);
        };
        void Wait(Func<bool> done)
        {
            for (int i = 0; i < 5000 && !done(); i++) { transport.Poll(); Thread.Sleep(1); }
        }

        Wait(() => offers.Count == 1);
        Assert.Empty(Assert.Single(offers).Packages);
        var setter = new Thread(() => host.SetUpdates(store, new[] { "update: 2 packages ready in 0.0 s" }));
        setter.Start();
        setter.Join();
        Wait(() => offers.Count == 2);
        Assert.Equal(new[] { "client", "editor" }, offers[^1].Packages.Select(p => p.Name));
        var log = new List<string>();
        while (host.TryTakeLog(out string line)) log.Add(line);
        int given = log.IndexOf("update: 2 packages ready in 0.0 s");
        Assert.True(given >= 0);
        Assert.True(log.FindIndex(l => l.Contains("offered to 1 waiting peers")) > given);
    }

    [Fact]
    public void LateUpdateStoreWithoutPackagesChangesNothing()
    {
        var room = new ServerCoreTests.Room();
        Peer floor = Transfer.Join(room, new Peer(room, "newer", simulation: 2));
        using var empty = new UpdateStore(Array.Empty<UpdateSource>());
        room.Core.SetUpdates(empty);
        Transfer.Pump(room, 20, floor);
        Assert.Single(floor.Got<UpdateOffer>());
        Assert.Contains(room.Log, l => l.Contains("no packages"));
        using UpdateStore store = Install();
        room.Core.SetUpdates(store);                                                      // a real one may still follow
        Transfer.Pump(room, 20, floor);
        Assert.Equal(2, floor.Got<UpdateOffer>().Count());
    }
}
