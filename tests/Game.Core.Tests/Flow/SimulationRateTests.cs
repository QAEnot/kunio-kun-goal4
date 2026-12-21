using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class SimulationRateTests
{
    [Fact]
    public void DefaultsToClassicAndRejectsUnsupportedRates()
    {
        Assert.Equal(20, new MatchConfig().SimulationFps);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MatchConfig(simulationFps: 45));
        var wire = new MatchConfig().ToBytes();
        wire[^4] = 45;
        Assert.Throws<FormatException>(() => MatchConfig.Read(wire));
    }

    [SkippableTheory]
    [InlineData(30)]
    [InlineData(60)]
    public void ClassicCareerUsesTheRateWithoutEnablingModernRules(int fps)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 0);
        var state = new ClassicStepState { ClassicSimulationFps = fps };
        var host = new ClassicHeadlessHost();
        var ram = MatchStarter.Start(config, rom, 0x2468).Ram.ToArray();
        ClassicMatchStep.Run(ram, rom, host, null, null, state);
        Assert.Equal(60 / fps, ram[0x5E6]);
        Assert.Null(state.Rules);
    }

    [SkippableTheory]
    [InlineData(20, 3)]
    [InlineData(30, 2)]
    [InlineData(60, 1)]
    public void FullPhysicsStepsAndClockTicksPerSixtyFrames(int fps, int frames)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = MatchConfig.Read(new MatchConfig(0, 0, simulationFps: fps).ToBytes());
        var start = MatchStarter.Start(config, rom, 0x2468);
        var match = start.Match(rom, new MatchRules(config));
        var pads = new byte[start.Extended ? 12 : 4];
        for (int i = 0; i < 500 && match.Ram[0x59] != 2; i++) match.Step(pads);
        Assert.Equal(2, match.Ram[0x59]);
        var reference = start.Match(rom, new MatchRules(new MatchConfig(0, 0)));
        var snapshot = match.SaveState();
        snapshot[0x5E6] = 3;
        reference.LoadState(snapshot);
        int elapsed = 0, before = Ticks(match.Ram);
        for (int i = 0; i < fps; i++)
        {
            match.Step(pads);
            reference.Step(pads);
            Assert.Equal(frames, match.Ram[0x5E6]);
            elapsed += match.Ram[0x5E6];
            // All player and ball position and velocity columns (06:9B95).
            Assert.True(match.Ram[0x301..0x3AC].SequenceEqual(reference.Ram[0x301..0x3AC]));
            Assert.True(match.Ram[0x3E8..0x458].SequenceEqual(reference.Ram[0x3E8..0x458]));
        }
        Assert.Equal(60, elapsed);
        Assert.Equal(fps, before - Ticks(match.Ram));
    }

    private static int Ticks(ReadOnlySpan<byte> ram) =>
        (ram[0x5C1] * 60 + ram[0x5C0] * 10 + ram[0x5BF]) * 20 + ram[0x5BE];
}
