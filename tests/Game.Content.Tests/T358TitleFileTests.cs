using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Tests;

/// <summary>E18.p: the title image file (§3.16) without the ROM: its format and the committed name table. The picture against the hack:
/// Nes.Oracle.Tests T358TitleTests.</summary>
public sealed class T358TitleFileTests
{
    private static byte[] File(byte colour)
    {
        var file = new byte[T358Title.Bytes];
        "KT358TI1"u8.CopyTo(file);
        file.AsSpan(8).Fill(colour);
        return file;
    }

    [Fact]
    public void AFileOfNesColoursParses()
    {
        byte[] pixels = T358Title.Pixels(File(0x12));
        Assert.Equal(T358Title.Width * T358Title.Height, pixels.Length);
        Assert.All(pixels, p => Assert.Equal(0x12, p));
        T358Title.Parse(File(0x3F), "t", T358Title.Path);
    }

    [Fact]
    public void AWrongFileIsRejected()
    {
        Assert.Throws<PackValidationException>(() => T358Title.Parse(new byte[10], "t", T358Title.Path));
        Assert.Throws<PackValidationException>(() => T358Title.Parse(File(0x40), "t", T358Title.Path));
        byte[] magic = File(0);
        magic[0] = (byte)'X';
        Assert.Throws<PackValidationException>(() => T358Title.Parse(magic, "t", T358Title.Path));
        Assert.Throws<ArgumentException>(() => T358Title.PackFile(new byte[100]));
    }

    [Fact]
    public void TheNameTableHoldsTheLogoCreditsAndPressStart()
    {
        byte[] cells = T358Title.NameTable();
        Assert.Equal(30 * 32, cells.Length);
        Assert.Equal(Enumerable.Range(0x80, 16).Select(t => (byte)t), cells.AsSpan(10 * 32 + 3, 16).ToArray());   // the credits
        Assert.Equal(0xE1, cells[T358Title.PressStartRow * 32 + T358Title.PressStartFirstColumn]);
        Assert.Equal(0xED, cells[T358Title.PressStartRow * 32 + T358Title.PressStartLastColumn]);
        Assert.Equal(3, cells[0]);                                              // the black band
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(7, true)]
    [InlineData(8, false)]
    [InlineData(19, false)]
    [InlineData(20, true)]
    [InlineData(31, true)]
    [InlineData(32, false)]
    public void PressStartBlinks12FramesOn12Off(long frame, bool shown) => Assert.Equal(shown, T358Title.PressStartShown(frame));
}
