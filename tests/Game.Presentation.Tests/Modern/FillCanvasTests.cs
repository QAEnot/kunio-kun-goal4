using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E19.f: the fill canvas (E19.a NOTES §2-3): scale, canvas and drawn column for a window, the drawn area inside
/// the rule area, the HUD band, the frame, and the Wide/Classic frames unchanged inside it.</summary>
public sealed class FillCanvasTests(ITestOutputHelper output)
{
    // E19.a NOTES §3: window, k, canvas, field drawn, frame (columns in all, lines in all).
    [Theory]
    [InlineData(1280, 720, 3, 427, 240, 427, 190, 0, 0)]
    [InlineData(1366, 768, 3, 456, 256, 456, 206, 0, 0)]
    [InlineData(1600, 900, 3, 534, 300, 534, 250, 0, 0)]
    [InlineData(1920, 1080, 4, 480, 270, 480, 220, 0, 0)]
    [InlineData(1920, 1200, 4, 480, 300, 480, 250, 0, 0)]
    [InlineData(2560, 1440, 6, 427, 240, 427, 190, 0, 0)]
    [InlineData(3840, 2160, 9, 427, 240, 427, 190, 0, 0)]
    [InlineData(2560, 1080, 4, 640, 270, 640, 220, 0, 0)]
    [InlineData(3440, 1440, 6, 574, 240, 574, 190, 0, 0)]
    [InlineData(5120, 1440, 6, 854, 240, 640, 190, 214, 0)]
    [InlineData(1024, 768, 2, 512, 384, 512, 256, 0, 78)]
    [InlineData(1280, 1024, 3, 427, 342, 427, 256, 0, 36)]
    [InlineData(800, 600, 1, 800, 600, 640, 256, 160, 294)]
    public void WindowTableOfTheDesign(int w, int h, int k, int cw, int ch, int dw, int dh, int frameColumns, int frameLines)
    {
        Assert.Equal(k, ModernView.FillScale(w, h));
        Assert.Equal((cw, ch), ModernView.FillCanvas(w, h));
        FillLayout l = ModernView.Layout(cw, ch, ClassicViewRule.Fill);
        Assert.Equal((dw, dh), (l.Width, l.FieldHeight));
        Assert.Equal(dh + ModernView.HudBand, l.Height);
        Assert.Equal((frameColumns, frameLines), (l.FrameColumns, l.FrameLines));
        Assert.Equal((frameColumns / 2, frameLines / 2), (l.X, l.Y));
    }

    [Fact]
    public void SmallWindowsFitTheWideCanvas()
    {
        Assert.Equal(0, ModernView.FillScale(415, 300));
        Assert.Equal(0, ModernView.FillScale(800, 233));
        Assert.Equal((416, 234), ModernView.FillCanvas(640, 200));
    }

    [Fact]
    public void TheDrawnAreaLiesInsideTheRuleArea()
    {
        int checks = 0;
        foreach (int dw in new[] { 416, 427, 456, 480, 534, 574, 640 })
            foreach (int dh in new[] { 184, 190, 206, 220, 250, 256 })
                for (int cameraX = 0; cameraX <= 768; cameraX++)
                    for (int cameraY = 0; cameraY <= 175; cameraY += 7)
                    {
                        (int left, int top) = ModernView.DrawnOrigin(cameraX, cameraY, dw, dh);
                        int rl = FillView.Left(cameraX), rt = FillView.Top(cameraY);
                        Assert.True(left >= rl && left + dw <= rl + FillView.Width, $"x cam {cameraX} dw {dw}");
                        Assert.True(top >= rt && top + dh <= rt + FillView.Height, $"y cam {cameraY} dh {dh}");
                        checks++;
                    }
        output.WriteLine($"{checks} camera positions and sizes checked");
    }

    /// <summary>Fill match: the canvas's field equals the presentation's area cropped at the drawn origin, the HUD band is
    /// under it, the frame (index $FF) only outside the column. Wide and Classic in a fill canvas: their usual frame, centred.</summary>
    [SkippableTheory]
    [InlineData(ClassicViewRule.Fill, 480, 270)]
    [InlineData(ClassicViewRule.Fill, 854, 240)]
    [InlineData(ClassicViewRule.Fill, 800, 600)]
    [InlineData(ClassicViewRule.Wide, 416, 234)]
    [InlineData(ClassicViewRule.Wide, 854, 240)]
    [InlineData(ClassicViewRule.Classic, 480, 270)]
    public void ComposesTheFillCanvas(ClassicViewRule rule, int cw, int ch)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, Kunio.Game.Core.Flow.MatchStarter.Mode, 2, 0x2525, new ClassicMatchEnvironment(0, 1, 0x50, 2, 1, 0, 0, 0));
        byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
        p.StepState.ViewRule = rule;
        p.InterruptsFromState(ram);
        var hud = new Hud(_ => new byte[8], new HudLabels());
        ModernView.Attach(p, hud);
        FillLayout l = ModernView.Layout(cw, ch, rule);
        var canvas = new byte[cw * ch];
        int rw = ModernView.Width(rule), rh = ModernView.Height(rule);
        var own = new byte[rw * rh];
        var random = new Random(7);
        byte[] pads = new byte[4];
        int fieldFrames = 0, otherFrames = 0, stadiumFrames = 0, frames = 0;
        for (int step = 0; step < 900; step++)
        {
            pads[0] = (byte)(random.Next(256) & 0xDF);
            pads[1] = (byte)(random.Next(256) & 0xDF);
            p.Step(ram, rom, pads, frame =>
            {
                ModernView.Compose(p, frame, canvas, cw, ch, hud);
                if (frames++ % 10 == 0)                                         // the frame mask: every 10th frame (it is slow)
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < cw; x++)
                    {
                        bool inside = x >= l.X && x < l.X + l.Width && y >= l.Y && y < l.Y + l.Height;
                        bool frameIndex = canvas[y * cw + x] == ModernView.FrameIndex;
                        if (rule == ClassicViewRule.Fill && !p.FieldViewRendered) continue;   // pillarbox: checked below
                        Assert.True(inside != frameIndex, $"({x},{y}) inside {inside}");
                    }
                if (rule != ClassicViewRule.Fill)
                {
                    ModernView.Compose(p, frame, own, hud);
                    int skip = (rh - l.Height) / 2;
                    for (int y = 0; y < l.Height; y++)
                        Assert.True(canvas.AsSpan((l.Y + y) * cw + l.X, l.Width).SequenceEqual(own.AsSpan((skip + y) * rw, l.Width)));
                    if (p.FieldViewRendered) fieldFrames++; else otherFrames++;
                    return;
                }
                if (!p.FieldViewRendered && p.StadiumRendered)
                {
                    // E22.c: a stadium sub-screen fills the drawn column; the console frame (but its hidden left 8 pixels) in its middle.
                    otherFrames++;
                    stadiumFrames++;
                    int fx = l.X + (l.Width - 256) / 2, fy = l.Y + (l.Height - 240) / 2;
                    for (int y = 0; y < ch; y++)
                        for (int x = 0; x < cw; x++)
                        {
                            bool inside = x >= l.X && x < l.X + l.Width && y >= l.Y && y < l.Y + l.Height;
                            Assert.True(inside != (canvas[y * cw + x] == ModernView.FrameIndex), $"stadium ({x},{y}) inside {inside}");
                        }
                    for (int y = 0; y < 240; y++)
                        if (fy + y >= l.Y && fy + y < l.Y + l.Height)
                            Assert.True(canvas.AsSpan((fy + y) * cw + fx + 8, 248).SequenceEqual(frame.Pixels.AsSpan(y * 256 + 8, 248)));
                    return;
                }
                if (!p.FieldViewRendered)
                {
                    otherFrames++;
                    int px = (cw - 256) / 2, py = (ch - ModernView.WideHeight) / 2;
                    for (int y = 0; y < ModernView.WideHeight; y++)
                        Assert.True(canvas.AsSpan((py + y) * cw + px, 256).SequenceEqual(frame.Pixels.AsSpan((y + ModernView.PillarboxTop) * 256, 256)));
                    return;
                }
                fieldFrames++;
                byte[] f = p.FrameRam;
                (int left, int top) = ModernView.DrawnOrigin(f[0xEC] | f[0xED] << 8, f[0xEE] | f[0xEF] << 8, l.Width, l.FieldHeight);
                int sx = left - p.FieldViewX, sy = top - p.FieldViewY;
                Assert.InRange(sx, 0, FillView.Width - l.Width);
                Assert.InRange(sy, 0, FillView.Height - l.FieldHeight);
                for (int y = 0; y < l.FieldHeight; y++)
                    Assert.True(canvas.AsSpan((l.Y + y) * cw + l.X, l.Width).SequenceEqual(p.ViewPixels.AsSpan((sy + y) * FillView.Width + sx, l.Width)));
                var band = new byte[l.Width * ModernView.HudBand];
                hud.Render(f, p.StepState, band, l.Width, 0);
                for (int y = 0; y < ModernView.HudBand; y++)
                    Assert.True(canvas.AsSpan((l.Y + l.FieldHeight + y) * cw + l.X, l.Width).SequenceEqual(band.AsSpan(y * l.Width, l.Width)));
            });
        }
        output.WriteLine($"{rule} {cw}x{ch}: column {l.Width}x{l.Height} at ({l.X},{l.Y}), field {l.FieldHeight}; {fieldFrames} field frames, {otherFrames} other ({stadiumFrames} stadium)");
        Assert.True(fieldFrames > 0);
    }
}
