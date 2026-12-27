using Kunio.Client.Debug;

namespace Kunio.Game.Presentation.Tests.Client;

public sealed class PhaseTimingTests
{
    [Fact]
    public void EmptyWindowHasNoPercentiles()
    {
        var phase = new PhaseTiming();
        Assert.Equal("n/a", phase.Percentile(99));
        Assert.Contains("count=0 meanUs=0.0", phase.Summary("empty"));
    }

    [Fact]
    public void QuantilesUseNearestRankAndDoNotClipTheMaximum()
    {
        var phase = new PhaseTiming();
        phase.Record(50001, 9);
        for (int i = 0; i < 95; i++) phase.Record(13, 1);
        for (int i = 0; i < 4; i++) phase.Record(110, 0);
        Assert.Equal("20", phase.Percentile(95));
        Assert.Equal("110", phase.Percentile(99));
        Assert.Equal(">40950", phase.Percentile(100));
        Assert.Equal(50001, phase.MaxUs);
        Assert.Equal(51676, phase.TotalUs);
        Assert.Equal(104, phase.AllocatedBytes);
        Assert.Equal(100, phase.Count);
    }

    [Fact]
    public void IndependentWindowsDoNotMixAllocations()
    {
        var outer = new PhaseTiming();
        var inner = new PhaseTiming();
        outer.Start();
        inner.Start();
        GC.KeepAlive(new byte[512]);
        inner.Stop();
        GC.KeepAlive(new byte[1024]);
        outer.Stop();
        Assert.True(inner.AllocatedBytes >= 512);
        Assert.True(outer.AllocatedBytes >= inner.AllocatedBytes + 1024);
    }
}
