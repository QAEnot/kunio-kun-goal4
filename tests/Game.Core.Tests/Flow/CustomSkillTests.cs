using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

public class CustomSkillTests
{
    private static ClassicMatch Start(int characters = 1, bool extended = false, bool left = false)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 0, team0: 0, team1: 3);
        var records = MatchStarter.Records(config, rom);
        records[0].SetCustomSkills([new CustomSkill("Dash", characters, 192, 1, true, true,
            [new(4, 1, 6), new(3, 8, 4), new(2, 1, 3)])]);
        var state = BallShotFromTheBallTests.Holding(rom);
        state[0x4A3] = left ? (byte)128 : (byte)0;
        var match = new ClassicMatch(rom, state) { Rules = new MatchRules(config), Teams = records };
        if (extended)
        {
            match.Humans = new HumanControl();
            match.Humans.SetObject(1, 0);
        }
        return match;
    }

    private static void Press(ClassicMatch m, byte bits)
    {
        var pads = new byte[m.Humans == null ? 4 : 12];
        pads[0] = bits;
        m.Step(pads);
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DashWithBallThenSidestepThenRunAndReplay(bool extended)
    {
        var m = Start(extended: extended);
        int size = m.SaveState().Length;
        static int X(ClassicMatch m) => m.Ram[0x314] | m.Ram[0x327] << 8;
        int x = X(m);
        Press(m, 0xC1);
        Assert.Equal(size + CustomSkillState.Size, m.SaveState().Length);
        for (int i = 1; i < 4; i++) Press(m, 1);
        Assert.True(X(m) > x);
        int y = m.Ram[0x34D];
        var checkpoint = m.SaveState();
        for (int i = 0; i < 3; i++) Press(m, 1);
        Assert.True(m.Ram[0x34D] < y);
        for (int i = 0; i < 3; i++) Press(m, 1);
        Assert.Equal(0x21, m.Ram[0x459] & 127);
        Assert.Equal(0, m.Ram[0x4D6]);
        Assert.Equal(0x40, m.Ram[0x492] & 0x40);
        Assert.Equal(size, m.SaveState().Length);
        var after = m.SaveState();
        m.LoadState(checkpoint);
        for (int i = 0; i < 6; i++) Press(m, 1);
        Assert.Equal(after, m.SaveState());
    }

    [SkippableFact]
    public void HoldingTheComboThroughTheDashDoesNotQueueAJump()
    {
        var m = Start();
        for (int i = 0; i < 16; i++) Press(m, 0xC1);
        Assert.Equal(0x21, m.Ram[0x459] & 127);
        Assert.Equal(0x40, m.Ram[0x492] & 0x40);
        Assert.Equal(ClassicMatch.SnapshotSize, m.SaveState().Length);
    }

    [SkippableFact]
    public void FreshPressOnFirstFreeStepCanStartTheNextMove()
    {
        var m = Start();
        Press(m, 0xC1);
        for (int i = 1; i < 9; i++) Press(m, 1);
        Press(m, 0xC1);
        Assert.Equal(ClassicMatch.SnapshotSize + CustomSkillState.Size, m.SaveState().Length);
        Assert.Equal(1, m.SaveState()[ClassicMatch.SnapshotSize + 24]);
    }

    [SkippableFact]
    public void WithoutBallMoveCanStopInPlaceAndUsesOnlyItsOwnButton()
    {
        var m = Start();
        m.Teams![0].SetCustomSkills([new CustomSkill("Wait", 1, 64, 0, false, false, [new(3, 0, 15)])]);
        var state = m.SaveState();
        state[0x4D6] = 2;
        state[0x486] &= 0xBF;
        state[0x488] |= 0x40;
        m.LoadState(state);
        Press(m, 64);
        Assert.Equal(ClassicMatch.SnapshotSize + CustomSkillState.Size, m.SaveState().Length);
        Press(m, 0);
        Press(m, 0);
        Assert.Equal(state[0x314], m.Ram[0x314]);
        Assert.Equal(state[0x34D], m.Ram[0x34D]);
        Press(m, 0);
        Assert.Equal(ClassicMatch.SnapshotSize, m.SaveState().Length);
        Assert.Equal(1, m.Ram[0x459] & 127);
    }

    [SkippableFact]
    public void ForwardMirrorsAndLosingPossessionEndsTheMove()
    {
        var m = Start(left: true);
        int x = m.Ram[0x314] | m.Ram[0x327] << 8;
        Press(m, 0xC2);
        Press(m, 0);
        Assert.True((m.Ram[0x314] | m.Ram[0x327] << 8) < x);
        var moving = m.SaveState();
        Assert.Equal(ClassicMatch.SnapshotSize + CustomSkillState.Size, moving.Length);
        moving[0x492] &= 0xBF;
        moving[0x4D6] = 1;
        m.LoadState(moving);
        Press(m, 0);
        Assert.Equal(ClassicMatch.SnapshotSize, m.SaveState().Length);
    }

    [Fact]
    public void SameTriggerAllowedForDifferentCharactersOrPossessionOnly()
    {
        static CustomSkill Dash(string name, int mask, bool ball) =>
            new(name, mask, 192, 1, ball, true, [new SkillPhase(4, 1, 6)]);
        var first = Dash("Dash", 5, true);
        CustomSkill.ValidateSet([first, Dash("Turn", 2, true), Dash("Feint", 5, false)]);
        CustomSkill.ValidateSet([first, new CustomSkill("Air", 5, 192, 1, true, false, [new(4, 1, 6)], inAir: true)]);
        Assert.Throws<ArgumentException>(() => CustomSkill.ValidateSet([first, Dash("Turn", 4, true)]));
        Assert.Throws<ArgumentException>(() => CustomSkill.ValidateSet([first, Dash("Dash", 2, false)]));
    }

    [SkippableFact]
    public void UnassignedCharacterKeepsTheOriginalCombo()
    {
        var m = Start(2);
        int size = m.SaveState().Length;
        Press(m, 0xC1);
        Assert.Equal(size, m.SaveState().Length);
    }

    private static CustomSkill Leap(SkillJump jump, int steps = 30) =>
        new("Leap", 1, 192, 1, true, true, [new(steps, 0, 0, jump: jump)]);

    private static CustomSkill Air() =>
        new("Air", 1, 64, 0, true, false, [new(2, 8, 3), new(30, 0, 0)], inAir: true);

    private static int Height(ClassicMatch m) => (short)(m.Ram[0x386] | m.Ram[0x399] << 8);

    [SkippableTheory]
    [InlineData(SkillJump.Normal, 0x30, 4)]
    [InlineData(SkillJump.High, 0x57, 6)]
    public void TakeoffOccursOnceAtPhaseStartAndContinuesIntoRun(SkillJump jump, int action, int initialHeight)
    {
        var m = Start();
        m.Teams![0].SetCustomSkills([new CustomSkill("Leap", 1, 192, 1, true, true,
            [new(2, 1, 3), new(4, 0, 0, jump: jump), new(26, 0, 0)])]);
        Press(m, 0xC1);
        Press(m, 1);
        Assert.Equal(0, Height(m));
        Press(m, 1);
        Assert.Equal(action, m.Ram[0x459] & 127);
        Assert.Equal(initialHeight, Height(m));
        var snapshot = m.SaveState();
        for (int i = 3; i <= 32; i++) Press(m, 1);
        Assert.Equal(0, Height(m));
        Assert.Equal(0x21, m.Ram[0x459] & 127);
        Assert.Equal(0x40, m.Ram[0x492] & 0x40);
        Assert.Equal(0, m.Ram[0x4D6]);
        var result = m.SaveState();
        Assert.Equal(ClassicMatch.SnapshotSize, result.Length);
        m.LoadState(snapshot);
        for (int i = 3; i <= 32; i++) Press(m, 1);
        Assert.Equal(result, m.SaveState());
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AirMoveCanFollowANativeOrAuthoredJumpAndKeepsTheArc(bool authored)
    {
        var m = Start();
        m.Teams![0].SetCustomSkills([Leap(SkillJump.Normal), Air()]);
        Press(m, authored ? (byte)0xC1 : (byte)0xC8);
        Press(m, 0);
        Assert.Equal(0x30, m.Ram[0x459] & 127);
        int y = m.Ram[0x34D];
        var atStart = m.SaveState();
        Press(m, 64);
        Assert.Equal(2, m.SaveState()[ClassicMatch.SnapshotSize]);
        Press(m, 0);
        Assert.True(m.Ram[0x34D] < y);
        int height = Height(m);
        var active = m.SaveState();
        m.LoadState(atStart);
        Press(m, 0);
        Press(m, 0);
        Assert.Equal(height, Height(m));
        m.LoadState(active);
        for (int i = 0; i < 30 && Height(m) > 0; i++) Press(m, 0);
        Assert.Equal(0, Height(m));
        Assert.Equal(ClassicMatch.SnapshotSize, m.SaveState().Length);
    }

    [SkippableTheory]
    [InlineData(SkillRule.Original)]
    [InlineData(SkillRule.Hack)]
    public void JumpWithoutPossessionCanBeRedirectedInFlight(SkillRule rule)
    {
        var m = Start();
        m.Rules = new MatchRules(new MatchConfig(1, 0, team0: 0, team1: 3, skillRule: rule));
        m.Teams![0].SetCustomSkills([new CustomSkill("Air", 1, 128, 0, false, false, [new(2, 8, 3)], inAir: true)]);
        var state = m.SaveState();
        state[0x4D6] = 2;
        state[0x486] &= 0xBF;
        state[0x488] |= 0x40;
        m.LoadState(state);
        Press(m, 0xC0);
        Press(m, 0);
        Assert.True(Height(m) > 0);
        Assert.Equal(state.Length, m.SaveState().Length);
        int y = m.Ram[0x34D];
        Press(m, 0x80);
        Assert.Equal(state.Length + CustomSkillState.Size, m.SaveState().Length);
        Press(m, 0);
        Assert.True(m.Ram[0x34D] < y);
        Press(m, 0);
        Assert.Equal(state.Length, m.SaveState().Length);
        Assert.True(Height(m) > 0);
    }

    [SkippableTheory]
    [InlineData(SkillJump.None, false, false, true)]
    [InlineData(SkillJump.Normal, false, true, true)]
    [InlineData(SkillJump.High, false, true, false)]
    [InlineData(SkillJump.High, false, true, true, 7)]
    [InlineData(SkillJump.Normal, true, true, true)]
    [InlineData(SkillJump.Normal, true, false, false)]
    public void OpponentUsesNativeContactAndInterruptsBeforeSnapshot(SkillJump jump, bool airMove, bool airHit, bool hit, int frame = -1)
    {
        var m = Start();
        m.Teams![0].SetCustomSkills([Leap(jump), Air()]);
        Press(m, 0xC1);
        Press(m, 0);
        if (airMove) Press(m, 64);
        if (frame >= 0)
        {
            // $57 uses the ROM's frame-dependent contact table. Only frame 7 has a hitbox.
            for (int i = 0; i < 32 && Height(m) > 0 && m.Ram[0x94] != frame; i++) Press(m, 0);
            Assert.Equal(frame, m.Ram[0x94]);
        }
        byte[] s = m.SaveState();
        Assert.Equal(airMove ? 2 : 1, s[ClassicMatch.SnapshotSize]);
        // Opponent 1 runs AFTER the target. Use a ground attack ($22) or an airborne attack ($3B)
        // at the same spot. A ground attack must miss the jumping target.
        PlaceAttacker(s, 0, airHit);
        m.LoadState(s);
        Press(m, 0);
        Assert.Equal(hit ? 48 : 50, m.Ram[0x4E4]);
        Assert.Equal(hit, (m.Ram[0x459] & 127) is 0x3C or 0x3D);
        Assert.Equal(hit ? ClassicMatch.SnapshotSize : s.Length, m.SaveState().Length);
        if (hit)
        {
            Press(m, 64);
            Assert.Equal(ClassicMatch.SnapshotSize, m.SaveState().Length);
        }
    }

    // The opposite order. The victim must not override a blow with their next phase.
    [SkippableTheory]
    [InlineData(SkillJump.None)]
    [InlineData(SkillJump.Normal)]
    public void EarlierOpponentInterruptsTheNextPhaseWithoutTheBall(SkillJump jump)
    {
        var m = Start(extended: true);
        m.Humans!.SetObject(1, 2);
        m.Teams![0].SetCustomSkills([new CustomSkill("Dodge", 63, 64, 0, false, false,
            [new(2, 0, 0, jump: jump), new(6, 1, 5)])]);
        var ready = m.SaveState();
        ready[0x45B] = 0x81;
        ready[0x47B] = 0xFF;
        ready[0x488] = 0;
        ready[0x652] &= 0x7F;
        m.LoadState(ready);
        Press(m, 64);
        Press(m, 0);
        byte[] s = m.SaveState();
        Assert.Equal(ready.Length + CustomSkillState.Size, s.Length);
        PlaceAttacker(s, 2, jump != SkillJump.None);
        m.LoadState(s);
        Press(m, 0);
        Assert.Equal(48, m.Ram[0x4E6]);
        Assert.Contains(m.Ram[0x45B] & 127, new[] { 0x3C, 0x3D });
        Assert.Equal(ready.Length, m.SaveState().Length);
    }

    private static void PlaceAttacker(byte[] s, int target, bool airHit)
    {
        foreach (int a in new[] { 0x301, 0x314, 0x327, 0x33A, 0x34D, 0x360 }) s[a + 1] = s[a + target];
        foreach (int a in new[] { 0x373, 0x386, 0x399, 0x420, 0x42E, 0x43C, 0x44A }) s[a + 1] = airHit ? s[a + target] : (byte)0;
        foreach (int a in new[] { 0x3E8, 0x3F6, 0x404, 0x412, 0x94, 0x46C }) s[a + 1] = 0;
        s[0x45A] = airHit ? (byte)0xBB : (byte)0xA2;
        s[0x487] = airHit ? (byte)128 : (byte)0;
        s[0xD9 + target] = s[0xDA] = 1; // both objects on screen (B3A0)
        s[0x47A] = 0xFF;
        s[0x88] = 6;
        s[0x4E4 + target] = 50;
        s[0x4E5] = 200;
    }
}
