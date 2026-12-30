using Kunio.Client.Video;
using Kunio.Client.Loop;

namespace Kunio.Game.Net.Tests.Client;

public sealed class NetworkDisplayTests
{
    private static QueuedFrame Publish(PpuFrameQueue queue, int step, int tick)
    {
        var frame = queue.Rent();
        frame.Step = step;
        frame.At = step * 1000;
        frame.Field = true;
        frame.Width = frame.Height = 1;
        frame.EnsureCapacity(1);
        frame.Pixels[0] = (byte)tick;
        frame.Writes.Add(tick);
        queue.Publish(frame);
        return frame;
    }

    private static int Tick(PpuFrameQueue queue, int due, List<int[]> output)
    {
        var writes = new List<int>();
        int dropped = queue.TrimNetworkBurst(due, writes);
        for (int i = 0; i < due; i++)
        {
            Assert.True(queue.ConsumeFrame(writes));
            output.Add(writes.ToArray());
        }
        var shown = Assert.IsType<QueuedFrame>(queue.TakeForDisplay(dropped != 0));
        Assert.False(queue.Previewing);
        int pixel = shown.Pixels[0];
        queue.Release(shown);
        return pixel;
    }

    [Theory]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    public void IdleDisplayAddsOneEndpointWithoutChangingAnyDueTick(int fps)
    {
        int perStep = 60 / fps;
        int count = Math.Max(7, 4 * perStep);
        for (int due = 1; due <= 4; due++)
        {
            var original = new PpuFrameQueue();
            var staged = new PpuFrameQueue();
            for (int i = 0; i < count; i++)
            {
                Publish(original, i / perStep, i);
                Publish(staged, i / perStep, i);
            }
            Assert.Null(staged.TakeForDisplay(false));
            var extra = Assert.IsType<QueuedFrame>(staged.BorrowNetworkEndpoint(1, 1));
            Assert.Equal(count - 3 * perStep - 1, extra.Pixels[0]);
            Assert.Equal(extra.Step, staged.PresentedStep);
            Assert.Equal(extra.At, staged.StepStartedAt);
            Assert.True(staged.Previewing);
            Assert.Null(staged.BorrowNetworkEndpoint(1, 1));
            Assert.Equal(count, staged.Count);

            var expected = new List<int[]>();
            var actual = new List<int[]>();
            long step = extra.Step;
            foreach (int ticks in new[] { due, 1, 1 })
            {
                Assert.Equal(Tick(original, ticks, expected), Tick(staged, ticks, actual));
                Assert.Equal(++step, staged.PresentedStep);
                Assert.Equal(original.Count, staged.Count);
                Assert.InRange(staged.Count, 0, 2);
            }
            Assert.Equal(0, staged.Count + staged.WaitingForDisplay);
            Assert.Equal(Enumerable.Range(0, count), actual.SelectMany(batch => batch));
            Assert.Equal(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++) Assert.Equal(expected[i], actual[i]);
        }
    }

    [Fact]
    public void ClockChecksTheRemainingIntervalWithoutAdvancing()
    {
        var clock = new NesClock();
        Assert.False(clock.FitsBeforeNextFrame(0));
        Assert.True(clock.FitsBeforeNextFrame(16_639));
        Assert.False(clock.FitsBeforeNextFrame(16_640));
        Assert.Equal(0, clock.Advance(6_944));
        Assert.Equal(0, clock.Advance(6_944));
        Assert.Equal(1, clock.Advance(6_944));
        Assert.True(clock.FitsBeforeNextFrame(6_944));
        Assert.False(clock.FitsBeforeNextFrame(12_448));
        Assert.Equal(0, clock.Advance(6_944));
        Assert.False(clock.FitsBeforeNextFrame(6_944));
        Assert.Equal(1, clock.Advance(6_944));
        Assert.Equal(0, clock.Dropped);
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(20, false)]
    [InlineData(30, true)]
    [InlineData(30, false)]
    public void SingleTickArrivalCanUseOnlyOneFollowingCallback(int fps, bool spareArrives)
    {
        int perStep = 60 / fps;
        var queue = new PpuFrameQueue();
        var baseline = new PpuFrameQueue();
        var writes = new List<int>();
        var expected = new List<int[]>();
        var actual = new List<int[]>();
        for (int i = 0; i < 4 * perStep; i++)
        {
            Publish(queue, i / perStep, i).At = 9000;
            Publish(baseline, i / perStep, i).At = 9000;
        }
        int normal = Tick(baseline, 1, expected);
        Assert.Equal(4 * perStep - 3, queue.TrimNetworkBurst(1, writes, (1, 1)));
        Assert.True(queue.ConsumeFrame(writes));
        actual.Add(writes.ToArray());
        var extra = Assert.IsType<QueuedFrame>(queue.TakeForDisplay(true));
        Assert.True(queue.Previewing);
        Assert.Equal(perStep - 1, extra.Pixels[0]);
        Assert.Empty(extra.Writes);
        queue.Release(extra);
        Assert.Equal(2, queue.Count);
        Assert.Equal(1, queue.WaitingForDisplay);
        if (spareArrives)
        {
            var deferred = Assert.IsType<QueuedFrame>(queue.TakeForDisplay(false));
            Assert.Equal(normal, deferred.Pixels[0]);
            Assert.False(queue.Previewing);
            queue.Release(deferred);
            Assert.Null(queue.TakeForDisplay(false));
        }
        for (int i = 0; i < 2; i++)
        {
            Assert.Equal(Tick(baseline, 1, expected), Tick(queue, 1, actual));
            Assert.Equal(0, queue.WaitingForDisplay);
        }
        Assert.Equal(0, queue.Count);
        Assert.Equal(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++) Assert.Equal(expected[i], actual[i]);
    }

    [Fact]
    public void SteadyFastDisplayRecoversAStepWithoutMovingTheLastTwoUploads()
    {
        static (long Step, long Age)[] Replay(bool preview)
        {
            const int interval = 6_944;
            var clock = new NesClock();
            var queue = new PpuFrameQueue();
            var seen = new List<(long, long)>();
            var writes = new List<int>();
            bool idle = false;
            for (int callback = 1; callback <= 8; callback++)
            {
                if (callback == 3)
                    for (int i = 0; i < 12; i++) Publish(queue, i / 3, i).At = callback * interval;
                int due = clock.Advance(interval);
                bool spare = preview && due == 1 && idle && clock.FitsBeforeNextFrame(interval);
                idle = due == 0;
                int dropped = queue.TrimNetworkBurst(due, writes, spare ? (1, 1) : null);
                for (int i = 0; i < due; i++) Assert.True(queue.ConsumeFrame(writes));
                var shown = queue.TakeForDisplay(dropped != 0);
                if (shown == null) continue;
                seen.Add((shown.Step, callback * interval - shown.At));
                queue.Release(shown);
            }
            Assert.Equal(0, queue.Count + queue.WaitingForDisplay);
            return seen.ToArray();
        }

        Assert.Equal([(1L, 0L), (2L, 13_888L), (3L, 34_720L)], Replay(false));
        Assert.Equal([(0L, 0L), (1L, 6_944L), (2L, 13_888L), (3L, 34_720L)], Replay(true));
    }

    [Fact]
    public void NeverPostponeAFreshBatchForAnOlderOne()
    {
        var queue = new PpuFrameQueue();
        for (int i = 0; i < 8; i++) Publish(queue, i / 2, i);
        var writes = new List<int>();
        Assert.Equal(5, queue.TrimNetworkBurst(1, writes, (1, 1)));
        Assert.True(queue.ConsumeFrame(writes));
        var shown = Assert.IsType<QueuedFrame>(queue.TakeForDisplay(true));
        Assert.Equal(1, shown.Step);
        Assert.False(queue.Previewing);
        Assert.Equal(0, queue.WaitingForDisplay);
        queue.Release(shown);
    }

    [Fact]
    public void RejectsSmallQueuesAlreadySeenPicturesTransitionsAndDiscontinuities()
    {
        var queue = new PpuFrameQueue();
        for (int i = 0; i < 6; i++) Publish(queue, i, i);
        Assert.Null(queue.BorrowNetworkEndpoint(1, 1));
        var last = Publish(queue, 6, 6);
        last.Field = false;
        Assert.Null(queue.BorrowNetworkEndpoint(1, 1));
        last.Field = true;
        last.Width = 2;
        Assert.Null(queue.BorrowNetworkEndpoint(1, 1));
        last.Width = 1;
        last.Step = 0;
        Assert.Null(queue.BorrowNetworkEndpoint(1, 1));
        last.Step = 7;
        Assert.Null(queue.BorrowNetworkEndpoint(1, 1));
        last.Step = 6;
        Assert.NotNull(queue.BorrowNetworkEndpoint(1, 1));
        queue.Drain(null);
        Assert.False(queue.Previewing);
        Assert.Equal(-1, queue.PresentedStep);

        Publish(queue, 2, 0);
        Tick(queue, 1, []);
        for (int i = 1; i < 8; i++) Publish(queue, 2 + i / 2, i);
        Assert.Null(queue.BorrowNetworkEndpoint(1, 1));
    }
}
