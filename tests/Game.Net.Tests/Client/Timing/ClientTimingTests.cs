using System;
using System.Collections.Generic;
using Kunio.Game.Net.Client.Rollback;
using Kunio.Game.Net.Client.Timing;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Simulation;
using Xunit;

namespace Kunio.Game.Net.Tests.Client.Timing
{
    public sealed class ClientTimingTests
    {
        private const uint ServerOffset = 1_234_567;

        /// <summary>Ping replies with a fixed RTT every 250 ms, from local time <paramref name="from"/>.</summary>
        private static uint Feed(ClientTiming timing, uint from, int count, Func<int, int> rtt)
        {
            uint t = from;
            for (int i = 0; i < count; i++, t += ClientTiming.PingIntervalMs)
            {
                int r = rtt(i);
                timing.OnPong(t, unchecked(t + ServerOffset + (uint)(r / 2)), unchecked(t + (uint)r), -1, 0);
            }

            return t;
        }

        [Fact]
        public void StableLinkGivesDelayZero()
        {
            var timing = new ClientTiming();
            Feed(timing, 1000, 40, i => 40 + i % 3);
            Assert.Equal(41, timing.Rtt);
            Assert.True(timing.Jitter <= 1);
            Assert.Equal(0, timing.InputDelay);
            Assert.Equal(1, timing.TargetLead);                                       // (20.5 + 1) ms < one 49.9 ms step
            Assert.InRange((int)(timing.ServerNowMs(5000) - 5000 - ServerOffset), -1, 1);
        }

        [Fact]
        public void SlowLinkGivesDelayOne()
        {
            var timing = new ClientTiming();
            uint t = Feed(timing, 1000, 8, i => 120);
            Assert.Equal(120, timing.Rtt);
            Assert.Equal(0, timing.InputDelay);                                      // wanted for 1.75 s: not yet
            t = Feed(timing, t, 9, i => 120);
            Assert.Equal(1, timing.InputDelay);
            Assert.Equal(2, timing.TargetLead);                                       // 60 ms > one step

            // Back to a fast link: d returns to 0 once the median has been low for 2 s.
            t = Feed(timing, t, 5, i => 40);
            Assert.Equal(1, timing.InputDelay);
            Feed(timing, t, 12, i => 40);
            Assert.Equal(0, timing.InputDelay);
        }

        [Fact]
        public void HysteresisIgnoresShortSpikes()
        {
            var timing = new ClientTiming();
            // A single late reply every 2 s (well past the 80 ms limit): neither the median nor the trimmed jitter move.
            Feed(timing, 1000, 200, i => i % 8 == 3 ? 400 : 45);
            Assert.Equal(0, timing.InputDelay);
            Assert.True(timing.Jitter <= 15, $"jitter {timing.Jitter}");

            // A burst of slow replies shorter than 2 s: d stays.
            var burst = new ClientTiming();
            uint t = Feed(burst, 1000, 20, i => 45);
            t = Feed(burst, t, 6, i => 150);                                          // 1.5 s
            Feed(burst, t, 40, i => 45);
            Assert.Equal(0, burst.InputDelay);
        }

        [Fact]
        public void ScaleIsBounded()
        {
            var timing = new ClientTiming();
            Feed(timing, 1000, 9, i => 40);
            timing.OnPong(4000, ServerOffset + 4020, 4040, 100, 5000);               // far ahead
            Assert.Equal(ClientTiming.ScaleOne + ClientTiming.MaxStretch, timing.StepPeriodScale);
            for (int i = 0; i < 8; i++) timing.OnPong(4100, ServerOffset + 4120, 4140, 5000, 100);   // far behind
            Assert.Equal(ClientTiming.ScaleOne - ClientTiming.MaxStretch, timing.StepPeriodScale);
        }

        [Fact]
        public void ClockRebasesInsteadOfBursting()
        {
            var clock = new ClientStepClock(1000);
            int steps = 0;
            for (long now = 1000; now <= 1100; now++)
                while (clock.Ready(now)) { clock.Advance(3, ClientTiming.ScaleOne); steps++; }
            Assert.Equal(3, steps);                                                   // at 1000, 1049.9, 1099.8

            // Held for 2 minutes (a break): a handful of steps, not 2400.
            steps = 0;
            while (clock.Ready(121_000)) { clock.Advance(3, ClientTiming.ScaleOne); steps++; }
            Assert.Equal(1, steps);
            Assert.Equal(1, clock.Rebases);
        }

        [Theory]
        [InlineData(30, 5, 0, 3)]                                                    // fast link, starts 3 steps behind the target
        [InlineData(30, 5, 0, -3)]                                                   // fast link, starts 3 steps ahead
        [InlineData(65, 20, 1, 2)]                                                   // slow, jittery link
        public void LeadConverges(int oneWayMs, int jitterMs, int expectedDelay, int startBehind)
        {
            var random = new Random(oneWayMs * 31 + jitterMs);
            var timing = new ClientTiming(expectedDelay);
            const long serverT0 = ServerOffset + 2000;
            var server = new StepClock(serverT0);
            int ServerStepAt(long localMs)
            {
                while (server.Reached(localMs + ServerOffset, ServerCore.GraceFrames)) server.Advance(3);
                return server.Step;
            }

            // The client starts when it believes step 0 is due, off by startBehind steps.
            var clock = new ClientStepClock(2000 + startBehind * 50);
            int present = 0;
            var replies = new List<(long At, uint Sent, uint ServerMs, int ServerStep)>();
            var requests = new List<(long At, uint Sent)>();
            long sumError = 0, windows = 0, worst = 0, windowSum = 0, windowCount = 0, settled = 0, below = 0;
            for (long now = 0; present < 5000; now++)
            {
                if (now % ClientTiming.PingIntervalMs == 0)
                    requests.Add((now + oneWayMs + random.Next(jitterMs + 1), (uint)now));
                for (int i = requests.Count - 1; i >= 0; i--)
                    if (requests[i].At == now)
                    {
                        replies.Add((now + oneWayMs + random.Next(jitterMs + 1), requests[i].Sent, (uint)(now + ServerOffset),
                            ServerStepAt(now)));
                        requests.RemoveAt(i);
                    }

                for (int i = replies.Count - 1; i >= 0; i--)
                    if (replies[i].At <= now)
                    {
                        timing.OnPong(replies[i].Sent, replies[i].ServerMs, (uint)now, replies[i].ServerStep, present);
                        replies.RemoveAt(i);
                    }

                while (clock.Ready(now))
                {
                    present++;
                    clock.Advance(3, timing.StepPeriodScale);
                }

                if (now < 2000) continue;
                // The true lead of the input step over the server's next step, against the target: averaged per second. The
                // control keeps it half a step above the target on average (the server's phase within its step is unknown), so the
                // whole-step lead seldom drops below the target.
                int lead = present + timing.InputDelay - ServerStepAt(now);
                windowSum += (lead - timing.TargetLead) * 1000L - 500;
                if (now >= 12_000)
                {
                    settled++;
                    if (lead < timing.TargetLead) below++;
                }

                windowCount++;
                if (windowCount == 1000)
                {
                    long mean = windowSum / windowCount;
                    if (now >= 12_000)
                    {
                        worst = Math.Max(worst, Math.Abs(mean));
                        sumError += mean;
                        windows++;
                    }

                    windowSum = windowCount = 0;
                }
            }

            Assert.Equal(expectedDelay, timing.InputDelay);
            Assert.True(below * 20 < settled, $"lead below the target {below} of {settled} ms");
            Assert.True(windows > 200, $"{windows} windows");
            Assert.True(worst <= 1000, $"worst per-second lead error {worst} thousandths of a step");
            Assert.True(Math.Abs(sumError / windows) <= 500, $"mean lead error {sumError / windows} thousandths");
            Assert.InRange(timing.StepPeriodScale, ClientTiming.ScaleOne - ClientTiming.MaxStretch,
                ClientTiming.ScaleOne + ClientTiming.MaxStretch);
        }

        [Fact]
        public void DelayChangesKeepOneInputPerStep()
        {
            var session = new RollbackSession(new CountingMatch(), human: 1, delay: 0);
            session.AddLocalInput(1);                                                 // step 0
            session.OnConfirmed(0, Step(1));
            Assert.True(session.TryAdvance());
            session.SetDelay(1);
            session.AddLocalInput(2);                                                 // step 2, and step 1 (skipped) gets the same pad
            Assert.Equal(new byte[] { 2, 2 }, session.OwnInput()!.Pads.ToArray());
            session.OnConfirmed(1, Step(2));
            Assert.True(session.TryAdvance());
            session.SetDelay(0);
            session.AddLocalInput(3);                                                 // step 2 has its input already: dropped
            Assert.Equal(new byte[] { 2 }, session.OwnInput()!.Pads.ToArray());
            session.OnConfirmed(2, Step(2));
            Assert.True(session.TryAdvance());
            session.AddLocalInput(4);                                                 // step 3
            Assert.Equal(new byte[] { 4 }, session.OwnInput()!.Pads.ToArray());
            Assert.Throws<ArgumentOutOfRangeException>(() => session.SetDelay(2));
        }

        private static ConfirmedStep Step(byte pad)
        {
            var pads = new byte[12];
            pads[0] = pad;
            return new ConfirmedStep(pads);
        }

        private sealed class CountingMatch : INetMatch
        {
            private long _state;
            public int Frames => 3;
            public bool Over => false;
            public int Winner => -1;
            public bool HeldBreak => false;
            public bool Changeable => true;
            public string Check(Kunio.Game.Net.Messages.Command command) => "";
            public void Apply(Kunio.Game.Net.Messages.Command command) { }
            public void Step(ReadOnlySpan<byte> inputs) { _state = _state * 31 + inputs[0] + 1; }
            public ulong Hash() => (ulong)_state;
            public byte[] SaveState() => BitConverter.GetBytes(_state);
            public void LoadState(ReadOnlySpan<byte> state) => _state = BitConverter.ToInt64(state.ToArray(), 0);
        }
    }
}
