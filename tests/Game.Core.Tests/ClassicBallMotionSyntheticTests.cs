namespace Kunio.Game.Core.Tests;

public class ClassicBallMotionSyntheticTests
{
    [Fact]
    public void PlanarScalingRetainsFractionAndSignedOverflowBehavior()
    {
        byte[] ram = new byte[0x800];
        ram[0x2C] = 3;
        ram[0x2E] = 0x80; // +0.5 vector component
        ram[0x30] = 0x80; ram[0x31] = 0xFF; // -0.5
        ClassicBallMotion.ScalePlanarVelocity(ram, 12);
        Assert.Equal(1, ram[0x3F4]); Assert.Equal(0, ram[0x402]);
        Assert.Equal(0xFE, ram[0x410]); Assert.Equal(0xFF, ram[0x41E]);
        Assert.Equal(0x80, ram[0x1F]); Assert.Equal(0x80, ram[0x20]);
    }

    [Fact]
    public void PassProfileUsesWrappedLowByteDistanceSum()
    {
        byte[] bytes = new byte[ClassicPrgRom.Size];
        bytes[ClassicRomAddress.Source(6, 0xA4C6).PrgOffset] = 0x34;
        bytes[ClassicRomAddress.Source(6, 0xA4C7).PrgOffset] = 0x12;
        byte[] ram = new byte[0x800];
        ram[0x38] = 0xF0; ram[0x39] = 0x0F; // >>4 gives $FF
        ram[0x3A] = 0x10; // >>4 gives $01; byte sum wraps to zero
        ram[0x492] = 0x80; // disable flat-pass override
        ClassicBallMotion.SelectPassProfile(ram, 12, new ClassicPrgRom(bytes));
        Assert.Equal(0, ram[0x2B]); Assert.Equal(0x34, ram[0x2C]); Assert.Equal(0x12, ram[0x2D]);
    }

    [Fact]
    public void DividerRetainsOriginalLeadingBitExitAndZeroDivisorScratchContract()
    {
        byte[] ram = new byte[0x800];
        ram[0x1C] = 1; ram[0x2C] = 1;
        ClassicUnsignedMath.Divide24By16(ram);
        Assert.Equal(0, ram[0x1C]); // literal F4E5 exit on last leading shift
        ram[0x1C] = ram[0x1D] = ram[0x1E] = 0xFF;
        ram[0x2C] = 0; ram[0x2B] = 0xAA; ram[0x22] = 0xBB;
        ClassicUnsignedMath.Divide24By16(ram);
        Assert.Equal(new byte[6], ram.AsSpan(0x1C, 6).ToArray());
        Assert.Equal(0xAA, ram[0x2B]); Assert.Equal(0xBB, ram[0x22]);
    }
}
