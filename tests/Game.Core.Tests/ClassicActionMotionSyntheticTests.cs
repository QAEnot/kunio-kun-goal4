namespace Kunio.Game.Core.Tests;

public class ClassicActionMotionSyntheticTests
{
    private static ClassicPrgRom Tables(out byte[] bytes)
    {
        bytes = new byte[ClassicPrgRom.Size];
        bytes[ClassicRomAddress.Source(6, 0xAC65).PrgOffset] = 0;
        bytes[ClassicRomAddress.Source(6, 0xAC66).PrgOffset] = 0xB0;
        return new ClassicPrgRom(bytes);
    }

    [Fact]
    public void UninitializedMovementRetainsPendingAction()
    {
        var prg = Tables(out _);
        byte[] ram = new byte[0x800];
        ram[0x479] = 0x20;
        ram[0x459] = 1;
        ClassicActionTransition.ApplyPending(ram, 0, prg);
        Assert.Equal(0x20, ram[0x479]);
        Assert.Equal(1, ram[0x459]);
    }

    [Fact]
    public void EqualPriorityRejectsActionButHigherPriorityStartsNewMovement()
    {
        var prg = Tables(out byte[] bytes);
        bytes[ClassicRomAddress.Source(6, 0xB003).PrgOffset] = 2; // current movement 1
        bytes[ClassicRomAddress.Source(6, 0xB041).PrgOffset] = 2; // pending movement $20
        byte[] ram = new byte[0x800];
        ram[0x459] = 0x81;
        ram[0x479] = 0x20;
        ClassicActionTransition.ApplyPending(ram, 0, prg);
        Assert.Equal(0x81, ram[0x459]);
        Assert.Equal(0xFF, ram[0x479]);
        bytes[ClassicRomAddress.Source(6, 0xB041).PrgOffset] = 3;
        ram[0x479] = 0x20;
        ClassicActionTransition.ApplyPending(ram, 0, prg);
        Assert.Equal(0x20, ram[0x459]); // init flag is cleared, handler must initialize
    }

    [Fact]
    public void VectorCalculationPreservesPerShiftRounding()
    {
        var prg = Tables(out byte[] bytes);
        int offset = ClassicRomAddress.Source(6, 0x9A57).PrgOffset;
        bytes[offset] = 3; // X vector = 3
        bytes[offset + 2] = 0xFF; bytes[offset + 3] = 0xFF; // Y vector = -1
        byte[] ram = new byte[0x800];
        ClassicPlanarMotion.SetProfileVelocity(ram, 0, 3, prg);
        Assert.Equal(0, ram[0x3E8]); Assert.Equal(0, ram[0x3F6]);
        Assert.Equal(0xFE, ram[0x404]); Assert.Equal(0xFF, ram[0x412]);
        Assert.Equal(0, ram[0x1C]);
    }

    [Fact]
    public void FrictionStopsBothSignsAtZeroWithoutChangingVerticalVelocity()
    {
        var prg = Tables(out byte[] bytes);
        bytes[ClassicRomAddress.Source(6, 0x9AFC).PrgOffset] = 0x20;
        byte[] ram = new byte[0x800];
        ram[0x4D7] = 0x80;
        ram[0x3E8] = 0x10;
        ram[0x404] = 0xF0; ram[0x412] = 0xFF;
        ram[0x420] = 0x37;
        ClassicPlanarMotion.ApplyFriction(ram, 0, 0, prg);
        Assert.Equal(0, ram[0x3E8]); Assert.Equal(0, ram[0x3F6]);
        Assert.Equal(0, ram[0x404]); Assert.Equal(0, ram[0x412]);
        Assert.Equal(0x37, ram[0x420]);
    }
}
