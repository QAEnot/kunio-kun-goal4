using System;
using System.Collections.Generic;

namespace Kunio.Game.Net.Transport
{
    /// <summary>
    /// An endpoint of a <see cref="MemoryNetwork"/> (E5.b): <see cref="ITransport"/> for tests. Peers are connected by
    /// <see cref="MemoryNetwork.Connect"/>; peer ids count from 1 on each endpoint. After <see cref="Disconnect"/> the local side sees
    /// <see cref="Disconnected"/> ("local") at its next poll, the remote side ("remote") after the reliable packets already sent, and
    /// nothing more arrives from that peer.
    /// </summary>
    public sealed class MemoryTransport : ITransport
    {
        internal enum Kind { Connected, Data, Disconnected }

        private readonly struct Pending
        {
            public Pending(long at, long sequence, Kind kind, int peer, int channel, byte[]? data, string? reason)
            {
                At = at; Sequence = sequence; What = kind; Peer = peer; Channel = channel; Data = data; Reason = reason;
            }

            public long At { get; }
            public long Sequence { get; }
            public Kind What { get; }
            public int Peer { get; }
            public int Channel { get; }
            public byte[]? Data { get; }
            public string? Reason { get; }
        }

        private sealed class Peer
        {
            public Peer(MemoryTransport remote) => Remote = remote;
            public MemoryTransport Remote { get; }
            public int IdAtRemote { get; set; }
            public bool Open { get; set; } = true;       // sends allowed (cleared at Disconnect)
            public bool Up { get; set; }                 // delivered Connected and not yet Disconnected
        }

        private readonly Dictionary<int, Peer> _peers = new Dictionary<int, Peer>();
        private readonly List<Pending> _queue = new List<Pending>();
        private int _nextPeer = 1;
        private bool _disposed;

        internal MemoryTransport(MemoryNetwork network, int endpoint)
        {
            Network = network;
            Endpoint = endpoint;
            LocalAddress = "10.0.0." + endpoint;
        }

        public MemoryNetwork Network { get; }

        /// <summary>This endpoint's number in its network.</summary>
        public int Endpoint { get; }

        /// <summary>The address peers see for this endpoint (default 10.0.0.n, n = <see cref="Endpoint"/>); tests may give two
        /// endpoints the same address.</summary>
        public string LocalAddress { get; set; } = "";

        public string? Address(int peer) => _peers.TryGetValue(peer, out Peer? p) ? p.Remote.LocalAddress : null;

        /// <summary>The links' latency both ways (jitter not counted).</summary>
        public int RoundTripMs(int peer) =>
            _peers.TryGetValue(peer, out Peer? p) ? Network.Latency(Endpoint, p.Remote.Endpoint) + Network.Latency(p.Remote.Endpoint, Endpoint) : -1;

        /// <summary>Packets and events not yet delivered.</summary>
        public int PendingCount => _queue.Count;

        public event Action<int>? Connected;
        public event Action<int, string>? Disconnected;
        public event Action<int, int, ReadOnlyMemory<byte>>? Received;

        public void Send(int peer, int channel, ReadOnlySpan<byte> data)
        {
            Channels.Check(channel);
            if (_disposed || !_peers.TryGetValue(peer, out Peer? p) || !p.Open) return;
            long at = Network.Arrival(Endpoint, p.Remote.Endpoint, channel);
            if (at < 0) return;                                                     // lost
            p.Remote.Enqueue(at, Network.Next(), Kind.Data, p.IdAtRemote, channel, data.ToArray());
        }

        public void Poll()
        {
            if (_queue.Count == 0) return;
            _queue.Sort((a, b) => a.At != b.At ? a.At.CompareTo(b.At) : a.Sequence.CompareTo(b.Sequence));
            int due = 0;
            while (due < _queue.Count && _queue[due].At <= Network.Now) due++;
            if (due == 0) return;
            Pending[] now = _queue.GetRange(0, due).ToArray();
            _queue.RemoveRange(0, due);
            foreach (Pending e in now)
            {
                if (!_peers.TryGetValue(e.Peer, out Peer? p)) continue;
                switch (e.What)
                {
                    case Kind.Connected:
                        p.Up = true;
                        Connected?.Invoke(e.Peer);
                        break;
                    case Kind.Data:
                        if (p.Up) Received?.Invoke(e.Peer, e.Channel, e.Data!);
                        break;
                    case Kind.Disconnected:
                        _peers.Remove(e.Peer);
                        if (p.Up) Disconnected?.Invoke(e.Peer, e.Reason ?? "");
                        break;
                }
            }
        }

        public void Disconnect(int peer)
        {
            if (!_peers.TryGetValue(peer, out Peer? p) || !p.Open) return;
            p.Open = false;
            Enqueue(Network.Now, Network.Next(), Kind.Disconnected, peer, 0, null, "local");
            if (p.Remote._peers.TryGetValue(p.IdAtRemote, out Peer? back)) back.Open = false;
            long at = Network.Arrival(Endpoint, p.Remote.Endpoint, Channels.Reliable);
            p.Remote.Enqueue(at, Network.Next(), Kind.Disconnected, p.IdAtRemote, 0, null, "remote");
        }

        /// <summary>Disconnects every peer (they see "remote" later); this endpoint delivers nothing more.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            foreach (int peer in new List<int>(_peers.Keys)) Disconnect(peer);
            _disposed = true;
            _queue.Clear();
            _peers.Clear();
        }

        internal int AddPeer(MemoryTransport remote)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(MemoryTransport));
            int id = _nextPeer++;
            _peers[id] = new Peer(remote);
            return id;
        }

        internal void Link(int peer, int idAtRemote) => _peers[peer].IdAtRemote = idAtRemote;

        internal void Enqueue(long at, long sequence, Kind kind, int peer, int channel, byte[]? data, string? reason = null)
        {
            if (!_disposed) _queue.Add(new Pending(at, sequence, kind, peer, channel, data, reason));
        }
    }
}
