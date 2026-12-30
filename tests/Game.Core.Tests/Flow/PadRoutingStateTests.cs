namespace Kunio.Game.Core.Tests.Flow;

public sealed class PadRoutingStateTests
{
    private static readonly ClassicPrgRom Rom = new(new byte[ClassicPrgRom.Size]);

    [Theory]
    [InlineData(0x80, 0x0A)]
    [InlineData(0x40, 0x09)]
    [InlineData(0xC0, 0x0A)]
    public void KickoffWritesTheFirstMatchingPadActionEvenWhenTheOwnerIsDifferent(byte press, byte action)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x4D6] = ram[0x569] = ram[0x56B] = 8;
        ram[0x09] = press;
        ram[0x0B] = 0x40;
        var expected = (byte[])ram.Clone();
        expected[0x479 + 1] = action;

        ClassicKickoffInput.Route(ram, Rom);

        Assert.Equal(expected, ram);
    }

    [Theory]
    [InlineData(0x10, 0x0A)]
    [InlineData(0x20, 0x0A)]
    [InlineData(0, 0)]
    public void OnlyTheFirstPadsMenuButtonsCanLaunchTheKick(byte firstPad, byte expectedAction)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x4D6] = ram[0x56A] = 8;
        ram[0x08] = firstPad;
        ram[0x0A] = 0x30;
        ram[0x4B0 + 8] = 0x7F;
        var expected = (byte[])ram.Clone();
        if (expectedAction == 0) expected[0x4B0 + 8] = 0;
        else expected[0x479 + 2] = expectedAction;

        ClassicKickoffInput.Route(ram, Rom);

        Assert.Equal(expected, ram);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(0x7F)]
    [InlineData(0xFF)]
    public void CpuKickoffKeepsTheRawOwnerOffset(byte owner)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x650] = ram[0x651] = 0x80;
        ram[0x4D6] = owner;
        var expected = (byte[])ram.Clone();
        expected[0x67E + owner] = (byte)(owner | 0x12);
        expected[0x479 + owner] = 0x0A;

        ClassicKickoffInput.Route(ram, Rom);

        Assert.Equal(expected, ram);
    }

    [Fact]
    public void PadRouterKeepsTheRawPositiveOffsetAndReReadsGestures()
    {
        var ram = new byte[ClassicMatch.StateSize];
        const int offset = 0x7F;
        ram[0x56B] = offset;
        ram[0x479 + offset] = 0xFF;
        ram[0x07] = 0x02;
        ram[0x0B] = 0x02;
        ram[0x56C + 3] = ram[0x570 + 3] = 0x80;
        ram[0x4B0 + offset] = 0xFF;

        ClassicPadRouter.Route(ram, 3, Rom);

        Assert.Equal(3, ram[0x43]);
        Assert.Equal(2, ram[0x1D]);
        Assert.Equal(2, ram[0x1E]);
        Assert.Equal(0, ram[0x1F]);
        Assert.Equal(0, ram[0x20]);
        Assert.Equal(0, ram[0x4B0 + offset]);
    }
}
