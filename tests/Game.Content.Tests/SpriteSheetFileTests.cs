using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Tests;

/// <summary>E16.b: indexed PNG sprite sheets (docs/CONTENT_PACKS.md §3.15).</summary>
public sealed class SpriteSheetFileTests
{
    private static byte[] Palette(int entries)
    {
        var p = new byte[entries * 3];
        for (int i = 0; i < p.Length; i++) p[i] = (byte)(i * 11 + 1);
        return p;
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(4, 2)]
    [InlineData(4, 3)]
    [InlineData(4, 4)]
    [InlineData(8, 4)]
    [InlineData(8, 0)]
    public void DecodesEveryDepthAndFilter(int depth, int filter)
    {
        const int w = 21, h = 7;
        var pixels = new byte[w * h];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = (byte)((i * 7 + i / w) % (1 << depth));
        IndexedPng png = IndexedPng.Decode(IndexedPng.Encode(w, h, pixels, Palette(1 << depth), depth, filter));
        Assert.Equal((w, h), (png.Width, png.Height));
        Assert.Equal(pixels, png.Pixels);
        Assert.Equal(Palette(1 << depth), png.Palette);
    }

    [Fact]
    public void CellsReplaceConsecutiveTilesAndTheOwnColoursArePlteNineToFifteen()
    {
        // 16 × 8 px = 2 cells; cell 0 index = x, cell 1 index = 15 - y.
        var pixels = new byte[16 * 8];
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 16; x++) pixels[y * 16 + x] = (byte)(x < 8 ? x : 15 - y);
        SpriteSheet sheet = SpriteSheet.Parse(IndexedPng.Encode(16, 8, pixels, Palette(16), 4), 0x200, "t", "graphics/a.png");
        Assert.Equal((0x200, 2), (sheet.FirstTile, sheet.TileCount));
        Assert.Equal(7, sheet.Pixels[3 * 8 + 7]);
        Assert.Equal(15 - 3, sheet.Pixels[64 + 3 * 8 + 1]);
        Assert.Equal(Palette(16).AsSpan(9 * 3, 21).ToArray(), sheet.Colours);

        SpriteSheet short_ = SpriteSheet.Parse(IndexedPng.Encode(8, 8, new byte[64], Palette(10), 8), 0, "t", "x.png");
        Assert.Equal(Palette(10).AsSpan(27, 3).ToArray(), short_.Colours.AsSpan(0, 3).ToArray());   // index 9
        Assert.All(short_.Colours.AsSpan(3).ToArray(), b => Assert.Equal(0, b));                   // 10-15: past the PLTE
    }

    [Fact]
    public void InvalidSheetsAreRejected()
    {
        void Fails(byte[] png, int tile) =>
            Assert.Equal(PackError.InvalidValue, Assert.Throws<PackValidationException>(() => SpriteSheet.Parse(png, tile, "t", "x.png")).Code);
        Fails(IndexedPng.Encode(12, 8, new byte[96], Palette(16)), 0);                           // not whole cells
        var high = new byte[64]; high[5] = 16;
        Fails(IndexedPng.Encode(8, 8, high, Palette(17)), 0);                                    // index above 15
        Fails(IndexedPng.Encode(8, 8, new byte[64], Palette(16)), SpriteSheet.ChrTiles);          // outside the CHR
        Fails(IndexedPng.Encode(16, 8, new byte[128], Palette(16)), SpriteSheet.ChrTiles - 1);
        Fails(new byte[] { 1, 2, 3 }, 0);                                                         // not a PNG
        byte[] png = IndexedPng.Encode(8, 8, new byte[64], Palette(16));
        png[8 + 8 + 9] = 2;                                                                       // IHDR colour type 2 (RGB)
        Fails(png, 0);
        Fails(png.AsSpan(0, png.Length - 20).ToArray(), 0);                                       // truncated
    }
}
