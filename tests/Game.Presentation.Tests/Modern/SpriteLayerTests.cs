using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E11.c: every object's sprites every frame, without the 64 limit, the flicker or the 8-per-line limit.</summary>
public sealed class SpriteLayerTests(ITestOutputHelper output)
{
    /// <summary>The renderer equals the PPU's sprite pass (8-per-line limit off) for random OAM over a random background.</summary>
    [Fact]
    public void RenderEqualsThePpuSpritePass()
    {
        var random = new Random(11);
        var chr = new byte[0x20000];
        random.NextBytes(chr);
        foreach (bool tall in new[] { false, true })
            for (int trial = 0; trial < 20; trial++)
            {
                var state = new PpuState(chr) { SpriteLimit = false, Control = (byte)((tall ? 0x20 : 0) | random.Next(2) << 3), Mask = 0x1E };
                for (int i = 0; i < 6; i++) state.ChrBanks[i] = (byte)random.Next(128);
                random.NextBytes(state.Palette);
                for (int i = 0; i < 0x20; i++) state.Palette[i] &= 0x3F;
                random.NextBytes(state.Oam);
                var frame = new PpuFrame();
                var background = new byte[256 * 240];
                random.NextBytes(background);
                for (int i = 0; i < background.Length; i++)
                {
                    frame.Pixels[i] = (byte)(background[i] & 0x3F);
                    frame.BackgroundOpaque[i] = (background[i] & 0x40) != 0;
                }
                byte[] layer = (byte[])frame.Pixels.Clone();
                for (int line = 0; line < 240; line++) SpriteRenderer.RenderLine(state, frame, line);
                var parts = new List<SpritePart>();
                for (int i = 0; i < 64; i++) parts.Add(new SpritePart(state.Oam[i * 4 + 3], state.Oam[i * 4], state.Oam[i * 4 + 1], state.Oam[i * 4 + 2]));
                SpriteLayer.Render(state, parts, 0, 256, 240, layer, frame.BackgroundOpaque, hideLeft: false);
                Assert.Equal(frame.Pixels, layer);
            }
    }

    /// <summary>Along matches: (1) the classic emission equals the OAM 04:8031 builds; (2) the modern parts, from the list
    /// before the flicker, are never fewer than the classic ones and exceed 64 in crowded frames; (3) in frames without
    /// flicker, drops or limits the modern view equals the classic window of the PPU.</summary>
    [SkippableFact]
    public void ClassicEmissionEqualsOamAndModernDropsNothing()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        int steps = 0, oamChecked = 0, crowded = 0, maxParts = 0, fewer = 0, viewFrames = 0;
        long viewDiff = 0, viewPixels = 0;
        foreach (int seed in new[] { 0x2525, 0x7F37 })
        {
            var options = new ClassicMatchOptions(0, 11, 0x20, 1, (ushort)seed, new ClassicMatchEnvironment(0, 0, 0, 0, 0, 0, 0, 0));
            byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
            var sprites = new SpriteLayer { BuildClassic = true };
            var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = sprites };
            p.State.SpriteLimit = false;
            p.InterruptsFromState(ram);
            var random = new Random(seed);
            byte[] pads = new byte[4];
            for (int step = 0; step < 3000; step++, steps++)
            {
                for (int k = 0; k < 2; k++) if (random.Next(4) == 0) pads[k] = (byte)(random.Next(256) & 0xDF);
                long stepPixels = 0, stepDiff = 0;
                int stepFrames = 0;
                p.Step(ram, rom, pads, frame =>
                {
                    if (!p.FieldViewRendered || !p.State.BackgroundEnabled) return;
                    stepFrames++;
                    for (int y = 0; y < ClassicPresentation.FieldLines; y++)
                        for (int x = 8; x < 256 - (p.FieldViewX & 31); x++)
                        {
                            if (p.FieldViewY + y < 32) continue;                 // rows 0-3 (E11.b)
                            int i = y * 256 + x;
                            if (p.FieldPixels[i] != frame.Pixels[y * PpuFrame.Width + x] && p.ViewPixels[i] == p.FieldPixels[i]) continue;   // background-only difference (E11.b artefacts)
                            stepPixels++;
                            if (p.ViewPixels[i] != frame.Pixels[y * PpuFrame.Width + x]) stepDiff++;
                        }
                });
                IReadOnlyList<SpritePart> classic = sprites.ClassicParts, modern = sprites.Parts;
                maxParts = Math.Max(maxParts, modern.Count);
                if (modern.Count < classic.Count) fewer++;
                if (classic.Count >= 64) crowded++;
                if (classic.Count < 64 && classic.Count > 0 && ram[0x466] == 0 && ram[0x58] == 0)
                {
                    oamChecked++;
                    for (int k = 0; k < classic.Count; k++)
                    {
                        int slot = (63 - k) * 4;
                        Assert.Equal(classic[k].Y, ram[0x200 + slot]);
                        Assert.Equal(classic[k].Tile, ram[0x201 + slot]);
                        Assert.Equal(classic[k].Attributes, ram[0x202 + slot]);
                        Assert.Equal(classic[k].X, ram[0x203 + slot]);
                    }
                }
                // Frames where the classic OAM holds the same parts in the same order as the modern list: no flicker
                // reordering, no wrap drop, under 64.
                bool same = classic.Count == modern.Count && classic.Count < 64 && ram[0x466] == 0;
                for (int k = 0; same && k < classic.Count; k++)
                {
                    SpritePart a = classic[k], b = modern[modern.Count - 1 - k];
                    same = a.X == b.X && a.Y == b.Y && a.Tile == b.Tile && a.Attributes == b.Attributes;
                }
                if (same) { viewFrames += stepFrames; viewPixels += stepPixels; viewDiff += stepDiff; }
            }
        }
        output.WriteLine($"{steps} steps, OAM compared in {oamChecked}, {crowded} steps at the 64 limit, most modern parts {maxParts}, modern fewer than classic {fewer}; view: {viewFrames} frames, {viewDiff} of {viewPixels} pixels differ");
        Assert.True(viewFrames > 1000);
        Assert.Equal(0, viewDiff);
        Assert.True(oamChecked > 1000);
        Assert.Equal(0, fewer);
    }

    /// <summary>Paused ($5C bit 7) the original keeps its OAM, so the players stay on screen: the parts of the last build are kept.</summary>
    [SkippableFact]
    public void PauseKeepsTheLastParts()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, 0, 0, 0, 0, 0, 0, 0));
        byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        var sprites = new SpriteLayer { BuildClassic = true };
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = sprites };
        p.InterruptsFromState(ram);
        byte[] pads = new byte[4];
        for (int step = 0; step < 600 && sprites.Parts.Count < 12; step++) p.Step(ram, rom, pads, _ => { });
        Assert.True(sprites.Parts.Count >= 12, $"{sprites.Parts.Count} parts");
        SpritePart[] before = sprites.Parts.ToArray(), classic = sprites.ClassicParts.ToArray();
        ram[0x5C] |= 0x80;
        sprites.Build(ram, rom);
        Assert.Equal(before, sprites.Parts);
        Assert.Equal(classic, sprites.ClassicParts);
    }

    /// <summary>Under Wide the parts include objects in the margins (screen X outside 0..255 of the original window) and
    /// the view with sprites is 416 px wide.</summary>
    [SkippableFact]
    public void WideViewDrawsObjectsInTheMargins()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, 0, 0, 0, 0, 0, 0, 0));
        byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
        p.StepState.ViewRule = ClassicViewRule.Wide;
        p.InterruptsFromState(ram);
        var random = new Random(3);
        byte[] pads = new byte[4];
        int margin = 0, frames = 0, drawnInMargin = 0;
        for (int step = 0; step < 3000; step++)
        {
            if (random.Next(4) == 0) pads[0] = (byte)(random.Next(256) & 0xDF);
            p.Step(ram, rom, pads, _ =>
            {
                if (!p.FieldViewRendered) return;
                frames++;
                Assert.Equal(WideView.Width * ClassicPresentation.FieldLines, p.ViewPixels.Length);
                for (int y = 0; y < ClassicPresentation.FieldLines; y++)
                    for (int x = 0; x < WideView.Width; x++)
                    {
                        int screen = x - ((ram[0xEC] | ram[0xED] << 8) - p.FieldViewX);
                        if ((screen < 0 || screen > 255) && p.ViewPixels[y * WideView.Width + x] != p.FieldPixels[y * WideView.Width + x]) drawnInMargin++;
                    }
            });
            foreach (SpritePart part in p.Sprites!.Parts) if (part.X < 0 || part.X > 255) margin++;
        }
        output.WriteLine($"{frames} wide frames, {margin} parts in the margins, {drawnInMargin} sprite pixels drawn there");
        Assert.True(margin > 0);
        Assert.True(drawnInMargin > 0);
    }
}
