using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

public sealed class NetworkPanTests
{
    [Fact]
    public void RewindRestoresBothCameraSamplesAndDiscardsOldBranches()
    {
        var camera = new FieldCamera();
        for (int step = 0; step < 48; step++)
        {
            camera.BeginNetworkStep(step);
            camera.Follow(100 + step, 80 - step, 1);
        }
        Assert.False(camera.BeginNetworkStep(32));
        Assert.Equal((132, 48), camera.Follow(135, 45, 1));
        Assert.True(camera.BeginNetworkStep(33));
        Assert.Equal((134, 46), camera.Follow(136, 44, 1));
        Assert.False(camera.BeginNetworkStep(42));
        Assert.Equal((141, 35), camera.Follow(141, 35, 1));
        Assert.False(camera.BeginNetworkStep(32));
        Assert.Equal((142, 34), camera.Follow(142, 34, 1));
        Assert.False(camera.BeginNetworkStep(-1));
        Assert.Equal((143, 33), camera.Follow(143, 33, 1));
    }

    [SkippableTheory]
    [InlineData(20, false)]
    [InlineData(20, true)]
    [InlineData(30, false)]
    [InlineData(30, true)]
    [InlineData(60, false)]
    [InlineData(60, true)]
    public void FirstVisibleStepAfterRollbackUsesTheCorrectedPan(int fps, bool smooth)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(6, 6, simulationFps: fps, viewRule: ClassicViewRule.Fill, goalReplays: false);
        var start = MatchStarter.StartPlayable(config, rom, 0x2468);
        var game = start.Match(rom, MatchRules.ForNetplay(config));
        game.ViewRule = config.ViewRule;
        var pads = new byte[12];
        ClassicPresentation View()
        {
            var view = new ClassicPresentation(LocalAssets.Rom!.Chr)
            {
                Field = new FieldLayer(), Sprites = new SpriteLayer(), ConsoleFieldLines = false,
                SmoothCamera = true, SmoothMotion = smooth, LocalFieldSize = (480, 220)
            };
            view.StepState.Rules = MatchRules.ForNetplay(config);
            view.StepState.Teams = start.Teams;
            view.StepState.Humans = start.Humans();
            view.StepState.ViewRule = config.ViewRule;
            view.InterruptsFromState(start.Ram);
            return view;
        }
        var clean = View();
        var client = View();
        var ram = new byte[ClassicMatch.StateSize];
        var frames = new Queue<((int X, int Y) Camera, SpritePart[] Parts)>();
        int corrections = 0, moving = 0, recorded = 0, cuts = 0;
        bool checkNext = false;
        for (int step = 0; step < 105; step++)
        {
            byte[] snapshot = game.SaveState();
            var state = new ClassicMatchState(game.Ram);
            Array.Fill(pads, state.OnField ? (byte)1 : (byte)(step % 4 == 0 ? 0x40 : 0));
            bool pan = !checkNext && state.OnField && state.CameraX != state.SpriteCameraX;
            bool discontinuity = !smooth && pan && cuts < 2;
            bool rollback = pan && !discontinuity;
            // Both timelines get the same server loads. Only one sees the stale prediction.
            int number = step;
            if (discontinuity) number = ++cuts == 1 ? step + 3 : -1;
            ClassicMatch.LoadSnapshot(snapshot, ram, clean.StepState);
            clean.BeginNetworkStep(number);
            clean.Step(ram, rom, pads, _ =>
            {
                if (checkNext) frames.Enqueue((clean.DrawCamera, clean.Sprites!.Parts.ToArray()));
            });

            if (rollback)
            {
                // A wrong prediction has already reached the display. Re-run
                // the same step quietly, with and without highlight recording.
                var stale = snapshot.ToArray();
                var predicted = new ClassicImage(stale.AsSpan(0, ClassicMatch.StateSize));
                predicted.Camera.ProjectionXWord.Write(state.SpriteCameraX + 10);
                predicted.Slot(0).XWord.Write(state.Object(0).X + 10);
                ClassicMatch.LoadSnapshot(stale, ram, client.StepState);
                client.BeginNetworkStep(step);
                client.Step(ram, rom, pads, _ => { });
                client.Quiet = true;
                client.CaptureCorrections = ++corrections % 2 == 0;
            }

            ClassicMatch.LoadSnapshot(snapshot, ram, client.StepState);
            client.BeginNetworkStep(number);
            int visible = 0;
            client.Step(ram, rom, pads, _ =>
            {
                if (client.Quiet) recorded++;
                if (client.Quiet && fps == 60) Assert.Equal(clean.DrawCamera, client.DrawCamera);
                if (!smooth && (client.Quiet && fps != 60 || discontinuity))
                {
                    // A replay's first corrected Current pose, an unnumbered
                    // server load and a gap all lack a consecutive predecessor.
                    var frame = new ClassicMatchState(client.FrameRam);
                    Assert.Equal((frame.CameraX, frame.CameraY), client.DrawCamera);
                }
                if (!checkNext) return;
                var expected = frames.Dequeue();
                visible++;
                Assert.Equal(expected.Camera, client.DrawCamera);
                Assert.Equal<SpritePart>(expected.Parts, client.Sprites!.Parts);
            });
            if (checkNext && state.CameraX != state.SpriteCameraX && client.Sprites!.Parts.Count > 0)
            {
                Assert.Equal(60 / fps, visible);
                moving++;
            }
            Assert.Empty(frames);
            client.Quiet = client.CaptureCorrections = false;
            checkNext = rollback;
            game.Step(pads);
        }
        Assert.True(corrections >= 4 && moving >= 2 && recorded > 0, $"rollbacks={corrections}, pans={moving}, recorded={recorded}");
    }
}
