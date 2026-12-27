using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

public sealed class FieldTimingTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void KickoffFieldMatchesClassicRate()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        (byte[] Pixels, List<byte> Palettes) Kickoff(int rate)
        {
            var config = new MatchConfig(simulationFps: rate);
            var start = MatchStarter.Start(config, rom, 0x2468);
            var ram = start.Ram.ToArray();
            var view = new ClassicPresentation(LocalAssets.Rom!.Chr)
            {
                Field = new FieldLayer(), ConsoleFieldLines = false
            };
            view.StepState.Rules = new MatchRules(config);
            view.StepState.Humans = start.Humans();
            view.StepState.Teams = start.Teams;
            view.StepState.ViewRule = config.ViewRule;
            view.InterruptsFromState(ram);
            var pads = new byte[start.Extended ? 12 : 4];
            var palettes = new List<byte>();
            // Hold kickoff through the reported step. Check the background alone so
            // sprites and the HUD cannot make a blank field look like a valid frame.
            for (int step = 1; step <= 123; step++)
            {
                view.Step(ram, rom, pads, null);
                Assert.Equal(60 / rate, ram[0x51]);
                palettes.AddRange(view.State.Palette);
            }
            Assert.Equal(1, ram[0x59]);
            Assert.True(view.FieldViewRendered);
            return (view.FieldPixels, palettes);
        }

        var expected = Kickoff(20);
        Assert.True(expected.Pixels.Distinct().Count() > 1);
        foreach (int rate in new[] { 30, 60 })
        {
            var actual = Kickoff(rate);
            Assert.Equal(expected.Palettes, actual.Palettes);
            Assert.Equal(expected.Pixels, actual.Pixels);
        }
    }

    private sealed class Trace : IClassicStepHost, IClassicFrameSink
    {
        private readonly ClassicHeadlessHost _host = new();
        public readonly List<string> Calls = [];
        public readonly List<byte[]> Pictures = [];
        public void Leaf(ushort routine, int x, bool ported)
        {
            if (routine == ClassicMatchStep.Far(1)) Calls.Add("sprites");
            if (routine == 0x802D) Calls.Add($"player{x}");
            if (routine == 0x8C9D) Calls.Add("ball");
        }
        public void Execute(ushort routine, Span<byte> ram, int x, byte a) => _host.Execute(routine, ram, x, a);
        public void ReadPads(Span<byte> pads)
        {
            Calls.Add("poll");
            _host.ReadPads(pads);
        }
        public void Nmi(Span<byte> ram)
        {
            Calls.Add("video");
            // Object XYZ (06:9B95), movement scripts, animation steps and displayed sprite indices.
            Pictures.Add([.. ram[0x301..0x3AC], .. ram[0x459..0x466], .. ram[0x94..0xA1], .. ram[0x74..0x81]]);
        }
        public void WaitNmi(Span<byte> ram) => Calls.Add("wait");
        public void VramUpload(Span<byte> ram) { }
    }

    [SkippableTheory]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    public void OpenPlaySchedule(int fps)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(0, 0, simulationFps: fps);
        var start = MatchStarter.Start(config, rom, 0x2468);
        var state = new ClassicStepState { Rules = new MatchRules(config), Teams = start.Teams, ViewRule = config.ViewRule };
        var ram = start.Ram.ToArray();
        var trace = new Trace();
        for (int i = 0; i < 500 && ram[0x59] != 2; i++)
            ClassicMatchStep.Run(ram, rom, trace, null, trace, state);

        string[] expected = ["sprites", "poll", .. Enumerable.Range(0, 12).Select(i => $"player{i}"),
            "ball", .. Enumerable.Repeat("video", 60 / fps)];
        int pictures = 0, changed = 0, poses = 0;
        byte[]? last = null;
        for (int step = 0; step < fps; step++)
        {
            Assert.Equal(2, ram[0x59]);
            trace.Calls.Clear();
            trace.Pictures.Clear();
            ClassicMatchStep.Run(ram, rom, trace, null, trace, state);
            Assert.Equal(expected, trace.Calls);
            foreach (var next in trace.Pictures)
            {
                if (last != null && !next.AsSpan(0, 0xAB).SequenceEqual(last.AsSpan(0, 0xAB))) changed++;
                if (last != null && !next.AsSpan(next.Length - 13).SequenceEqual(last.AsSpan(last.Length - 13))) poses++;
                Assert.Equal(trace.Pictures[0], next);
                last = next;
                pictures++;
            }
        }
        output.WriteLine($"polls={fps} video={pictures} XYZ changes={changed} sprite index changes={poses}");
        Assert.Equal(60, pictures);
        Assert.InRange(changed, 1, fps - 1);
    }

    [SkippableTheory]
    [InlineData(20, 0)]
    [InlineData(30, 0)]
    [InlineData(60, 0)]
    [InlineData(20, 20)]
    [InlineData(30, 20)]
    [InlineData(60, 20)]
    [InlineData(20, 0, true)]
    [InlineData(30, 0, true)]
    [InlineData(60, 0, true)]
    [InlineData(20, 20, true)]
    [InlineData(30, 20, true)]
    [InlineData(60, 20, true)]
    public void DirectionReachesSpritePartsAfterMotion(int fps, int settle, bool smooth = false)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(1, 0, simulationFps: fps);
        var start = MatchStarter.Start(config, rom, 0x2468);
        var pads = new byte[start.Extended ? 12 : 4];
        var views = new ClassicPresentation[2];
        var states = new[] { start.Ram.ToArray(), start.Ram.ToArray() };
        for (int i = 0; i < 2; i++)
        {
            var view = views[i] = new ClassicPresentation(LocalAssets.Rom.Chr)
            {
                Field = new FieldLayer(), Sprites = new SpriteLayer(), ConsoleFieldLines = false, SmoothMotion = smooth
            };
            view.StepState.Rules = new MatchRules(config);
            view.StepState.Humans = start.Humans();
            view.StepState.Teams = start.Teams;
            view.StepState.ViewRule = config.ViewRule;
            view.InterruptsFromState(states[i]);
        }

        // Same kickoff on both sides. Hold Right in the second run only, either
        // immediately after kickoff or when object 0 is free to move.
        int play = -1, input = -1, motion = -1, parts = -1;
        var actions = new List<string>();
        static (int X, int Y) Position(byte[] ram) =>
            (ram[0x314] | ram[0x327] << 8, ram[0x34D] | ram[0x360] << 8);
        for (int step = 0; step < 300 && parts < 0; step++)
        {
            if (play < 0 && states[0][0x59] == 2 && (states[0][0x5C] & 1) == 0) play = step;
            if (play >= 0 && step == play + settle) input = step;
            for (int i = 0; i < 2; i++)
            {
                pads[0] = play < 0 ? (byte)(step % 4 == 0 ? 0x40 : 0) : input < 0 ? (byte)0 : (byte)i;
                var view = views[i];
                int callbacks = 0;
                view.Step(states[i], rom, pads, _ => { if (view.FieldViewRendered) callbacks++; });
                if (input >= 0) Assert.Equal(60 / fps, callbacks);
            }
            if (input < 0) continue;
            Assert.Equal(0, states[1][0x568]);
            Assert.Equal(1, states[1][4]);
            Assert.Equal(step == input ? 1 : 0, states[1][8]);
            actions.Add($"{states[1][0x459]:X2}/{states[1][0x94]:X2}");
            if (motion < 0 && Position(states[0]) != Position(states[1])) motion = step;
            if (!views[0].Sprites!.Parts.SequenceEqual(views[1].Sprites!.Parts)) parts = step;
        }
        output.WriteLine($"fps={fps} input step={input} XY step={motion} sprite parts step={parts} action/phase={string.Join(" ", actions)}");
        Assert.True(input >= 0 && motion >= input && parts >= input);
        Assert.Equal(settle == 0 ? 5 : 0, motion - input);
        Assert.Equal(motion + (smooth ? 0 : 1), parts);
    }
}
