namespace Kunio.Game.Core.Tests.Flow;

public sealed class PadGestureStateTests
{
    private const int Pad = 3;
    private static readonly ClassicPrgRom Rom = SyntheticRom();

    private static ClassicPrgRom SyntheticRom()
    {
        var prg = new byte[ClassicPrgRom.Size];
        prg[ClassicRomAddress.Source(7, 0xFBA9).PrgOffset] = 2;
        prg[ClassicRomAddress.Source(7, 0xFBAA).PrgOffset] = 6;
        return new ClassicPrgRom(prg);
    }

    [Theory]
    [InlineData(-1, 1, 2, 0x40)]
    [InlineData(4, 1, 2, 0)]
    [InlineData(4, 3, 4, 0x40)]
    [InlineData(4, 0xFF, 0, 0)]
    public void PendingButtonComparesTheIncrementedByteToTheWindow(int window, byte age, byte next, byte edge)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x04 + Pad] = 0x80;
        ram[0x574 + Pad] = 0x40;
        ram[0x578 + Pad] = age;

        ClassicPadGestures.Update(ram, Pad, Rom, window);

        Assert.Equal(next, ram[0x578 + Pad]);
        Assert.Equal(edge, ram[0x570 + Pad]);
        Assert.Equal(0x40, ram[0x574 + Pad]);
    }

    [Theory]
    [InlineData(0x7F, 0x7F)]
    [InlineData(0xFE, 0x7F)]
    [InlineData(0xFF, 0)]
    public void RepeatAgeWrapsBeforeTheSignCheck(byte age, byte next)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x584 + Pad] = age;
        ClassicPadGestures.Update(ram, Pad, Rom);
        Assert.Equal(next, ram[0x584 + Pad]);
    }

    [Theory]
    [InlineData(5, 8, 0xA9, 5)]
    [InlineData(6, 0, 0xA8, 0)]
    public void ConsumedComboStillChecksTheDirectionWindow(byte age, byte repeat, byte previous, byte next)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x04 + Pad] = 0xCA;
        ram[0x08 + Pad] = 0x0A;
        ram[0x570 + Pad] = ram[0x574 + Pad] = ram[0x578 + Pad] = 0xFF;
        ram[0x580 + Pad] = 0xA9;
        ram[0x584 + Pad] = age;

        ClassicPadGestures.Consume(ram, Pad, Rom);

        Assert.Equal(0xE5, ram[0x56C + Pad]);
        Assert.Equal(0, ram[0x570 + Pad]);
        Assert.Equal(0, ram[0x574 + Pad]);
        Assert.Equal(0, ram[0x578 + Pad]);
        Assert.Equal(8, ram[0x1C]);
        Assert.Equal(repeat, ram[0x57C + Pad]);
        Assert.Equal(previous, ram[0x580 + Pad]);
        Assert.Equal(next, ram[0x584 + Pad]);
    }
}
