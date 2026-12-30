using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation;
using Kunio.Game.Net.Simulation;
using Kunio.Nes.Oracle;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Game.Net.Tests.Simulation;

public sealed class FieldCorrectionTests
{
    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LiveSpriteOffsetsLeaveRawPicturesAndNextStepUnchanged(bool botPads)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(0, 0, simulationFps: 20, viewRule: ClassicViewRule.Wide);
        var start = botPads ? MatchStarter.StartPlayable(config, rom, 0x2468) : MatchStarter.Start(config, rom, 0x2468);
        var server = botPads ? ClassicNetMatch.Create(rom, config, 0x2468) : null;
        var pads = new byte[start.Extended ? 12 : 4];
        ClassicPresentation View()
        {
            var view = new ClassicPresentation(LocalAssets.Rom!.Chr)
            {
                Field = new FieldLayer(), SmoothMotion = true, SmoothCamera = true,
                LocalFieldSize = (WideView.Width, WideView.FieldLines), ConsoleFieldLines = false, Sprites = new SpriteLayer()
            };
            view.StepState.Rules = botPads ? MatchRules.ForNetplay(config) : new MatchRules(config);
            view.StepState.Humans = start.Humans();
            view.StepState.Teams = start.Teams;
            view.StepState.ViewRule = config.ViewRule;
            view.InterruptsFromState(start.Ram);
            return view;
        }
        var a = View();
        var b = View();
        var raw = start.Ram.ToArray();
        var corrected = raw.ToArray();
        var filter = new FieldCorrection();
        int changed = 0, compared = 0;
        var frames = new Queue<byte[]>();
        for (int step = 0; step < 100; step++)
        {
            // Simulate a 12 px difference in the previous prediction only.
            if (step == 50)
            {
                var old = raw.ToArray();
                for (int o = 0; o < 12; o++)
                {
                    int x = (old[0x314 + o] | old[0x327 + o] << 8) + 12;
                    old[0x314 + o] = (byte)x;
                    old[0x327 + o] = (byte)(x >> 8);
                }
                filter.Remember(step - 1, old);
            }
            server?.FillBotInputs(pads);
            server?.Step(pads);
            filter.Begin(step, corrected, -1);
            a.Step(raw, rom, pads, _ => frames.Enqueue(a.ViewPixels.ToArray()));
            b.Step(corrected, rom, pads, _ =>
            {
                var reference = frames.Dequeue();
                Assert.True(reference.AsSpan().SequenceEqual(b.ViewPixels));
                compared++;
                if (b.DrawCorrection(filter) && !reference.AsSpan().SequenceEqual(b.ViewPixels)) changed++;
            });
            filter.Remember(step, corrected);
            Assert.Empty(frames);
            Assert.True(corrected.AsSpan().SequenceEqual(raw));
            if (server != null) CompareField(server.Match, a, raw);
        }
        Assert.True(compared >= 100);
        Assert.InRange(changed, 1, 3);
    }

    // Rendering also writes PPU scratch bytes. Compare the shared gameplay fields
    // and all controller records with the headless simulation.
    private static void CompareField(ClassicMatch server, ClassicPresentation view, byte[] raw)
    {
        var simulation = new ClassicFieldState(server.Ram);
        var picture = new ClassicFieldState(raw);
        Assert.Equal(simulation.Carrier, picture.Carrier);
        for (int i = 0; i <= ClassicFieldState.BallIndex; i++)
        {
            var a = simulation.Object(i);
            var b = picture.Object(i);
            Assert.Equal((a.X, a.Y, a.Z, a.VelocityX, a.VelocityY, a.VelocityZ),
                (b.X, b.Y, b.Z, b.VelocityX, b.VelocityY, b.VelocityZ));
        }
        byte[] expected = new byte[HumanControl.Size], actual = new byte[HumanControl.Size];
        server.Humans!.Save(expected);
        view.StepState.Humans!.Save(actual);
        Assert.Equal(expected, actual);
    }

    private static byte[] Frame()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        return ram;
    }

    [Fact]
    public void FollowsPadSwitchesAndIgnoresSpectators()
    {
        var ram = Frame();
        byte[] pads = [2, 1, 0, 0];
        ram[0x568] = 4;
        ram[0x569] = 3;
        Assert.Equal(4, FieldCorrection.LocalObject(ram, null, pads, 2));
        ram[0x568] = 10;
        Assert.Equal(10, FieldCorrection.LocalObject(ram, null, pads, 2));
        Assert.Equal(-1, FieldCorrection.LocalObject(ram, null, pads, 0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void RemotePlayersAndFreeBallConvergeWhileLocalAndLargeChangesSnap(int owner)
    {
        var before = Frame();
        var after = Frame();
        if (owner >= 0)
        {
            before[0x492] = after[0x492] = 0x40;
            before[0x4D6] = after[0x4D6] = (byte)owner;
        }
        after[0x314] = 12;
        after[0x315] = 24;
        after[0x316] = 25;
        after[0x320] = 16;
        before[0x34E] = 8;
        var filter = new FieldCorrection();
        filter.Remember(7, before);
        filter.Begin(8, after, 0);
        for (int i = 1; i <= 5; i++)
        {
            var sample = after.ToArray();
            int left = Math.Max(0, 4 - i);
            Assert.Equal(left > 0, filter.Apply(sample));
            Assert.Equal(12, sample[0x314]);
            Assert.Equal(24 - left * 6, sample[0x315]);
            Assert.Equal(left * 2, sample[0x34E]);
            Assert.Equal(25, sample[0x316]);
            int ball = 16 - left * (owner == 0 ? 0 : owner == 1 ? 6 : 4);
            Assert.Equal(ball & 255, sample[0x320]);
            Assert.Equal((ball >> 8) & 255, sample[0x333]);
            Assert.Equal(owner == 1 ? left * 2 : 0, sample[0x359]);
        }
        Assert.Equal(24, after[0x315]);
        Assert.Equal(0, before[0x315]);
    }

    [Fact]
    public void DoesNotFilterOrdinaryMotionAndRebasesFromCurrentOffset()
    {
        var filter = new FieldCorrection();
        var ram = Frame();
        filter.Remember(0, ram);
        filter.Begin(1, ram, -1);
        ram[0x314] = 20;
        Assert.False(filter.Apply(ram));
        filter.Remember(1, ram);
        ram[0x314] = 36;
        filter.Begin(2, ram, -1);
        var image = ram.ToArray();
        Assert.True(filter.Apply(image));
        Assert.Equal(24, image[0x314]);
        filter.Remember(2, ram);
        ram[0x314] = 24;
        filter.Begin(3, ram, -1);
        Assert.False(filter.Apply(ram));
    }

    [Fact]
    public void ClearsOnGapResetPauseAndFieldExit()
    {
        for (int test = 0; test < 4; test++)
        {
            var ram = Frame();
            var filter = new FieldCorrection();
            filter.Remember(0, ram);
            ram[0x314] = 8;
            filter.Begin(test == 0 ? 2 : 1, ram, -1);
            if (test == 1) filter.Reset();
            if (test == 2) ram[0x5C] = 128;
            if (test == 3) ram[0x59] = 6;
            Assert.False(filter.Apply(ram));
            ram[0x59] = 2;
            ram[0x5C] = 0;
            Assert.False(filter.Apply(ram));
        }
    }
}
