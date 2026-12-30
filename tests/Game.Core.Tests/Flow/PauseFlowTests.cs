using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class PauseFlowTests
{
    private const byte Start = 0x10, A = 0x80, Select = 0x20;

    [Theory]
    [InlineData(true, 0x35, 0xB5)]
    [InlineData(false, 0xB5, 0xB5)]
    public void SimultaneousStartsGiveTheFirstPressPriorityAndPreserveOtherFlags(bool flag, byte initial, byte paused)
    {
        var ram = new byte[ClassicMatch.StateSize];
        var state = new ClassicStepState();
        ram[0x5C] = initial;
        ram[0x04] = Start; // Held on P1, newly pressed on P2 and P4.
        ram[0x09] = ram[0x0B] = Start;
        Assert.Equal(1, PauseFlow.Step(ram, state, flag));
        Assert.Equal(1, PauseFlow.Owner(state.Pause));
        Assert.Equal(paused, ram[0x5C]);

        ram[0x09] = 0;
        Assert.Equal(0, PauseFlow.Step(ram, state, flag));
        Assert.Equal(1, PauseFlow.Owner(state.Pause));
        state.Pause = PauseFlow.Released + 1;
        Assert.Equal(2, PauseFlow.Step(ram, state, flag));
        Assert.Equal(0, state.Pause);
        Assert.Equal(initial, ram[0x5C]);
    }

    private static ClassicMatch InPlay()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(2, 2);
        var match = new ClassicMatch(rom, MatchStarter.Start(config, rom, 5).Ram) { Rules = new MatchRules(config) };
        for (int s = 0; match.Ram[0x59] != 2; s++)
        {
            Assert.True(s < 2000);
            byte press = s % 20 == 0 ? A : (byte)0;
            match.Step(new[] { press, press, press, press });
        }

        for (int s = 0; s < 20; s++) Press(match, 0, 0);
        Press(match, 0, 0);
        return match;
    }

    private static void Press(ClassicMatch match, int pad, byte mask)
    {
        var pads = new byte[4];
        pads[pad] = mask;
        match.Step(pads);
    }

    [SkippableTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void OnlyThePadThatPausedResumesAfterTheCountdown(int owner)
    {
        ClassicMatch match = InPlay();
        Press(match, owner, Start);
        Assert.Equal(owner, PauseFlow.Owner(match.Pause));
        Assert.Equal(0x80, match.Ram[0x5C]);
        byte[] clock = match.Ram.Slice(0x5BE, 4).ToArray(), ball = match.Ram.Slice(0x320, 1).ToArray();
        for (int s = 0; s < 100; s++) Press(match, s % 4, s % 8 < 4 ? (byte)0 : (byte)0xCF);
        for (int pad = 0; pad < 4; pad++)
        {
            if (pad == owner) continue;
            Press(match, pad, Start);
            Press(match, pad, 0);
            Assert.Equal(owner, PauseFlow.Owner(match.Pause));
        }

        Press(match, owner, Start);
        var digits = new List<int>();
        int steps = 0;
        while (match.Pause != 0)
        {
            Assert.Equal(-1, PauseFlow.Owner(match.Pause));
            Assert.Equal(0x80, match.Ram[0x5C]);
            Assert.Equal(clock, match.Ram.Slice(0x5BE, 4).ToArray());
            digits.Add(PauseFlow.Digit(match.Pause));
            Press(match, owner, steps % 2 == 0 ? (byte)0 : Start);              // further Starts do nothing
            steps++;
        }

        Assert.Equal(PauseFlow.CountdownSteps, steps);
        Assert.Equal(new[] { 4, 3, 2, 1 }, digits.Distinct());
        Assert.All(new[] { 4, 3, 2, 1 }, d => Assert.Equal(16, digits.Count(x => x == d)));
        Assert.Equal(0, match.Ram[0x5C] & 0x80);
        Assert.NotEqual(clock, match.Ram.Slice(0x5BE, 4).ToArray());            // the step that ends the countdown plays
    }

    [SkippableFact]
    public void ASetPiecePausesAndResumes()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(0, 0);                                     // E25.e: the computer plays until the ball leaves the field
        var match = new ClassicMatch(rom, MatchStarter.Start(config, rom, 5).Ram) { Rules = new MatchRules(config) };
        int steps = 0;
        while (match.Ram[0x59] != 6)
        {
            Assert.True(++steps < 30000, "no set piece within 30000 steps");
            Press(match, 0, 0);
        }

        Press(match, 1, Start);
        Assert.Equal(1, PauseFlow.Owner(match.Pause));
        byte[] held = match.Ram.Slice(0x301, 0xFF).ToArray();
        byte screen = match.Ram[0x5C];
        for (int s = 0; s < 50; s++) Press(match, s % 4, s % 8 < 4 ? (byte)0 : (byte)0xCF);
        Assert.Equal(1, PauseFlow.Owner(match.Pause));
        Assert.Equal(held, match.Ram.Slice(0x301, 0xFF).ToArray());        // the objects hold ($0300 counts the steps)
        Assert.Equal(screen, match.Ram[0x5C]);
        Assert.Equal(6, match.Ram[0x59]);
        Press(match, 1, Start);
        for (int s = 0; s < PauseFlow.CountdownSteps; s++) Press(match, 1, 0);
        Assert.Equal(0, match.Pause);
        for (int s = 0; s < 5; s++) Press(match, 1, 0);
        Assert.NotEqual(held, match.Ram.Slice(0x301, 0xFF).ToArray());     // the set piece goes on
    }

    [SkippableFact]
    public void AReleasedPauseResumesByAnyPad()
    {
        ClassicMatch match = InPlay();
        match.ReleasePause();
        Assert.Equal(0, match.Pause);
        Press(match, 2, Start);
        match.ReleasePause();
        Assert.Equal((-1, 0), (PauseFlow.Owner(match.Pause), PauseFlow.Digit(match.Pause)));
        Press(match, 1, Start);
        Assert.Equal(4, PauseFlow.Digit(match.Pause));
        byte countdown = match.Pause;
        match.ReleasePause();
        Assert.Equal(countdown, match.Pause);
    }

    [SkippableFact]
    public void ThePauseIsPartOfTheSnapshotAndTheHash()
    {
        ClassicMatch a = InPlay();
        Press(a, 3, Start);
        for (int s = 0; s < 120; s++)
        {
            byte[] saved = a.SaveState();
            Assert.Equal(ClassicMatch.SnapshotSize, saved.Length);
            var b = new ClassicMatch(new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr), saved) { Rules = a.Rules };
            Assert.Equal((a.Pause, a.Hash()), (b.Pause, b.Hash()));
            byte mask = s == 10 ? Start : (byte)0;
            Press(a, 3, mask);
            Press(b, 3, mask);
            Assert.Equal((a.Pause, a.Hash()), (b.Pause, b.Hash()));
        }

        Assert.Equal(0, a.Pause);
        byte[] state = a.SaveState();
        ulong plain = a.Hash();
        state[ClassicMatch.StateSize + 1] = 2;
        a.LoadState(state);
        Assert.NotEqual(plain, a.Hash());
        state[ClassicMatch.StateSize + 1] = 70;
        Assert.Throws<ArgumentException>(() => a.LoadState(state));
    }

    /// <summary>A match with rules has no debug stop on pad 3's Select (07:CEA0); one without keeps it.</summary>
    [SkippableFact]
    public void SelectOfThePadThreeDoesNotStopAMatchWithRules()
    {
        ClassicMatch match = InPlay();
        byte frames = match.Ram[0x300];
        Press(match, 2, Select);
        Press(match, 2, 0);
        Assert.False(match.Frozen);
        Assert.Equal(frames + 2 & 0xFF, match.Ram[0x300]);
    }

    /// <summary>Without rules the original's pause: pad 1 toggles, no countdown.</summary>
    [SkippableFact]
    public void WithoutRulesThePauseIsTheOriginals()
    {
        ClassicMatch match = InPlay();
        match.Rules = null;
        Press(match, 1, Start);
        Assert.Equal(0, match.Ram[0x5C] & 0x80);
        Press(match, 0, Start);
        Assert.Equal(0x80, match.Ram[0x5C] & 0x80);
        Press(match, 0, 0);
        Press(match, 0, Start);
        Assert.Equal((0, 0), (match.Ram[0x5C] & 0x80, match.Pause));
    }
}
