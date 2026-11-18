using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Tests.Ppu;

public sealed class BackgroundTests
{
    // Synthetic CHR: 128 KiB; tile t in 1 KiB bank b has low plane = b, high plane = t
    // except where a test writes its own pattern.
    private static byte[] Chr()
    {
        var chr = new byte[0x20000];
        for (int bank = 0; bank < 128; bank++)
            for (int i = 0; i < 0x400; i++)
                chr[(bank << 10) | i] = (byte)bank;
        return chr;
    }

    private static PpuState State(byte[]? chr = null)
    {
        var s = new PpuState(chr ?? Chr()) { Mask = 0x0A }; // background on, left 8 shown
        for (int i = 0; i < 32; i++) s.Palette[i] = (byte)(i + 0x01);
        return s;
    }

    private static void Pattern(byte[] chr, int bank, int tile, byte low, byte high)
    {
        for (int row = 0; row < 8; row++)
        {
            chr[(bank << 10) | ((tile & 0x3F) << 4) | row] = low;
            chr[(bank << 10) | ((tile & 0x3F) << 4) | 8 | row] = high;
        }
    }

    [Fact]
    public void DecodesPlanesPaletteAndAttributeQuadrant()
    {
        byte[] chr = Chr();
        Pattern(chr, 0, 1, 0b1010_0000, 0b1100_0000);   // pixels 0..3: 3, 2, 1, 0
        var s = State(chr);
        s.Vram[2] = 1;                                     // tile (2, 0): attribute quadrant x bit 1
        s.Vram[0x3C0] = 0b11_10_01_00;                     // top-right quadrant -> palette 1
        var f = new PpuFrame();
        BackgroundRenderer.RenderLine(s, f, 0);
        Assert.Equal(s.Palette[4 + 3], f[16, 0]);
        Assert.Equal(s.Palette[4 + 2], f[17, 0]);
        Assert.Equal(s.Palette[4 + 1], f[18, 0]);
        Assert.Equal(s.Palette[0], f[19, 0]);             // value 0 is the backdrop
        Assert.True(f.BackgroundOpaque[16]);
        Assert.False(f.BackgroundOpaque[19]);
    }

    [Fact]
    public void FineXShiftsAndCoarseXWrapsIntoTheNextNameTable()
    {
        byte[] chr = Chr();
        Pattern(chr, 0, 1, 0xFF, 0x00);                    // colour 1 everywhere
        Pattern(chr, 0, 2, 0x00, 0xFF);                    // colour 2 everywhere
        Pattern(chr, 0, 0, 0x00, 0x00);
        var s = State(chr);
        s.Vram[31] = 1;                                    // table 0, last column
        s.Vram[0x400] = 2;                                 // table 1, first column
        s.V = 31; s.FineX = 3;                             // coarse X 31
        var f = new PpuFrame();
        BackgroundRenderer.RenderLine(s, f, 0);
        for (int x = 0; x < 5; x++) Assert.Equal(s.Palette[1], f[x, 0]);
        for (int x = 5; x < 13; x++) Assert.Equal(s.Palette[2], f[x, 0]);
        Assert.Equal(s.Palette[0], f[13, 0]);
    }

    [Fact]
    public void EndLineIncrementsFineYThenCoarseYWithNameTableToggleAt29()
    {
        var s = State();
        s.V = 0x7000 | (28 << 5) | 5;                      // fine Y 7, coarse Y 28
        s.T = 0x0400 | 9;
        s.EndLine();
        Assert.Equal((29 << 5) | 0x0400 | 9, s.V);         // coarse Y 29, horizontal bits from t
        s.V = 0x7000 | (29 << 5);
        s.EndLine();
        Assert.Equal(0x0800 | 0x0400 | 9, s.V);            // wrap to 0, vertical table toggled
        s.V = 0x7000 | (31 << 5);
        s.EndLine();
        Assert.Equal(0x0400 | 9, s.V);                     // row 31 (attribute area) wraps without toggle
        s.V = 0x2000;
        s.EndLine();
        Assert.Equal(0x3000 | 0x0400 | 9, s.V);
    }

    [Fact]
    public void FrameStartsFromTAndScrollsVertically()
    {
        byte[] chr = Chr();
        Pattern(chr, 0, 1, 0xFF, 0x00);
        Pattern(chr, 0, 0, 0x00, 0x00);
        var s = State(chr);
        s.Vram[32] = 1;                                    // row 1 of table 0
        s.T = 0x5000;                                      // fine Y 5, coarse Y 0
        s.BeginFrame();
        var f = new PpuFrame();
        for (int line = 0; line < PpuFrame.Height; line++)
        {
            BackgroundRenderer.RenderLine(s, f, line);
            s.EndLine();
        }

        Assert.Equal(s.Palette[0], f[0, 2]);               // row 0 still (fine Y 7)
        Assert.Equal(s.Palette[1], f[0, 3]);               // row 1 starts at line 3
        Assert.Equal(s.Palette[1], f[7, 10]);
        Assert.Equal(s.Palette[0], f[0, 11]);
    }

    [Theory]
    [InlineData(PpuMirroring.Vertical, 0x2000, 0x000)]
    [InlineData(PpuMirroring.Vertical, 0x2400, 0x400)]
    [InlineData(PpuMirroring.Vertical, 0x2805, 0x005)]
    [InlineData(PpuMirroring.Vertical, 0x2FFF, 0x7FF)]
    [InlineData(PpuMirroring.Horizontal, 0x2400, 0x000)]
    [InlineData(PpuMirroring.Horizontal, 0x2805, 0x405)]
    [InlineData(PpuMirroring.Horizontal, 0x3C00, 0x400)]
    public void MirroringMapsNameTables(PpuMirroring mirroring, int address, int expected)
    {
        var s = State();
        s.Mirroring = mirroring;
        Assert.Equal(expected, s.VramIndex(address));
    }

    [Fact]
    public void Mmc3ChrMappingAndInversion()
    {
        var s = State();
        s.ChrBanks[0] = 0x0B; s.ChrBanks[1] = 0x20;        // R0/R1 ignore bit 0
        s.ChrBanks[2] = 0x40; s.ChrBanks[3] = 0x41; s.ChrBanks[4] = 0x42; s.ChrBanks[5] = 0x7F;
        int[] normal = { 0x0A, 0x0B, 0x20, 0x21, 0x40, 0x41, 0x42, 0x7F };
        for (int slot = 0; slot < 8; slot++) Assert.Equal(normal[slot], s.ReadChr(slot << 10));
        s.BankSelect = 0x80;
        for (int slot = 0; slot < 8; slot++) Assert.Equal(normal[slot ^ 4], s.ReadChr(slot << 10));
    }

    [Fact]
    public void PaletteMirrorsLeftClipGreyscaleAndDisabledBackground()
    {
        Assert.Equal(0x00, PpuState.PaletteIndex(0x3F10));
        Assert.Equal(0x0C, PpuState.PaletteIndex(0x3F1C));
        Assert.Equal(0x11, PpuState.PaletteIndex(0x3F31));

        byte[] chr = Chr();
        Pattern(chr, 0, 0, 0xFF, 0x00);
        var s = State(chr);
        s.Palette[1] = 0x2C;
        s.Mask = 0x08;                                     // left 8 hidden
        var f = new PpuFrame();
        BackgroundRenderer.RenderLine(s, f, 0);
        Assert.Equal(s.Palette[0], f[7, 0]);
        Assert.False(f.BackgroundOpaque[7]);
        Assert.Equal(0x2C, f[8, 0]);
        s.Mask = 0x0B;                                     // greyscale
        BackgroundRenderer.RenderLine(s, f, 0);
        Assert.Equal(0x20, f[8, 0]);
        s.Mask = 0x10;                                     // background off
        BackgroundRenderer.RenderLine(s, f, 0);
        Assert.Equal(s.Palette[0], f[8, 0]);
    }
}
