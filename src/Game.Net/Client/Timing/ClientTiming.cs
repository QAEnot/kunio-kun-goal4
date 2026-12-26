using System;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Client.Timing
{
    /// <summary>
    /// The client's view of the link and the server clock (NETPLAY.md §6, E5.h), fed with the Ping replies: RTT, jitter, the server
    /// clock offset, the target lead, the input delay d with hysteresis and the stretch of the local step clock (at most ±2 %).
    /// Integer arithmetic only. Times are the 32-bit millisecond clocks of the Ping message (local and server), compared with wrapping
    /// subtraction.
    /// </summary>
    public sealed class ClientTiming
    {
        /// <summary>RTT samples kept (the last 9 Ping replies).</summary>
        public const int Samples = 9;

        /// <summary>How often the client sends Ping (§6).</summary>
        public const int PingIntervalMs = 250;

        /// <summary>d = 0 while the RTT is at most this and the jitter at most <see cref="DelayJitterMs"/>; else d = 1.</summary>
        public const int DelayRttMs = 80;

        public const int DelayJitterMs = 15;

        /// <summary>d changes only after the other value has been wanted for this long.</summary>
        public const int DelayHoldMs = 2000;

        /// <summary><see cref="StepPeriodScale"/> is per this many: 10 000 = the nominal step period.</summary>
        public const int ScaleOne = 10_000;

        /// <summary>The largest stretch of the step period: 200 / 10 000 = 2 %.</summary>
        public const int MaxStretch = 200;

        /// <summary>Lead errors averaged for the stretch (about 1 s of Ping replies).</summary>
        public const int LeadSamples = 4;

        /// <summary>A usual step: 3 NES frames of 16 639.27 µs.</summary>
        public const int DefaultStepMicros = 49_918;

        private uint _lastReply;

        internal int RecentRtt(uint now) =>
            _count > 0 && unchecked(now - _lastReply) < PlayerPings.ExpiryMs ? Rtt : -1;

        // The server echoes our send time. The other time field is unused on requests from older clients.
        internal Ping Request(uint now, int step) => new Ping(now, (uint)(RecentRtt(now) + 1), step);

        private readonly int[] _rtt = new int[Samples];
        private readonly int[] _offset = new int[Samples];
        private readonly int[] _sorted = new int[Samples];
        private readonly int[] _leadError = new int[LeadSamples];
        private int _count;
        private int _next;
        private int _leadCount;
        private int _leadNext;
        private bool _delayPending;
        private uint _delayPendingSince;

        public ClientTiming(int initialDelay = 0, int stepMicros = DefaultStepMicros)
        {
            if (initialDelay < 0 || initialDelay > 1) throw new ArgumentOutOfRangeException(nameof(initialDelay));
            if (stepMicros < 1_000) throw new ArgumentOutOfRangeException(nameof(stepMicros));
            InputDelay = initialDelay;
            StepMicros = stepMicros;
        }

        /// <summary>Nominal duration of the room's simulation step for estimating lead and catch-up.</summary>
        public int StepMicros { get; private set; }

        // Keep the RTT samples from the lobby. Recompute the lead in units of the new match's steps.
        internal void SetMatchRate(int fps)
        {
            int frames = Core.Flow.MatchRate.FramesPerStep(fps);
            StepMicros = (int)((frames * ClientStepClock.UnitsPerFrame * 1000 + ClientStepClock.UnitsPerMs / 2)
                / ClientStepClock.UnitsPerMs);
            _leadCount = _leadNext = LeadErrorMilli = 0;
            StepPeriodScale = ScaleOne;
            if (_count != 0) Measure();
        }

        /// <summary>RTT samples received (at most <see cref="Samples"/> are used).</summary>
        public int SampleCount => _count;

        /// <summary>Median of the last 9 RTTs, ms (0 before the first reply).</summary>
        public int Rtt { get; private set; }

        /// <summary>Half the range of the last 9 RTTs without the highest and the lowest one, ms: one late reply does not count as
        /// jitter (§6).</summary>
        public int Jitter { get; private set; }

        /// <summary>Server clock minus local clock, ms, from the reply with the smallest RTT among the last 9.</summary>
        public int OffsetMs { get; private set; }

        /// <summary>Steps the input step (present + d) must run ahead of the server's step: ceil((RTT/2 + jitter) / step).</summary>
        public int TargetLead { get; private set; }

        /// <summary>The input delay d: 0 or 1.</summary>
        public int InputDelay { get; private set; }

        /// <summary>The mean of the last lead errors, thousandths of a step: positive when the client is too far ahead.</summary>
        public int LeadErrorMilli { get; private set; }

        /// <summary>The local step period per <see cref="ScaleOne"/>: above it the client slows down (it is too far ahead), below it the
        /// client speeds up. Within <see cref="ScaleOne"/> ± <see cref="MaxStretch"/>.</summary>
        public int StepPeriodScale { get; private set; } = ScaleOne;

        /// <summary>The server's clock at local time <paramref name="localMs"/>.</summary>
        public uint ServerNowMs(uint localMs) => unchecked(localMs + (uint)OffsetMs);

        /// <summary>A Ping reply: our <paramref name="sentMs"/> echoed, the server's time and next step (−1 outside a match) when it
        /// answered, our time on arrival and our present step then (<c>RollbackSession.Present</c>).</summary>
        public void OnPong(uint sentMs, uint serverMs, uint receivedMs, int serverStep, int localStep)
        {
            int rtt = unchecked((int)(receivedMs - sentMs));
            if (rtt < 0 || rtt > PlayerPings.MaxRttMs) return;
            _lastReply = receivedMs;
            _rtt[_next] = rtt;
            _offset[_next] = unchecked((int)(serverMs + (uint)(rtt / 2) - receivedMs));
            _next = (_next + 1) % Samples;
            if (_count < Samples) _count++;
            Measure();
            UpdateDelay(receivedMs);
            if (serverStep >= 0) UpdateLead(serverMs, receivedMs, serverStep, localStep);
        }

        private void Measure()
        {
            Array.Copy(_rtt, _sorted, _count);
            Array.Sort(_sorted, 0, _count);
            Rtt = _sorted[_count / 2];
            Jitter = _count >= 3 ? (_sorted[_count - 2] - _sorted[1]) / 2 : 0;
            int best = 0;
            for (int i = 1; i < _count; i++)
                if (_rtt[i] < _rtt[best]) best = i;
            OffsetMs = _offset[best];
            long micros = Rtt * 500L + Jitter * 1000L;
            TargetLead = (int)((micros + StepMicros - 1) / StepMicros);
        }

        private void UpdateDelay(uint nowMs)
        {
            int wanted = Rtt <= DelayRttMs && Jitter <= DelayJitterMs ? 0 : 1;
            if (wanted == InputDelay)
            {
                _delayPending = false;
                return;
            }

            if (!_delayPending)
            {
                _delayPending = true;
                _delayPendingSince = nowMs;
                return;
            }

            if (unchecked((int)(nowMs - _delayPendingSince)) < DelayHoldMs) return;
            InputDelay = wanted;
            _delayPending = false;
        }

        private void UpdateLead(uint serverMs, uint receivedMs, int serverStep, int localStep)
        {
            // The server's step now, in thousandths: its next step when it answered, half a step for the unknown phase within that
            // step, plus the time since it answered (our server clock estimate minus its stamp).
            int sinceMs = unchecked((int)(ServerNowMs(receivedMs) - serverMs));
            long server = serverStep * 1000L + 500 + sinceMs * 1_000_000L / StepMicros;
            long lead = (localStep + (long)InputDelay) * 1000 - server;
            long error = lead - TargetLead * 1000L;
            if (error > int.MaxValue / 2) error = int.MaxValue / 2;
            if (error < int.MinValue / 2) error = int.MinValue / 2;
            _leadError[_leadNext] = (int)error;
            _leadNext = (_leadNext + 1) % LeadSamples;
            if (_leadCount < LeadSamples) _leadCount++;
            long sum = 0;
            for (int i = 0; i < _leadCount; i++) sum += _leadError[i];
            LeadErrorMilli = (int)(sum / _leadCount);

            // Proportional: a whole step of error takes the full 2 % (a step is made up in about 50 steps, 2.5 s).
            int stretch = LeadErrorMilli / 5;
            if (stretch > MaxStretch) stretch = MaxStretch;
            if (stretch < -MaxStretch) stretch = -MaxStretch;
            StepPeriodScale = ScaleOne + stretch;
        }
    }
}
