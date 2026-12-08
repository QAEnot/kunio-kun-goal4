using Kunio.Game.Net.Transport;

namespace Kunio.Game.Net.Tests.Transport;

public sealed class MemoryTransportTests
{
    private sealed class Log
    {
        public readonly List<(int Peer, int Channel, int Value)> Packets = new();
        public readonly List<int> Connected = new();
        public readonly List<(int Peer, string Reason)> Disconnected = new();

        public Log(ITransport t)
        {
            t.Connected += Connected.Add;
            t.Disconnected += (p, r) => Disconnected.Add((p, r));
            t.Received += (p, c, d) => Packets.Add((p, c, BitConverter.ToInt32(d.Span)));
        }
    }

    private static (MemoryNetwork Net, MemoryTransport Server, MemoryTransport Client, int ServerId, Log ServerLog, Log ClientLog) Pair(int seed, LinkConditions link)
    {
        var net = new MemoryNetwork(seed) { Default = link };
        MemoryTransport server = net.CreateEndpoint(), client = net.CreateEndpoint();
        var serverLog = new Log(server);
        var clientLog = new Log(client);
        int id = net.Connect(client, server);
        server.Poll();
        client.Poll();
        return (net, server, client, id, serverLog, clientLog);
    }

    // Sends values 0..count-1 from the client, one per virtual millisecond, then waits for everything in flight.
    private static void Run(MemoryNetwork net, MemoryTransport client, MemoryTransport server, int peer, int channel, int count)
    {
        for (int i = 0; i < count; i++)
        {
            client.Send(peer, channel, BitConverter.GetBytes(i));
            net.Advance(1);
            server.Poll();
        }
        net.Advance(10_000);
        server.Poll();
    }

    [Fact]
    public void MemoryTransportDeliversReliableInOrder()
    {
        var p = Pair(7, new LinkConditions(40, 30, 0.5));
        Run(p.Net, p.Client, p.Server, p.ServerId, Channels.Reliable, 2000);
        Assert.Single(p.ServerLog.Connected);
        Assert.Equal(Enumerable.Range(0, 2000), p.ServerLog.Packets.Select(x => x.Value));
        Assert.All(p.ServerLog.Packets, x => Assert.Equal(Channels.Reliable, x.Channel));
    }

    [Fact]
    public void MemoryTransportLosesOnlyUnreliable()
    {
        var p = Pair(11, new LinkConditions(20, 0, 0.1));
        Run(p.Net, p.Client, p.Server, p.ServerId, Channels.Unreliable, 10_000);
        int arrived = p.ServerLog.Packets.Count;
        Assert.InRange(arrived, 9_000 - 300, 9_000 + 300);
        Assert.Equal(arrived, p.ServerLog.Packets.Select(x => x.Value).Distinct().Count());

        var r = Pair(11, new LinkConditions(20, 0, 0.1));
        Run(r.Net, r.Client, r.Server, r.ServerId, Channels.Reliable, 10_000);
        Assert.Equal(10_000, r.ServerLog.Packets.Count);
    }

    [Fact]
    public void MemoryTransportReordersUnreliableWithJitter()
    {
        var p = Pair(3, new LinkConditions(30, 40));
        Run(p.Net, p.Client, p.Server, p.ServerId, Channels.Unreliable, 1000);
        int[] values = p.ServerLog.Packets.Select(x => x.Value).ToArray();
        Assert.Equal(1000, values.Length);
        Assert.NotEqual(Enumerable.Range(0, 1000), values);
        Assert.Equal(Enumerable.Range(0, 1000), values.OrderBy(v => v));
    }

    [Fact]
    public void LatencyHoldsPacketsUntilDue()
    {
        var p = Pair(1, new LinkConditions(50));
        p.Client.Send(p.ServerId, Channels.Unreliable, BitConverter.GetBytes(5));
        p.Net.Advance(49);
        p.Server.Poll();
        Assert.Empty(p.ServerLog.Packets);
        p.Net.Advance(1);
        p.Server.Poll();
        Assert.Equal(5, Assert.Single(p.ServerLog.Packets).Value);
    }

    [Fact]
    public void SameSeedSameDelivery()
    {
        List<(int, int, int)> Trace(int seed)
        {
            var p = Pair(seed, new LinkConditions(25, 35, 0.2));
            var trace = new List<(int, int, int)>();
            p.Server.Received += (_, c, d) => trace.Add(((int)p.Net.Now, c, BitConverter.ToInt32(d.Span)));
            for (int i = 0; i < 3000; i++)
            {
                p.Client.Send(p.ServerId, i % 3 == 0 ? Channels.Reliable : Channels.Unreliable, BitConverter.GetBytes(i));
                p.Net.Advance(1);
                p.Server.Poll();
            }
            p.Net.Advance(1000);
            p.Server.Poll();
            return trace;
        }

        Assert.Equal(Trace(42), Trace(42));
        Assert.NotEqual(Trace(42), Trace(43));
    }

    [Fact]
    public void DisconnectReachesTheOtherSideAfterReliableData()
    {
        var p = Pair(5, new LinkConditions(10, 5));
        int clientId = p.ServerLog.Connected[0];
        p.Client.Send(p.ServerId, Channels.Reliable, BitConverter.GetBytes(1));
        p.Client.Disconnect(p.ServerId);
        p.Client.Send(p.ServerId, Channels.Reliable, BitConverter.GetBytes(2));   // after Disconnect: not sent
        p.Client.Poll();
        Assert.Equal((p.ServerId, "local"), Assert.Single(p.ClientLog.Disconnected));
        p.Net.Advance(100);
        p.Server.Poll();
        Assert.Equal(1, Assert.Single(p.ServerLog.Packets).Value);
        Assert.Equal((clientId, "remote"), Assert.Single(p.ServerLog.Disconnected));
        p.Server.Send(clientId, Channels.Reliable, BitConverter.GetBytes(3));      // an unknown peer: ignored
        p.Net.Advance(100);
        p.Client.Poll();
        Assert.Empty(p.ClientLog.Packets);
    }

    [Fact]
    public void ServerTellsClientsApart()
    {
        var net = new MemoryNetwork(9);
        MemoryTransport server = net.CreateEndpoint(), a = net.CreateEndpoint(), b = net.CreateEndpoint();
        var log = new Log(server);
        int sa = net.Connect(a, server), sb = net.Connect(b, server);
        net.SetLink(b, server, new LinkConditions(30));
        a.Poll(); b.Poll(); server.Poll();
        a.Send(sa, Channels.Unreliable, BitConverter.GetBytes(10));
        b.Send(sb, Channels.Unreliable, BitConverter.GetBytes(20));
        net.Advance(1);
        server.Poll();
        Assert.Equal(new[] { 1, 2 }, log.Connected);
        Assert.Equal((1, Channels.Unreliable, 10), Assert.Single(log.Packets));
        net.Advance(29);
        server.Poll();
        Assert.Equal((2, Channels.Unreliable, 20), log.Packets[1]);
    }
}
