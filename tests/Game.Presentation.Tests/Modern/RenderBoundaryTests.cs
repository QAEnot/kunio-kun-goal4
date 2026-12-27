using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Tests;

public sealed class RenderBoundaryTests
{
    [Theory]
    [InlineData(-5, -2)]
    [InlineData(3, 0)]
    [InlineData(FieldLayer.Width - 19, FieldLayer.Height - 6)]
    public void FlatRunsClipBothEdgesAndRefreshPaletteAndPattern(int left, int top)
    {
        const int width = 39, height = 11;
        var field = new FieldLayer();
        var chr = new byte[8192];
        var ppu = new PpuState(chr);
        byte[] pixels = new byte[width * height], withoutMask = new byte[pixels.Length];
        bool[] opaque = new bool[pixels.Length];
        // The empty map repeats tile zero. Exercise transparent and solid values
        // including a solid pattern with exactly the same colour as the backdrop.
        for (int pattern = 0; pattern < 4; pattern++)
        {
            Array.Fill(chr, (byte)((pattern & 1) == 0 ? 0 : 255), 0, 8);
            Array.Fill(chr, (byte)((pattern & 2) == 0 ? 0 : 255), 8, 8);
            ppu.Palette[0] = 9;
            ppu.Palette[pattern] = (byte)(pattern < 2 ? 9 : 0x21 + pattern);
            ppu.Mask = (byte)(pattern == 3 ? 1 : 0);
            Array.Fill(opaque, true);
            field.Render(ppu, left, top, width, height, pixels, opaque);
            field.Render(ppu, left, top, width, height, withoutMask);
            Assert.Equal(pixels, withoutMask);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                bool inside = (uint)(left + x) < FieldLayer.Width && (uint)(top + y) < FieldLayer.Height;
                Assert.Equal(inside && pattern != 0, opaque[y * width + x]);
                Assert.Equal(ppu.PaletteColor(inside ? pattern : 0), pixels[y * width + x]);
            }
        }
    }

    [Fact]
    public void FlatRowsKeepStadiumInkAndPatternPrioritySeparate()
    {
        var ink = new byte[StadiumSkin.PitchSize];
        ink[7] = 3;
        ink[8] = 5;
        var skin = new StadiumSkin(ink, new byte[StadiumSkin.StandSize], new byte[StadiumSkin.Roles], 0);
        var field = new FieldLayer { Skin = skin };
        var ppu = new PpuState(new byte[8192]);
        ppu.Palette[13] = 0x30;
        var pixels = new byte[17];
        var opaque = new bool[17];
        field.Render(ppu, 0, 0, 17, 1, pixels, opaque);
        Assert.NotEqual(pixels[7], pixels[8]);
        for (int x = 0; x < pixels.Length; x++)
        {
            Assert.Equal(skin.FieldPixel(x, 0, 0, 0, 0x30, 0, 0), pixels[x]);
            Assert.False(opaque[x]);
        }
    }

    [Theory]
    [InlineData(0, 32)]
    [InlineData(5, 31)]
    [InlineData(-3, 63)]
    public void FirstOpaquePartClaimsThePixelEvenBehindTheField(int offsetY, int lastRow)
    {
        const int width = 16, height = 70;
        var chr = new byte[8192];
        Array.Fill(chr, (byte)0xBF, 0, 8); // Transparent at x=9, solid elsewhere.
        Array.Fill(chr, (byte)0xFF, 16, 8);
        var ppu = new PpuState(chr) { Mask = 0x10 };
        ppu.Palette[17] = 7;
        ppu.Palette[21] = 11;
        int top = lastRow - 2;
        SpritePart[] parts = [new(8, top - offsetY - 1, 0, 0x20), new(8, top - offsetY - 1, 1, 1)];
        var pixels = Enumerable.Repeat((byte)42, width * height).ToArray();
        var opaque = new bool[pixels.Length];
        for (int y = top; y < top + 8; y++) opaque[y * width + 8] = true;
        SpriteLayer.Render(ppu, parts, 0, offsetY, width, height, pixels, opaque, false, null, null, null);
        for (int y = top; y < top + 8; y++)
        {
            Assert.Equal(42, pixels[y * width + 8]);
            Assert.Equal(11, pixels[y * width + 9]);
            Assert.Equal(7, pixels[y * width + 10]);
        }
    }

    [Fact]
    public void FlippedTallSheetUsesBothTilesAcrossStripAndLeftMask()
    {
        const int width = 12, height = 42;
        var ppu = new PpuState(new byte[8192]) { Control = 0x20, Mask = 0x10 };
        var sheets = new SpriteSheets();
        var art = new byte[128];
        for (int i = 0; i < art.Length; i++) art[i] = (byte)(1 + i % 15);
        sheets.Add(0, 2, art, new byte[21]);
        SpritePart[] parts = [new(5, 24, (byte)0, 0xC0, 2)];
        var pixels = new byte[width * height];
        SpriteLayer.Render(ppu, parts, 0, width, height, pixels, new bool[pixels.Length], true,
            null, new SpritePalettes(new byte[192]), sheets);
        for (int y = 25; y < 41; y++)
        for (int x = 5; x < width; x++)
        {
            int value = art[(40 - y) * 8 + (12 - x)];
            int expected = x < 8 ? 0 : SpritePalettes.SheetColour(2, value);
            Assert.Equal(expected, pixels[y * width + x]);
        }
    }
}
