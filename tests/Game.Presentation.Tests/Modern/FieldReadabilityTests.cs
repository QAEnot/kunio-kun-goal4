using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E14.k: the minimap's markings on every surface, and the right penalty area's junction drawn as a line in the 16:9 view.</summary>
public sealed class FieldReadabilityTests(ITestOutputHelper output)
{
    // Collect the HUD and palette from a live match, including its initial fade.
    private static (Hud Hud, byte[] Palette) Play(FieldSurface surface, int humidity)
    {
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 1, surface: surface, humidity: humidity);
        byte[] ram = MatchStarter.Start(config, rom, 0x1234).Ram.ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
        p.StepState.ViewRule = ClassicViewRule.Wide;
        p.StepState.Rules = new MatchRules(config);
        p.InterruptsFromState(ram);
        var hud = new Hud(_ => new byte[8], new HudLabels());
        var palette = new byte[16];
        p.FieldRendered = (layer, ppu) =>
        {
            hud.Follow(layer, ppu);
            for (int i = 0; i < 16; i++) palette[i] = ppu.PaletteColor(i);
        };
        byte[] pads = new byte[4];
        for (int step = 0; step < 700 && palette[1] < 0x30; step++) p.Step(ram, rom, pads, _ => { });
        Assert.Equal(1, hud.MapUpdates);
        return (hud, palette);
    }

    [SkippableTheory]
    [InlineData(FieldSurface.Grass, 0)]
    [InlineData(FieldSurface.Grass, 60)]
    [InlineData(FieldSurface.Ground, 0)]
    [InlineData(FieldSurface.Ground, 60)]
    [InlineData(FieldSurface.Sand, 0)]
    public void MapShowsTheMarkingsOnADimmedField(FieldSurface surface, int humidity)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        (Hud hud, byte[] palette) = Play(surface, humidity);
        byte[] map = hud.Map.ToArray();
        byte line = palette[1];                                                // the field palette's line colour: $30 or $37
        int lines = map.Count(b => b == line);
        output.WriteLine($"{surface} {humidity}: line {line:X2} x {lines}; " + string.Join(" ", map.GroupBy(b => b).Select(g => $"{g.Key:X2}={g.Count()}")));
        Assert.InRange(lines, 400, 1500);
        // Only grass has two tones. No bright stand, water or texture pixels.
        Assert.Equal(surface == FieldSurface.Grass ? 3 : 2, map.Distinct().Count());
        Assert.True(map.Count(b => b == palette[0]) < map.Length / 2, $"{palette[0]:X2} not dimmed");
        Assert.DoesNotContain(map, b => b != line && b >= 0x30);
    }

    [SkippableTheory]
    [InlineData(FieldSurface.Grass)]
    [InlineData(FieldSurface.Ground)]
    public void MapIgnoresPuddlesAndStormFlashes(FieldSurface surface)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var dry = Play(surface, 0).Hud;
        var wet = Play(surface, 60).Hud;
        Assert.Equal(dry.Map.ToArray(), wet.Map.ToArray());

        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var ram = MatchStarter.Start(new MatchConfig(1, 1, surface: surface), rom, 0x1234).Ram.ToArray();
        var layer = new FieldLayer();
        var ppu = new PpuState(LocalAssets.Rom.Chr);
        layer.Load(ram, rom);
        ram[0x5F1] ^= 0xFF;
        layer.UpdateMap(ram, rom);
        Array.Fill(ppu.Palette, (byte)0x30);
        wet.Follow(layer, ppu);
        Assert.Equal(1, wet.MapUpdates);
        Assert.Equal(dry.Map.ToArray(), wet.Map.ToArray());
    }

    [SkippableTheory]
    [InlineData(256, 1, 4, 50)]
    [InlineData(416, 2, 3, 43)]
    [InlineData(640, 2, 3, 43)]
    public void GrassHasCleanSymmetricLinesAndHorizontalBands(int width, int inset, int top, int bottom)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var hud = Play(FieldSurface.Grass, 60).Hud;
        var ram = new byte[ClassicMatch.StateSize];
        ram.AsSpan(0x74, 13).Fill(0x7F);
        var panel = new byte[width * Hud.HeightFor(width)];
        hud.Render(ram, new ClassicStepState(), panel, width, 0);
        byte At(int x, int y) => panel[(inset + y) * width + (width - Hud.MapWidth) / 2 + x];
        int changes = 0;
        for (int y = top; y <= bottom; y++)
        {
            Assert.Equal(Hud.Frame, At(64, y));
            Assert.Equal(Hud.Frame, At(5, y));
            for (int x = 1; x < Hud.MapWidth; x++)
            {
                byte ink = At(x, y);
                Assert.Equal(ink, At(Hud.MapWidth - x, y));
                Assert.Equal(ink == Hud.Frame, At(x, top + bottom - y) == Hud.Frame);
                if (y == top || y == bottom) Assert.Equal(x >= 5 && x <= 123, ink == Hud.Frame);
                else if (ink != Hud.Frame) Assert.Equal(At(32, y), ink);
            }
            if (y > top + 1 && y < bottom && At(32, y) != At(32, y - 1)) changes++;
        }
        Assert.InRange(changes, 14, 16);
    }

    /// <summary>Along a match on every surface, with the camera on both halves (both CHR banks): neither junction cell is ever drawn as
    /// the framed square, and both banks occurred (in one of them each junction's own tile is the square).</summary>
    [SkippableTheory]
    [InlineData(FieldSurface.Grass)]
    [InlineData(FieldSurface.Ground)]
    [InlineData(FieldSurface.Sand)]
    public void PenaltyJunctionsAreNeverTheFramedSquare(FieldSurface surface)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 1, surface: surface);
        byte[] ram = MatchStarter.Start(config, rom, 0x1234).Ram.ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
        p.StepState.ViewRule = ClassicViewRule.Wide;
        p.StepState.Rules = new MatchRules(config);
        p.InterruptsFromState(ram);
        var cell = new byte[64];
        int leftFrames = 0, rightFrames = 0, checks = 0;
        p.FieldRendered = (layer, ppu) =>
        {
            int pb = (ppu.Control & 0x10) << 8;
            if (FieldLayer.IsFrame(ppu, pb, FieldLayer.LeftJunctionTile)) leftFrames++;
            if (FieldLayer.IsFrame(ppu, pb, FieldLayer.RightJunctionTile)) rightFrames++;
            foreach (int column in new[] { FieldLayer.LeftJunctionColumn, FieldLayer.RightJunctionColumn })
            {
                layer.Render(ppu, column * 8, FieldLayer.JunctionRow * 8, 8, 8, cell);
                bool frame = true;
                for (int i = 0; i < 8 && frame; i++)
                    frame = cell[i] == cell[0] && cell[56 + i] == cell[0] && cell[i * 8] == cell[0] && cell[i * 8 + 7] == cell[0];
                frame &= cell[27] != cell[0];                                    // something else inside (not a blank cell)
                Assert.False(frame, $"junction column {column} drawn as a square");
                checks++;
            }
        };
        var random = new Random(3);
        byte[] pads = new byte[4];
        for (int step = 0; step < 6000; step++)
        {
            if (random.Next(4) == 0) pads[0] = (byte)(random.Next(2) == 0 ? 0x01 : random.Next(256) & 0xCF);
            p.Step(ram, rom, pads, _ => { });
        }
        output.WriteLine($"{surface}: {checks} checks; $8E a frame in {leftFrames} frames, $8F in {rightFrames}");
        Assert.True(leftFrames > 0 && rightFrames > 0, $"both banks: {leftFrames} / {rightFrames}");
    }
}
