using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Tests.Ppu;

/// <summary><see cref="PpuState.SpriteLimit"/>: eight sprites per scanline like the NES when on (default), all when off.</summary>
public sealed class SpriteLimitTests
{
    // Ten solid 8×8 sprites side by side on lines 11..18 (Y = 10), tile 1 at $0010 (8×8 table 0), x = 16·i.
    private static PpuState TenSprites()
    {
        var chr = new byte[0x20000];
        for (int r = 0; r < 8; r++) chr[0x10 + r] = 0xFF;                 // colour 1 on every pixel
        var s = new PpuState(chr) { Mask = 0x1E };
        for (int i = 0; i < 32; i++) s.Palette[i] = (byte)(0x20 + i);
        for (int i = 0; i < 64; i++) s.Oam[i * 4] = 0xF0;
        for (int i = 0; i < 10; i++) { s.Oam[i * 4] = 10; s.Oam[i * 4 + 1] = 1; s.Oam[i * 4 + 3] = (byte)(16 * i); }
        return s;
    }

    private static int Drawn(PpuState s, int line)
    {
        Span<byte> sprites = stackalloc byte[PpuFrame.Width];
        SpriteRenderer.Evaluate(s, line, sprites);
        int count = 0;
        for (int i = 0; i < 10; i++) if (sprites[16 * i] != 0) count++;
        return count;
    }

    [Fact]
    public void DefaultIsOn() => Assert.True(new PpuState(new byte[0x20000]).SpriteLimit);

    [Fact]
    public void LimitDrawsTheFirstEightInOamOrder()
    {
        PpuState s = TenSprites();
        Assert.Equal(8, Drawn(s, 11));
        Span<byte> sprites = stackalloc byte[PpuFrame.Width];
        SpriteRenderer.Evaluate(s, 11, sprites);
        Assert.NotEqual(0, sprites[16 * 7]);
        Assert.Equal(0, sprites[16 * 8]);
        Assert.Equal(0, sprites[16 * 9]);
    }

    [Fact]
    public void WithoutTheLimitAllTenAreDrawn()
    {
        PpuState s = TenSprites();
        s.SpriteLimit = false;
        Assert.Equal(10, Drawn(s, 11));
        Assert.Equal(10, Drawn(s, 18));
        Assert.Equal(0, Drawn(s, 19));
    }
}
