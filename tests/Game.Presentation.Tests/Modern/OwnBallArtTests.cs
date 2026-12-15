using Kunio.Game.Core;
using Kunio.Game.Core.Shots;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E27.i: a custom super's own ball art in the match: while the ball flies a custom id with art the modern view leaves the
/// ball's metasprite out and places the art's pixels at the ball's point (where the metasprite was); a classic id, or a custom one
/// without art, draws the original's ball.</summary>
public sealed class OwnBallArtTests(ITestOutputHelper output)
{
    private const int Ball = 12;
    private const string Key = "test/comet";

    // Every look: a 3 x 3 block centred 4 lines above the ball's point, in one RGB colour.
    private static OwnBallArt Art()
    {
        var look = new List<RgbPixel>();
        for (int y = -5; y <= -3; y++)
            for (int x = -1; x <= 1; x++) look.Add(new RgbPixel(x, y, 0xF0, 0x20, 0x10));
        var looks = new List<IReadOnlyList<RgbPixel>>();
        for (int i = 0; i < 256; i++) looks.Add(look);
        var art = new OwnBallArt();
        art.Set(Key, looks);
        return art;
    }

    private static SuperTable Table(string key)
    {
        var phase = new SuperPhase();
        phase.Steps.Add(new SuperStep(3, 0x85));
        var super = new CustomSuper(key);
        super.Phases.Add(phase);
        return new SuperTable(new[] { super });
    }

    [Fact]
    public void LooksResolveByTheMatchsTable()
    {
        OwnBallArt art = Art();
        SuperTable table = Table(Key);
        Assert.True(art.TryLook(table, SuperTable.FirstId, 2, out RgbPixel[] pixels));
        Assert.Equal(9, pixels.Length);
        Assert.False(art.TryLook(table, 0x1D, 2, out _));                       // a classic id
        Assert.False(art.TryLook(null, SuperTable.FirstId, 2, out _));
        Assert.False(art.TryLook(Table("test/other"), SuperTable.FirstId, 2, out _));   // a custom super without art
        var few = new OwnBallArt();
        few.Set(Key, new List<IReadOnlyList<RgbPixel>> { new List<RgbPixel> { new RgbPixel(0, 0, 1, 2, 3) } });
        Assert.True(few.TryLook(table, SuperTable.FirstId, 5, out pixels));       // past the art's looks: nothing drawn (vanishing ball)
        Assert.Empty(pixels);
    }

    [Fact]
    public void PaintPutsTheColoursAtTheirPlaces()
    {
        var rgb = new byte[4 * 3 * 3];
        var art = new List<RgbPixel> { new RgbPixel(12, 21, 9, 8, 7), new RgbPixel(10, 20, 1, 2, 3), new RgbPixel(30, 20, 5, 5, 5) };
        ModernView.PaintArt(art, rgb, 4, 3, 10, 20);
        Assert.Equal(new byte[] { 1, 2, 3 }, rgb.AsSpan(0, 3).ToArray());
        Assert.Equal(new byte[] { 9, 8, 7 }, rgb.AsSpan((1 * 4 + 2) * 3, 3).ToArray());
        Assert.Equal(6, rgb.Count(b => b != 0));                                  // the one outside the picture is left out
    }

    /// <summary>Two presentations step the same match, one with the art; before each step the ball's $050F is a custom id (the
    /// art's super) or classic $03. Custom: the pictures differ only where the original drew the ball (around the art's point),
    /// and the art lands on the canvas where the view put it. Classic: the same pictures, no art.</summary>
    [SkippableTheory]
    [InlineData(ClassicViewRule.Wide, 0)]
    [InlineData(ClassicViewRule.Fill, 0)]
    [InlineData(ClassicViewRule.Wide, 3)]
    public void TheArtReplacesTheBallWhereItWasDrawn(ClassicViewRule rule, int classicId)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, Kunio.Game.Core.Flow.MatchStarter.Mode, 2, 0x2525, new ClassicMatchEnvironment(0, 1, 0x50, 2, 1, 0, 0, 0));
        byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        byte[] twin = ram.ToArray();
        ClassicPresentation With() =>
            new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
        ClassicPresentation p = With(), q = With();
        p.Sprites!.OwnBallArt = Art();
        foreach (ClassicPresentation each in new[] { p, q })
        {
            each.StepState.ViewRule = rule;
            each.StepState.CustomSupers = Table(Key);
            each.InterruptsFromState(ram);
        }
        const int cw = 480, ch = 270;
        var canvasArt = new List<RgbPixel>();
        byte id = (byte)(classicId != 0 ? classicId : SuperTable.FirstId);
        var pads = new byte[4];
        int drawn = 0, differing = 0;
        for (int step = 0; step < 700; step++)
        {
            ram[0x50F] = twin[0x50F] = id;
            p.Step(ram, rom, pads, _ => { });
            q.Step(twin, rom, pads, _ => { });
            Assert.True(ram.AsSpan().SequenceEqual(twin), $"step {step}: the art changed the simulation");
            if (!p.FieldViewRendered) continue;
            if (classicId != 0)
            {
                Assert.Null(p.Sprites.BallArt);
                Assert.Empty(p.ViewArt);
                Assert.True(p.ViewPixels.AsSpan().SequenceEqual(q.ViewPixels), $"step {step}: a classic id's ball changed");
                continue;
            }
            if (p.Sprites.BallArt == null) { Assert.True(p.ViewPixels.AsSpan().SequenceEqual(q.ViewPixels)); continue; }
            if (p.ViewArt.Count == 0) continue;
            drawn++;
            Assert.Equal(9, p.ViewArt.Count);                                     // the whole block (the ball well inside the view)
            int ox = p.ViewArt[4].X, oy = p.ViewArt[4].Y + 4;                     // the centre pixel is (0, -4) from the ball's point
            int width = p.FieldViewWidth;
            for (int i = 0; i < p.ViewPixels.Length; i++)
            {
                if (p.ViewPixels[i] == q.ViewPixels[i]) continue;
                differing++;
                int x = i % width, y = i / width;
                // The original's ball (8 x 8 parts, up to 16 lines) around its point, where the art is drawn instead.
                Assert.True(x >= ox - 9 && x <= ox + 9 && y >= oy - 17 && y <= oy + 1, $"step {step}: ({x},{y}) differs, ball point ({ox},{oy})");
            }
            ModernView.Art(p, cw, ch, canvasArt);
            if (rule == ClassicViewRule.Wide)
            {
                var wide = new List<RgbPixel>();
                ModernView.Art(p, wide);
                Assert.Equal(p.ViewArt.Select(a => (a.X, a.Y)), wide.Select(a => (a.X, a.Y)));
            }
            FillLayout l = ModernView.Layout(cw, ch, rule);
            Assert.All(canvasArt, a => Assert.True(a.X >= l.X && a.X < l.X + l.Width && a.Y >= l.Y && a.Y < l.Y + l.Height));
        }
        output.WriteLine($"{rule} id {id:X2}: art drawn in {drawn} frames, {differing} pixels differ from the original's ball");
        if (classicId == 0)
        {
            Assert.True(drawn > 100, $"art drawn in {drawn} frames");
            Assert.True(differing > 0, "the original's ball never left out");
        }
    }
}
