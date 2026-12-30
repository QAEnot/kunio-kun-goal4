namespace Kunio.Game.Core.Tests;

public sealed class ClassicScreenMotionStateTests
{
    private static readonly ClassicPrgRom Blank = new(new byte[ClassicPrgRom.Size]);

    [Fact]
    public void VictoryResetsAllNineteenSlotsIncludingOverlapsButKeepsLowXVelocity()
    {
        byte[] image = Enumerable.Repeat((byte)0xA5, ClassicMatch.StateSize).ToArray();
        ClassicVictoryMotion.Prepare(image, Blank);

        for (int i = 0; i < 19; i++)
        {
            Assert.Equal(0x7F, image[0x74 + i]);
            Assert.Equal(1, image[0x327 + i]);
            Assert.Equal(0, image[0x360 + i]);
            Assert.Equal(0, image[0x3F6 + i]);
            Assert.Equal(0, image[0x42E + i]);
            Assert.Equal(0xA5, image[0x301 + i]);
        }
        // The extra five Z velocity entries overlap the first gravity column.
        Assert.All(image[0x3E8..0x3F6], b => Assert.Equal(0xA5, b));
        Assert.Equal(0, image[0x43C + 4]);
        Assert.Equal(0xA5, image[0x43C + 5]);
        Assert.Equal(0xA5, image[0x44A]);
        Assert.Equal(0xA5, image[0x4D6]);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void ScoreSceneClearsOnlyTheSelectedPairAndKeepsTheBall(int flag, int side)
    {
        byte[] image = Enumerable.Repeat((byte)0xA5, ClassicMatch.StateSize).ToArray();
        image[0x52A] = (byte)flag;
        ClassicScoreScreenMotion.Prepare(image, Blank);
        for (int i = 0; i < 19; i++) Assert.Equal(0x7F, image[0x74 + i]);
        for (int i = 0; i <= 12; i++)
        {
            bool chosen = i == side || i == side + 2;
            Assert.Equal(chosen ? 0x0C : 0xA5, image[0x459 + i]);
            Assert.Equal(chosen ? 0xFF : 0xA5, image[0x479 + i]);
            Assert.Equal(chosen ? 0 : 0xA5, image[0x3E8 + i]);
            Assert.Equal(chosen ? 0 : 0xA5, image[0x44A + i]);
            Assert.Equal(chosen ? 0 : 0xA5, image[0x373 + i]);
        }
        Assert.Equal(0xA5, image[0x4D6]);
    }
}
