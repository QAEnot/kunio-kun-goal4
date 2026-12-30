using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

public sealed class LocalPanTests(ITestOutputHelper output)
{
    [Fact]
    public void CurrentKeepsTheBallAtTheDrawnFootAndTheShadowOnTheGround()
    {
        var ram = new byte[ClassicMatch.StateSize];
        var image = new ClassicImage(ram);
        image.FramesPerStep = 3;
        image.LastOwner = 2;
        image.Ball.StateFlags = 0x40;
        var edit = new ClassicMatchEditor(ram);
        edit.SetSpritePosition(2, 150, 100, 8);
        edit.SetSpritePosition(12, 160, 100, 0);
        var motion = new FieldMotion();
        motion.Begin(ram);
        edit.SetSpritePosition(2, 156, 106, 8);
        edit.SetSpritePosition(12, 146, 106, 0);
        image.Slot(2).ScreenY = 106;
        image.Slot(2).LiftedY = 98;
        motion.End(ram);
        var picture = new byte[ram.Length];
        var origin = new ClassicMatchState(new byte[ram.Length]);
        image.Camera.ScrollXLow = image.Camera.ScrollYLow = 6;
        image.Ball.StateFlags = 0; // the following step already released it
        for (int i = 2; i <= 6; i += 2)
        {
            var pan = new FieldPan(origin, new ClassicMatchState(ram), (i, i), (256, 184));
            Assert.True(motion.Draw(picture, ram, ClassicViewRule.Classic, camera: pan, currentPose: true));
            var drawn = new ClassicImageReader(picture);
            Assert.Equal(150 + i, drawn.Slot(2).X);
            Assert.Equal(100 + i, drawn.Slot(2).ScreenY);
            Assert.Equal(92 + i, drawn.Slot(2).LiftedY);
            Assert.Equal(140 + i, drawn.Ball.X);
            Assert.Equal(100 + i, drawn.Ball.Y);
        }
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    public void SharedTravelIsMonotoneInBothDirections(int frames, bool smooth)
    {
        for (int pan = -8; pan <= 8; pan++)
        for (int delta = -8; delta <= 8; delta++)
        {
            var camera = new FieldCamera();
            camera.Follow(128, 80, frames);
            int previous = 0, distance = 0, world = 0;
            for (int i = 1; i <= frames; i++)
            {
                var (x, y) = camera.Follow(128 + pan, 80 + pan, frames);
                Assert.Equal(x - 128, y - 80);
                var axis = new FieldPan.Axis(pan, 128 + pan - x);
                int next = axis.Position(delta, delta, frames - i, frames, smooth);
                Assert.InRange(next, Math.Min(world, delta), Math.Max(world, delta));
                world = next;
                int screen = next - (x - 128);
                distance += Math.Abs(screen - previous);
                previous = screen;
            }
            Assert.Equal(delta, world);
            Assert.Equal(Math.Abs(delta - pan), distance);
        }
    }

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(5120, 1440)]
    [InlineData(1280, 1024)]
    public void UsesTheVisibleCropAndSnapsOnCuts(int width, int height)
    {
        var (cw, ch) = ModernView.FillCanvas(width, height);
        var layout = ModernView.Layout(cw, ch, ClassicViewRule.Fill);
        var size = (layout.Width, layout.FieldHeight);
        static byte[] At(int x, int y)
        {
            var ram = new byte[ClassicMatch.StateSize];
            var camera = new ClassicImage(ram).Camera;
            camera.ProjectionXWord.Write(x);
            camera.ProjectionYWord.Write(y);
            ClassicCamera.Apply(ram);
            return ram;
        }

        int x = layout.Width / 2 - 128, y = layout.FieldHeight / 2 - 92;
        var start = new ClassicMatchState(At(x - 3, y - 3));
        var end = new ClassicMatchState(At(x + 3, y + 3));
        var pan = new FieldPan(start, end, (x, y), size);
        // The first half of the pan is clamped, only three pixels actually scroll.
        Assert.Equal(100, pan.X.Position(103, 3, 1, 2, true));
        Assert.Equal(100, pan.Y.Position(103, 3, 1, 2, false));
        var cut = new FieldPan(start, new ClassicMatchState(At(x + 20, y + 3)), (x, y), size);
        Assert.Equal(103, cut.X.Position(103, 3, 1, 2, false));
        Assert.Equal(103, cut.Y.Position(103, 3, 1, 2, false));
    }

    public static IEnumerable<object[]> PanCases()
    {
        foreach (bool network in new[] { false, true })
        {
            foreach (int fps in new[] { 20, 30 })
            foreach (bool smooth in new[] { false, true })
            foreach (var rule in Enum.GetValues<ClassicViewRule>())
                yield return [fps, smooth, rule, network, false];
            yield return [20, false, ClassicViewRule.Wide, network, true];
            yield return [30, true, ClassicViewRule.Fill, network, true];
        }
    }

    [SkippableTheory]
    [MemberData(nameof(PanCases))]
    public void MovingPlayerDoesNotReverseInsideAPan(int fps, bool smooth, ClassicViewRule rule, bool network, bool vertical)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(1, 0, simulationFps: fps, viewRule: rule);
        var start = MatchStarter.Start(config, rom, 0x2468);
        var ram = start.Ram.ToArray();
        var pads = new byte[start.Extended ? 12 : 4];
        var view = new ClassicPresentation(LocalAssets.Rom.Chr)
        {
            Field = new FieldLayer(), Sprites = new SpriteLayer(), ConsoleFieldLines = false,
            SmoothCamera = true, SmoothMotion = smooth
        };
        view.StepState.Rules = network ? MatchRules.ForNetplay(config) : MatchRules.ForPlay(config);
        view.StepState.Teams = start.Teams;
        view.StepState.Humans = start.Humans();
        view.StepState.ViewRule = rule;
        view.InterruptsFromState(ram);
        int width = rule == ClassicViewRule.Fill ? 480 : view.FieldViewWidth;
        int height = rule == ClassicViewRule.Fill ? 220 : 184;
        view.LocalFieldSize = (width, height);
        int extent = vertical ? height : width;
        int Origin(int x, int y)
        {
            var origin = ModernView.DrawnOrigin(x, y, width, height);
            return vertical ? origin.Top : origin.Left;
        }
        void Positions(ClassicMatchState state, int[] positions)
        {
            for (int o = 0; o < 12; o++)
            {
                var actor = state.Object(o);
                // Only track ground motion. A jump changes the sprite's Y independently.
                positions[o] = !vertical ? actor.X : actor.Z == 0 ? actor.Y : -1;
            }
        }
        int[] previous = new int[12], current = new int[12];
        int[,] path = new int[12, 3];
        int pans = 0, reversals = 0, peak = 0;
        bool playing = false;
        int lastOrigin = 0;
        for (int step = 0; step < 200; step++)
        {
            var before = new ClassicMatchState(ram);
            pads[0] = before.OnField ? (byte)(vertical ? 5 : 1) : (byte)(step % 4 == 0 ? 0x40 : 0);
            if (!smooth) Positions(before, current);
            int frames = 0;
            view.Step(ram, rom, pads, _ =>
            {
                var image = new ClassicMatchState(view.FrameRam);
                if (!view.FieldViewRendered || !image.OnField) return;
                int offset = (vertical ? image.CameraY : image.CameraX) - Origin(view.DrawCamera.X, view.DrawCamera.Y);
                for (int o = 0; o < 12; o++) path[o, frames] = int.MaxValue;
                foreach (var part in view.Sprites.Parts)
                    if (part.Owner >= 0)
                        path[part.Owner, frames] = Math.Min(path[part.Owner, frames], (vertical ? part.Y : part.X) + offset);
                frames++;
            });
            var after = new ClassicMatchState(ram);
            if (smooth) Positions(after, current);
            int origin = Origin(after.CameraX, after.CameraY), pan = origin - lastOrigin;
            if (playing && frames == 60 / fps && pan != 0)
            {
                for (int o = 0; o < 12; o++)
                {
                    int delta = current[o] - previous[o], screen = current[o] - origin;
                    if (previous[o] < 0 || delta * pan <= 0 || Math.Abs(delta) > 32 || screen < 40 || screen >= extent - 40) continue;
                    int end = path[o, frames - 1];
                    if (end == int.MaxValue) continue;
                    // Refer every frame to the same pose. A new running animation can
                    // change the outermost tile independently of the player's position.
                    int last = end - (delta - pan), distance = 0;
                    for (int f = 0; f < frames; f++)
                    {
                        Assert.NotEqual(int.MaxValue, path[o, f]);
                        distance += Math.Abs(path[o, f] - last);
                        last = path[o, f];
                    }
                    int backtrack = (distance - Math.Abs(delta - pan)) / 2;
                    pans++;
                    if (backtrack > 0) reversals++;
                    peak = Math.Max(peak, backtrack);
                }
            }
            playing = frames == 60 / fps;
            lastOrigin = origin;
            (previous, current) = (current, previous);
        }
        string metrics = $"{rule} {fps} net={network}, smooth={smooth}, vertical={vertical}, backwards={reversals}/{pans}, peak={peak}px";
        output.WriteLine(metrics);
        Assert.True(pans >= 15 && reversals == 0, metrics);
    }

    [SkippableTheory]
    [InlineData(20, false)]
    [InlineData(30, false)]
    [InlineData(60, false)]
    [InlineData(20, true)]
    [InlineData(30, true)]
    [InlineData(60, true)]
    public void EndpointsAndStateMatchTheIndependentRenderer(int fps, bool network)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Local T358 fixture required");
        var sprites = T358SpriteImage.Parse(T358Sprites.PackFile(File.ReadAllBytes(path)));
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(1, 0, simulationFps: fps, viewRule: ClassicViewRule.Wide);
        var start = MatchStarter.Start(config, rom, 0x2468);
        var pads = new byte[start.Extended ? 12 : 4];
        ClassicPresentation View()
        {
            var view = new ClassicPresentation(LocalAssets.Rom!.Chr)
            {
                Field = new FieldLayer(), ConsoleFieldLines = false,
                Sprites = new SpriteLayer { Players = T358Players.WithDefaultKits(sprites, new byte[192]) }
            };
            view.StepState.Rules = network ? MatchRules.ForNetplay(config) : MatchRules.ForPlay(config);
            view.StepState.Teams = start.Teams;
            view.StepState.Humans = start.Humans();
            view.StepState.ViewRule = config.ViewRule;
            view.InterruptsFromState(start.Ram);
            return view;
        }
        var reference = View();
        var local = View();
        local.LocalFieldSize = (WideView.Width, WideView.FieldLines);
        byte[] a = start.Ram.ToArray(), b = start.Ram.ToArray();
        var frames = new Queue<byte[]>();
        int changed = 0, paused = 0;
        for (int step = 0; step < 175; step++)
        {
            reference.SmoothMotion = local.SmoothMotion = step >= 72 && step < 130;
            reference.SmoothCamera = local.SmoothCamera = step < 50 || step >= 60 && step < 105 || step >= 120;
            pads[0] = !new ClassicMatchState(a).OnField ? (byte)(step % 4 == 0 ? 0x40 : 0)
                : step == 151 ? (byte)0x10 : (byte)1;
            reference.Step(a, rom, pads, _ => frames.Enqueue(reference.ViewPixels.ToArray()));
            local.Step(b, rom, pads, _ =>
            {
                bool same = frames.Dequeue().AsSpan().SequenceEqual(local.ViewPixels);
                if (local.StepState.Pause != 0) paused++;
                if (frames.Count == 0 || !local.SmoothCamera || local.StepState.Pause != 0)
                    Assert.True(same, $"Unexpected pixel change at step {step}");
                if (!same) changed++;
            });
            Assert.Empty(frames);
            Assert.True(a.AsSpan().SequenceEqual(b), $"Match changed at step {step}");
        }
        Assert.True(paused > 0);
        if (fps == 60) Assert.Equal(0, changed);
        else Assert.True(changed > 0);
    }
}
