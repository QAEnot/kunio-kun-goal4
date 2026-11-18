using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Tests.Ppu;

public sealed class ScanlineRendererTests
{
    // Without mid-frame accesses the dot-timed renderer must equal the line-level reference
    // (BackgroundRenderer + SpriteRenderer with BeginFrame/EndLine).
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void StaticFramesEqualTheLineReference(int seed)
    {
        var random = new Random(seed);
        var chr = new byte[0x20000];
        random.NextBytes(chr);
        PpuState a = RandomState(chr, random), b = Copy(a, chr);

        var reference = new PpuFrame();
        a.BeginFrame();
        for (int line = 0; line < PpuFrame.Height; line++)
        {
            BackgroundRenderer.RenderLine(a, reference, line);
            SpriteRenderer.RenderLine(a, reference, line);
            a.EndLine();
        }

        var frame = new PpuFrame();
        new ScanlineRenderer(b).RenderFrame(frame, null);
        Assert.Equal(reference.Pixels, frame.Pixels);
    }

    [Fact]
    public void FineXWrittenMidLineShiftsTheRestOfTheLine()
    {
        var chr = new byte[0x20000];
        for (int i = 0; i < 8; i++) chr[0x10 + i] = 0xF0;     // tile 1: left half colour 1
        var s = new PpuState(chr) { Mask = 0x0A };
        for (int i = 0; i < 32; i++) s.Palette[i] = (byte)i;
        for (int i = 0; i < 32; i++) s.Vram[i] = 1;
        var frame = new PpuFrame();
        new ScanlineRenderer(s).RenderFrame(frame, (line, dot) => { if (line == 0 && dot == 101) s.FineX = 2; });
        Assert.Equal(1, frame[96, 0]);                          // x 96..99 colour 1, 100..103 backdrop
        Assert.Equal(0, frame[100, 0]);
        Assert.Equal(1, frame[102, 0]);                         // from x = 100 the window is shifted by 2
        Assert.Equal(0, frame[106, 0]);
        Assert.Equal(1, frame[96, 1]);                          // next line keeps fine X 2: x 94..97
        Assert.Equal(0, frame[98, 1]);
    }

    private static PpuState RandomState(byte[] chr, Random random)
    {
        var s = new PpuState(chr);
        random.NextBytes(s.Vram);
        random.NextBytes(s.Palette);
        random.NextBytes(s.Oam);
        random.NextBytes(s.ChrBanks);
        s.BankSelect = (byte)(random.Next(2) << 7);
        s.Mirroring = (PpuMirroring)random.Next(2);
        s.Control = (byte)random.Next(256);
        s.Mask = (byte)(random.Next(256) | 0x18);
        s.T = random.Next(0x8000);
        s.V = random.Next(0x8000);
        s.FineX = random.Next(8);
        return s;
    }

    private static PpuState Copy(PpuState a, byte[] chr)
    {
        var b = new PpuState(chr);
        a.Vram.CopyTo(b.Vram, 0); a.Palette.CopyTo(b.Palette, 0); a.Oam.CopyTo(b.Oam, 0); a.ChrBanks.CopyTo(b.ChrBanks, 0);
        b.BankSelect = a.BankSelect; b.Mirroring = a.Mirroring; b.Control = a.Control; b.Mask = a.Mask;
        b.T = a.T; b.V = a.V; b.FineX = a.FineX;
        return b;
    }
}
