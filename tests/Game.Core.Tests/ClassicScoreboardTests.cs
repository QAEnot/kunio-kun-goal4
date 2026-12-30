using Kunio.Game.Core.Flow;

namespace Kunio.Game.Core.Tests;

public sealed class ClassicScoreboardTests
{
    [Fact]
    public void ClockSetupPreservesStoppageAndScore()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x52E] = 0x19;
        ram[0x52F] = 0x21;
        ram[0x559] = 2;
        ram[0x5C2] = 11;
        var board = new ClassicScoreboard(ram);
        for (int seconds = 1; seconds <= 600; seconds++)
        {
            MatchStarter.SetClock(ram, seconds);
            Assert.Equal(seconds, board.Regulation.Seconds);
            Assert.Equal(0, board.Regulation.Fraction);
            Assert.Equal(11, board.Stoppage.Fraction);
            Assert.False(board.ShowLoss);
        }
        Assert.Equal(19, board.Goals(0));
        Assert.Equal(21, board.Goals(1));
        Assert.Equal(3, board.Half);
        Assert.False(board.Tied);
        ram[0x52E] = 0x21;
        Assert.True(board.Tied);
    }

    [Fact]
    public void DisplayIncludesFractionOnlyLossAndExcludesShootouts()
    {
        var ram = new byte[ClassicMatch.StateSize];
        var board = new ClassicScoreboard(ram);
        Assert.False(board.ShowLoss);
        ram[0x5C2] = 1;
        Assert.True(board.Stoppage.Expired);
        Assert.True(board.ShowLoss);
        ram[0x5C2] = 0;
        ram[0x5C5] = 1;
        Assert.Equal(60, board.Stoppage.Seconds);
        Assert.True(board.ShowLoss);
        ram[0x57] = 0x20;
        Assert.False(board.ShowLoss);
    }
}
