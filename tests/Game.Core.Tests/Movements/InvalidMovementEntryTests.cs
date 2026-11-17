namespace Kunio.Game.Core.Tests;

public class InvalidMovementEntryTests
{
    [Theory]
    [InlineData((ushort)0xBD60, 0x5D)]
    [InlineData((ushort)0x0459, 0x5E)]
    [InlineData((ushort)0x0630, 0x5F)]
    public void PlayerEntriesPastTheTableAreReportedAsInvalid(ushort handler, int movement)
    {
        Assert.True(ClassicPlayerMovementTable.TryGet(handler, movement, out var run));
        var ram = new byte[0x800];
        ram[0x459] = (byte)movement;
        var e = Assert.Throws<NotSupportedException>(() => run!(ram, 0, null!));
        Assert.Contains("invalid table entry", e.Message);
    }

    [Fact]
    public void BallEntryPastTheTableIsReportedAsInvalid()
    {
        Assert.True(ClassicBallMovementTable.TryGet(0xBD60, 0x19, out var run));
        var ram = new byte[0x800];
        ram[0x465] = 0x19;
        var e = Assert.Throws<NotSupportedException>(() => run!(ram, 12, null!));
        Assert.Contains("invalid table entry", e.Message);
    }
}
