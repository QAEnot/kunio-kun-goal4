using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

public sealed class GoalSpriteTests(ITestOutputHelper output)
{
    private static ResolvedContent Pack()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "artifacts/packs/classic");
        if (!Directory.Exists(path)) path = Path.Combine(LocalAssets.RepositoryRoot, "../../artifacts/packs/classic");
        Skip.IfNot(File.Exists(Path.Combine(path, "manifest.json")), "Local classic pack needed.");
        var pack = ContentPack.LoadSet(path);
        Skip.If(pack.SpriteImage == null || pack.StadiumImage == null || pack.SystemPalette == null, "T358 art needed.");
        return pack;
    }

    [SkippableFact]
    public void CareerResultsKeepSpriteMemoryAndMoveBetweenSteps()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var start = MatchStarter.Start(new MatchConfig(1, 0), rom, 7);
        var a = start.Ram.ToArray();
        a[0x58] = 3;
        a[0x59] = a[0x61F] = a[0x5C] = a[0xF4] = 0;
        var b = a.ToArray();
        ClassicPresentation Results(bool smooth)
        {
            var view = new ClassicPresentation(LocalAssets.Rom!.Chr) { Sprites = new SpriteLayer(), SmoothMotion = smooth };
            view.StepState.PlayableCareer = true;
            view.InterruptsFromState(a);
            return view;
        }
        var old = Results(false);
        var next = Results(true);
        int changes = 0;
        byte[] pads = [1, 0, 0, 0];
        for (int step = 0; step < 70 && a[0x59] <= 1; step++)
        {
            old.Step(a, rom, pads, null);
            byte[]? first = null;
            next.Step(b, rom, pads, frame =>
            {
                first ??= frame.Pixels.ToArray();
                if (!first.AsSpan().SequenceEqual(frame.Pixels)) changes++;
            });
            Assert.Equal(a, b);
            Assert.Equal(old.State.Oam, next.State.Oam);
        }
        Assert.True(changes > 0);
    }

    [SkippableTheory]
    [InlineData(20, 5, true)]
    [InlineData(20, 5, true, true, true)]
    [InlineData(30, 5, true)]
    [InlineData(60, 5, true)]
    [InlineData(20, 8, true)]
    [InlineData(30, 8, true)]
    [InlineData(20, 5, false)]
    [InlineData(30, 12, false)]
    [InlineData(20, 10, false)]
    [InlineData(20, 5, true, false)]
    public void SmoothStadiumPhasesKeepTheMatchAndPoseClock(int fps, int scene, bool themed, bool camera = true, bool opposite = false)
    {
        var pack = Pack();
        var config = new MatchConfig(1, 1, team0: scene == 10 ? 0 : 3, team1: 5, simulationFps: fps);
        var start = MatchStarter.Start(config, pack.Rom, 7);
        var pads = new byte[start.Extended ? 12 : 4];
        ClassicPresentation Picture(bool smooth)
        {
            var p = new ClassicPresentation(pack.PresentationChr!)
            {
                Field = new FieldLayer(), Stadium = themed ? MatchBannerTests.Art(pack) : null,
                SmoothMotion = smooth, SmoothCamera = camera, ConsoleFieldLines = false,
                LocalFieldSize = (WideView.Width, WideView.FieldLines),
                Sprites = new SpriteLayer { Players = themed
                    ? T358Players.WithDefaultKits(T358SpriteImage.Parse(pack.SpriteImage!), pack.SystemPalette!) : null }
            };
            p.StepState.ViewRule = config.ViewRule;
            p.StepState.Rules = MatchRules.ForNetplay(config);
            p.StepState.Teams = start.Teams;
            p.StepState.Humans = start.Humans();
            p.InterruptsFromState(start.Ram);
            return p;
        }

        var a = start.Ram.ToArray();
        var b = start.Ram.ToArray();
        var normal = Picture(false);
        var smooth = Picture(true);
        bool entered = false;
        int stadium = 0, pitch = 0, pans = 0, regularPans = 0, moving = 0;
        int? lastX = null, lastRegular = null;
        var runner = new List<int>();
        var previous = new byte[PpuFrame.Width * PpuFrame.Height];
        var endpoint = new byte[previous.Length];
        for (int step = 0; step < 450 && stadium < 120; step++)
        {
            if (!entered && a[0x59] == 2 && (a[0x492] & 0x40) == 0)
            {
                entered = true;
                foreach (var ram in new[] { a, b })
                {
                    if (scene == 5)
                    {
                        // Keep the net and the moving ball in view at both ends.
                        bool left = fps == 30 || opposite;
                        ram[0x320] = left ? (byte)0x60 : (byte)0xA0;
                        ram[0x333] = left ? (byte)0 : (byte)3;
                        ram[0xF0] = left ? (byte)0x40 : (byte)0xC0;
                        ram[0xF1] = left ? (byte)0 : (byte)2;
                        ClassicCamera.Apply(ram);
                        ClassicBallBounds.Goal(ram, 12, pack.Rom);
                    }
                    else
                    {
                        // Enter the real screen loader for half-time, victory or a draw.
                        ram[0x5C] = 0;
                        ram[0x52A] = scene == 10 || scene == 8 && fps == 30 ? (byte)1 : (byte)0;
                        ram[0x52B] = (byte)(1 - ram[0x52A]);
                        ram[0x3AD] = 0x8C;
                        ram[0x59] = (byte)(scene - 1);
                    }
                }
            }
            pads[0] = pads[1] = (byte)(a[0x59] == 1 && step % 8 == 0 ? 0x80 : 0);
            if (a[0x59] is 8 or 12 && stadium == 60)
            {
                // Both figures can stand still for the entire fade. Start the real
                // score-screen jump handler after the loader has initialized the actor.
                int actor = (a[0x52A] & 1) != 0 ? 0 : 1;
                a[0x459 + actor] = b[0x459 + actor] = 8;
            }
            int calls = 0;
            normal.Step(a, pack.Rom, pads, f =>
            {
                calls++;
                if (!normal.StadiumRendered || a[0x59] != scene) return;
                if (lastRegular.HasValue && normal.StadiumScrollX != lastRegular) regularPans++;
                lastRegular = normal.StadiumScrollX;
                f.Pixels.CopyTo(endpoint, 0);
            });
            SpritePart[]? parts = null;
            int index = 0;
            smooth.Step(b, pack.Rom, pads, f =>
            {
                calls--;
                if (smooth.FieldViewRendered && b[0x59] == 3)
                {
                    parts ??= smooth.Sprites!.Parts.ToArray();
                    if (!parts.SequenceEqual(smooth.Sprites!.Parts)) pitch++;
                }
                if (!smooth.StadiumRendered || b[0x59] != scene) return;
                if (lastX.HasValue && smooth.StadiumScrollX != lastX) pans++;
                lastX = smooth.StadiumScrollX;
                if (index++ > 0 && !previous.AsSpan().SequenceEqual(f.Pixels)) moving++;
                f.Pixels.CopyTo(previous, 0);
                stadium++;
                if (scene == 5 && themed && fps == 20 && camera && stadium is >= 57 and <= 60)
                {
                    // Same T358 running pose throughout this step. Measure the
                    // visible left edge so changes of animation cannot mask a reversal.
                    int edge = PpuFrame.Width;
                    for (int p = 0; p < f.Pixels.Length; p++)
                        if (f.Pixels[p] >= T358Players.FirstColour) edge = Math.Min(edge, p % PpuFrame.Width);
                    Assert.True(edge < PpuFrame.Width);
                    runner.Add(edge);
                }
            });
            Assert.Equal(0, calls);
            Assert.True(a.AsSpan().SequenceEqual(b), $"Match RAM differs at step {step}");
            Assert.Equal(normal.GoalBandFrame, smooth.GoalBandFrame);
            if (index > 0 && scene == 5 && themed)
            {
                Assert.Equal(normal.StadiumScrollX, smooth.StadiumScrollX);
                Assert.True(endpoint.AsSpan().SequenceEqual(previous), $"Run endpoint differs at step {step}");
            }
        }
        output.WriteLine($"scene={scene} themed={themed} fps={fps} pitch={pitch} frames={stadium} changes={moving} pans={regularPans}->{pans}");
        Assert.True(stadium >= 60);
        if (scene == 5 && themed && fps == 20 && camera)
        {
            Assert.Equal(4, runner.Count);
            int travel = runner.Zip(runner.Skip(1), (a, b) => Math.Abs(b - a)).Sum();
            Assert.True(travel == Math.Abs(runner[^1] - runner[0]), $"Runner reversed at {string.Join(",", runner)}");
        }
        if (fps == 60) return;
        if (scene == 5) Assert.True(pitch > 0);
        Assert.True(moving > 0);
        if (!camera) Assert.Equal(regularPans, pans);
        else if (scene == 5 && themed) Assert.True(pans > regularPans);
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DryGoalsShowOnlyTheExpectedFiguresAcrossQuietScreenLoads(bool skip)
    {
        var pack = Pack();
        var config = new MatchConfig(1, 1, team0: 3, team1: 5, viewRule: ClassicViewRule.Wide, surface: FieldSurface.Grass);
        var start = MatchStarter.Start(config, pack.Rom, 7);
        var game = start.Match(pack.Rom, MatchRules.ForNetplay(config));
        game.ViewRule = config.ViewRule;
        ClassicPresentation Picture()
        {
            var p = new ClassicPresentation(pack.PresentationChr!)
            {
                Field = new FieldLayer(), Stadium = MatchBannerTests.Art(pack), ConsoleFieldLines = false,
                Sprites = new SpriteLayer { Players = T358Players.WithDefaultKits(T358SpriteImage.Parse(pack.SpriteImage!), pack.SystemPalette!) }
            };
            p.StepState.ViewRule = config.ViewRule;
            p.StepState.Teams = start.Teams;
            p.StepState.Rules = game.Rules;
            p.InterruptsFromState(start.Ram);
            return p;
        }

        var clean = Picture();
        var replay = Picture();
        var expected = new List<(byte[] Pixels, int StadiumFrame)>();
        int scorer = -1;
        var pads = new byte[4];
        int goals = 0, returns = 0, stadium = 0, field = 0, figures = 0, quietLoads = 0, compared = 0;
        int stadiumFrame = 0, resumed = 0;
        var a = start.Ram.ToArray();
        var b = start.Ram.ToArray();
        // Hide just the OAM entries for the reference image. ShowSprites also
        // gates the T358 layer, which uses a separate run and camera track.
        var savedOam = new byte[256];
        replay.RenderProbe = stage =>
        {
            if (!replay.StadiumRendered) return;
            if (stage == 1)
            {
                replay.State.Oam.CopyTo(savedOam, 0);
                Array.Fill(replay.State.Oam, (byte)0xFF);
            }
            if (stage == 2) savedOam.CopyTo(replay.State.Oam, 0);
        };
        for (int step = 0; step < 1400 && resumed < 2; step++)
        {
            if (goals < 2 && goals == returns && game.Ram[0x59] == 2 && (game.Ram[0x492] & 0x40) == 0)
            {
                var state = game.SaveState();
                state[0x327 + 12] = (byte)(goals == 0 ? 3 : 0);
                ClassicBallBounds.Goal(state.AsSpan(0, ClassicMatch.StateSize), 12, pack.Rom);
                scorer = state[0x4D6];
                Assert.Equal(1, state[0x52E + goals]);
                game.LoadState(state);
                goals++;
            }
            byte[] snapshot = game.SaveState();
            int screen = game.Ram[0x59];
            bool pressStart = skip && screen is 3 or 5 && pads[0] != 0x10;
            pads[0] = pads[1] = (byte)(screen == 1 && step % 8 == 0 ? 0x80 : pressStart ? 0x10 : 0);
            game.Step(pads);
            expected.Clear();
            ClassicMatch.LoadSnapshot(snapshot, a, clean.StepState);
            ClassicMatch.LoadSnapshot(snapshot, b, replay.StepState);
            int version = clean.Field!.Version;
            clean.Step(a, pack.Rom, pads, frame =>
            {
                if (clean.StadiumRendered)
                {
                    stadium++;
                    stadiumFrame++;
                    expected.Add((frame.Pixels.ToArray(), stadiumFrame));
                    return;
                }
                stadiumFrame = 0;
                if (!clean.FieldViewRendered) return;
                if (goals != returns && a[0x59] == 1) returns++;
                // Dry field oracle. Only objects from the sprite list should overlay its pixels.
                var pixels = clean.FieldPixels.ToArray();
                var layer = clean.Sprites!;
                int dx = (a[0xEC] | a[0xED] << 8) - clean.FieldViewX;
                int dy = (a[0xEE] | a[0xEF] << 8) - clean.FieldViewY;
                SpriteLayer.Render(clean.State, layer.Parts, dx, dy, clean.FieldViewWidth, clean.FieldViewHeight, pixels,
                    clean.FieldOpaque, false, layer.Players, layer.Palettes, layer.Sheets);
                Assert.True(clean.ViewPixels.AsSpan().SequenceEqual(pixels), $"Unlisted field sprite on step {step}");
                expected.Add((pixels, 0));
                field++;
            });
            replay.Quiet = goals > 0 && clean.Field.Version != version;
            if (replay.Quiet) quietLoads++;
            int index = 0;
            replay.Step(b, pack.Rom, pads, frame =>
            {
                if (!replay.StadiumRendered && !replay.FieldViewRendered) return;
                var (truth, number) = expected[index++];
                Assert.Equal(number > 0, replay.StadiumRendered);
                byte[] pixels = replay.ViewPixels;
                if (replay.StadiumRendered)
                {
                    pixels = frame.Pixels;
                    int side = (b[0x52A] & 1) != 0 ? 0 : 1;
                    int slot = (uint)scorer < T358Players.Objects && (scorer & 1) == side ? scorer : side;
                    bool visible = false;
                    foreach (byte colour in pixels)
                        if (colour >= T358Players.FirstColour)
                        {
                            Assert.Equal(slot, (colour - T358Players.FirstColour) / 16);
                            visible = true;
                        }
                    Assert.Equal(number >= 7, visible);
                    if (visible) figures++;
                }
                else if (b[0x59] == 1 && resumed < quietLoads) resumed++;
                int first = truth.AsSpan().CommonPrefixLength(pixels);
                Assert.True(first == truth.Length, $"Step {step}, scene {b[0x59]}, stadium frame {number}, first difference {first}");
                compared++;
            });
            if (!replay.Quiet) Assert.Equal(expected.Count, index);
            Assert.True(a.AsSpan().SequenceEqual(b), $"RAM mismatch at step {step}");
        }
        output.WriteLine($"goals {goals}, returns {returns}, field {field}, stadium {stadium}, figures {figures}, quiet loads {quietLoads}, compared {compared}");
        Assert.Equal(2, returns);
        Assert.Equal(2, quietLoads);
        Assert.Equal(2, resumed);
        Assert.True(field > 0 && compared > 0);
        Assert.True(figures > 0);
        Assert.Equal(12, stadium - figures); // The first six frames on each side are background only.
    }
}
