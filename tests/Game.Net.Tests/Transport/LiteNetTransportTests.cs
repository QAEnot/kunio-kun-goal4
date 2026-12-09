using System.Diagnostics;
using System.Net;
using Kunio.Game.Net.Transport;

namespace Kunio.Game.Net.Tests.Transport;

/// <summary>Real UDP sockets on 127.0.0.1 (no outside network).</summary>
public sealed class LiteNetTransportTests
{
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
        using var server = LiteNetTransport.Listen(0, endpoint =>
        {
            requests++;
            admitted ??= endpoint;
            return endpoint.Equals(admitted);                                  // the first endpoint only
        });
        using var client = LiteNetTransport.Connect("127.0.0.1", server.LocalPort);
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

    private static LiteNetTransport SecondClient(int port, out Func<string?> refused)
    {
        var t = LiteNetTransport.Connect("127.0.0.1", port);
        string? reason = null;
        bool connected = false;
        t.Connected += _ => connected = true;
        t.Disconnected += (_, r) => reason = r;
        refused = () => connected ? "connected" : reason;
        return t;
    }
}
