using System.Diagnostics;
using System.Net;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Transport;
using LiteNetLib;

namespace Kunio.Game.Net.Tests.Transport;

/// <summary>Real UDP sockets on 127.0.0.1 (no outside network).</summary>
public sealed class LiteNetTransportTests
{
    private static readonly RoomKey Key = RoomKey.FromText("local-fixture");

    private static void PollUntil(Func<bool> done, params ITransport[] transports)
    {
        var clock = Stopwatch.StartNew();
        while (!done())
        {
            if (clock.ElapsedMilliseconds > 5000) throw new TimeoutException("No answer within 5 s on loopback.");
            foreach (ITransport t in transports) t.Poll();
            Thread.Sleep(2);
        }
    }

    [Fact]
    public void LiteNetLoopback()
    {
        IPEndPoint? admitted = null;
        int requests = 0;
        using var server = LiteNetTransport.Listen(0, () => Key, endpoint =>
        {
            requests++;
            admitted ??= endpoint;
            return endpoint.Equals(admitted);                                  // the first endpoint only
        });
        using var client = LiteNetTransport.Connect("127.0.0.1", server.LocalPort, Key);
        var atServer = new List<(int Peer, int Channel, byte[] Data)>();
        var atClient = new List<(int Peer, int Channel, byte[] Data)>();
        int serverPeer = -1, clientPeer = -1;
        server.Connected += p => clientPeer = p;
        client.Connected += p => serverPeer = p;
        server.Received += (p, c, d) => atServer.Add((p, c, d.ToArray()));
        client.Received += (p, c, d) => atClient.Add((p, c, d.ToArray()));
        PollUntil(() => serverPeer >= 0 && clientPeer >= 0, server, client);

        client.Send(serverPeer, Channels.Reliable, new byte[] { 1, 2, 3 });
        client.Send(serverPeer, Channels.Unreliable, new byte[] { 4 });
        server.Send(clientPeer, Channels.Reliable, new byte[] { 5, 6 });
        server.Send(clientPeer, Channels.Unreliable, new byte[] { 7 });
        PollUntil(() => atServer.Count == 2 && atClient.Count == 2, server, client);
        Assert.Contains(atServer, x => x.Peer == clientPeer && x.Channel == Channels.Reliable && x.Data.SequenceEqual(new byte[] { 1, 2, 3 }));
        Assert.Contains(atServer, x => x.Peer == clientPeer && x.Channel == Channels.Unreliable && x.Data.SequenceEqual(new byte[] { 4 }));
        Assert.Contains(atClient, x => x.Peer == serverPeer && x.Channel == Channels.Reliable && x.Data.SequenceEqual(new byte[] { 5, 6 }));
        Assert.Contains(atClient, x => x.Peer == serverPeer && x.Channel == Channels.Unreliable && x.Data.SequenceEqual(new byte[] { 7 }));
        Assert.Equal("127.0.0.1", server.Address(clientPeer));                // E5.d: rate limits are per address
        Assert.Null(server.Address(-5));

        // A second endpoint (another client socket on loopback) is rejected by the allow callback before Accept.
        using var second = SecondClient(server.LocalPort, out Func<string?> refused);
        PollUntil(() => refused() != null, server, client, second);
        Assert.Equal(2, requests);
        Assert.Contains("Reject", refused());

        // Disconnect reaches the other side.
        string? reason = null;
        client.Disconnected += (_, r) => reason = r;
        server.Disconnect(clientPeer);
        PollUntil(() => reason != null, server, client);
    }

    /// <summary>E30.s: 500 messages of 4106 bytes (a full PackageChunk) each way on the bulk channel.</summary>
    private static byte[] BulkMessage(int i)
    {
        var b = new byte[4106];
        BitConverter.TryWriteBytes(b, i);
        return b;
    }

    [Fact]
    public void BulkUsesEveryChannelOnceBothEndsKnowThem()
    {
        using var server = LiteNetTransport.Listen(0, () => Key);
        using var client = LiteNetTransport.Connect("127.0.0.1", server.LocalPort, Key);
        int serverPeer = -1, clientPeer = -1;
        server.Connected += p => clientPeer = p;
        client.Connected += p => serverPeer = p;
        var atServer = new List<int>();
        var atClient = new List<int>();
        server.Received += (_, c, d) => { Assert.Equal(Channels.Bulk, c); atServer.Add(BitConverter.ToInt32(d.Span)); };
        client.Received += (_, c, d) => { Assert.Equal(Channels.Bulk, c); atClient.Add(BitConverter.ToInt32(d.Span)); };
        PollUntil(() => serverPeer >= 0 && clientPeer >= 0, server, client);
        Assert.Equal(LiteNetTransport.BulkChannels, server.BulkChannelsOf(clientPeer));     // named in the connection request
        Assert.Equal(1, client.BulkChannelsOf(serverPeer));                                 // not known yet
        for (int i = 0; i < 500; i++) server.Send(clientPeer, Channels.Bulk, BulkMessage(i));
        PollUntil(() => atClient.Count == 500, server, client);
        Assert.Equal(LiteNetTransport.BulkChannels, client.BulkChannelsOf(serverPeer));     // seen on the messages
        for (int i = 0; i < 500; i++) client.Send(serverPeer, Channels.Bulk, BulkMessage(i));
        PollUntil(() => atServer.Count == 500, server, client);
        Assert.Equal(Enumerable.Range(0, 500), atClient.Order());
        Assert.Equal(Enumerable.Range(0, 500), atServer.Order());
    }

    [Fact]
    public void RotationUsesTheNewKeyAndKeepsTheOldSession()
    {
        RoomKey current = Key;
        using var server = LiteNetTransport.Listen(0, () => Volatile.Read(ref current));
        using var first = LiteNetTransport.Connect("127.0.0.1", server.LocalPort, Key);
        int original = -1;
        first.Connected += p => original = p;
        PollUntil(() => original >= 0, server, first);
        var next = RoomKey.FromText("new local room");
        Volatile.Write(ref current, next);
        using var second = LiteNetTransport.Connect("127.0.0.1", server.LocalPort, next);
        int latest = -1;
        second.Connected += p => latest = p;
        PollUntil(() => latest >= 0, server, first, second);
        var seen = new HashSet<int>();
        server.Received += (id, _, _) => seen.Add(id);
        first.Send(original, Channels.Reliable, new byte[] { 1 });
        second.Send(latest, Channels.Reliable, new byte[] { 2 });
        PollUntil(() => seen.Count == 2, server, first, second);
    }

    [Fact]
    public void PlaintextCannotJoinAndProtectedClientDoesNotDowngrade()
    {
        var listener = new EventBasedNetListener();
        bool connected = false;
        listener.ConnectionRequestEvent += r => r.Accept();
        listener.PeerConnectedEvent += _ => connected = true;
        var legacy = new NetManager(listener) { AutoRecycle = true };
        try
        {
            Assert.True(legacy.Start());
            using var server = LiteNetTransport.Listen(0, () => Key);
            server.Connected += _ => connected = true;
            legacy.Connect("127.0.0.1", server.LocalPort, string.Empty);
            using var client = LiteNetTransport.Connect("127.0.0.1", legacy.LocalPort, Key);
            client.Connected += _ => connected = true;
            string? why = null;
            client.Disconnected += (_, reason) => why = reason;
            var watch = Stopwatch.StartNew();
            while (why == null && !connected && watch.ElapsedMilliseconds < 8000)
            {
                legacy.PollEvents();
                server.Poll();
                client.Poll();
                Thread.Sleep(3);
            }
            Assert.False(connected);
            Assert.Contains("DTLS", why);
        }
        finally { legacy.Stop(); }
    }

    private static LiteNetTransport SecondClient(int port, out Func<string?> refused)
    {
        var t = LiteNetTransport.Connect("127.0.0.1", port, Key);
        string? reason = null;
        bool connected = false;
        t.Connected += _ => connected = true;
        t.Disconnected += (_, r) => reason = r;
        refused = () => connected ? "connected" : reason;
        return t;
    }
}
