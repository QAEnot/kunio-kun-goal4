using System;
using System.Collections.Generic;
using System.Net;
using LiteNetLib;

namespace Kunio.Game.Net.Transport
{
    /// <summary>
    /// <see cref="ITransport"/> over UDP with LiteNetLib (E5.b, NETPLAY.md §2). Channel 0 is <see cref="DeliveryMethod.ReliableOrdered"/>,
    /// channel 1 <see cref="DeliveryMethod.Unreliable"/>, channel 2 (E30.g) <see cref="DeliveryMethod.ReliableUnordered"/>. LiteNetLib's connection key is not used (it travels in clear): every request
    /// the allow callback admits is accepted with an empty key, and the application handshake (E5.d) authenticates. Peer ids are
    /// LiteNetLib's <see cref="NetPeer.Id"/>.
    /// </summary>
    public sealed class LiteNetTransport : ITransport
    {
        private readonly EventBasedNetListener _listener = new EventBasedNetListener();
        private readonly NetManager _manager;
        private readonly Dictionary<int, NetPeer> _peers = new Dictionary<int, NetPeer>();
        private readonly Func<IPEndPoint, bool>? _allow;
        private readonly bool _server;

        private LiteNetTransport(bool server, Func<IPEndPoint, bool>? allow)
        {
            _server = server;
            _allow = allow;
            _manager = new NetManager(_listener) { AutoRecycle = true };
            _listener.ConnectionRequestEvent += OnRequest;
            _listener.PeerConnectedEvent += peer =>
            {
                _peers[peer.Id] = peer;
                Connected?.Invoke(peer.Id);
            };
            _listener.PeerDisconnectedEvent += (peer, info) =>
            {
                _peers.Remove(peer.Id);
                Disconnected?.Invoke(peer.Id, info.Reason.ToString());
            };
            _listener.NetworkReceiveEvent += (peer, reader, channel, method) =>
            {
                byte[] data = reader.GetRemainingBytes();
                Received?.Invoke(peer.Id, method == DeliveryMethod.ReliableOrdered ? Channels.Reliable
                    : method == DeliveryMethod.ReliableUnordered ? Channels.Bulk : Channels.Unreliable, data);
            };
        }

        /// <summary>A server on <paramref name="port"/> (0: any free port, see <see cref="LocalPort"/>). <paramref name="allow"/> decides
        /// each connection request by its endpoint before it is accepted (the dedicated server's allowlist); null: everyone.</summary>
        public static LiteNetTransport Listen(int port, Func<IPEndPoint, bool>? allow = null)
        {
            var t = new LiteNetTransport(true, allow);
            if (!t._manager.Start(port)) { t.Dispose(); throw new InvalidOperationException($"Cannot listen on UDP port {port}."); }
            return t;
        }

        /// <summary>A client connecting to <paramref name="host"/>:<paramref name="port"/>; <see cref="Connected"/> follows when the
        /// server accepts, <see cref="Disconnected"/> when it rejects or does not answer.</summary>
        public static LiteNetTransport Connect(string host, int port)
        {
            var t = new LiteNetTransport(false, null);
            if (!t._manager.Start()) { t.Dispose(); throw new InvalidOperationException("Cannot open a UDP socket."); }
            t._manager.Connect(host, port, string.Empty);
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
            p.Send(data.ToArray(), channel == Channels.Reliable ? DeliveryMethod.ReliableOrdered
                : channel == Channels.Bulk ? DeliveryMethod.ReliableUnordered : DeliveryMethod.Unreliable);
        }

        public void Poll() => _manager.PollEvents();

        public void Disconnect(int peer)
        {
            if (_peers.TryGetValue(peer, out NetPeer? p)) _manager.DisconnectPeer(p);
        }

        public string? Address(int peer) => _peers.TryGetValue(peer, out NetPeer? p) ? p.Address.ToString() : null;

        public int RoundTripMs(int peer) => _peers.TryGetValue(peer, out NetPeer? p) ? p.RoundTripTime : -1;

        public void Dispose() => _manager.Stop();

        private void OnRequest(ConnectionRequest request)
        {
            if (!_server || _allow != null && !_allow(request.RemoteEndPoint)) request.Reject();
            else request.Accept();
        }
    }
}
