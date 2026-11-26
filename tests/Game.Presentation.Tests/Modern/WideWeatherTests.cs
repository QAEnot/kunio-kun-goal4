using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E11.h: weather over the whole 16:9 view, without the 30 Hz alternation of the precipitation.</summary>
public sealed class WideWeatherTests(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PrecipitationCoversTheViewWithTheOriginalDensity(int rain)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, 0, 0, rain, 2, 0, 0, 0));
        byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
        p.StepState.ViewRule = ClassicViewRule.Wide;
        p.InterruptsFromState(ram);
        var random = new Random(rain);
        byte[] pads = new byte[4];
        var effects = new SortedDictionary<int, int>();
        int missing = 0;
        long centre = 0, margins = 0, marginWidth = 0, frames = 0, oamChecked = 0;
        var parts = new List<SpritePart>();
        for (int step = 0; step < 2000; step++)
        {
            if (random.Next(4) == 0) pads[0] = (byte)(random.Next(256) & 0xDF);
            p.Step(ram, rom, pads, _ =>
            {
                int effect = ram[0x466];
                effects[effect] = effects.GetValueOrDefault(effect) + 1;
                if (!p.FieldViewRendered || (effect != 2 && effect != 4)) return;
                parts.Clear();
                p.Weather.AddParts(ram, true, p.FieldViewX, parts);
                int camera = ram[0xEC] | ram[0xED] << 8, left = p.FieldViewX - camera, right = left + WideView.Width;
                // Every OAM weather sprite the original wrote this frame is among the first set's parts.
                int written = ram[0x5E3] == 0 ? 0 : Math.Min(12, (int)ram[0x5E3]);
                for (int i = 0; i < written; i++)
                {
                    if (ram[0x200 + i * 4] >= 0xF0) continue;
                    var o = new SpritePart(ram[0x203 + i * 4], ram[0x200 + i * 4], ram[0x201 + i * 4], ram[0x202 + i * 4]);
                    if (!parts.Exists(q => q.X == o.X && q.Y == o.Y && q.Tile == o.Tile && q.Attributes == o.Attributes))
                    {
                        if (missing++ < 8) output.WriteLine($"  missing slot {i}: X {o.X} Y {o.Y} tile {o.Tile:X2} attr {o.Attributes:X2}; effect {effect} wind {ram[0x140]:X2} 3AC {ram[0x3AC]} 5E3 {ram[0x5E3]}; particle X {ram[0x100 + i]} Y {ram[0x10C + i]} 118 {ram[0x118 + i]:X2}");
                        continue;
                    }
                    oamChecked++;
                }
                if (ram[0x3AC] == 0 || p.Weather.SecondSetEffect != effect) return;
                frames++;
                foreach (SpritePart q in parts)
                {
                    if (q.Y >= 0xF0 || q.X < left || q.X >= right) continue;
                    if (q.X >= 0 && q.X < 256) centre++; else margins++;
                }
                marginWidth += WideView.Width - 256;
            });
        }
        double centreDensity = frames == 0 ? 0 : (double)centre / (frames * 256), marginDensity = marginWidth == 0 ? 0 : (double)margins / marginWidth;
        output.WriteLine($"rain {rain}: effects {string.Join(", ", effects.Select(e => $"${e.Key:X2}×{e.Value}"))}; {frames} frames, drops per px centre {centreDensity:F4} margins {marginDensity:F4}; {oamChecked} OAM drops found");
        Assert.Equal(0, missing);
        if (frames == 0) return;
        Assert.True(oamChecked > 0);
        Assert.InRange(marginDensity / centreDensity, 0.75, 1.25);
    }

    /// <summary>A tornado in the right margin: the original hides its particles (outside 256 px); the wide view shows
    /// them around object 13's real screen X.</summary>
    [Fact]
    public void TornadoInTheMarginIsDrawnAroundItsObject()
    {
        var ram = new byte[ClassicRam.Size];
        ram[0x466] = 3;
        ram[0x56] = 0xB1;
        ram[0xEC] = 0x00; ram[0xED] = 0x01;                     // camera X $100
        int stormX = 0x100 + 300;                                 // 44 px right of the original window
        ram[0x314 + 13] = (byte)stormX; ram[0x327 + 13] = (byte)(stormX >> 8);
        ram[0x34D + 13] = 0x80;
        ram[0x13D] = (byte)(stormX - 0x100);                      // 01:BBCB's low byte
        for (int i = 0; i < 12; i++) { ram[0x100 + i] = (byte)(ram[0x13D] + i - 6); ram[0x10C + i] = 0x60; }
        var parts = new List<SpritePart>();
        new WideWeather().AddParts(ram, true, WideView.Left(0x100), parts);
        Assert.Equal(12, parts.Count);
        for (int i = 0; i < 12; i++) Assert.Equal(300 + i - 6, parts[i].X);
        parts.Clear();
        new WideWeather().AddParts(ram, false, 0x100, parts);     // 4:3: the OAM as written
        Assert.Equal(12, parts.Count);
    }
}
