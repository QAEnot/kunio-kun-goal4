using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

public sealed class FieldCameraTests(ITestOutputHelper output)
{
    [Fact]
    public void EndsAtTargetAndCutsImmediately()
    {
        var camera = new FieldCamera();
        Assert.Equal((30, 21), camera.Follow(30, 21, 3));
        Assert.Equal((32, 20), camera.Follow(36, 18, 3));
        Assert.Equal((34, 19), camera.Follow(36, 18, 3));
        Assert.Equal((36, 18), camera.Follow(36, 18, 3));
        Assert.Equal((320, 80), camera.Follow(320, 80, 2));
        Assert.Equal((318, 81), camera.Follow(316, 82, 2));
        Assert.Equal((316, 82), camera.Follow(316, 82, 2));
        camera.Reset();
        Assert.Equal((318, 80), camera.Follow(318, 80, 2));
    }

    [Theory]
    [InlineData(10, "3", 39)]
    [InlineData(8, "11", 47)]
    public void OnlineNumbersRemainAnchoredNearTheLeftEdge(int player, string label, int lift)
    {
        var camera = new FieldCamera();
        camera.Follow(86, 12, 3);
        var humans = new HumanControl();
        humans.SetObject(1, (byte)player);
        var ram = new byte[ClassicMatch.StateSize];
        ram[0xF0] = 80;
        ram[0xF2] = 18;
        ram[0x314 + player] = 14;
        ram[0x34D + player] = 102;
        var rules = MatchRules.ForNetplay(new MatchConfig(2, 1));
        foreach (int left in new[] { 4, 2, 0 })
        {
            var (x, y) = camera.Follow(80, 18, 3);
            Assert.Equal(left, WideView.Left(x));
            const int width = ModernView.WideWidth;
            var pixels = new byte[width * ClassicPresentation.FieldLines];
            FieldNumbers.Draw(ram, humans, pixels, width, ClassicPresentation.FieldLines,
                80 - left, 18 - y, compact: true, rules: rules);
            int gx = 14 - left - (label.Length * 4 - 1) / 2, gy = 102 - y - lift;
            foreach (char digit in label)
            {
                var glyph = Hud.TinyDigits[digit - '0'];
                for (int row = 0; row < Hud.TinyHeight; row++)
                    for (int col = 0; col < Hud.TinyWidth; col++)
                        Assert.Equal((glyph[row] & (4 >> col)) != 0, pixels[(gy + row) * width + gx + col] == Hud.Text);
                gx += 4;
            }
        }
    }

    [SkippableTheory]
    [InlineData(20, ClassicViewRule.Wide)]
    [InlineData(30, ClassicViewRule.Wide)]
    [InlineData(60, ClassicViewRule.Wide)]
    [InlineData(20, ClassicViewRule.Classic)]
    [InlineData(30, ClassicViewRule.Fill)]
    public void CameraPacing(int fps, ClassicViewRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(0, 0, simulationFps: fps, viewRule: rule);
        var start = MatchStarter.Start(config, rom, 0x2468);
        var pads = new byte[start.Extended ? 12 : 4];
        bool fill = rule == ClassicViewRule.Fill;
        int w = fill ? 480 : ModernView.Width(rule), h = fill ? 270 : ModernView.Height(rule);
        int height = fill ? h - ModernView.HudBand : ClassicPresentation.FieldLines;
        int steps = rule == ClassicViewRule.Wide ? 240 : 96;
        var raw = new List<int>();
        var shown = new List<int>();
        var original = new Queue<(int X, int Y, byte[] Pixels)>();

        (ClassicPresentation View, Hud Hud, byte[] Ram) Source(bool smooth)
        {
            var ram = start.Ram.ToArray();
            var view = new ClassicPresentation(LocalAssets.Rom!.Chr)
            {
                Field = new FieldLayer(), Sprites = new SpriteLayer(), ConsoleFieldLines = false, SmoothCamera = smooth
            };
            view.StepState.Rules = new MatchRules(config, false);
            view.StepState.Humans = start.Humans();
            view.StepState.Teams = start.Teams;
            view.StepState.ViewRule = config.ViewRule;
            view.InterruptsFromState(ram);
            var hud = new Hud(_ => new byte[8], new HudLabels());
            ModernView.Attach(view, hud);
            return (view, hud, ram);
        }

        void Observe(ClassicPresentation view, Hud hud, PpuFrame frame)
        {
            if (!view.FieldViewRendered || view.FrameRam[0x59] != 2) return;
            var canvas = new byte[w * h];
            if (fill) ModernView.Compose(view, frame, canvas, w, h, hud);
            else ModernView.Compose(view, frame, canvas, hud);
            (int x, int y) = fill
                ? ModernView.DrawnOrigin(view.DrawCamera.X, view.DrawCamera.Y, w, height)
                : (view.FieldViewX, view.FieldViewY);
            if (!view.SmoothCamera)
            {
                raw.Add(x);
                original.Enqueue((x, y, canvas));
                return;
            }

            shown.Add(x);
            var before = original.Dequeue();
            Assert.True(canvas.AsSpan(height * w).SequenceEqual(before.Pixels.AsSpan(height * w)), "HUD changed");
            int dx = x - before.X, dy = y - before.Y;
            // Keep away from the original left mask and sprite clipping at the viewport edge.
            for (int row = 16; row < height - 16; row++)
                Assert.True(canvas.AsSpan(row * w + 16, w - 32).SequenceEqual(
                    before.Pixels.AsSpan((row + dy) * w + 16 + dx, w - 32)), "World layers drifted apart");
        }

        var normal = Source(false);
        var smooth = Source(true);
        for (int step = 0; step < steps; step++)
        {
            normal.View.Step(normal.Ram, rom, pads, frame => Observe(normal.View, normal.Hud, frame));
            smooth.View.Step(smooth.Ram, rom, pads, frame => Observe(smooth.View, smooth.Hud, frame));
            Assert.Empty(original);
            Assert.True(normal.Ram.AsSpan().SequenceEqual(smooth.Ram));
        }
        var a = Motion(raw);
        var b = Motion(shown);
        output.WriteLine($"{rule} {fps} Hz {shown.Count} frames. Changes, peak and total speed variation {a} -> {b}");
        Assert.True(b.Variation < a.Variation);
        if (fps < 60)
        {
            Assert.True(b.Moves > a.Moves);
            Assert.True(b.Peak < a.Peak);
        }
    }

    private static (int Moves, int Peak, int Variation) Motion(List<int> path)
    {
        var dx = path.Zip(path.Skip(1), (a, b) => b - a).ToArray();
        return (dx.Count(d => d != 0), dx.Max(Math.Abs), dx.Zip(dx.Skip(1), (a, b) => Math.Abs(b - a)).Sum());
    }
}
