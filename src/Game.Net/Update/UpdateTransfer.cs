using System;
using System.Collections.Generic;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Update
{
    /// <summary>
    /// E30.g (docs/UPDATES.md §4): the server's side of package downloads. Requests are queued per peer and answered with
    /// <see cref="PackageChunk"/>s under one byte budget for all transfers (a token bucket of <see cref="Rate"/> bytes a second,
    /// a quarter of it while a match is played, so a host's upload never starves the match). Requests over the budget wait in the
    /// queue, they are not dropped; the peers are served in turn, a chunk each. A peer may queue at most
    /// <see cref="MaxQueued"/> requests (a client keeps up to 128 in flight); more are refused.
    /// </summary>
    public sealed class UpdateTransfer
    {
        /// <summary>Requests one peer may have waiting (twice the client's 128 in flight).</summary>
        public const int MaxQueued = 256;

        /// <summary>The bytes a chunk costs besides its data (type, package, file, offset, length; transport overhead aside).</summary>
        public const int ChunkOverhead = 10;

        /// <summary>The bucket holds at most this long of the rate (a burst after a quiet moment), and at least one full chunk.</summary>
        public const int BurstMs = 50;

        private readonly UpdateStore _store;
        private readonly Dictionary<int, Queue<(int Package, int File, uint Offset, int Wire)>> _queues =
            new Dictionary<int, Queue<(int, int, uint, int)>>();
        private readonly List<int> _order = new List<int>();          // peers with requests, in serving turn
        private readonly byte[] _buffer = new byte[PackageChunk.MaxData];
        private double _tokens;
        private long _last = -1;
        private int _next;

        /// <param name="rate">Bytes a second for all transfers together (<see cref="Server.ServerOptions.UpdateRate"/>).</param>
        public UpdateTransfer(UpdateStore store, int rate)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            if (rate < 1) throw new ArgumentOutOfRangeException(nameof(rate), "At least 1 byte a second.");
            Rate = rate;
        }

        public int Rate { get; }

        /// <summary>Data bytes sent in all (statistics, tests).</summary>
        public long Sent { get; private set; }

        /// <summary>Requests waiting, all peers.</summary>
        public int Queued
        {
            get
            {
                int n = 0;
                foreach (var q in _queues.Values) n += q.Count;
                return n;
            }
        }

        /// <summary>Queues a request for store package <paramref name="package"/> (the peer's offer already mapped to the store);
        /// the reason when it is refused (outside the store, the queue full), else null. A request at or past the end of the file's
        /// deflated stream is answered with the end chunk (length 0) at that offset.</summary>
        public string? Request(int peer, int package, int file, uint offset)
        {
            if (package < 0 || package >= _store.Packages.Count) return "no such package";
            UpdatePackage p = _store.Packages[package];
            if (file >= p.FileCount) return $"no file {file} (the package has {p.FileCount - 1} and the manifest)";
            if (!_queues.TryGetValue(peer, out var queue))
            {
                queue = new Queue<(int, int, uint, int)>();
                _queues[peer] = queue;
            }

            if (queue.Count >= MaxQueued) return $"more than {MaxQueued} requests waiting";
            if (queue.Count == 0 && !_order.Contains(peer)) _order.Add(peer);
            int length = (int)Math.Max(0, Math.Min(PackageChunk.MaxData, p.DeflatedLength(file) - offset));
            queue.Enqueue((package, file, offset, length + ChunkOverhead));
            return null;
        }

        /// <summary>Forgets a peer's requests (it left).</summary>
        public void Remove(int peer)
        {
            _queues.Remove(peer);
            int i = _order.IndexOf(peer);
            if (i < 0) return;
            _order.RemoveAt(i);
            if (_next > i) _next--;
        }

        /// <summary>Sends what the budget allows since the last call: refills the bucket for the time passed (a quarter of the
        /// rate when <paramref name="matchRunning"/>), then serves the peers in turn. <paramref name="package"/> maps a store
        /// package back to the index in that peer's offer (the chunk carries the peer's index).</summary>
        public void Pump(long nowMs, bool matchRunning, Func<int, int, int> package, Action<int, PackageChunk> send)
        {
            double rate = matchRunning ? Rate / 4.0 : Rate;
            double cap = Math.Max(rate * BurstMs / 1000.0, PackageChunk.MaxData + ChunkOverhead);
            if (_last < 0) _tokens = cap;
            else if (nowMs > _last) _tokens = Math.Min(cap, _tokens + rate * (nowMs - _last) / 1000.0);
            _last = nowMs;
            while (_order.Count > 0)
            {
                if (_next >= _order.Count) _next = 0;
                int peer = _order[_next];
                Queue<(int Package, int File, uint Offset, int Wire)> queue = _queues[peer];
                var r = queue.Peek();
                if (_tokens < r.Wire) return;                                    // wait for the budget: nothing is dropped
                queue.Dequeue();
                _tokens -= r.Wire;
                int n = _store.Read(r.Package, r.File, r.Offset, _buffer);
                if (n >= 0)
                {
                    send(peer, new PackageChunk(package(peer, r.Package), r.File, r.Offset, _buffer.AsSpan(0, n)));
                    Sent += n;
                }

                if (queue.Count == 0)
                {
                    _queues.Remove(peer);
                    _order.RemoveAt(_next);
                }
                else _next++;
            }
        }
    }
}
