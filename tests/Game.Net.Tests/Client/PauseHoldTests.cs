using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Tests.Client;

public sealed class PauseHoldTests
{
    [Fact]
    public void OneCommandAtTenSecondsEvenWithRepeatedFrames()
    {
        var hold = new PauseHold();
        Command? Tick(long now, byte pad = 32) => hold.Update(now, 7, 9, true, false, pad);
        Assert.Null(Tick(140));
        for (int i = 0; i < 50; i++) Assert.Null(Tick(140));
        Assert.Equal(10, hold.RemainingSeconds);
        Assert.Null(Tick(10139));
        Assert.Equal(1, hold.RemainingSeconds);
        Assert.Equal(0, hold.Filter(32));
        var request = Tick(10140);
        Assert.NotNull(request);
        Assert.Equal(CommandId.SetController, request.Id);
        Assert.Equal(new byte[] { 1, 4, 0 }, request.Args.ToArray());
        Assert.Null(Tick(25140));
        Assert.Null(hold.Update(26140, 7, -1, false, false, 32));
        Assert.Equal(0, hold.Filter(32));
        Assert.Null(Tick(27000, 0));
        Assert.Equal(1, hold.Filter(1));
        Assert.Null(Tick(28000));
        Assert.NotNull(Tick(38000));
    }

    [Fact]
    public void FocusExitBetweenSamplesCannotCompleteAnOldHold()
    {
        var hold = new PauseHold();
        Assert.Null(hold.Update(30, 2, 1, true, false, 32));
        hold.Interrupt();
        Assert.False(hold.Capturing);
        Assert.Null(hold.Update(30000, 2, 1, true, false, 32));
        Assert.Equal(10, hold.RemainingSeconds);
        Assert.Null(hold.Update(40000, 2, 1, true, true, 32));
        Assert.False(hold.Available);
        Assert.Null(hold.Update(50000, 2, 1, true, false, 32));
    }

    [Theory]
    [InlineData(0, 3, true, false, 32)]
    [InlineData(1, -1, true, false, 32)]
    [InlineData(1, 3, true, true, 32)]
    [InlineData(1, 3, false, false, 32)]
    [InlineData(1, 3, true, false, 0)]
    [InlineData(1, 3, true, false, 33)]
    [InlineData(2, 3, true, false, 32)]
    [InlineData(1, 5, true, false, 32)]
    public void InterruptionsAndChangedOwnershipRestartTheTimer(int human, int obj, bool pause, bool blocked, byte held)
    {
        var hold = new PauseHold();
        Assert.Null(hold.Update(0, 1, 3, true, false, 32));
        Assert.Null(hold.Update(9999, human, obj, pause, blocked, held));
        if (!pause) Assert.Equal(32, hold.Filter(32));
        Assert.Null(hold.Update(10000, 1, 3, true, false, 32));
        Assert.Null(hold.Update(19999, 1, 3, true, false, 32));
        Assert.NotNull(hold.Update(20000, 1, 3, true, false, 32));
    }
}
