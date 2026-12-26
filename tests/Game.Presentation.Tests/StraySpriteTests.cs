using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

public sealed class StraySpriteTests(ITestOutputHelper output)
{
    [Fact]
    public void PendingEffectsDoNotImportObjectSprites()
    {
        byte[] ram = new byte[ClassicRam.Size];
        ram[0x200] = 100;
        ram[0x203] = 128;
        var weather = new WideWeather();
        var parts = new List<SpritePart>();
        foreach (ClassicViewRule view in Enum.GetValues<ClassicViewRule>())
            for (int effect = 1; effect <= 6; effect++)
            {
                ram[0x466] = (byte)(effect | 0x80);
                weather.AddParts(ram, view, 0, 0, parts);
                Assert.Empty(parts);
            }
    }

    [Theory]
    [InlineData(1)] // lightning
    [InlineData(3)] // classic tornado
    [InlineData(5)] // left and right goalpost effects
    [InlineData(6)]
    public void ObjectBuildCannotReplaceTheWeatherUntilTheNextNmi(byte effect)
    {
        var ram = new byte[ClassicRam.Size];
        ram[0x466] = effect;
        var weather = new WideWeather();
        var parts = new List<SpritePart>();
        // A genuine effect at screen centre must survive an object writing the same slot.
        ram[0x200] = 100;
        ram[0x201] = 7;
        ram[0x202] = 1;
        ram[0x203] = 128;
        weather.BeforeSpriteBuild(ram);
        ram[0x201] = 23;
        weather.AddParts(ram, false, 0, parts);
        Assert.Equal(new SpritePart(128, 100, 7, 1), parts[0]);
        Assert.Equal(23, ram[0x201]);

        weather.BeforeWeatherUpdate(ram);
        ram[0x201] = 8;
        parts.Clear();
        weather.AddParts(ram, false, 0, parts);
        Assert.Equal(new SpritePart(128, 100, 8, 1), parts[0]);
    }

    // Snapshot-backed steps follow the net client's redraw path. Continuous steps use local RAM.
    [SkippableTheory]
    [InlineData(ClassicViewRule.Classic, 20, false)]
    [InlineData(ClassicViewRule.Wide, 30, true)]
    [InlineData(ClassicViewRule.Fill, 60, true)]
    [InlineData(ClassicViewRule.Wide, 20, false)]
    public void LightningUsesWeatherSlotsEvenWhenObjectsFillOam(ClassicViewRule view, int fps, bool restore)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var cfg = new MatchConfig(team0: 3, team1: 5, lightning: 3, rain: view == ClassicViewRule.Fill ? 4 : 0, viewRule: view, simulationFps: fps);
        var start = MatchStarter.Start(cfg, rom, 7);
        var match = new ClassicMatch(rom, start.Ram) { Rules = new MatchRules(cfg), ViewRule = view };
        var p = new ClassicPresentation(LocalAssets.Rom.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer(), ConsoleFieldLines = false };
        p.StepState.Rules = new MatchRules(cfg);
        p.StepState.ViewRule = view;
        var ram = start.Ram.ToArray();
        p.InterruptsFromState(ram);
        var random = new Random(11);
        var pads = new byte[4];
        int collisions = 0, visible = 0, frames = 0;
        var prior = new byte[12 * 4];
        for (int step = 0; step < 1900 && collisions < 3; step++)
        {
            if (step % 8 == 0) { pads[0] = (byte)random.Next(256); pads[1] = (byte)random.Next(256); }
            if (restore) ClassicMatch.LoadSnapshot(match.SaveState(), ram, p.StepState);
            ram.AsSpan(0x200, prior.Length).CopyTo(prior);
            match.Step(pads);
            p.Quiet = match.Ram[0x466] != 1 && ram[0x466] != 1;
            int frame = 0;
            p.Step(ram, rom, pads, _ =>
            {
                if (!p.FieldViewRendered || ram[0x466] is not (1 or 0x81)) return;
                var slots = ram.AsSpan(0x200, prior.Length);
                bool first = frame++ == 0;
                if (first && ram[0x466] == 1 && !slots.SequenceEqual(prior)) collisions++;
                // The first picture precedes the weather update. Later ones use the new NMI output.
                ReadOnlySpan<byte> expected = first ? prior : slots;
                var parts = new List<SpritePart>();
                if (ram[0x466] == 1)
                    for (int i = 0; i < expected.Length; i += 4)
                        parts.Add(new SpritePart(expected[i + 3], expected[i], expected[i + 1], expected[i + 2]));
                var actual = new List<SpritePart>();
                p.Weather.AddParts(ram, view, p.FieldViewX, p.FieldViewY, actual);
                Assert.Equal(parts, actual);
                visible += parts.Count(s => s.Y < p.FieldViewHeight);
                frames++;
                parts.AddRange(p.Sprites.Parts);
                byte[] clean = (byte[])p.FieldPixels.Clone();
                int dx = (ram[0xEC] | ram[0xED] << 8) - p.FieldViewX;
                int dy = (ram[0xEE] | ram[0xEF] << 8) - p.FieldViewY;
                SpriteLayer.Render(p.State, parts, dx, dy, p.FieldViewWidth, p.FieldViewHeight, clean, p.FieldOpaque,
                    view == ClassicViewRule.Classic && (p.State.Mask & 4) == 0, null, null, null);
                Assert.True(clean.AsSpan().SequenceEqual(p.ViewPixels), $"Step {step}, frame {frame}");
            });
        }
        output.WriteLine($"{frames} lightning frames, {collisions} OAM collisions, {visible} visible parts");
        Assert.True(collisions > 0 && visible > 0);
    }
}
