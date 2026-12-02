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
    // A match of the new menus on <surface> until the field is lit; the HUD and the whole field picked up at the last field frame.
    private static (Hud Hud, byte[] Field, byte[] Palette) Play(FieldSurface surface, int humidity)
    {
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 1, surface: surface, humidity: humidity);
        byte[] ram = MatchStarter.Start(config, rom, 0x1234).Ram.ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
        p.StepState.ViewRule = ClassicViewRule.Wide;
        p.StepState.Rules = new MatchRules(config);
        p.InterruptsFromState(ram);
        var hud = new Hud(_ => new byte[8], new HudLabels());
        var field = new byte[FieldLayer.Width * FieldLayer.Height];
        var palette = new byte[16];
        p.FieldRendered = (layer, ppu) =>
        {
            hud.Follow(layer, ppu);
            layer.Render(ppu, 0, 0, FieldLayer.Width, FieldLayer.Height, field);
            for (int i = 0; i < 16; i++) palette[i] = ppu.PaletteColor(i);
        };
        byte[] pads = new byte[4];
        for (int step = 0; step < 700; step++) p.Step(ram, rom, pads, _ => { });
        return (hud, field, palette);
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
        (Hud hud, _, byte[] palette) = Play(surface, humidity);
        byte[] map = hud.Map.ToArray();
        byte line = palette[1];                                                // the field palette's line colour: $30 or $37
        int lines = map.Count(b => b == line);
        output.WriteLine($"{surface} {humidity}: line {line:X2} x {lines}; " + string.Join(" ", map.GroupBy(b => b).Select(g => $"{g.Key:X2}={g.Count()}")));
        Assert.InRange(lines, 400, 1500);                                       // the lines, not the whole field (5888 tiles)
        // The bare field one row darker than on screen: its colour is not the majority any more, and nothing but the lines is in the
        // brightest row (wet grass: light patches $3A -> $2A).
        Assert.True(map.Count(b => b == palette[0]) < map.Length / 2, $"{palette[0]:X2} not dimmed");
        Assert.DoesNotContain(map, b => b != line && b >= 0x30);
    }

    [SkippableFact]
    public void RightPenaltyJunctionIsTheLeftOneMirrored()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        (_, byte[] field, _) = Play(FieldSurface.Grass, 0);
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                int left = (FieldLayer.JunctionRow * 8 + y) * FieldLayer.Width + 29 * 8 + 7 - x;
                int right = (FieldLayer.JunctionRow * 8 + y) * FieldLayer.Width + FieldLayer.JunctionColumn * 8 + x;
                Assert.Equal(field[left], field[right]);
            }
    }
}
