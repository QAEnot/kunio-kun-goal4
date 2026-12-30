using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

public sealed class FieldMotionTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void StadiumRunnerAndStandShareTheRoundedScroll(int direction)
    {
        var ram = new byte[ClassicMatch.StateSize];
        var image = new ClassicImage(ram);
        image.FramesPerStep = 3;
        var editor = new ClassicMatchEditor(ram);
        editor.SetSpritePosition(0, 412, 100, 0);
        image.Camera.ProjectionXWord.Write(264);
        var motion = new FieldMotion();
        motion.Begin(ram);
        editor.SetSpritePosition(0, 412 + direction * 5, 100, 0);
        image.Camera.ProjectionXWord.Write(264 + direction * 4);
        motion.End(ram);
        var picture = new byte[ram.Length];
        foreach (int offset in new[] { 0, direction, direction })
        {
            Assert.True(motion.Draw(picture, ram, ClassicViewRule.Classic, pan: true));
            var state = new ClassicMatchState(picture);
            Assert.Equal(148 + offset, state.Object(0).X - state.SpriteCameraX);
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    [InlineData(1)]
    public void JumpAndBallUseTheSameGroundPointAsTheirShadows(int frames)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x5E6] = (byte)frames;
        ram[0xEC] = 50;
        ram[0xEE] = 12;
        ram[0xF0] = 58;
        ram[0xF2] = 16;
        ram[0xF4] = 4;
        new byte[] { 0, 0x20, 12, 0x2C }.CopyTo(ram, 0xA1);
        ram[0x314] = ram[0x320] = 100;
        ram[0x34D] = ram[0x359] = 112;
        var motion = new FieldMotion();
        var pic = new byte[ram.Length];
        motion.Begin(ram);
        ram[0x314] += 6;
        ram[0x320] -= 6;
        ram[0x34D] += 6;
        ram[0x359] -= 6;
        ram[0x386] = 12;
        ram[0x392] = 6;
        motion.End(ram);
        for (int i = 1; i <= frames; i++)
        {
            Assert.True(motion.Draw(pic, ram, ClassicViewRule.Wide));
            int d = 6 * i / frames;
            Assert.Equal(50 + d, pic[0x3AF]);
            Assert.Equal(50 - d, pic[0x3BB]);
            Assert.Equal(100 + d, pic[0x3D5]);
            Assert.Equal(100 - d, pic[0x3E1]);
            Assert.Equal(100 - d, pic[0x3C2]);
            Assert.Equal(100 - 2 * d, pic[0x3CE]);
            Assert.Equal(4, pic[0xF4]);
            var labels = new byte[128 * 128];
            FieldNumbers.Draw(pic, null, labels, 128, 128, 0, 0, [1, 0, 0, 0]);
            for (int row = 0; row < Hud.TinyHeight; row++)
                for (int col = 0; col < Hud.TinyWidth; col++)
                    Assert.Equal((Hud.TinyDigits[1][row] & (4 >> col)) != 0,
                        labels[(100 - d - 44 + 2 * row) * 128 + 50 + d - 3 + 2 * col] == Hud.Text);
        }
        motion.Begin(ram);
        Assert.False(motion.Draw(pic, ram, ClassicViewRule.Wide));
        ram[0x314] = 206;
        ram[0x34D] += 6;
        motion.End(ram);
        Assert.True(motion.Draw(pic, ram, ClassicViewRule.Wide));
        Assert.Equal(206, pic[0x314]);
        Assert.Equal(124, pic[0x34D]);
    }

    [SkippableTheory]
    [InlineData(20, ClassicViewRule.Wide)]
    [InlineData(30, ClassicViewRule.Fill)]
    [InlineData(60, ClassicViewRule.Classic)]
    public void SmoothPosesLeadByOneStepWithoutChangingTheMatch(int fps, ClassicViewRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Local T358 fixture required");
        var image = T358SpriteImage.Parse(T358Sprites.PackFile(File.ReadAllBytes(path)));
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(0, 0, simulationFps: fps, viewRule: rule);
        var start = MatchStarter.Start(config, rom, 0x2468);
        var pads = new byte[start.Extended ? 12 : 4];
        ClassicPresentation View(bool smooth)
        {
            var view = new ClassicPresentation(LocalAssets.Rom!.Chr)
            {
                Field = new FieldLayer(), SmoothCamera = true, SmoothMotion = smooth, ConsoleFieldLines = false,
                Sprites = new SpriteLayer { Players = T358Players.WithDefaultKits(image, new byte[192]) }
            };
            view.StepState.Rules = new MatchRules(config);
            view.StepState.Humans = start.Humans();
            view.StepState.Teams = start.Teams;
            view.StepState.ViewRule = config.ViewRule;
            view.InterruptsFromState(start.Ram);
            return view;
        }
        var a = View(false);
        var b = View(true);
        var old = start.Ram.ToArray();
        var current = start.Ram.ToArray();
        int paired = 0, transitions = 0, moving = 0;
        var last = new List<SpritePart>();
        bool comparePose = false;
        for (int step = 0; step < 160; step++)
        {
            bool play = current[0x59] == 2;
            b.SmoothMotion = step < 105 || step >= 115;
            a.Quiet = b.Quiet = step is >= 75 and < 80;
            a.Step(old, rom, pads, null);
            if (comparePose)
            {
                for (int o = 0; o < 12; o++)
                    Assert.Equal(a.Sprites!.Players!.Frame(o), b.Sprites!.Players!.Frame(o));
                paired++;
            }
            int frame = 0;
            b.Step(current, rom, pads, _ =>
            {
                if (!play || current[0x59] != 2 || !b.SmoothMotion) return;
                var parts = b.Sprites!.Parts;
                if (frame++ > 0)
                {
                    transitions++;
                    if (!parts.SequenceEqual(last)) moving++;
                }
                last.Clear();
                last.AddRange(parts);
            });
            Assert.True(old.AsSpan().SequenceEqual(current), $"RAM changed at step {step}");
            if (!b.SmoothMotion) Assert.True(a.Sprites!.Parts.SequenceEqual(b.Sprites!.Parts));
            comparePose = play && current[0x59] == 2 && b.SmoothMotion && !b.Quiet;
        }
        output.WriteLine($"fps={fps} poses compared={paired}, intermediate changes={moving}/{transitions}");
        Assert.True(paired > 80);
        if (fps < 60) Assert.True(moving > transitions / 2 && transitions > 0);
        else Assert.Equal(0, transitions);
    }
}
