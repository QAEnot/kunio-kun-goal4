using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Tests.Ppu;

public sealed class SpriteTests
{
    private const int BackdropColor = 0x0F;

    private static (PpuState State, byte[] Chr) Setup()
    {
        var chr = new byte[0x20000];
        var s = new PpuState(chr) { Mask = 0x1E };          // background and sprites on, left 8 shown
        for (int i = 0; i < 32; i++) s.Palette[i] = (byte)(0x20 + i);
        s.Palette[0] = BackdropColor;
        for (int i = 0; i < 64; i++) s.Oam[i * 4] = 0xF0;    // all off-screen
        // R2..R5 = banks 4..7 at $1000-$1FFF, R0/R1 = 0..3 at $0000-$0FFF.
        s.ChrBanks[0] = 0; s.ChrBanks[1] = 2;
        for (int i = 0; i < 4; i++) s.ChrBanks[2 + i] = (byte)(4 + i);
        return (s, chr);
    }

    // Pattern rows of a tile at a PPU pattern address (banks are identity-mapped by Setup).
    private static void Rows(byte[] chr, int address, Func<int, (byte Low, byte High)> row)
    {
        for (int r = 0; r < 8; r++)
        {
            (byte low, byte high) = row(r);
            chr[address + r] = low;
            chr[address + 8 + r] = high;
        }
    }

    private static void Sprite(PpuState s, int index, int y, int tile, int attributes, int x)
    {
        s.Oam[index * 4] = (byte)y; s.Oam[index * 4 + 1] = (byte)tile;
        s.Oam[index * 4 + 2] = (byte)attributes; s.Oam[index * 4 + 3] = (byte)x;
    }

    private static PpuFrame Render(PpuState s, int line, bool backgroundOpaque = false)
    {
        var f = new PpuFrame();
        Array.Fill(f.Pixels, (byte)BackdropColor);
        Array.Fill(f.BackgroundOpaque, backgroundOpaque);
        SpriteRenderer.RenderLine(s, f, line);
        return f;
    }

    [Fact]
    public void SpriteStartsOneLineBelowItsYAndUsesItsPalette()
    {
        var (s, chr) = Setup();
        Rows(chr, 0x0010, _ => (0x80, 0x80));               // tile 1, table 0: leftmost pixel = 3
        Sprite(s, 0, 9, 1, 0x02, 40);
        Assert.Equal(BackdropColor, Render(s, 9)[40, 9]);
        Assert.Equal(s.Palette[0x10 + 8 + 3], Render(s, 10)[40, 10]);
        Assert.Equal(s.Palette[0x10 + 8 + 3], Render(s, 17)[40, 17]);
        Assert.Equal(BackdropColor, Render(s, 18)[40, 18]);
        Assert.Equal(BackdropColor, Render(s, 10)[41, 10]);
    }

    [Fact]
    public void PatternTableFromControlBit3AndFlips()
    {
        var (s, chr) = Setup();
        Rows(chr, 0x1000 + 0x20, r => (r == 0 ? (byte)0x01 : (byte)0, 0)); // tile 2 table 1: row 0 rightmost pixel
        s.Control = 0x08;
        Sprite(s, 0, 0, 2, 0x00, 100);
        Assert.Equal(s.Palette[0x11], Render(s, 1)[107, 1]);
        Sprite(s, 0, 0, 2, 0x40, 100);                      // horizontal flip
        Assert.Equal(s.Palette[0x11], Render(s, 1)[100, 1]);
        Sprite(s, 0, 0, 2, 0xC0, 100);                      // and vertical: row 0 drawn on the last line
        Assert.Equal(BackdropColor, Render(s, 1)[100, 1]);
        Assert.Equal(s.Palette[0x11], Render(s, 8)[100, 8]);
    }

    [Fact]
    public void TallSpritesTakeTheTableFromTileBit0AndFlipOver16Rows()
    {
        var (s, chr) = Setup();
        s.Control = 0x20;
        Rows(chr, 0x1000 + (6 << 4), _ => (0x80, 0));       // top half of tile 7 (table 1, 6/7)
        Rows(chr, 0x1000 + (7 << 4), _ => (0x00, 0x80));    // bottom half
        Sprite(s, 0, 19, 7, 0x00, 0);
        Assert.Equal(s.Palette[0x11], Render(s, 20)[0, 20]);
        Assert.Equal(s.Palette[0x12], Render(s, 28)[0, 28]);
        Assert.Equal(s.Palette[0x12], Render(s, 35)[0, 35]);
        Sprite(s, 0, 19, 7, 0x80, 0);
        Assert.Equal(s.Palette[0x12], Render(s, 20)[0, 20]);
        Assert.Equal(s.Palette[0x11], Render(s, 35)[0, 35]);
    }

    [Fact]
    public void OnlyTheFirstEightSpritesOfALineAreDrawn()
    {
        var (s, chr) = Setup();
        Rows(chr, 0x0010, _ => (0xFF, 0));
        for (int i = 0; i < 10; i++) Sprite(s, 5 + i, 49, 1, 0, i * 16);
        PpuFrame f = Render(s, 50);
        for (int i = 0; i < 8; i++) Assert.Equal(s.Palette[0x11], f[i * 16, 50]);
        Assert.Equal(BackdropColor, f[8 * 16, 50]);
        Assert.Equal(BackdropColor, f[9 * 16, 50]);
    }

    [Fact]
    public void FirstOpaqueSpriteWinsAndItsBehindBitLetsTheBackgroundHideLaterSprites()
    {
        var (s, chr) = Setup();
        Rows(chr, 0x0010, _ => (0x80, 0));                  // tile 1: leftmost pixel only
        Rows(chr, 0x0020, _ => (0xFF, 0));                  // tile 2: full row
        Sprite(s, 0, 0, 1, 0x21, 10);                       // behind, palette 5
        Sprite(s, 1, 0, 2, 0x02, 10);                       // in front, palette 6
        PpuFrame front = Render(s, 1);
        Assert.Equal(s.Palette[0x15], front[10, 1]);        // background transparent: sprite 0 shows
        Assert.Equal(s.Palette[0x19], front[11, 1]);
        PpuFrame behind = Render(s, 1, backgroundOpaque: true);
        Assert.Equal(BackdropColor, behind[10, 1]);         // sprite 0 hidden, and it masks sprite 1
        Assert.Equal(s.Palette[0x19], behind[11, 1]);
    }

    [Fact]
    public void LeftClipLineZeroRightEdgeAndDisabledSprites()
    {
        var (s, chr) = Setup();
        Rows(chr, 0x0010, _ => (0xFF, 0));
        Sprite(s, 0, 0xFF, 1, 0, 0);                        // Y = $FF: never on screen
        Assert.All(Render(s, 0).Pixels, p => Assert.Equal(BackdropColor, p));
        Sprite(s, 0, 0, 1, 0, 4);
        s.Mask = 0x1A;                                      // sprites hidden in the left 8 pixels
        PpuFrame f = Render(s, 1);
        Assert.Equal(BackdropColor, f[7, 1]);
        Assert.Equal(s.Palette[0x11], f[8, 1]);
        Sprite(s, 0, 0, 1, 0, 252);
        f = Render(s, 1);
        Assert.Equal(s.Palette[0x11], f[255, 1]);           // clipped at the right edge, no wrap
        Assert.Equal(BackdropColor, f[0, 1]);
        s.Mask = 0x0E;
        Assert.Equal(BackdropColor, Render(s, 1)[255, 1]);
    }
}
