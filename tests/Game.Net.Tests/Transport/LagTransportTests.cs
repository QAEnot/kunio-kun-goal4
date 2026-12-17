using Kunio.Game.Net.Transport;

namespace Kunio.Game.Net.Tests.Transport;

// E31.c: LagTransport over a perfect MemoryNetwork link, so every delay and loss seen comes from the wrapper.
public sealed class LagTransportTests
{
    private sealed class Log
    {
        public readonly List<(int Peer, int Channel, int Value, long At)> Packets = new();
        public readonly List<int> Connected = new();
        public readonly List<(int Peer, string Reason)> Disconnected = new();

        public Log(ITransport t, Func<long> clock)
        {
            t.Connected += Connected.Add;
            t.Disconnected += (p, r) => Disconnected.Add((p, r));
            t.Received += (p, c, d) => Packets.Add((p, c, BitConverter.ToInt32(d.Span), clock()));
        }
    }

    private sealed class Setup
    {
        public required MemoryNetwork Net;
        public required MemoryTransport Server;
        public required LagTransport Client;
        public required int ServerId, ClientId;
        public required Log ServerLog, ClientLog;

        public void PollBoth()
        {
            Client.Poll();
            Server.Poll();
        }

        // Advances the clock 1 ms at a time, polling both sides.
        public void Run(int ms)
        {
            for (int i = 0; i < ms; i++)
            {
                Net.Advance(1);
                PollBoth();
            }
        }
    }

    private static Setup Pair(int seed, int pingMs, int jitterMs, int lossPercent)
    {
        var net = new MemoryNetwork(1);
        MemoryTransport server = net.CreateEndpoint(), inner = net.CreateEndpoint();
        var client = new LagTransport(inner, () => net.Now, seed, pingMs, jitterMs, lossPercent);
        var serverLog = new Log(server, () => net.Now);
        var clientLog = new Log(client, () => net.Now);
        int serverId = net.Connect(inner, server);
        client.Poll();
        server.Poll();
        return new Setup
        {
            Net = net, Server = server, Client = client, ServerId = serverId, ClientId = serverLog.Connected.Single(),
            ServerLog = serverLog, ClientLog = clientLog,
        };
    }

    private static byte[] Bytes(int value) => BitConverter.GetBytes(value);

    [Fact]
    public void LagTransportDelaysBothWays()
    {
        Setup s = Pair(5, 100, 0, 0);
        Assert.Equal(new[] { s.ServerId }, s.ClientLog.Connected);                 // Connected passes at once
        Assert.Equal(100, s.Client.RoundTripMs(s.ServerId));                      // inner 0 + ping
        Assert.Equal(-1, s.Client.RoundTripMs(99));

        s.Client.Send(s.ServerId, Channels.Unreliable, Bytes(1));
        s.Client.Send(s.ServerId, Channels.Reliable, Bytes(2));
        s.Run(49);
        Assert.Empty(s.ServerLog.Packets);
        s.Run(1);
        Assert.Equal(new[] { (1, 50L), (2, 50L) }, s.ServerLog.Packets.Select(p => (p.Value, p.At)));

        s.Server.Send(s.ClientId, Channels.Unreliable, Bytes(3));                  // at 50: in the inner client at once, out at 100
        s.Client.Poll();
        s.Run(49);
        Assert.Empty(s.ClientLog.Packets);
        s.Run(1);
        Assert.Equal(new[] { (3, 100L) }, s.ClientLog.Packets.Select(p => (p.Value, p.At)));
        Assert.Equal(0, s.Client.PendingCount);
    }

    [Fact]
    public void LagTransportLosesUnreliableAtTheSetRatio()
    {
        Setup s = Pair(11, 20, 5, 10);
        for (int i = 0; i < 10_000; i++)
        {
            s.Client.Send(s.ServerId, Channels.Unreliable, Bytes(i));
            s.Server.Send(s.ClientId, Channels.Unreliable, Bytes(i));
            s.Run(1);
        }
        s.Run(1000);
        Assert.InRange(s.ServerLog.Packets.Count, 9_000 - 300, 9_000 + 300);
        Assert.InRange(s.ClientLog.Packets.Count, 9_000 - 300, 9_000 + 300);
        Assert.Equal(s.ServerLog.Packets.Count, s.ServerLog.Packets.Select(p => p.Value).Distinct().Count());
        int[] values = s.ServerLog.Packets.Select(p => p.Value).ToArray();
        Assert.NotEqual(values.OrderBy(v => v), values);                           // jitter reorders Unreliable
    }

    [Fact]
    public void LagTransportNeverLosesReliableAndKeepsItsOrder()
    {
        Setup s = Pair(7, 60, 40, 30);
        for (int i = 0; i < 2000; i++)
        {
            s.Client.Send(s.ServerId, Channels.Reliable, Bytes(i));
            s.Server.Send(s.ClientId, Channels.Reliable, Bytes(i));
            s.Client.Send(s.ServerId, Channels.Bulk, Bytes(10_000 + i));
            s.Run(1);
        }
        s.Run(1000);
        Assert.Equal(Enumerable.Range(0, 2000), s.ServerLog.Packets.Where(p => p.Channel == Channels.Reliable).Select(p => p.Value));
        Assert.Equal(Enumerable.Range(0, 2000), s.ClientLog.Packets.Select(p => p.Value));
        Assert.Equal(Enumerable.Range(10_000, 2000),
            s.ServerLog.Packets.Where(p => p.Channel == Channels.Bulk).Select(p => p.Value).OrderBy(v => v));
        // Some "lost" ones came one round trip later: the latest one-way delay exceeds ping/2 + jitter.
        Assert.Contains(s.ServerLog.Packets.Where(p => p.Channel == Channels.Bulk), p => p.At - (p.Value - 10_000) > 30 + 40);
    }

    [Fact]
    public void LagTransportTakesNewSettingsWhileConnected()
    {
        Setup s = Pair(3, 200, 0, 0);
        s.Client.Send(s.ServerId, Channels.Unreliable, Bytes(1));                  // due at 100
        s.Client.Send(s.ServerId, Channels.Reliable, Bytes(10));                   // due at 100
        s.Client.Set(20, 0, 0);
        Assert.Equal((20, 0, 0), (s.Client.PingMs, s.Client.JitterMs, s.Client.LossPercent));
        Assert.Equal(20, s.Client.RoundTripMs(s.ServerId));
        s.Client.Send(s.ServerId, Channels.Unreliable, Bytes(2));                  // due at 10: overtakes 1
        s.Client.Send(s.ServerId, Channels.Reliable, Bytes(11));                   // waits for 10
        s.Run(100);
        Assert.Equal(new[] { (2, 10L), (1, 100L), (10, 100L), (11, 100L) }, s.ServerLog.Packets.Select(p => (p.Value, p.At)));

        s.Client.Set(0, 0, 100);                                                    // everything "lost"
        s.Client.Send(s.ServerId, Channels.Unreliable, Bytes(3));
        s.Client.Send(s.ServerId, Channels.Reliable, Bytes(12));
        s.Run(10);
        Assert.Equal(new[] { 12 }, s.ServerLog.Packets.Skip(4).Select(p => p.Value));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.Client.Set(0, 0, 101));
    }

    [Fact]
    public void LagTransportWithZeroSettingsPassesStraightThrough()
    {
        Setup s = Pair(9, 0, 0, 0);
        s.Client.Send(s.ServerId, Channels.Unreliable, Bytes(1));
        s.Client.Send(s.ServerId, Channels.Reliable, Bytes(2));
        s.Client.Send(s.ServerId, Channels.Bulk, Bytes(3));
        Assert.Equal(0, s.Client.PendingCount);
        s.Server.Poll();                                                            // no LagTransport.Poll needed
        Assert.Equal(new[] { 1, 2, 3 }, s.ServerLog.Packets.Select(p => p.Value));

        s.Server.Send(s.ClientId, Channels.Unreliable, Bytes(4));
        s.Client.Poll();
        Assert.Equal(new[] { 4 }, s.ClientLog.Packets.Select(p => p.Value));
        Assert.Equal("10.0.0.0", s.Client.Address(s.ServerId));

        s.Client.Disconnect(s.ServerId);
        s.PollBoth();
        Assert.Equal(new[] { (s.ServerId, "local") }, s.ClientLog.Disconnected);
        Assert.Equal(new[] { (s.ClientId, "remote") }, s.ServerLog.Disconnected);
    }

    [Fact]
    public void LagTransportDropsAPeersQueueWhenItDisconnects()
    {
        Setup s = Pair(4, 100, 0, 0);
        s.Server.Send(s.ClientId, Channels.Reliable, Bytes(1));
        s.Server.Disconnect(s.ClientId);
        s.PollBoth();                                                               // packet queued in the wrapper, then Disconnected
        Assert.Single(s.ClientLog.Disconnected);
        Assert.Equal(0, s.Client.PendingCount);
        s.Run(200);
        Assert.Empty(s.ClientLog.Packets);
    }
}
