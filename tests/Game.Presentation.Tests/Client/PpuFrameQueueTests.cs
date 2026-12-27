using Kunio.Client.Video;

namespace Kunio.Game.Presentation.Tests.Client;

public sealed class PpuFrameQueueTests
{
    private static QueuedFrame Publish(PpuFrameQueue queue, int step, int write, int width = 4, bool field = true)
    {
        var frame = queue.Rent();
        frame.Step = step;
        frame.At = step * 100;
        frame.Width = width;
        frame.Height = 2;
        frame.Content = (0, 0, width, 2);
        frame.Field = field;
        frame.EnsureCapacity(width * 2);
        Array.Fill(frame.Pixels, (byte)step);
        frame.Writes.Add(write);
        queue.Publish(frame);
        return frame;
    }

    [Fact]
    public void DisplayOwnsThePixelsUntilItReturnsThem()
    {
        var queue = new PpuFrameQueue();
        byte[] shown = [];
        var first = Publish(queue, 1, 10);
        byte[] original = first.Pixels;
        Assert.True(queue.ConsumeFrame([]));
        Assert.Same(first, queue.TakeForDisplay(false));
        first.ExchangePixels(ref shown);
        Assert.Same(original, shown);
        queue.Release(first);

        var second = Publish(queue, 2, 20, width: 9);
        Assert.Same(first, second);
        Assert.NotSame(shown, second.Pixels);
        Assert.All(shown, pixel => Assert.Equal((byte)1, pixel));
        var writes = new List<int>();
        Assert.True(queue.ConsumeFrame(writes));
        Assert.Equal(new[] { 20 }, writes);
        Assert.Same(second, queue.TakeForDisplay(false));
        second.ExchangePixels(ref shown);
        Assert.Same(original, second.Pixels);
        Assert.Equal(18, shown.Length);
        queue.Release(second);
        Assert.Same(original, Publish(queue, 3, 30).Pixels);
        Assert.All(shown, pixel => Assert.Equal((byte)2, pixel));
    }

    [Fact]
    public void ReplayAndDirectConsumersKeepIndependentPictures()
    {
        var source = Publish(new(), 7, 42);
        source.Colours[3] = 8;
        source.Art.Add(new(1, 2, 3, 4, 5));
        var replay = new QueuedFrame { Step = 5, At = 123 };
        replay.CopyPicture(source);
        byte[] direct = new byte[7];
        Assert.Throws<ArgumentException>(() => source.CopyPixels(ref direct, false));
        source.CopyPixels(ref direct, true);
        source.Pixels[0] = 99;
        source.Colours[3] = 99;
        source.Art.Clear();
        Assert.Equal(7, direct[0]);
        Assert.Equal(direct, replay.Pixels);
        Assert.NotSame(direct, replay.Pixels);
        Assert.Equal(8, replay.Colours[3]);
        Assert.Single(replay.Art);
        Assert.Empty(replay.Writes);
        Assert.Equal(5, replay.Step);
        Assert.Equal(123, replay.At);
    }

    [Theory]
    [InlineData(4, true, false, 1)]
    [InlineData(8, true, false, 2)]
    [InlineData(4, false, false, 2)]
    [InlineData(4, true, true, 2)]
    public void SpareCallbackOnlyDefersContinuousFieldSteps(int width, bool field, bool recovering, int expected)
    {
        var queue = new PpuFrameQueue();
        Publish(queue, 1, 11);
        Publish(queue, 2, 22, width, field);
        Publish(queue, 3, 33);
        var writes = new List<int>();
        Assert.True(queue.ConsumeFrame(writes));
        Assert.Equal(new[] { 11 }, writes);
        Assert.True(queue.ConsumeFrame(writes));
        Assert.Equal(new[] { 22 }, writes);
        var shown = queue.TakeForDisplay(recovering);
        Assert.NotNull(shown);
        Assert.Equal(expected, shown.Step);
        Assert.Equal(expected * 100, queue.StepStartedAt);
        Assert.Equal(expected, queue.PresentedStep);
        queue.Release(shown);
        if (expected == 1) Assert.Equal(2, queue.TakeForDisplay(false)!.Step);
        Assert.Null(queue.TakeForDisplay(false));
        queue.Drain(writes);
        Assert.Equal(new[] { 22, 33 }, writes);
        Assert.Equal(-1, queue.PresentedStep);
        Assert.Equal(0, queue.WaitingForDisplay);
    }

    [Fact]
    public void TrimmingLongBurstPreservesEveryWriteAndTheFinalPicture()
    {
        var queue = new PpuFrameQueue();
        for (int i = 0; i < 36; i++) Publish(queue, i / 3, i);
        Assert.Equal(0, queue.TrimNetworkBurst(0, []));
        Assert.Equal(32, queue.TrimNetworkBurst(2, []));
        Assert.Equal(4, queue.Count);
        var actual = new List<int>();
        long last = -1;
        while (queue.Take() is { } frame)
        {
            actual.AddRange(frame.Writes);
            last = frame.Step;
            queue.Release(frame);
        }
        Assert.Equal(Enumerable.Range(0, 36), actual);
        Assert.Equal(11, last);
    }
}
