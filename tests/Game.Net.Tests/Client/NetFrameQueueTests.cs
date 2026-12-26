using Kunio.Client.Video;

namespace Kunio.Game.Net.Tests.Client;

public sealed class NetFrameQueueTests
{
    [Theory]
    [InlineData(7, 0, 0)]
    [InlineData(6, 1, 0)]
    [InlineData(7, 1, 4)]
    [InlineData(7, 2, 3)]
    [InlineData(7, 3, 2)]
    [InlineData(7, 4, 1)]
    [InlineData(18, 4, 12)]
    public void BudgetReservesEveryDueTick(int queued, int due, int dropped) =>
        Assert.Equal(dropped, NetFrameQueue.Drops(queued, due));

    [Fact]
    public void FourDueTicksLeaveTwoDifferentStepsForLaterCallbacks()
    {
        long[] steps = [0, 0, 0, 1, 1, 1, 2, 2, 2];
        var keep = new bool[steps.Length];
        NetFrameQueue.Select(steps, -1, 6, keep);
        Assert.Equal([0L, 0L, 0L, 1L, 1L, 2L], steps.Where((_, i) => keep[i]).ToArray());
    }

    [Fact]
    public void AlwaysKeepTheTailEvenWhenTheStepCounterRestarts()
    {
        long[] steps = [98, 99, 100, 101, 0, 1, 2];
        var keep = new bool[steps.Length];
        NetFrameQueue.Select(steps, 2, 3, keep);
        Assert.Equal([0L, 1L, 2L], steps.Where((_, i) => keep[i]).ToArray());
    }

    [Fact]
    public void ProtectUnseenEndpointsBeforeIntermediatePictures()
    {
        long[] steps = [1, 2, 2, 2, 3, 3, 3];
        var keep = new bool[steps.Length];
        NetFrameQueue.Select(steps, 0, 3, keep);
        Assert.Equal([true, false, false, true, false, false, true], keep);
        NetFrameQueue.Select(steps, 1, 3, keep);
        Assert.Equal([false, false, false, true, false, true, true], keep);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    public void PartialHeadDoesNotCrowdDistinctStepsOutOfLaterCallbacks(int fps)
    {
        int frames = 60 / fps;
        for (int count = 7; count <= 18; count++)
        for (int due = 1; due <= 4; due++)
        for (int offset = 0; offset < frames; offset++)
        {
            long[] steps = Enumerable.Range(0, count).Select(i => (long)((i + offset) / frames)).ToArray();
            var keep = new bool[count];
            NetFrameQueue.Select(steps, 0, count - NetFrameQueue.Drops(count, due), keep);
            var retained = steps.Where((_, i) => keep[i]).ToArray();
            Assert.Equal(steps[^1], retained[^1]);
            // Both later callbacks can be distinct if the penultimate step
            // ends after the batch and at least three new steps were queued.
            if (steps[^1] >= 3 && Array.LastIndexOf(steps, steps[^1] - 1) >= due)
                Assert.Equal(steps[^1] - 1, retained[^2]);
        }
    }

    [Theory]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    public void BurstsKeepTheNewestDistinctStepsAndBoundTheTail(int fps)
    {
        int frames = 60 / fps;
        for (int count = 7; count <= 18; count++)
        for (int due = 1; due <= 4; due++)
        {
            long[] steps = Enumerable.Range(0, count).Select(i => (long)(i / frames)).ToArray();
            int slots = count - NetFrameQueue.Drops(count, due);
            var keep = new bool[count];
            NetFrameQueue.Select(steps, -1, slots, keep);
            var retained = steps.Where((_, i) => keep[i]).ToArray();
            Assert.Equal(2, retained.Length - due);
            Assert.True(keep[^1]);
            Assert.Equal(steps.Distinct().TakeLast(slots), retained.Distinct());
            foreach (long step in retained.Distinct())
                Assert.True(keep[Array.LastIndexOf(steps, step)]);
            Assert.True(retained.Distinct().Count() >= steps.TakeLast(3).Distinct().Count());
        }
    }
}
