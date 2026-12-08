using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Tests;

/// <summary>E18.q: the intro image file (§3.17) without the ROM: its format and the timeline. The pictures, colours and timeline against
/// the hack: Nes.Oracle.Tests T358IntroTests.</summary>
public sealed class T358IntroFileTests
{
    private static byte[] File(byte index)
    {
        var file = new byte[T358Intro.Bytes];
        "KT358IN1"u8.CopyTo(file);
        int picture = T358Intro.Pixels + 64;
        file.AsSpan(8, T358Intro.Pixels).Fill(index);
        file.AsSpan(8 + picture, T358Intro.Pixels).Fill(index);
        file[8 + T358Intro.Pixels] = 0x55;                                      // the logo's first attribute: row 1 everywhere in it
        int sets = 8 + 2 * picture;
        file[sets + (T358Intro.White * T358Intro.Positions + 16 + index) * 3] = 200;
        return file;
    }

    [Fact]
    public void AFileParsesAndGivesPositionsAndColours()
    {
        T358Intro.Image image = T358Intro.Read(File(5));
        Assert.Equal(5, image.Index(false, 0, 0));
        var attributes = new byte[64];
        T358Intro.Attributes(image, 100, attributes);
        Assert.Equal(0x55, attributes[0]);
        Assert.Equal(16 + 5, T358Intro.Position(image, false, attributes, 3, 3));
        Assert.Equal(5, T358Intro.Position(image, false, attributes, 40, 3));   // attribute 1: row 0
        Assert.Equal(200, image.Rgb(T358Intro.White, 21, 0));
        Assert.Equal(0, T358Intro.Position(T358Intro.Read(File(0)), false, attributes, 3, 3));   // index 0: entry 0 whatever the row
        T358Intro.Parse(File(15), "t", T358Intro.Path);
    }

    [Fact]
    public void AWrongFileIsRejected()
    {
        Assert.Throws<PackValidationException>(() => T358Intro.Parse(new byte[10], "t", T358Intro.Path));
        Assert.Throws<PackValidationException>(() => T358Intro.Parse(File(16), "t", T358Intro.Path));
        byte[] magic = File(0);
        magic[0] = (byte)'X';
        Assert.Throws<PackValidationException>(() => T358Intro.Parse(magic, "t", T358Intro.Path));
        Assert.Throws<ArgumentException>(() => T358Intro.PackFile(new byte[100]));
    }

    [Theory]
    [InlineData(0, T358Intro.Flash, 0)]
    [InlineData(5, T358Intro.Flash, 1)]
    [InlineData(17, T358Intro.Flash, 13)]
    [InlineData(18, T358Intro.Flash + 1, 15)]
    [InlineData(21, T358Intro.Flash + 4, T358Intro.Full)]
    [InlineData(30, T358Intro.Flash, T358Intro.Full)]
    [InlineData(43, T358Intro.White, T358Intro.Full)]
    [InlineData(142, T358Intro.White, 16)]
    [InlineData(157, T358Intro.White, 1)]
    [InlineData(170, T358Intro.White, 0)]
    [InlineData(184, T358Intro.Story, 0)]
    [InlineData(185, T358Intro.Story, 1)]
    [InlineData(200, T358Intro.Story, T358Intro.Full)]
    [InlineData(1625, T358Intro.Story, 7)]
    public void TheColoursFollowTheHacksTimeline(long t, int set, int level) => Assert.Equal((set, level), T358Intro.Colours(t));

    [Fact]
    public void FadesAndFigures()
    {
        Assert.Equal(0xFC, T358Intro.Dim(0xFC, T358Intro.Full));
        Assert.Equal(0x0F, T358Intro.Dim(0xFC, 1));
        Assert.Equal(0xF0, T358Intro.Dim(0xFC, 16));
        Assert.Equal(0, T358Intro.TitleDim(0xFC, 0));
        Assert.Equal(0x1F, T358Intro.TitleDim(0xFC, 9));
        Assert.Equal(0xFC, T358Intro.TitleDim(0xFC, T358Intro.TitleFadeFrames));
        Assert.Equal(16, T358Intro.OutLevel(1));
        Assert.Equal(0, T358Intro.OutLevel(17));
        Assert.Equal(-1, T358Intro.BoyFrame(0));
        Assert.Equal(7, T358Intro.BoyFrame(100));
        Assert.Equal(-1, T358Intro.MonkFrame(180));
        Assert.Equal(3, T358Intro.MonkFrame(181 + 50));
        Assert.Equal(2, T358Intro.MonkFrame(T358Intro.StoryEnd - 1));
    }
}
