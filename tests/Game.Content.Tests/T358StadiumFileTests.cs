using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Tests;

/// <summary>E22.c: the stadium image file (§3.18) without the ROM: its format. The pictures against the hack: Game.Presentation.Tests
/// T358StadiumTests.</summary>
public sealed class T358StadiumFileTests
{
    private static byte[] File(byte colour, byte value)
    {
        var file = new byte[T358Stadium.Bytes];
        "KT358ST1"u8.CopyTo(file);
        file.AsSpan(T358Stadium.PaletteOffset, T358Stadium.PixelOffset - T358Stadium.PaletteOffset).Fill(colour);
        file.AsSpan(T358Stadium.PixelOffset).Fill(value);
        return file;
    }

    [Fact]
    public void AFileParsesIntoPaletteAndTwoTileTables()
    {
        byte[] file = File(0x2A, 15);
        Assert.All(T358Stadium.Palette(file), c => Assert.Equal(0x2A, c));
        Assert.Equal(64, T358Stadium.Palette(file).Length);
        Assert.Equal(256 * 64, T358Stadium.TilePixelValues(file).Length);
        Assert.Equal(256 * 64, T358Stadium.HudPixelValues(file).Length);
        T358Stadium.Parse(file, "t", T358Stadium.Path);
    }

    [Fact]
    public void AWrongFileIsRejected()
    {
        Assert.Throws<PackValidationException>(() => T358Stadium.Parse(new byte[10], "t", T358Stadium.Path));
        Assert.Throws<PackValidationException>(() => T358Stadium.Parse(File(0x40, 0), "t", T358Stadium.Path));
        Assert.Throws<PackValidationException>(() => T358Stadium.Parse(File(0x0F, 16), "t", T358Stadium.Path));
        byte[] magic = File(0, 0);
        magic[0] = (byte)'X';
        Assert.Throws<PackValidationException>(() => T358Stadium.Parse(magic, "t", T358Stadium.Path));
        Assert.Throws<ArgumentException>(() => T358Stadium.PackFile(new byte[100]));
    }
}
