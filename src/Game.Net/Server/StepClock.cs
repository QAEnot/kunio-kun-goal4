using System;

namespace Kunio.Game.Net.Server
{
    /// <summary>
    /// The server's step clock of NETPLAY.md §6 (E5.f): step k is due at <c>T0 + Σ_{j&lt;k} frames(j)</c> NES frames, where frames(j) is
    /// <c>max($05E6, 1)</c> after step j. Exact integer time as the client's <c>NesClock</c> (copied, not referenced: Game.Net is engine
    /// free): a frame lasts 10¹⁰ / 600 988 µs, so time is counted in units of 1/600 988 µs and a frame is exactly 10¹⁰ units.
    /// A long holds about 177 days of units.
    /// </summary>
    public sealed class StepClock
    {
        public const long UnitsPerMs = 600_988_000;
        public const long UnitsPerFrame = 10_000_000_000;

        private long _due;

        /// <param name="t0Ms">The due time of step 0, in milliseconds of the server's clock.</param>
        public StepClock(long t0Ms) => Rebase(t0Ms);

        internal StepClock(long t0Ms, int step) : this(t0Ms) => Step = step;

        /// <summary>The step whose due time is <see cref="DueUnits"/>.</summary>
        public int Step { get; private set; }

        /// <summary>The due time of <see cref="Step"/> in units.</summary>
        public long DueUnits => _due;

        /// <summary>The due time of <see cref="Step"/> in whole milliseconds, rounded up.</summary>
        public long DueMs => (_due + UnitsPerMs - 1) / UnitsPerMs;

        /// <summary>True when <paramref name="nowMs"/> is at or past the due time of <see cref="Step"/> plus <paramref name="frames"/>
        /// frames (the deadline of §6 with frames = the grace D).</summary>
        public bool Reached(long nowMs, int frames)
        {
            if (frames < 0) throw new ArgumentOutOfRangeException(nameof(frames));
            return nowMs * UnitsPerMs >= _due + frames * UnitsPerFrame;
        }

        /// <summary>Step <see cref="Step"/> has run and lasts <paramref name="frames"/> frames (max($05E6, 1) read after it): the next
        /// step is due that much later.</summary>
        public void Advance(int frames)
        {
            if (frames < 1 || frames > 255) throw new ArgumentOutOfRangeException(nameof(frames));
            _due += frames * UnitsPerFrame;
            Step++;
        }

        /// <summary>Makes <see cref="Step"/> due at <paramref name="nowMs"/> (§6 "Held break": T0 is re-based).</summary>
        public void Rebase(long nowMs)
        {
            if (nowMs < 0) throw new ArgumentOutOfRangeException(nameof(nowMs));
            _due = nowMs * UnitsPerMs;
        }
    }
}
