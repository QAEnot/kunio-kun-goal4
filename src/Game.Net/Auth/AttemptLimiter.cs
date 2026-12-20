using System.Collections.Generic;

namespace Kunio.Game.Net.Authentication
{
    /// <summary>Bad proofs per address in a sliding window (NETPLAY.md §4: 3 tries per minute). Times are milliseconds.</summary>
    public sealed class AttemptLimiter
    {
        public const int DefaultLimit = 3, DefaultWindowMs = 60_000;
        // Same address budget as HostCommand's refusal cache. One entry per failure up to Limit.
        internal const int MaxAddresses = 4096;
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
        private readonly Queue<(string Address, long At)> _events = new Queue<(string, long)>();
        private long _last;
        internal int Tracked => _counts.Count;

        public AttemptLimiter(int limit = DefaultLimit, int windowMs = DefaultWindowMs)
        {
            Limit = limit;
            WindowMs = windowMs;
        }

        public int Limit { get; }
        public int WindowMs { get; }

        /// <summary>At saturation, wait for the oldest address to expire instead of discarding active limits.</summary>
        public bool Blocked(string address, long now)
        {
            Expire(now);
            return _counts.TryGetValue(address, out int count) ? count >= Limit : _counts.Count >= MaxAddresses;
        }

        public void Fail(string address, long now)
        {
            if (Blocked(address, now)) return;
            _counts.TryGetValue(address, out int count);
            _counts[address] = count + 1;
            _events.Enqueue((address, _last));
        }

        // Expire across all sources, even those which never contact the server again.
        private void Expire(long now)
        {
            if (now > _last) _last = now;
            while (_events.Count > 0 && _last - _events.Peek().At >= WindowMs)
            {
                string address = _events.Dequeue().Address;
                if (--_counts[address] == 0) _counts.Remove(address);
            }
        }
    }
}
