using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

public sealed class SurfaceParityTests
{
    [SkippableTheory]
    [InlineData(FieldSurface.Sand, 20)]
    [InlineData(FieldSurface.Sand, 30)]
    [InlineData(FieldSurface.Sand, 60)]
    [InlineData(FieldSurface.Grass, 20)]
    [InlineData(FieldSurface.Ground, 20)]
    public void FootprintSlotsSurviveRestoreAndMatchTheField(FieldSurface surface, int fps)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        bool rain = surface == FieldSurface.Grass;
        var config = new MatchConfig(6, 0, team0: 1, team1: 8, halfSeconds: 120, botSpeed: BotSpeed.Hard,
            surface: surface, humidity: rain ? 100 : 0, rain: rain ? 4 : 0, wind: surface == FieldSurface.Sand ? 4 : 0,
            simulationFps: fps, goalReplays: false);
        var start = MatchStarter.Start(config, rom, 31700);
        var core = start.Match(rom, new MatchRules(config, true));
        core.ViewRule = config.ViewRule;
        var view = new ClassicPresentation(LocalAssets.Rom.Chr)
        {
            Quiet = true, Field = new FieldLayer(), Sprites = new SpriteLayer(), ConsoleFieldLines = false
        };
        view.State.SpriteLimit = false;
        view.StepState.ViewRule = config.ViewRule;
        view.StepState.Rules = new MatchRules(config, true);
        view.StepState.Teams = start.Teams;
        view.StepState.Humans = start.Humans();
        var ram = start.Ram.ToArray();
        view.InterruptsFromState(ram);
        var pads = new byte[12];
        var apu = new ClassicApu();
        int reused = 0;
        for (int step = 1; step <= 320; step++)
        {
            if (step == 22 || step == 120)
            {
                var restored = start.Match(rom, new MatchRules(config, true));
                restored.ViewRule = config.ViewRule;
                restored.LoadState(core.SaveState());
                core = restored;
            }
            byte last = ram[0x5EC];
            // Tap A to start play, then run to the right.
            Array.Fill(pads, (byte)(step < 60 && step % 2 == 0 ? 0x80 : 1));
            core.Step(pads);
            view.Step(ram, rom, pads, null, apu);
            if (last != ram[0x5EC]) reused++;
            Assert.True(core.Ram.Slice(0x5E8, 9).SequenceEqual(ram.AsSpan(0x5E8, 9)),
                $"step {step}, count Core {core.Ram[0x5F0]}, client {ram[0x5F0]}");
            Assert.True(core.Ram.Slice(0x314, 0x200).SequenceEqual(ram.AsSpan(0x314, 0x200)), $"objects at step {step}");
        }
        if (surface != FieldSurface.Ground) Assert.True(reused > 1, $"slot changes {reused}");
    }
}
