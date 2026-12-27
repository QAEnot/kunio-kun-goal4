using Kunio.Game.Presentation.Ppu;
using Kunio.Game.Presentation.Port;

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

    [Theory]
    [InlineData(0, -1, 0)]
    [InlineData(0, 0, 1)]
    [InlineData(0, 183, 184)]
    [InlineData(184, 184, 185)]
    [InlineData(185, 184, 185)]
    [InlineData(220, 184, 185)]
    [InlineData(239, 238, 239)]
    [InlineData(240, 239, 239)]
    public void ScheduledAccessesMatchEveryDotIncludingTheNextFrame(int skip, int first, int last)
    {
        var random = new Random(302 + skip);
        var chr = new byte[0x20000];
        random.NextBytes(chr);
        var reference = RandomState(chr, random);
        var actual = Copy(reference, chr);
        var slow = new ScanlineRenderer(reference) { SkipOutputLines = skip };
        var fast = new ScanlineRenderer(actual) { SkipOutputLines = skip };
        var expected = new PpuFrame();
        var result = new PpuFrame();
        Array.Fill(expected.Pixels, (byte)0xFE);
        Array.Fill(result.Pixels, (byte)0xFE);

        ScanlineRenderer.DotHook Hook(PpuState state)
        {
            var bus = new PpuBus(state);
            return (line, dot) =>
            {
                if (line == first)
                {
                    // Interrupt a tile fetch, then change scroll between Y increment and X copy.
                    if (dot == 2) bus.Write(0x2001, 0);
                    if (dot == 51) bus.Write(0x2001, 0x1F);
                    if (dot == 198) bus.Write(0x2005, 0xFF);
                    if (dot == 257) bus.Write(0x2005, 0xE7);
                    if (dot == 329) bus.Write(0x8000, 0x82);
                    if (dot == 330) bus.Write(0x8001, 9);
                }
                if (line != last) return;
                // The second write takes effect on the next line, outside the hook interval.
                if (dot == 338) bus.Read(0x2002);
                if (dot == 339) bus.Write(0x2006, 0x27);
                if (dot == 340) bus.Write(0x2006, 0xBF);
            };
        }

        slow.RenderFrame(expected, Hook(reference));
        fast.RenderFrame(result, Hook(actual), first, last);
        AssertEquivalent(reference, actual, expected, result);
        Assert.False(result.Pixels.AsSpan(0, skip * PpuFrame.Width).ContainsAnyExcept((byte)0xFE));

        // Preserve the fetch latches as well as v when pre-render fetches are interrupted.
        slow.SkipOutputLines = fast.SkipOutputLines = 0;
        static ScanlineRenderer.DotHook Restart(PpuState state) => (line, dot) =>
        {
            if (line == -1 && dot == 0) state.Mask = 0;
            if (line == 0 && dot == 53) state.Mask = 0x1E;
        };
        slow.RenderFrame(expected, Restart(reference));
        fast.RenderFrame(result, Restart(actual), -1, 0);
        AssertEquivalent(reference, actual, expected, result);
    }

    [Theory]
    [InlineData(0x0A, 0)]
    [InlineData(0x14, 184)]
    [InlineData(0x1F, 239)]
    [InlineData(0x18, 240)]
    public void StableLinesMatchTheDotPathThroughVerticalWrap(int mask, int skip)
    {
        var random = new Random(776);
        var chr = new byte[0x20000];
        random.NextBytes(chr);
        foreach (int coarseY in new[] { 29, 30, 31 })
        {
            var reference = RandomState(chr, random);
            reference.Mask = (byte)mask;
            reference.T = 0x7000 | (coarseY << 5) | 31;
            reference.FineX = 7;
            var actual = Copy(reference, chr);
            var expected = new PpuFrame();
            var result = new PpuFrame();
            int dots = 0;
            new ScanlineRenderer(reference) { SkipOutputLines = skip }.RenderFrame(expected, (_, _) => dots++);
            new ScanlineRenderer(actual) { SkipOutputLines = skip }.RenderFrame(result, null);
            Assert.Equal(241 * 341, dots);
            AssertEquivalent(reference, actual, expected, result);
        }
    }

    private static void AssertEquivalent(PpuState a, PpuState b, PpuFrame first, PpuFrame second)
    {
        Assert.Equal((a.V, a.T, a.FineX, a.W, a.PendingV, a.PendingVDots),
            (b.V, b.T, b.FineX, b.W, b.PendingV, b.PendingVDots));
        Assert.Equal((a.Mask, a.Control, a.BankSelect), (b.Mask, b.Control, b.BankSelect));
        Assert.Equal(a.ChrBanks, b.ChrBanks);
        Assert.Equal(first.Pixels, second.Pixels);
        Assert.Equal(first.BackgroundOpaque, second.BackgroundOpaque);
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
