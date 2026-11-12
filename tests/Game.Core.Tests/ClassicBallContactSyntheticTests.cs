namespace Kunio.Game.Core.Tests;

/// <summary>No-ROM checks with invented fixtures for ball release and the in-RAM RNG call.</summary>
public class ClassicBallContactSyntheticTests
{
    [Theory]
    [InlineData(0xFF, 0x00, 1)] // ball below ground -> request 1
    [InlineData(0x00, 0x00, 7)] // on the ground -> request 7 (roll)
    [InlineData(0x00, 0x05, 6)] // in the air -> request 6 with gravity $0080
    public void ReleaseChoosesRequestByHeight(byte zHigh, byte zLow, byte request)
    {
        byte[] ram = new byte[0x800];
        ram[0x3A5] = zHigh; ram[0x392] = zLow;
        ram[0x410] = 0x34; ram[0x41E] = 0x12; ram[0x448] = 0x11; ram[0x456] = 0x22;
        ClassicBallCarry.Release(ram);
        Assert.Equal(request, ram[0x485]);
        Assert.Equal(0, ram[0x410] | ram[0x41E]);
        if (request == 6) { Assert.Equal(0x80, ram[0x448]); Assert.Equal(0, ram[0x456]); }
        else { Assert.Equal(0x11, ram[0x448]); Assert.Equal(0x22, ram[0x456]); }
    }

    [Fact]
    public void InRamRandomCallMatchesPureStepAndScratch()
    {
        byte[] ram = new byte[0x800];
        ram[0x45] = 0x5A; ram[0x46] = 0xC3;
        ushort expected = NesRandom.Advance(0xC35A);
        byte a = NesRandom.Next(ram);
        Assert.Equal((byte)expected, a);
        Assert.Equal(expected, (ushort)(ram[0x45] | ram[0x46] << 8));
        Assert.Equal(0x5A & 2, ram[0x0C]);
    }
}
