using System;
using System.Collections.Generic;
using System.Net;
using Kunio.Game.Net.Authentication;
using LiteNetLib;
using LiteNetLib.Utils;

namespace Kunio.Game.Net.Transport
{
    /// <summary>
    /// <see cref="ITransport"/> over UDP with LiteNetLib (E5.b, NETPLAY.md §2). Channel 0 is <see cref="DeliveryMethod.ReliableOrdered"/>,
    /// channel 1 <see cref="DeliveryMethod.Unreliable"/>, channel 2 (E30.g) <see cref="DeliveryMethod.ReliableUnordered"/>. DTLS protects the entire UDP payload. Every request
    /// the allow callback admits uses an empty LiteNetLib key. The application handshake (E5.d) runs inside DTLS. Peer ids are
    /// LiteNetLib's <see cref="NetPeer.Id"/>.
    /// <para>E30.s: LiteNetLib keeps at most 64 packets of about 1 KB unacknowledged per channel and sends the next ones only on its
    /// 15 ms tick, so one channel carries 64 KB per round trip + tick: 0.8 MiB/s at 50 ms. Bulk messages therefore go in turn over
    /// up to <see cref="BulkChannels"/> LiteNetLib channels, each with its own window. A packet on a channel the other end does not
    /// have is lost, so each side uses only what it knows the other has: the client names its count in the connection request (after
    /// the empty key; an older server ignores it), and the client learns the server's from the channels it receives on. With an older
    /// peer everything stays on channel 0.</para>
    /// </summary>
    public sealed class LiteNetTransport : ITransport
    {
        /// <summary>LiteNetLib channels this endpoint has for <see cref="Channels.Bulk"/> (E30.s).</summary>
        public const int BulkChannels = 8;

        // E30.s: a peer's bulk channels both ends have, and the one the next message takes. Only touched on the caller's thread.
        private sealed class Bulk
        {
            public int Channels = 1, Next;
        }

        private readonly Dictionary<int, Bulk> _bulk = new Dictionary<int, Bulk>();
        private readonly EventBasedNetListener _listener = new EventBasedNetListener();
        private readonly NetManager _manager;
        private readonly Dictionary<int, NetPeer> _peers = new Dictionary<int, NetPeer>();
        private readonly Func<IPEndPoint, bool>? _allow;
        private readonly bool _server;

        private readonly DtlsLayer _dtls;
        private IPEndPoint? _connecting;
        internal InviteBook? Invitations { get => _dtls.Invitations; set => _dtls.Invitations = value; }
        internal RoomKey? Ticket(int peer) => _peers.TryGetValue(peer, out var p) ? _dtls.Ticket(p) : null;

        private LiteNetTransport(bool server, Func<RoomKey> key, Func<IPEndPoint, bool>? allow)
        {
            _server = server;
            _allow = allow;
            _dtls = new DtlsLayer(server, key, (ep, data) => DtlsLayer.SendRecord(_manager!, ep, data));
            _manager = new NetManager(_listener, _dtls) { AutoRecycle = true, ChannelsCount = BulkChannels };
            _listener.ConnectionRequestEvent += OnRequest;
            _listener.PeerConnectedEvent += peer =>
            {
                _peers[peer.Id] = peer;
                Connected?.Invoke(peer.Id);
            };
            _listener.PeerDisconnectedEvent += (peer, info) =>
            {
                _dtls.Forget(peer);
                _peers.Remove(peer.Id);
                _bulk.Remove(peer.Id);
                Disconnected?.Invoke(peer.Id, info.Reason.ToString());
            };
            _listener.NetworkReceiveEvent += (peer, reader, channel, method) =>
            {
                byte[] data = reader.GetRemainingBytes();
                if (channel > 0) HasBulk(peer.Id, channel + 1);
                Received?.Invoke(peer.Id, method == DeliveryMethod.ReliableOrdered ? Channels.Reliable
                    : method == DeliveryMethod.ReliableUnordered ? Channels.Bulk : Channels.Unreliable, data);
            };
        }

        /// <summary>A server on <paramref name="port"/> (0: any free port, see <see cref="LocalPort"/>). <paramref name="allow"/> decides
        /// each connection request by its endpoint before it is accepted (the dedicated server's allowlist); null: everyone.</summary>
        public static LiteNetTransport Listen(int port, Func<RoomKey> key, Func<IPEndPoint, bool>? allow = null)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            var t = new LiteNetTransport(true, key, allow);
            if (!t._manager.Start(port)) { t.Dispose(); throw new InvalidOperationException($"Cannot listen on UDP port {port}."); }
            return t;
        }

        /// <summary>A client connecting to <paramref name="host"/>:<paramref name="port"/>; <see cref="Connected"/> follows when the
        /// server accepts, <see cref="Disconnected"/> when it rejects or does not answer.</summary>
        public static LiteNetTransport Connect(string host, int port, RoomKey key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            var remote = new IPEndPoint(NetUtils.ResolveAddress(host), port);
            var t = new LiteNetTransport(false, () => key, null);
            if (!t._manager.Start()) { t.Dispose(); throw new InvalidOperationException("Cannot open a UDP socket."); }
            t._connecting = remote;
            t._dtls.Begin(remote);
            return t;
        }

        /// <summary>The UDP port this endpoint listens on.</summary>
        public int LocalPort => _manager.LocalPort;

        public event Action<int>? Connected;
        public event Action<int, string>? Disconnected;
        public event Action<int, int, ReadOnlyMemory<byte>>? Received;

        public void Send(int peer, int channel, ReadOnlySpan<byte> data)
        {
            Channels.Check(channel);
            if (!_peers.TryGetValue(peer, out NetPeer? p)) return;
            if (channel == Channels.Bulk)
            {
                byte on = 0;
                if (_bulk.TryGetValue(peer, out Bulk? b))
                {
                    on = (byte)b.Next;
                    b.Next = (b.Next + 1) % b.Channels;
                }
                p.Send(data.ToArray(), on, DeliveryMethod.ReliableUnordered);
                return;
            }
            p.Send(data.ToArray(), channel == Channels.Reliable ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable);
        }

        public void Poll()
        {
            if (_connecting != null && (_dtls.Ready || _dtls.Failed))
            {
                var endpoint = _connecting;
                _connecting = null;
                if (_dtls.Failed)
                {
                    Disconnected?.Invoke(-1, "DTLS failed: check the room key and server version");
                    return;
                }
                var request = new NetDataWriter();
                request.Put(string.Empty);
                request.Put((byte)BulkChannels);
                _manager.Connect(endpoint, request);
            }
            _manager.PollEvents();
        }

        public void Disconnect(int peer)
        {
            if (_peers.TryGetValue(peer, out NetPeer? p)) _manager.DisconnectPeer(p);
        }

        public string? Address(int peer) => _peers.TryGetValue(peer, out NetPeer? p) ? p.Address.ToString() : null;

        public int RoundTripMs(int peer) => _peers.TryGetValue(peer, out NetPeer? p) ? p.RoundTripTime : -1;

        public void Dispose()
        {
            _manager.Stop();
            _dtls.Dispose();
        }

        private void OnRequest(ConnectionRequest request)
        {
            if (!_server || _allow != null && !_allow(request.RemoteEndPoint)) { request.Reject(); return; }
            int channels = request.Data.TryGetString(out _) && request.Data.TryGetByte(out byte n) ? n : 1;   // an older client: no count
            NetPeer? peer = request.Accept();
            if (peer == null) return;
            _bulk.Remove(peer.Id);                                                       // ids are used again
            HasBulk(peer.Id, channels);
        }

        // The peer has at least this many bulk channels.
        private void HasBulk(int peer, int channels)
        {
            channels = Math.Min(channels, BulkChannels);
            if (channels <= 1) return;
            if (!_bulk.TryGetValue(peer, out Bulk? b)) _bulk[peer] = b = new Bulk();
            b.Channels = Math.Max(b.Channels, channels);
        }

        /// <summary>E30.s: the bulk channels in use towards <paramref name="peer"/> (1: an older one, or not known yet).</summary>
        public int BulkChannelsOf(int peer) => _bulk.TryGetValue(peer, out Bulk? b) ? b.Channels : 1;
    }
}
