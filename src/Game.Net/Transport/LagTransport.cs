using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Kunio.Game.Net.Transport
{
    /// <summary>
    /// E31.c: an <see cref="ITransport"/> decorator that adds a bad link on top of another transport (the debug bots' client
    /// <see cref="LiteNetTransport"/>, E31.e): both ways a one-way delay of <see cref="PingMs"/>/2 ± <see cref="JitterMs"/> (uniform, never
    /// below 0) and a loss chance of <see cref="LossPercent"/>, all changeable while connected (<see cref="Set"/>; packets already
    /// queued keep their times).
    /// <list type="bullet">
    /// <item>Channel <see cref="Channels.Unreliable"/>: a lost packet is dropped; delayed packets may reorder (jitter).</item>
    /// <item>Channels <see cref="Channels.Reliable"/> and <see cref="Channels.Bulk"/> are never dropped: a "lost" one is delayed by one
    /// more round trip (<see cref="PingMs"/>, the retransmit the real link would make). A Reliable packet is never delivered before an
    /// earlier Reliable packet of the same peer and direction; Bulk is unordered.</item>
    /// <item><see cref="Connected"/> and <see cref="Disconnected"/> pass at once. A peer's queued packets (both ways) are dropped when it
    /// disconnects or is disconnected, so nothing of it arrives after its Disconnected.</item>
    /// <item><see cref="Send"/> queues; <see cref="Poll"/> flushes the due outgoing packets to the inner transport, polls it and
    /// delivers the due incoming ones, by due time, then arrival order. A packet whose delay is 0 and that would not overtake a queued
    /// Reliable one passes straight through, so zero settings behave exactly as the inner transport.</item>
    /// <item><see cref="RoundTripMs"/> = the inner one + <see cref="PingMs"/> (−1 stays −1).</item>
    /// </list>
    /// Per packet and direction: one draw decides the loss (only when the loss is not 0), then one the jitter (only when the jitter
    /// is not 0), from a seeded SplitMix64, so a run is reproducible from the seed, the clock and the order of calls.
    /// </summary>
    public sealed class LagTransport : ITransport
    {
        private readonly struct Pending
        {
            public Pending(long at, long sequence, int peer, int channel, byte[] data)
            {
                At = at; Sequence = sequence; Peer = peer; Channel = channel; Data = data;
            }

            public long At { get; }
            public long Sequence { get; }
            public int Peer { get; }
            public int Channel { get; }
            public byte[] Data { get; }
        }

        // One direction: the queue and, per peer, the due time of the last queued Reliable packet and how many are still queued.
        private sealed class Direction
        {
            public readonly List<Pending> Queue = new List<Pending>();
            public readonly Dictionary<int, long> LastReliable = new Dictionary<int, long>();
            public readonly Dictionary<int, int> ReliableQueued = new Dictionary<int, int>();

            public bool HasReliable(int peer) => ReliableQueued.TryGetValue(peer, out int n) && n > 0;

            public void Drop(int peer)
            {
                Queue.RemoveAll(p => p.Peer == peer);
                LastReliable.Remove(peer);
                ReliableQueued.Remove(peer);
            }
        }

        private readonly ITransport _inner;
        private readonly Func<long> _clock;
        private readonly Direction _out = new Direction(), _in = new Direction();
        private readonly HashSet<int> _gone = new HashSet<int>();                     // peers dropped during this poll
        private ulong _state;
        private long _sequence;
        private bool _disposed;

        /// <param name="inner">The real transport; owned and disposed by this one.</param>
        /// <param name="clock">Milliseconds, monotonic; null: a <see cref="Stopwatch"/> started here.</param>
        /// <param name="seed">The seed of the loss and jitter draws.</param>
        public LagTransport(ITransport inner, Func<long>? clock = null, int seed = 0, int pingMs = 0, int jitterMs = 0, int lossPercent = 0)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            if (clock == null)
            {
                Stopwatch watch = Stopwatch.StartNew();
                clock = () => watch.ElapsedMilliseconds;
            }
            _clock = clock;
            _state = (ulong)(uint)seed ^ 0x9E3779B97F4A7C15UL;
            Set(pingMs, jitterMs, lossPercent);
            _inner.Connected += OnConnected;
            _inner.Disconnected += OnDisconnected;
            _inner.Received += OnReceived;
        }

        /// <summary>The added round trip in ms (each way gets half).</summary>
        public int PingMs { get; private set; }

        /// <summary>The one-way delay varies by up to this many ms either way.</summary>
        public int JitterMs { get; private set; }

        /// <summary>The chance (0..100) that a packet is lost, per direction.</summary>
        public int LossPercent { get; private set; }

        /// <summary>Packets queued both ways, not yet sent or delivered.</summary>
        public int PendingCount => _out.Queue.Count + _in.Queue.Count;

        public event Action<int>? Connected;
        public event Action<int, string>? Disconnected;
        public event Action<int, int, ReadOnlyMemory<byte>>? Received;

        /// <summary>Changes the link from now on; packets already queued keep their due times.</summary>
        public void Set(int pingMs, int jitterMs, int lossPercent)
        {
            if (pingMs < 0) throw new ArgumentOutOfRangeException(nameof(pingMs));
            if (jitterMs < 0) throw new ArgumentOutOfRangeException(nameof(jitterMs));
            if (lossPercent < 0 || lossPercent > 100) throw new ArgumentOutOfRangeException(nameof(lossPercent));
            PingMs = pingMs;
            JitterMs = jitterMs;
            LossPercent = lossPercent;
        }

        public void Send(int peer, int channel, ReadOnlySpan<byte> data)
        {
            Channels.Check(channel);
            if (_disposed) return;
            long now = _clock();
            long at = Due(_out, peer, channel, now);
            if (at < 0) return;                                                         // lost
            if (at <= now && !(channel == Channels.Reliable && _out.HasReliable(peer)))
            {
                _inner.Send(peer, channel, data);
                return;
            }
            Enqueue(_out, at, peer, channel, data.ToArray());
        }

        public void Poll()
        {
            if (_disposed) return;
            _gone.Clear();
            long now = _clock();
            foreach (Pending p in TakeDue(_out, now)) _inner.Send(p.Peer, p.Channel, p.Data);
            _inner.Poll();
            foreach (Pending p in TakeDue(_in, _clock()))
            {
                if (_disposed) return;
                if (!_gone.Contains(p.Peer)) Received?.Invoke(p.Peer, p.Channel, p.Data);
            }
        }

        public void Disconnect(int peer)
        {
            Drop(peer);
            _inner.Disconnect(peer);
        }

        public string? Address(int peer) => _inner.Address(peer);

        public int RoundTripMs(int peer)
        {
            int inner = _inner.RoundTripMs(peer);
            return inner < 0 ? inner : inner + PingMs;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _out.Queue.Clear();
            _in.Queue.Clear();
            _inner.Connected -= OnConnected;
            _inner.Disconnected -= OnDisconnected;
            _inner.Received -= OnReceived;
            _inner.Dispose();
        }

        private void OnConnected(int peer) => Connected?.Invoke(peer);

        private void OnDisconnected(int peer, string reason)
        {
            Drop(peer);
            Disconnected?.Invoke(peer, reason);
        }

        private void OnReceived(int peer, int channel, ReadOnlyMemory<byte> data)
        {
            long now = _clock();
            long at = Due(_in, peer, channel, now);
            if (at < 0) return;                                                         // lost
            if (at <= now && !(channel == Channels.Reliable && _in.HasReliable(peer)))
            {
                Received?.Invoke(peer, channel, data);
                return;
            }
            Enqueue(_in, at, peer, channel, data.ToArray());
        }

        private void Drop(int peer)
        {
            _out.Drop(peer);
            _in.Drop(peer);
            _gone.Add(peer);
        }

        // The due time of a packet sent or received now, or −1 when it is lost (Unreliable only).
        private long Due(Direction d, int peer, int channel, long now)
        {
            bool lost = LossPercent > 0 && NextULong() % 100 < (ulong)LossPercent;
            if (lost && channel == Channels.Unreliable) return -1;
            long delay = PingMs / 2;
            if (JitterMs > 0) delay += (long)(NextULong() % (ulong)(2 * JitterMs + 1)) - JitterMs;
            if (delay < 0) delay = 0;
            if (lost) delay += PingMs;                                                  // the retransmit after one more round trip
            long at = now + delay;
            if (channel == Channels.Reliable && d.HasReliable(peer) && d.LastReliable.TryGetValue(peer, out long last) && last > at) at = last;
            return at;
        }

        private void Enqueue(Direction d, long at, int peer, int channel, byte[] data)
        {
            d.Queue.Add(new Pending(at, _sequence++, peer, channel, data));
            if (channel != Channels.Reliable) return;
            d.LastReliable[peer] = at;
            d.ReliableQueued[peer] = (d.ReliableQueued.TryGetValue(peer, out int n) ? n : 0) + 1;
        }

        private static List<Pending> TakeDue(Direction d, long now)
        {
            var due = new List<Pending>();
            if (d.Queue.Count == 0) return due;
            d.Queue.Sort((a, b) => a.At != b.At ? a.At.CompareTo(b.At) : a.Sequence.CompareTo(b.Sequence));
            int count = 0;
            while (count < d.Queue.Count && d.Queue[count].At <= now) count++;
            if (count == 0) return due;
            due.AddRange(d.Queue.GetRange(0, count));
            d.Queue.RemoveRange(0, count);
            foreach (Pending p in due)
            {
                if (p.Channel != Channels.Reliable) continue;
                int left = d.ReliableQueued[p.Peer] - 1;
                if (left > 0) d.ReliableQueued[p.Peer] = left;
                else { d.ReliableQueued.Remove(p.Peer); d.LastReliable.Remove(p.Peer); }
            }
            return due;
        }

        // SplitMix64, as MemoryNetwork: a seed means the same draws on every runtime.
        private ulong NextULong()
        {
            ulong z = _state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
