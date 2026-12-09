using System.Collections.Generic;

namespace Kunio.Game.Net.Authentication
{
    /// <summary>Bad proofs per address in a sliding window (NETPLAY.md §4: 3 tries per minute). Times are milliseconds.</summary>
    public sealed class AttemptLimiter
    {
        public const int DefaultLimit = 3, DefaultWindowMs = 60_000;
        private readonly Dictionary<string, Queue<long>> _failures = new Dictionary<string, Queue<long>>();

        public AttemptLimiter(int limit = DefaultLimit, int windowMs = DefaultWindowMs)
        {
            Limit = limit;
            WindowMs = windowMs;
        }

        public int Limit { get; }
        public int WindowMs { get; }

        /// <summary>True when <paramref name="address"/> already failed <see cref="Limit"/> times in the last window.</summary>
        public bool Blocked(string address, long now) => Recent(address, now) >= Limit;

        public void Fail(string address, long now)
        {
            Recent(address, now);
            if (!_failures.TryGetValue(address, out Queue<long>? times)) _failures[address] = times = new Queue<long>();
            times.Enqueue(now);
        }

        private int Recent(string address, long now)
        {
            if (!_failures.TryGetValue(address, out Queue<long>? times)) return 0;
            while (times.Count > 0 && now - times.Peek() >= WindowMs) times.Dequeue();
            if (times.Count == 0) _failures.Remove(address);          // forgotten addresses do not accumulate
            return times.Count;
        }
    }
}
