using System;
using System.Collections.Generic;

namespace Kunio.Game.Net.Resync
{
    /// <summary>
    /// The server's resync count for one client (NETPLAY.md §9, E5.j): at most <see cref="Limit"/> resyncs in any
    /// <see cref="WindowMs"/>; the next request inside the window disconnects the client (<c>Desync</c>).
    /// </summary>
    public sealed class ResyncLimiter
    {
        public const int Limit = 3;
        public const long WindowMs = 60_000;

        private readonly Queue<long> _times = new Queue<long>();

        /// <summary>Resyncs granted inside the window ending now (after the last <see cref="TryGrant"/>).</summary>
        public int Count => _times.Count;

        /// <summary>True (and counted) when a resync at <paramref name="nowMs"/> is within the limit; false: disconnect.</summary>
        public bool TryGrant(long nowMs)
        {
            while (_times.Count > 0 && nowMs - _times.Peek() >= WindowMs) _times.Dequeue();
            if (_times.Count >= Limit) return false;
            _times.Enqueue(nowMs);
            return true;
        }

        public void Clear() => _times.Clear();
    }
}
