using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E19.d (a versus match, modes of the new menus): under <see cref="ClassicViewRule.Fill"/> the presentation renders the whole rule area (640 × 256 at
/// <see cref="FillView.Left"/>/<see cref="FillView.Top"/>) with every visible object's sprites, also above the camera's top
/// and below the original's HUD line.</summary>
public sealed class FillViewTests(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData(0, ClassicViewRule.Fill)]
    [InlineData(2, ClassicViewRule.Fill)]
    [InlineData(0, ClassicViewRule.Wide)]
    public void RendersTheRuleAreaWithEveryVisibleObject(int ground, ClassicViewRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, Kunio.Game.Core.Flow.MatchStarter.Mode, 2, 0x2525, new ClassicMatchEnvironment(0, ground, 0x50, 0, 0, 0, 0, 0));
        byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
        p.StepState.ViewRule = rule;
        int W = rule == ClassicViewRule.Fill ? FillView.Width : WideView.Width, H = p.FieldViewHeight;
        p.InterruptsFromState(ram);
        var probe = new FieldLayer();
        var random = new Random(19);
        byte[] pads = new byte[4];
        int missed = 0, fieldFrames = 0, visible = 0, drawn = 0, above = 0, below = 0, outside = 0;
        string? folder = Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
        string palettePath = Path.Combine(LocalAssets.RepositoryRoot, "artifacts", "packs", "classic", "palette", "nes.pal");
        byte[]? palette = folder != null && File.Exists(palettePath) ? File.ReadAllBytes(palettePath) : null;
        if (palette != null) Directory.CreateDirectory(folder!);
        int shots = 0;
        for (int step = 0; step < 2500; step++)
        {
            pads[0] = (byte)(random.Next(256) & 0xDF);                         // no START: no pause
            pads[1] = (byte)(random.Next(256) & 0xDF);
            p.Step(ram, rom, pads, frame =>
            {
                if (!p.FieldViewRendered) return;
                fieldFrames++;
                byte[] f = p.FrameRam;
                int cameraX = f[0xEC] | f[0xED] << 8, cameraY = f[0xEE] | f[0xEF] << 8;
                if (rule == ClassicViewRule.Fill)
                {
                    Assert.Equal((FillView.Width, FillView.Height), (p.FieldViewWidth, p.FieldViewHeight));
                    Assert.Equal(FillView.Width * FillView.Height, p.ViewPixels.Length);
                    Assert.Equal(FillView.Left(cameraX), p.FieldViewX);
                    Assert.Equal(FillView.Top(cameraY), p.FieldViewY);
                }
                H = p.FieldViewHeight;
                // Play only: paused the parts of before stay; in the setups ($59 = 1) the list holds a few objects while $D9 keeps older flags.
                if (f[0x5C] >= 0x80 || f[0x59] != 2) return;
                for (int o = 0; o < 12; o++)
                {
                    if (f[0xD9 + o] == 0) continue;
                    int x = (f[0x314 + o] | f[0x327 + o] << 8) - p.FieldViewX;
                    int feet = (f[0x34D + o] | f[0x360 + o] << 8) - p.FieldViewY;
                    int top = feet - (f[0x386 + o] | f[0x399 + o] << 8) - 32;
                    if (x < 8 || x >= W - 8 || top < 0 || feet >= H) { outside++; continue; }
                    visible++;
                    if (!Differs(p, W, H, x - 12, top, x + 12, feet + 2)) { if (missed++ < 12) output.WriteLine($"miss o={o} x={x} feet={feet} z={f[0x386 + o]} anim={f[0x74 + o]:X2} set={f[0x61 + o]:X2} state={f[0x3E8 + o]:X2} 58/59={f[0x58]:X2}/{f[0x59]:X2} list={string.Join(',', f.AsSpan(0xA1, f[0xF4]).ToArray().Select(b => b.ToString("X2")))}"); continue; }
                    drawn++;
                    if (feet < cameraY - p.FieldViewY) above++;
                    if (feet > cameraY - p.FieldViewY + ClassicPresentation.FieldLines + 8) below++;
                }
                if (palette != null && fieldFrames % 900 == 450)
                    StartScreenshots.SavePng(p.ViewPixels, W, H, palette,
                        Path.Combine(folder!, $"e19d-{rule}-ground{ground}-{shots++:D2}.png"));
            });
        }
        output.WriteLine($"{rule} ground {ground}: {fieldFrames} field frames; visible players inside the area {visible}, drawn {drawn} "
            + $"({100.0 * drawn / Math.Max(1, visible):F2} %), above the camera's top {above}, below line 192 {below}; at the edges {outside}");
        Assert.True(fieldFrames > 1000);
        Assert.True(drawn >= visible * 0.99, $"{drawn} of {visible} drawn");
        if (rule == ClassicViewRule.Fill) { Assert.True(above > 0); Assert.True(below > 0); }
    }

    // True when the sprite layer changed a pixel of the box (view coordinates, clipped).
    private static bool Differs(ClassicPresentation p, int w, int h, int x0, int y0, int x1, int y1)
    {
        for (int y = Math.Max(0, y0); y < Math.Min(h, y1); y++)
            for (int x = Math.Max(0, x0); x < Math.Min(w, x1); x++)
                if (p.ViewPixels[y * w + x] != p.FieldPixels[y * w + x]) return true;
        return false;
    }
}
