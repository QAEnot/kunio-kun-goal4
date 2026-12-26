using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Transport;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;

namespace Kunio.Game.Net.Tests.Client;

public sealed class PlayerPingTests
{
    private static NetClient Connect(Room room, string name, out MemoryTransport end)
    {
        end = room.Network.CreateEndpoint();
        var client = new NetClient(end, RoomKey.FromText(Key), Server.ServerCoreTests.Version, name, PackHash, "classic",
            () => room.Network.Now, _ => new FakeMatch());
        room.Network.Connect(end, room.ServerEnd);
        return client;
    }

    [Fact]
    public void SeparateRoundTripsFollowThePlayerIntoTheMatchWithoutRefreshingTheLobby()
    {
        var room = new Room(10);
        using var a = Connect(room, "a", out _);
        using var b = Connect(room, "b", out var link);
        room.Network.SetLink(link, room.ServerEnd, new LinkConditions(35));
        void Tick() { a.Tick(0); b.Tick(0); }
        room.Pump(250, Tick);
        Assert.Equal(-1, a.PingMs(b.PlayerId));
        int changes = 0;
        a.LobbyChanged += () => changes++;
        room.Pump(2000, Tick);
        Assert.Equal(0, changes);
        Assert.Equal(70, a.PingMs(b.PlayerId));
        Assert.Equal(20, b.PingMs(a.PlayerId));

        var first = new LobbyPilot(a, 1, 3);
        var second = new LobbyPilot(b, 2, 5);
        room.Pump(4000, () => { Tick(); first.Step(); second.Step(); });
        Assert.Equal(NetClientStage.Match, a.Stage);
        room.Network.SetLink(link, room.ServerEnd, new LinkConditions(15));
        room.Pump(4000, Tick);
        Assert.Equal(30, a.PingMs(b.PlayerId));
        Assert.Equal(20, b.PingMs(a.PlayerId));
        b.Quit();
        room.Pump(100, () => a.Tick(0));
        Assert.Equal(-1, a.PingMs(b.PlayerId));
    }

    [Fact]
    public void StaleSamplesExpireAndLegacyPeersAreNotSentSnapshots()
    {
        var room = new Room(5);
        using var a = Connect(room, "a", out _);
        var legacy = room.Join("old");
        var reporter = room.Join("b");
        legacy.Send(new Ping(1, 0, -1));
        reporter.Send(new Ping(1, 1, -1));
        room.Pump(1200, () => a.Tick(0));
        Assert.Equal(0, a.PingMs(reporter.PlayerId));
        Assert.Equal(-1, a.PingMs(legacy.PlayerId));
        Assert.Empty(legacy.Got<PlayerPings>());
        Assert.Single(reporter.Got<PlayerPings>());
        room.Pump(4000, () => a.Tick(0));
        Assert.Equal(-1, a.PingMs(reporter.PlayerId));
        Assert.Equal(10, a.PingMs(a.PlayerId));
        room.Network.Default = new LinkConditions(5, loss: 1);
        room.Pump(4000, () => a.Tick(0));
        Assert.Equal(-1, a.PingMs(a.PlayerId));
    }

    [Fact]
    public void TwelveClientsSeeEachOthersRttAndAReusedIdStartsUnknown()
    {
        var room = new Room();
        var clients = new NetClient[12];
        for (int i = 0; i < clients.Length; i++)
        {
            clients[i] = Connect(room, $"p{i}", out var end);
            room.Network.SetLink(end, room.ServerEnd, new LinkConditions(i + 1));
        }
        void Tick() { foreach (var client in clients) client.Tick(0); }
        room.Pump(2100, Tick);
        foreach (var client in clients)
            for (int i = 0; i < clients.Length; i++)
                Assert.Equal(2 * (i + 1), client.PingMs(clients[i].PlayerId));

        int id = clients[3].PlayerId;
        clients[3].Quit();
        clients[3].Dispose();
        room.Pump(100, () => clients[0].Tick(0));
        clients[3] = Connect(room, "replacement", out var link);
        room.Network.SetLink(link, room.ServerEnd, new LinkConditions(25));
        room.Pump(200, Tick);
        Assert.Equal(id, clients[3].PlayerId);
        Assert.Equal(-1, clients[0].PingMs(id));
        room.Pump(1000, Tick);
        Assert.Equal(50, clients[0].PingMs(id));
        foreach (var client in clients) client.Dispose();
    }

    [Fact]
    public void SnapshotBoundsAndMissingIds()
    {
        var samples = new ushort[Welcome.MaxPlayerId];
        samples[^1] = 10001;
        var snapshot = (PlayerPings)MessageCodec.Read(MessageCodec.ToBytes(new PlayerPings(0, samples)));
        Assert.Equal(10000, snapshot.Milliseconds(Welcome.MaxPlayerId));
        Assert.Equal(-1, snapshot.Milliseconds(1));
        Assert.Equal(-1, snapshot.Milliseconds(0));
        Assert.Equal(-1, snapshot.Milliseconds(Welcome.MaxPlayerId + 1));
        Assert.Throws<FormatException>(() => MessageCodec.Read([0x24, 0, 0, 0, 0, 1, 255, 255]));
        Assert.Throws<FormatException>(() => MessageCodec.Read([0x24, 0, 0, 0, 0, 65]));
    }
}
