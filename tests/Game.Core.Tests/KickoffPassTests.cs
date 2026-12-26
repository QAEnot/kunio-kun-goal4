using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests;

public class KickoffPassTests
{
    private const int Ball = 12;

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
    }

    private static void AssertGround(ReadOnlySpan<byte> ram)
    {
        Assert.Equal(7, ram[0x459 + Ball] & 0x7F);
        Assert.Equal(0, ram[0x386 + Ball] | ram[0x399 + Ball]);
        Assert.Equal(0, ram[0x420 + Ball] | ram[0x42E + Ball]);
    }

    private static void Kick(ClassicMatch match, int side, byte direction = 0)
    {
        match.Facts = new();
        var pads = new byte[match.Humans == null ? 4 : 12];
        for (int i = 0; i < 230; i++)
        {
            byte[] before = match.SaveState();
            pads[0] = pads[1] = (byte)(direction | (i >= 120 ? 0x80 : 0));
            match.Step(pads);
            if (!match.Facts.Any(f => f.Action is MatchAction.Pass or MatchAction.PassShot)) continue;
            Assert.Contains(match.Facts, f => f.Action == MatchAction.Pass && f.Player == side);
            Assert.Equal((1, 1, 0), ((int)before[0x59], (int)before[0x5C], (int)before[0x55B]));
            AssertGround(match.Ram);
            ulong released = match.Hash();
            match.LoadState(before);
            match.Step(pads);
            Assert.Equal(released, match.Hash());
            for (int tick = 0; tick < 120; tick++)
            {
                if ((match.Ram[0x465] & 0x7F) != 7) return;
                AssertGround(match.Ram);
                match.Step(pads);
            }
            Assert.Fail("The pass never left its ground movement.");
        }
        Assert.Fail("No kickoff pass.");
    }

    [SkippableTheory]
    [InlineData(0, 0, SkillRule.Hack, 0)]
    [InlineData(0, 1, SkillRule.Original, 0)]
    [InlineData(1, 0, SkillRule.Original, 8)]
    [InlineData(1, 1, SkillRule.Hack, 4)]
    public void FirstPassRollsOnBothSidesAndAfterGoal(int players, int side, SkillRule skills, byte direction)
    {
        var rom = Rom();
        var config = new MatchConfig(players, players, team0: 0, team1: 3, skillRule: skills);
        var match = MatchStarter.Start(config, rom, 0x2468).Match(rom, new MatchRules(config));
        byte[] state = match.SaveState();
        state[0x52A] = (byte)side;
        state[0x52B] = (byte)(side ^ 1);
        match.LoadState(state);
        Kick(match, side, direction);

        // Score on the opposite goal, then leave the stadium via the normal end of sub-screen 5.
        state = match.SaveState();
        state[0x492] = 0;
        state[0x327 + Ball] = (byte)(side == 0 ? 3 : 0);
        ClassicBallBounds.Goal(state.AsSpan(0, ClassicMatch.StateSize), Ball, rom);
        Assert.Equal(1, state[0x52E + side]);
        state[0x59] = 5;
        ClassicMatchFlow.NextSubScreen(state.AsSpan(0, ClassicMatch.StateSize));
        Assert.Equal(0, state[0x59]);
        match.LoadState(state);
        Kick(match, side ^ 1, direction);
    }

    [SkippableTheory]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    public void ClassicCareerOptsInWithoutChangingTheRomReference(int rate)
    {
        var rom = Rom();
        var ram = new ClassicCareer(rom).StartHalf(0);
        var host = new ClassicHeadlessHost();
        var state = new ClassicStepState { ClassicSimulationFps = rate, ClassicCareerGroundPass = true, Facts = new() };
        for (int step = 0; step < 240; step++)
        {
            host.Pads[0] = (byte)(step % 8 == 0 ? 0x80 : 0);
            ClassicMatchStep.Run(ram, rom, host, null, null, state);
            if (state.Facts.Any(f => f.Action == MatchAction.Pass))
            {
                AssertGround(ram);
                Assert.Null(state.Rules);
                return;
            }
            if (step != 0) continue;
            Assert.Equal(1, ram[0x5C]);
            // Same career RAM, distant stored command. The default step state retains the original arc.
            byte[] baseline = ram.ToArray();
            int owner = ram[0x4D6];
            int target = owner + 2;
            baseline[0x650 + owner] |= 0x80;
            baseline[0x67E + owner] = (byte)(0x10 | target);
            baseline[0x314 + target] = baseline[0x314 + Ball];
            baseline[0x327 + target] = (byte)(baseline[0x327 + Ball] + 1);
            byte[] optedIn = baseline.ToArray();
            using (ClassicStepState.Enter(new ClassicStepState())) ClassicPassSetup.Initialize(baseline, Ball, rom);
            using (ClassicStepState.Enter(state)) ClassicPassSetup.Initialize(optedIn, Ball, rom);
            Assert.NotEqual(0, baseline[0x420 + Ball] | baseline[0x42E + Ball]);
            Assert.Equal(0, optedIn[0x420 + Ball] | optedIn[0x42E + Ball]);
            Assert.Equal(0x10, optedIn[0x2B]);
        }
        Assert.Fail("No classic career kickoff.");
    }

    [SkippableFact]
    public void AfterTheBreakTheOppositeSideAlsoRollsTheBall()
    {
        var rom = Rom();
        var config = new MatchConfig(0, 0, team0: 0, team1: 3, halfSeconds: 60);
        var match = MatchStarter.Start(config, rom, 0x2468).Match(rom, new MatchRules(config, holdsBreaks: true));
        Kick(match, 0);
        var pads = new byte[12];
        for (int i = 0; !match.HalfBreak && i < 10000; i++) match.Step(pads);
        Assert.True(match.HalfBreak);
        match.EndBreak();
        Assert.Equal(1, match.Ram[0x559]);
        Kick(match, 1);
    }

    [SkippableTheory]
    [InlineData(48, 2)]
    [InlineData(240, 2)]
    [InlineData(-48, 255)]
    public void SameAimAndHorizontalSpeedAsOpenPlayForNearDistantAndMissingTargets(int distance, int target)
    {
        var rom = Rom();
        var config = new MatchConfig(1, 0, team0: 0, team1: 3);
        var match = MatchStarter.Start(config, rom, 0x2468).Match(rom, new MatchRules(config));
        match.Step(new byte[4]);
        var kickoff = match.Ram.ToArray();
        kickoff[0x4B0] = 0x40;
        for (int o = 2; o <= 10; o += 2)
        {
            int x = (kickoff[0x314 + Ball] | kickoff[0x327 + Ball] << 8) + (o == 2 ? distance : -80);
            kickoff[0x314 + o] = (byte)x;
            kickoff[0x327 + o] = (byte)(x >> 8);
            kickoff[0x34D + o] = kickoff[0x34D + Ball];
            kickoff[0x360 + o] = kickoff[0x360 + Ball];
        }
        var normal = kickoff.ToArray();
        normal[0x59] = 2;
        normal[0x5C] = 0;
        var state = new ClassicStepState { Rules = match.Rules };
        using (ClassicStepState.Enter(state))
        {
            ClassicPassSetup.Initialize(kickoff, Ball, rom);
            Assert.Equal(target, state.Passes.Target);
            Assert.Equal(0x10, kickoff[0x2B]);
            Assert.Equal(0, kickoff[0x420 + Ball] | kickoff[0x42E + Ball]);
            ClassicPassSetup.Initialize(normal, Ball, rom);
            Assert.Equal(target, state.Passes.Target);
            if (distance == 240)
            {
                Assert.NotEqual(0, normal[0x420 + Ball] | normal[0x42E + Ball]);
                // A free kick uses the same sub-screen, a different field state.
                var other = normal.ToArray();
                other[0x59] = 1;
                other[0x5C] = 0x20;
                ClassicPassSetup.Initialize(other, Ball, rom);
                Assert.NotEqual(0, other[0x420 + Ball] | other[0x42E + Ball]);
            }
        }
        foreach (int i in new[] { 0x4B0, 0x3E8, 0x3F6, 0x404, 0x412 })
            Assert.Equal(normal[i + Ball], kickoff[i + Ball]);
    }
}
