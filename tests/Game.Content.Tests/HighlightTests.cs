using Kunio.Game.Content.Statistics;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Content.Tests;

public sealed class HighlightTests
{
    private static SeriesHighlights.Picture Picture(int frame) => new(1, 1, [(byte)frame, (byte)(frame >> 8), 42]);

    [Fact]
    public void DiscardOnlyTheUnfinishedGameBeforeReusingItsNumber()
    {
        using var series = new SeriesHighlights();
        series.Add(new(1, 200, false, 3), Picture);
        series.Add(new(2, 100, false, 2), Picture);
        series.Add(new(2, 777, true, 3), Picture);
        series.DiscardGame(2);
        series.DiscardGame(2);
        Assert.Equal(1, series.Count);
        Assert.Equal(Picture(2).Rgb, series.Read(0, 2, []).Rgb);
        series.Add(new(2, 300, false, 2), Picture);
        Assert.Equal(2, series.Count);
        Assert.Equal(300, series[1].Step);
        Assert.Equal(Picture(1).Rgb, series.Read(1, 1, []).Rgb);
    }

    [Fact]
    public void AllGoalsSurviveGameBoundariesAndRandomAccess()
    {
        using var series = new SeriesHighlights();
        Assert.Equal(0, series.Count);
        series.Add(new(1, 50, false, 300), Picture);
        series.Add(new(1, 120, true, 2), i => new(2, 1, [1, 2, 3, 4, 5, (byte)i]));
        Assert.Equal(2, series.Count);
        Assert.Equal(Picture(299).Rgb, series.Read(0, 299, []).Rgb);
        series.Add(new(3, 1, false, 1), Picture);
        Assert.Equal(3, series.Count);
        Assert.True(series[1].Shootout);
        Assert.Equal(3, series[2].Game);
        var p = series.Read(1, 1, []);
        Assert.Equal(2, p.Width);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 1 }, p.Rgb);
        Assert.Equal(Picture(0).Rgb, series.Read(2, 0, p.Rgb).Rgb);
        Assert.Equal(Picture(0).Rgb, series.Read(0, 0, p.Rgb).Rgb);
    }

    [Fact]
    public void HalfSpeedKeepsShortPlaysShortAndEachViewerIndependent()
    {
        using var series = new SeriesHighlights();
        series.Add(new(1, 100, false, GoalReplay.Capacity), Picture);
        series.Add(new(2, 10, true, 30), Picture);
        var first = new HighlightPlayer(series);
        var second = new HighlightPlayer(series);
        first.Advance(9.98);
        Assert.Equal(299, first.Frame);
        first.Paused = true;
        first.Advance(1);
        Assert.Equal(299, first.Frame);
        first.Paused = false;
        first.Advance(0.52);
        Assert.True(first.Goal.Shootout);
        Assert.Equal(15, first.Frame);
        Assert.Equal(0, second.Frame);
        Assert.Equal(0, second.Clip);
        second.Move(1);
        second.Advance(0.5);
        second.Move(-1);
        Assert.Equal(0, second.Frame);
        Assert.Equal(0, second.Clip);
        Assert.False(first.Finished);
        first.Advance(0.5);
        Assert.True(first.Finished);
        Assert.False(second.Finished);
    }

    [Fact]
    public void StorageFailurePreservesEarlierGoalsAndStopsWriting()
    {
        using var series = new SeriesHighlights();
        series.Add(new(1, 100, false, 5), Picture);
        series.Add(new(1, 200, false, 1), _ => throw new IOException("full"));
        series.Add(new(1, 300, true, 1), Picture);
        Assert.Equal(1, series.Count);
        Assert.Equal("full", series.Error);
        Assert.Equal(Picture(4).Rgb, series.Read(0, 4, []).Rgb);
    }
}
