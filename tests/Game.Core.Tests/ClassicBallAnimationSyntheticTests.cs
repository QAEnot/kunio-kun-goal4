namespace Kunio.Game.Core.Tests;

public class ClassicBallAnimationSyntheticTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BallRequestGateAndSoundCommandAdvanceWithoutResettingFrameTimer(bool hasBallFlag)
    {
        // Entirely invented lookup/animation bytes, not extracted ROM data.
        byte[] bytes = new byte[ClassicPrgRom.Size];
        void Put(int address, byte value) => bytes[ClassicRomAddress.Source(6, (ushort)address).PrgOffset] = value;
        Put(0xA5C2, 0); Put(0xA5C3, 0xB0);
        Put(0xB012, 0); Put(0xB013, 0xB1); // movement 09 -> $B100
        Put(0xB100, 0xF0); Put(0xB101, 6); // gated ball request
        Put(0xB102, 0xF1); Put(0xB103, 0x20); // suppressed sound
        Put(0xB104, 4); Put(0xB105, 0x33); // timed frame
        Put(0xB106, 0xFF); Put(0x8BDE, 1); // end movement 09 -> 01
        var prg = new ClassicPrgRom(bytes);
        byte[] ram = new byte[0x800];
        ram[0x459] = 0x89; ram[0x486] = hasBallFlag ? (byte)0x40 : (byte)0;
        ram[0x485] = 0xFF; ram[0x58B] = 0x40; ram[0x87] = 2;
        ClassicPlayerAnimation.AdvanceBallAction(ram, 0, prg);
        Assert.Equal(hasBallFlag ? 6 : 0xFF, ram[0x485]);
        Assert.Equal(2, ram[0x94]); Assert.Equal(3, ram[0x87]); Assert.Equal(0x33, ram[0x74]);
        ClassicPlayerAnimation.AdvanceBallAction(ram, 0, prg);
        Assert.Equal(2, ram[0x94]); Assert.Equal(4, ram[0x87]); // equality keeps frame
        ClassicPlayerAnimation.AdvanceBallAction(ram, 0, prg);
        Assert.Equal(1, ram[0x459]); Assert.Equal(0, ram[0x87]); Assert.Equal(0, ram[0x94]);
        Assert.Equal(0x33, ram[0x74]);
    }
}
