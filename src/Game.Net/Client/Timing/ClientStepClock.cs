using System;

namespace Kunio.Game.Net.Client.Timing
{
    /// <summary>
    /// The client's local step clock (NETPLAY.md §6, E5.h): the server's exact NES time units (<c>StepClock</c>), each step stretched
    /// by <see cref="ClientTiming.StepPeriodScale"/>. A client that fell far behind (a held break, a stalled loop, a rollback hold)
    /// does not run a long burst of steps to catch up: past <see cref="MaxLagFrames"/> the clock is re-based to now and the lead
    /// control does the rest.
    /// </summary>
    public sealed class ClientStepClock
    {
        public const long UnitsPerMs = 600_988_000;
        public const long UnitsPerFrame = 10_000_000_000;

        /// <summary>The most the clock may lag behind now before it is re-based: 8 usual steps.</summary>
        public const int MaxLagFrames = 24;

        private long _due;

        /// <param name="nowMs">The local time at which the first step is due.</param>
        public ClientStepClock(long nowMs) => Rebase(nowMs);

        /// <summary>The due time of the next step, in units of 1/600 988 µs.</summary>
        public long DueUnits => _due;

        /// <summary>Times the clock was re-based because it lagged too far.</summary>
        public int Rebases { get; private set; }

        /// <summary>True when the next step is due at <paramref name="nowMs"/> (re-basing first if the clock lags too far).</summary>
        public bool Ready(long nowMs)
        {
            long now = nowMs * UnitsPerMs;
            if (now - _due > MaxLagFrames * UnitsPerFrame)
            {
                _due = now;
                Rebases++;
            }

            return now >= _due;
        }

        /// <summary>A step of <paramref name="frames"/> frames ran: the next one is due that much later, stretched by
        /// <paramref name="scale"/> / <see cref="ClientTiming.ScaleOne"/>.</summary>
        public void Advance(int frames, int scale)
        {
            if (frames < 1 || frames > 255) throw new ArgumentOutOfRangeException(nameof(frames));
            if (scale < ClientTiming.ScaleOne - ClientTiming.MaxStretch || scale > ClientTiming.ScaleOne + ClientTiming.MaxStretch)
                throw new ArgumentOutOfRangeException(nameof(scale));
            _due += frames * UnitsPerFrame / ClientTiming.ScaleOne * scale;
        }

        /// <summary>Makes the next step due at <paramref name="nowMs"/>.</summary>
        public void Rebase(long nowMs)
        {
            if (nowMs < 0) throw new ArgumentOutOfRangeException(nameof(nowMs));
            _due = nowMs * UnitsPerMs;
        }
    }
}
