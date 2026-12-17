using System;

namespace Kunio.Game.Update
{
    /// <summary>
    /// E30.s (docs/UPDATES.md §4): how many requests a download keeps in flight. The answers' delay over the shortest one seen is
    /// time spent waiting in some queue (the server's rate limit, the narrowest link): more requests then bring no more speed, they
    /// only fill a router's buffer and lose packets. So once per round trip: when more than a quarter of the round's answers waited
    /// longer than <see cref="TargetDelay"/> the window shrinks by a quarter, else it grows: doubled until the first shrink, then by
    /// <see cref="Step"/>. A quarter, not any: a single lost packet is also late and says nothing about the link's width.
    /// </summary>
    public sealed class DownloadWindow
    {
        /// <summary>The least requests in flight and the first window.</summary>
        public const int Least = 8, First = 16;
        /// <summary>Milliseconds an answer may wait in queues before the window is too large.</summary>
        public const int TargetDelay = 75;
        public const int Step = 8;

        private readonly int _least;
        private long _shortest = long.MaxValue, _roundStart = long.MinValue;
        private int _answers, _late;
        private bool _shrunk;

        /// <param name="most">The largest window.</param>
        public DownloadWindow(int most)
        {
            if (most < 1) throw new ArgumentOutOfRangeException(nameof(most));
            Most = most;
            _least = Math.Min(Least, most);
            Size = Math.Min(First, most);
        }

        public int Most { get; }

        /// <summary>Requests that may be in flight now.</summary>
        public int Size { get; private set; }

        /// <summary>An answer, read at <paramref name="now"/>, to a request of <paramref name="sent"/>. It arrived at any time after
        /// <paramref name="polled"/>, when the caller last looked, so a slow frame does not count as the link's delay.</summary>
        public void OnAnswer(long sent, long now, long polled)
        {
            long delay = Math.Max(0, Math.Min(now, polled) - sent);
            _shortest = Math.Min(_shortest, delay);
            _answers++;
            if (delay - _shortest > TargetDelay) _late++;
            if (_roundStart == long.MinValue) _roundStart = sent;
            if (sent < _roundStart || _answers < Size) return;                          // a round: a whole window, asked since it began
            if (_late * 4 > _answers)
            {
                Size = Math.Max(_least, Size - Math.Max(1, Size / 4));
                _shrunk = true;
            }
            else Size = Math.Min(Most, _shrunk ? Size + Step : Size * 2);
            _roundStart = now;
            _answers = _late = 0;
        }
    }
}
