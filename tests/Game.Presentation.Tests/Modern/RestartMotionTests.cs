using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

public sealed class RestartMotionTests(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData(20, ClassicViewRule.Wide, false, false)]
    [InlineData(30, ClassicViewRule.Wide, false, false)]
    [InlineData(20, ClassicViewRule.Fill, true, true)]
    [InlineData(30, ClassicViewRule.Classic, false, true)]
    [InlineData(30, ClassicViewRule.Fill, true, false, MatchMode.PenaltyTraining)]
    [InlineData(20, ClassicViewRule.Classic, false, false, MatchMode.PenaltyTraining)]
    public void RestartsAnimateWithoutChangingTheMatch(int fps, ClassicViewRule rule, bool online, bool career,
        MatchMode penaltyMode = MatchMode.PenaltyTournament)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        int pans = 0;
        foreach (MatchAction? restart in new MatchAction?[] { MatchAction.ThrowIn, MatchAction.Corner, MatchAction.GoalKick, null })
        {
            bool shootout = restart == null;
            var config = new MatchConfig(0, 0, mode: shootout ? penaltyMode : MatchMode.Minibattle,
                simulationFps: fps, viewRule: rule);
            var start = MatchStarter.Start(config, rom, 0x2468);
            var pads = new byte[start.Extended ? 12 : 4];
            ClassicPresentation View(bool smooth)
            {
                var p = new ClassicPresentation(LocalAssets.Rom!.Chr)
                {
                    Field = new FieldLayer(), Sprites = new SpriteLayer(), ConsoleFieldLines = false,
                    SmoothMotion = smooth, SmoothCamera = true
                };
                p.StepState.ViewRule = config.ViewRule;
                if (smooth) p.LocalFieldSize = rule == ClassicViewRule.Fill ? (480, 220) : (p.FieldViewWidth, p.FieldViewHeight);
                // This fixture has no input producer. Keep the seeded CPU kickoff and penalty.
                if (online) p.StepState.Rules = MatchRules.ForCpuReplay(config, japanCareer: career);
                else if (career)
                {
                    p.StepState.PlayableCareer = true;
                    p.StepState.ClassicSimulationFps = fps;
                    p.StepState.ClassicCareerGroundPass = true;
                }
                else p.StepState.Rules = new MatchRules(config);
                p.StepState.Humans = start.Humans();
                p.StepState.Teams = start.Teams;
                p.StepState.Facts = [];
                p.InterruptsFromState(start.Ram);
                return p;
            }
            var raw = View(false);
            var smooth = View(true);
            var a = start.Ram.ToArray();
            var b = start.Ram.ToArray();
            int step = 0, changed = 0, frames = 0;
            void Advance(bool quiet = false)
            {
                if (online) smooth.BeginNetworkStep(step);
                int phase = a[0x59];
                raw.Quiet = smooth.Quiet = quiet;
                raw.StepState.Facts!.Clear();
                smooth.StepState.Facts!.Clear();
                SpritePart[]? first = null;
                int count = 0;
                raw.Step(a, rom, pads, _ =>
                {
                    first ??= raw.Sprites!.Parts.ToArray();
                    Assert.True(first.SequenceEqual(raw.Sprites!.Parts), "Current changed within one step");
                    count++;
                });
                first = null;
                smooth.Step(b, rom, pads, _ =>
                {
                    count--;
                    if (!smooth.FieldViewRendered || phase != b[0x59] ||
                        (phase is not (1 or 6) && !(shootout && phase is 2 or 3))) return;
                    frames++;
                    var parts = smooth.Sprites!.Parts;
                    if (first == null) first = parts.ToArray();
                    else if (!first.SequenceEqual(parts)) changed++;
                    if (phase == 6 && smooth.DrawCamera != raw.DrawCamera) pans++;
                });
                Assert.Equal(0, count);
                Assert.True(a.AsSpan().SequenceEqual(b), $"RAM changed at {fps} Hz, step {step}, phase {phase}");
                Assert.Equal(raw.StepState.Facts, smooth.StepState.Facts);
                step++;
            }

            Advance();
            Assert.Equal(1, a[0x59]);
            while (a[0x59] == 1 && step < 160) Advance();
            Assert.Equal(2, a[0x59]);
            Assert.Equal(shootout, (a[0x57] & 0x20) != 0);
            Assert.True(frames >= MatchRate.FramesPerStep(fps));
            output.WriteLine($"{fps} Hz {(shootout ? "shootout" : "kickoff")} frames={frames} changed={changed}");
            if (restart is not MatchAction action)
            {
                // The shootout setup fades in without motion. Follow the actual penalty,
                // including the keeper's reaction, until the ball has travelled.
                frames = changed = 0;
                int startKick = step;
                int BallX() => a[0x320] | a[0x333] << 8;
                int initialX = BallX();
                while (a[0x59] is 2 or 3 && step - startKick < 120 && Math.Abs(BallX() - initialX) < 48)
                    Advance();
                output.WriteLine($"{fps} Hz penalty steps={step - startKick} frames={frames} changed={changed}");
                Assert.True(Math.Abs(BallX() - initialX) >= 48, "The penalty did not travel");
                Assert.True(changed > 0, $"No intermediate motion during a penalty at {fps} Hz");
                continue;
            }
            Assert.True(changed > 0, $"No intermediate motion at kickoff at {fps} Hz");

            // Start with a real kickoff pass. Move the released ball just beyond a boundary
            // and select the last touch. Core decides the restart, taker and entire run-up.
            PutOut(a, action, rom);
            PutOut(b, action, rom);
            Advance();
            Assert.Equal(6, a[0x59]);
            Assert.Contains(raw.StepState.Facts!, f => f.Action == restart);
            frames = changed = 0;
            int entered = step;
            while (a[0x59] == 6 && step - entered < 600)
                Advance(quiet: step - entered >= 36 && changed > 0 && pans > 0);
            Assert.Equal(2, a[0x59]);
            output.WriteLine($"{fps} Hz {restart} steps={step - entered} shown={frames} changed={changed}");
            Assert.True(changed > 0, $"No intermediate motion for {restart} at {fps} Hz");
            Advance(); // return to open play, including after a quiet tail
        }
        Assert.True(pans > 0, $"No intermediate restart camera position at {fps} Hz");
    }

    private static void PutOut(byte[] ram, MatchAction restart, ClassicPrgRom rom)
    {
        bool touchline = restart == MatchAction.ThrowIn;
        ram[0x4D6] = restart == MatchAction.Corner ? (byte)0 : (byte)1;
        ram[0x320] = 0x40;
        ram[0x333] = touchline ? (byte)1 : (byte)0;
        ram[0x359] = touchline ? (byte)0x20 : (byte)0x70;
        ram[0x36C] = 0;
        ram[0x50E] = 0xFF;
        ClassicBallBounds.Run(ram, 12, rom);
        Assert.Equal(touchline ? 0x44 : 0x48, ram[0x5C]);
    }
}
