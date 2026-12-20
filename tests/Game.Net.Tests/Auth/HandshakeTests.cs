using System.Text;
using Kunio.Game.Core;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Transport;

namespace Kunio.Game.Net.Tests.Authentication;

/// <summary>E5.d: the handshake of NETPLAY.md §4 over the in-memory network.</summary>
public sealed class HandshakeTests
{
    private const string Version = "0.9.0", KeyText = "секрет-room-7";

    /// <summary>Records every packet an endpoint sends.</summary>
    private sealed class Recording : ITransport
    {
        private readonly ITransport _inner;
        public Recording(ITransport inner) => _inner = inner;
        public List<byte[]> Sent { get; } = new();

        public void Send(int peer, int channel, ReadOnlySpan<byte> data)
        {
            Sent.Add(data.ToArray());
            _inner.Send(peer, channel, data);
        }

        public void Poll() => _inner.Poll();
        public event Action<int>? Connected { add => _inner.Connected += value; remove => _inner.Connected -= value; }
        public event Action<int, string>? Disconnected { add => _inner.Disconnected += value; remove => _inner.Disconnected -= value; }
        public event Action<int, int, ReadOnlyMemory<byte>>? Received { add => _inner.Received += value; remove => _inner.Received -= value; }
        public void Disconnect(int peer) => _inner.Disconnect(peer);
        public string? Address(int peer) => _inner.Address(peer);
        public void Dispose() => _inner.Dispose();
    }

    private sealed class Room
    {
        public readonly MemoryNetwork Network = new(17) { Default = new LinkConditions(30, 10) };
        public readonly MemoryTransport ServerEnd;
        public readonly Recording Server;
        public readonly ServerHandshake Handshake;
        public readonly List<AuthenticatedPeer> Welcomed = new();
        public readonly List<string> Failures = new();
        private readonly List<(Recording Transport, ClientHandshake? Client)> _clients = new();

        public Room(string keyText = KeyText, ServerHandshake? custom = null)
        {
            ServerEnd = Network.CreateEndpoint();
            Server = new Recording(ServerEnd);
            Handshake = new ServerHandshake(Server, RoomKey.FromText(keyText), Version, 0xC0FFEE, () => Network.Now);
            Handshake.Authenticated += Welcomed.Add;
            Handshake.Failed += (_, why) => Failures.Add(why);
            Server.Connected += Handshake.OnConnected;
            Server.Received += (peer, _, data) => Handshake.OnReceived(peer, data.Span);
            Server.Disconnected += (peer, _) => Handshake.OnDisconnected(peer);
        }

        /// <summary>A client that runs the handshake as soon as it is connected.</summary>
        public ClientHandshake Join(string keyText = KeyText, string name = "Кунио", string version = Version, string? address = null,
            ushort simulation = SimulationVersion.Current, HelloRole role = HelloRole.Play)
        {
            MemoryTransport end = Network.CreateEndpoint();
            if (address != null) end.LocalAddress = address;
            var transport = new Recording(end);
            int server = Network.Connect(end, ServerEnd);
            var client = new ClientHandshake(transport, server, RoomKey.FromText(keyText), version, name, () => Network.Now, null, role, simulation);
            transport.Connected += _ => client.Begin();
            transport.Received += (peer, _, data) => client.OnReceived(peer, data.Span);
            transport.Disconnected += (peer, _) => client.OnDisconnected(peer);
            _clients.Add((transport, client));
            return client;
        }

        /// <summary>A bare client endpoint (no handshake): for fake peers.</summary>
        public (Recording Transport, int Server) Raw()
        {
            MemoryTransport end = Network.CreateEndpoint();
            var transport = new Recording(end);
            int server = Network.Connect(end, ServerEnd);
            _clients.Add((transport, null));
            return (transport, server);
        }

        public IEnumerable<byte[]> AllSent => Server.Sent.Concat(_clients.SelectMany(c => c.Transport.Sent));

        public void Run(int ms)
        {
            for (int t = 0; t < ms; t += 5)
            {
                Network.Advance(5);
                Server.Poll();
                Handshake.Tick();
                foreach (var (transport, client) in _clients)
                {
                    transport.Poll();
                    client?.Tick();
                }
            }
        }
    }

    [Fact]
    public void RightKeyIsWelcomed()
    {
        var room = new Room();
        ClientHandshake a = room.Join(name: "Кунио"), b = room.Join(name: "Riki");
        room.Run(500);

        Assert.Equal(HandshakeState.Welcomed, a.State);
        Assert.Equal(HandshakeState.Welcomed, b.State);
        Assert.Equal(0xC0FFEEu, a.RoomId);
        Assert.Equal(new byte[] { 1, 2 }, new[] { a.PlayerId, b.PlayerId }.OrderBy(x => x));
        Assert.Equal(2, room.Welcomed.Count);
        Assert.Equal(new[] { "Riki", "Кунио" }, room.Welcomed.Select(w => w.Name).OrderBy(n => n, StringComparer.Ordinal));
        AuthenticatedPeer kunio = room.Welcomed.Single(w => w.Name == "Кунио");
        Assert.Equal(kunio.ReconnectToken, a.ReconnectToken);
        Assert.Equal(16, a.ReconnectToken.Length);
        Assert.NotEqual(a.ReconnectToken, b.ReconnectToken);
        Assert.Empty(room.Failures);

        room.Run(TimeoutAndMore);                                           // welcomed peers are not timed out
        Assert.Equal(2, room.Handshake.Peers.Count);
    }

    private const int TimeoutAndMore = ServerHandshake.TimeoutMs + 1000;

    [Fact]
    public void WrongKeyIsRejected()
    {
        var room = new Room();
        ClientHandshake client = room.Join(keyText: KeyText + " ");
        room.Run(500);

        Assert.Equal(HandshakeState.Failed, client.State);
        Assert.Equal(CloseReason.BadKey, client.RejectReason);
        Assert.Empty(room.Welcomed);
        Assert.Empty(room.Handshake.Peers);
    }

    [Fact]
    public void OtherSimulationVersionIsRejected()
    {
        var room = new Room();
        ClientHandshake client = room.Join(simulation: SimulationVersion.Current + 1);
        room.Run(500);

        Assert.Equal(CloseReason.VersionMismatch, client.RejectReason);
        Assert.Empty(room.Welcomed);
    }

    [Fact]
    public void OtherGameVersionIsWelcomedWithItsRoleWish()
    {
        // E30.c (developer 2026-12-17): the game version may differ when the protocol and the simulation match.
        var room = new Room();
        ClientHandshake client = room.Join(version: "0.8.9", role: HelloRole.Watch);
        room.Run(500);

        Assert.Equal(HandshakeState.Welcomed, client.State);
        AuthenticatedPeer peer = Assert.Single(room.Welcomed);
        Assert.Equal(("0.8.9", HelloRole.Watch), (peer.GameVersion, peer.Role));
    }

    [Fact]
    public void KeyBytesNeverOnTheWire()
    {
        var room = new Room();
        room.Join();
        room.Join(keyText: "wrong");
        room.Run(500);
        Assert.Single(room.Welcomed);

        byte[] text = Encoding.UTF8.GetBytes(KeyText);
        byte[] hash = System.Security.Cryptography.SHA256.HashData(text);
        var forbidden = new List<byte[]> { text };
        for (int i = 0; i + 8 <= hash.Length; i++) forbidden.Add(hash[i..(i + 8)]);   // any 8 bytes of the key
        List<byte[]> packets = room.AllSent.ToList();
        Assert.Equal(8, packets.Count);                                     // two clients × Hello, Challenge, Auth, Welcome or Reject
        foreach (byte[] packet in packets)
            foreach (byte[] secret in forbidden)
                Assert.True(packet.AsSpan().IndexOf(secret) < 0, "a piece of the key was sent");
    }

    [Fact]
    public void FakeServerIsDetected()
    {
        // A server that does not know the key answers Auth with a Welcome proved by another key.
        var network = new MemoryNetwork(3);
        MemoryTransport fake = network.CreateEndpoint(), end = network.CreateEndpoint();
        RoomKey wrong = RoomKey.FromText("guess");
        byte[] serverNonce = Enumerable.Repeat((byte)7, 16).ToArray();
        fake.Received += (peer, _, data) =>
        {
            Message m = MessageCodec.Read(data.Span);
            Message answer = m is Hello
                ? new Challenge(serverNonce, 1)
                : new Welcome(1, wrong.ServerProof(((Auth)m).ClientNonce, serverNonce), new byte[16]);
            fake.Send(peer, 0, MessageCodec.ToBytes(answer));
        };
        int server = network.Connect(end, fake);
        var client = new ClientHandshake(end, server, RoomKey.FromText(KeyText), Version, "Кунио", () => network.Now);
        end.Received += (peer, _, data) => client.OnReceived(peer, data.Span);
        client.Begin();
        for (int t = 0; t < 100; t++)
        {
            network.Advance(5);
            fake.Poll();
            end.Poll();
        }

        Assert.Equal(HandshakeState.Failed, client.State);
        Assert.Equal("the server does not know the room key", client.Failure);
        Assert.Equal(0, client.PlayerId);
    }

    [Fact]
    public void ExpiryReclaimsOneOffAddressesWithoutASecondAttempt()
    {
        var limiter = new AttemptLimiter();
        for (int i = 0; i < AttemptLimiter.MaxAddresses + 1; i++) limiter.Fail(i.ToString(), 10);
        Assert.Equal(AttemptLimiter.MaxAddresses, limiter.Tracked);
        Assert.True(limiter.Blocked("new", 10));
        Assert.False(limiter.Blocked("new", 10 + limiter.WindowMs));
        Assert.Equal(0, limiter.Tracked);
        limiter.Fail("one", 100000);
        limiter.Fail("one", 100001);
        limiter.Fail("one", 100002);
        Assert.True(limiter.Blocked("one", 159999));
        Assert.False(limiter.Blocked("one", 160000));
        Assert.Equal(1, limiter.Tracked);
    }

    [Fact]
    public void PendingHandshakesAreBoundedAndExpire()
    {
        var room = new Room();
        var active = room.Join();
        room.Run(300);
        Assert.Equal(HandshakeState.Welcomed, active.State);
        for (int i = 0; i <= Welcome.MaxPlayerId; i++) room.Raw();
        room.Run(300);
        Assert.Single(room.Failures, s => s == "pending handshake limit");
        room.Run(ServerHandshake.TimeoutMs);
        Assert.Equal(Welcome.MaxPlayerId, room.Failures.Count(s => s == "timeout"));
        Assert.Single(room.Handshake.Peers);
        var next = room.Join();
        room.Run(300);
        Assert.Equal(HandshakeState.Welcomed, next.State);
        Assert.Equal(2, room.Handshake.Peers.Count);
    }

    [Fact]
    public void RateLimit()
    {
        var room = new Room();
        for (int i = 0; i < AttemptLimiter.DefaultLimit; i++) room.Join(keyText: "wrong " + i, address: "192.0.2.5");
        room.Run(500);
        Assert.Equal(3, room.Failures.Count(f => f.Contains("bad key")));

        // The fourth try from that address is refused even with the right key; another address is not affected.
        ClientHandshake blocked = room.Join(address: "192.0.2.5"), other = room.Join(address: "192.0.2.6");
        room.Run(500);
        Assert.Equal(CloseReason.BadKey, blocked.RejectReason);
        Assert.Contains(room.Failures, f => f.Contains("too many tries"));
        Assert.Equal(HandshakeState.Welcomed, other.State);

        // A minute after the failures the address may try again.
        room.Run(AttemptLimiter.DefaultWindowMs);
        ClientHandshake later = room.Join(address: "192.0.2.5");
        room.Run(500);
        Assert.Equal(HandshakeState.Welcomed, later.State);
    }

    [Fact]
    public void TimeoutDrops()
    {
        var room = new Room();
        var (silent, _) = room.Raw();                                       // connects and never says Hello
        var disconnected = new List<int>();
        silent.Disconnected += (peer, _) => disconnected.Add(peer);
        room.Run(ServerHandshake.TimeoutMs - 200);
        Assert.Empty(disconnected);
        room.Run(400);
        Assert.Single(disconnected);
        Assert.Contains("timeout", room.Failures);

        // A client whose server never answers gives up after its own timeout.
        var network = new MemoryNetwork(4);
        MemoryTransport mute = network.CreateEndpoint(), end = network.CreateEndpoint();
        int server = network.Connect(end, mute);
        var client = new ClientHandshake(end, server, RoomKey.FromText(KeyText), Version, "x", () => network.Now);
        client.Begin();
        network.Advance(ClientHandshake.TimeoutMs);
        client.Tick();
        Assert.Equal(HandshakeState.Failed, client.State);
        Assert.Equal("timeout", client.Failure);
    }

    [Fact]
    public void ProtocolViolationsDrop()
    {
        var room = new Room();
        var (raw, server) = room.Raw();
        room.Run(100);
        raw.Send(server, 0, MessageCodec.ToBytes(new Auth(new byte[16], new byte[32])));   // Auth before Hello
        room.Run(200);
        Assert.Contains("unexpected Auth", room.Failures);

        var (garbage, server2) = room.Raw();
        room.Run(100);
        garbage.Send(server2, 0, new byte[] { 0x01, 0x01 });                                // truncated Hello
        room.Run(200);
        Assert.Contains(room.Failures, f => f.StartsWith("malformed"));
        Assert.Empty(room.Welcomed);
    }

    [Fact]
    public void ProofsFollowTheSpec()
    {
        // HMAC-SHA256(SHA-256(UTF-8(key)), domain ‖ nonces ‖ name), computed independently.
        byte[] keyBytes = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(KeyText));
        byte[] s = Enumerable.Range(0, 16).Select(i => (byte)i).ToArray(), c = Enumerable.Range(100, 16).Select(i => (byte)i).ToArray();
        RoomKey key = RoomKey.FromText(KeyText);
        Assert.Equal(System.Security.Cryptography.HMACSHA256.HashData(keyBytes,
            Encoding.ASCII.GetBytes("KNNP1-C").Concat(s).Concat(c).Concat(Encoding.UTF8.GetBytes("Кунио")).ToArray()),
            key.ClientProof(s, c, "Кунио"));
        Assert.Equal(System.Security.Cryptography.HMACSHA256.HashData(keyBytes, Encoding.ASCII.GetBytes("KNNP1-S").Concat(c).Concat(s).ToArray()),
            key.ServerProof(c, s));
        Assert.NotEqual(key.ClientProof(s, c, "Кунио"), key.ClientProof(s, c, "Кунио "));
    }
}
