namespace Kunio.Game.Core.Tests;

public class ClassicMotionIntegratorTests
{
    [Fact]
    public void GravityChangesVelocityAfterPositionWasIntegrated()
    {
        byte[] ram = new byte[0x800];
        ram[0x42E] = 1; // +1 world unit per call
        ram[0x43C] = 0x80; // 0.5 gravity
        ClassicMotionIntegrator.Integrate(ram, 0);
        Assert.Equal(1, ram[0x386]);
        Assert.Equal(0x80, ram[0x420]);
        Assert.Equal(0, ram[0x42E]);
    }

    [Fact]
    public void ExpiringBallTimerSaturatesAndStillSkipsGravity()
    {
        byte[] ram = new byte[0x800];
        ram[0x4BD + 12] = 1;
        ram[0x50D] = 0x80;
        ram[0x43C + 12] = 0x80;
        ClassicMotionIntegrator.Integrate(ram, 12);
        Assert.Equal(0, ram[0x4BD + 12]);
        Assert.Equal(0, ram[0x420 + 12]);
        Assert.Equal(0, ram[0x42E + 12]);
        ClassicMotionIntegrator.Integrate(ram, 12);
        Assert.Equal(0x80, ram[0x420 + 12]);
        Assert.Equal(0xFF, ram[0x42E + 12]);
    }

    [Fact]
    public void BallWindDoublingMutatesSharedWordsBeforeLaterPlayerCall()
    {
        byte[] ram = new byte[0x800];
        ram[0x5FC] = 1;
        ram[0x50D] = 0x80;
        ram[0x600] = 0x80;
        ram[0x486] = 0x80;
        ClassicMotionIntegrator.Integrate(ram, 12);
        ClassicMotionIntegrator.Integrate(ram, 0);
        Assert.Equal(1, ram[0x5FF]);
        Assert.Equal(0, ram[0x600]);
        Assert.Equal(1, ram[0x3F6 + 12]);
        Assert.Equal(1, ram[0x3F6]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void ScreenGateSkipsYButStillIntegratesXAndZ(byte screen)
    {
        byte[] ram = new byte[0x800];
        ram[0x58] = screen;
        ram[0x3F6] = ram[0x412] = ram[0x42E] = 1;
        ClassicMotionIntegrator.Integrate(ram, 0);
        Assert.Equal(1, ram[0x314]);
        Assert.Equal(0, ram[0x34D]);
        Assert.Equal(1, ram[0x386]);
    }
}
