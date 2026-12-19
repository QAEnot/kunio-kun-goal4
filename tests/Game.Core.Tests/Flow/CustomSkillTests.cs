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

    private static byte[] Target(ClassicMatch m, int dx = 0, int dy = 0, bool running = false)
    {
        var s = m.SaveState();
        PlaceAttacker(s, 0, false);
        s[0x45A] = running ? (byte)0xA1 : (byte)0x81;
        s[0x487] = running ? (byte)8 : (byte)0;
        s[0x651] &= 0x7F;
        s[0x4E4] = 200;
        s[0x4E5] = 50;
        s[0x4A4] = (byte)(s[0x4A3] ^ 128);
        int x = (s[0x314] | s[0x327] << 8) + dx;
        s[0x315] = (byte)x;
        s[0x328] = (byte)(x >> 8);
        s[0x34E] += (byte)dy;
        return s;
    }

    [SkippableTheory]
    [InlineData(SkillAttack.Power, 199, SkillJump.None)]
    [InlineData(SkillAttack.Strike, 200, SkillJump.None)]
    [InlineData(SkillAttack.Strike, 200, SkillJump.Normal)]
    public void AttackUsesNativeHpAndOnlyHitsOncePerPhaseEvenAfterRestore(SkillAttack attack, int hp, SkillJump jump)
    {
        var m = Start();
        m.Teams![0].SetCustomSkills([new CustomSkill("Strike", 1, 192, 1, true, true,
            [new(2, 0, 0, attack: attack, jump: jump), new(2, 0, 0, attack: attack)])]);
        m.LoadState(Target(m));
        Press(m, 0xC1);
        Assert.Equal(48, m.Ram[0x4E5]);
        Assert.Equal(hp, m.Ram[0x4E4]);
        Assert.Contains(m.Ram[0x45A] & 127, new[] { 0x3C, 0x3D });
        var spent = Target(m);
        Assert.Equal(64, spent[ClassicMatch.SnapshotSize + 12] & 64);
        m.LoadState(spent);
        Press(m, 0);
        Assert.Equal(50, m.Ram[0x4E5]);
        var snapshot = m.SaveState();
        m.LoadState(spent);
        Press(m, 0);
        Assert.Equal(snapshot, m.SaveState());
        m.LoadState(Target(m));
        Press(m, 0);
        Assert.Equal(48, m.Ram[0x4E5]);
    }

    [SkippableTheory]
    [InlineData(28, 0, 0, 0, false, false)]
    [InlineData(28, 0, 27, 0, false, true)]
    [InlineData(-28, 0, 27, 0, false, false)]
    [InlineData(-28, 0, 27, 0, true, true)]
    [InlineData(0, 20, 0, 0, false, false)]
    [InlineData(0, 20, 0, 19, false, true)]
    public void AttackAreaUsesFacingAndSideDistance(int dx, int dy, int reach, int width, bool left, bool hits)
    {
        var m = Start(left: left);
        var phase = new SkillPhase(3, 0, 0, attack: SkillAttack.Strike, reach: reach, widthY: width);
        m.Teams![0].SetCustomSkills([new CustomSkill("Strike", 1, 192, 1, true, true, [phase])]);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        Assert.Equal((4, reach == 0 ? 18 : reach, width == 0 ? 6 : width), ClassicBallCollision.AttackBounds(phase, rom));
        m.LoadState(Target(m, dx, dy));
        Press(m, left ? (byte)0xC2 : (byte)0xC1);
        Assert.Equal(hits ? 48 : 50, m.Ram[0x4E5]);
    }

    [SkippableTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void SlideOnlyTripsARunnerAndDoesNotDrainHp(bool running)
    {
        var m = Start();
        m.Teams![0].SetCustomSkills([new CustomSkill("Slide", 1, 192, 1, true, true,
            [new(3, 0, 0, attack: SkillAttack.Slide)])]);
        m.LoadState(Target(m, running: running));
        Press(m, 0xC1);
        Assert.Equal(running, (m.Ram[0x45A] & 127) is 0x2D or 0x2E);
        Assert.Equal(50, m.Ram[0x4E5]);
    }

    [SkippableTheory]
    [InlineData(0)]
    [InlineData(2)]
    public void GuardProtectsExactlyTheSelectedStepsRegardlessOfObjectOrder(int target)
    {
        var m = Start(extended: true);
        m.Humans!.SetObject(1, (byte)target);
        m.Teams![0].SetCustomSkills([new CustomSkill("Dodge", 63, 64, 0, target == 0, false,
            [new(2, 0, 0, protectedFromHits: true), new(2, 0, 0, effect: SkillEffect.Shield)])]);
        for (int step = 0; step < 3; step++)
        {
            var s = m.SaveState();
            if (step == 0 && target == 2)
            {
                s[0x45B] = 0x81;
                s[0x47B] = 0xFF;
                s[0x488] = 0;
                s[0x652] &= 0x7F;
            }
            PlaceAttacker(s, target, false);
            m.LoadState(s);
            Press(m, step == 0 ? (byte)64 : (byte)0);
            Assert.Equal(step < 2 ? 50 : 48, m.Ram[0x4E4 + target]);
        }
    }

    [SkippableTheory]
    [InlineData(false, 0x22, false)]
    [InlineData(true, 0x22, true)]
    [InlineData(true, 0x21, false)]
    public void BotOnlySubstitutesAnOptedInChallenge(bool enabled, byte order, bool expected)
    {
        var m = Start();
        m.Teams![1].SetCustomSkills([new CustomSkill("Slide", 63, 128, 1, false, false,
            [new(2, 0, 0), new(3, 1, 4, attack: SkillAttack.Slide)], allowBots: enabled)]);
        var s = m.SaveState();
        s[0x651] |= 128;
        s[0x45A] = 0x81;
        s[0x487] = 0;
        s[0x47A] = order;
        m.LoadState(s);
        Press(m, 0);
        Assert.Equal(expected, m.SaveState().Length > s.Length);
        if (!expected) return;
        for (int i = 1; i < 5; i++)
        {
            // The CPU can keep issuing the same challenge while the windup is in progress.
            var repeated = m.SaveState();
            repeated[0x47A] = order;
            m.LoadState(repeated);
            Press(m, 0);
        }
        var frame = m.SaveState();
        Assert.Equal(s.Length + CustomSkillState.Size, frame.Length);
        Assert.Equal(5, frame[s.Length + 24 + 1]);
    }

    [SkippableFact]
    public void LosingAChallengeStopsTheCustomSkillEvenIfTheNextPhaseWouldProtectIt()
    {
        var m = Start();
        m.Teams![0].SetCustomSkills([new CustomSkill("Strike", 1, 192, 1, true, true,
            [new(1, 0, 0, attack: SkillAttack.Strike), new(3, 0, 0, protectedFromHits: true)])]);
        var s = Target(m);
        s[0x4E4] = 30;
        s[0x4E5] = 200;
        m.LoadState(s);
        Press(m, 0xC1);
        Assert.Equal(198, m.Ram[0x4E5]);
        Assert.Contains(m.Ram[0x459] & 127, new[] { 0x2D, 0x2E });
        Assert.Equal(s.Length, m.SaveState().Length);
    }

    [SkippableFact]
    public void SkillSoundIsRequestedOnceAtTheStartOfEachPhase()
    {
        var m = Start();
        m.Teams![0].SetCustomSkills([new CustomSkill("Swing", 1, 192, 1, true, true,
            [new(2, 0, 0, sound: SkillSound.Swing), new(2, 0, 0, sound: SkillSound.Hit)])]);
        Press(m, 0xC1);
        Assert.Equal(0x3B, m.Ram[0x7FF]);
        var s = m.SaveState();
        s[0x7FF] = 0;
        m.LoadState(s);
        Press(m, 0);
        Assert.Equal(0, m.Ram[0x7FF]);
        Press(m, 0);
        Assert.Equal(0x36, m.Ram[0x7FF]);
    }

    [SkippableTheory]
    [InlineData(0x30, true, false)]
    [InlineData(0x30, false, true)]
    [InlineData(0x21, false, false)]
    public void BotCanUseAJumpAirMoveOrSprint(byte order, bool jump, bool inAir)
    {
        var m = Start();
        m.Teams![1].SetCustomSkills([new CustomSkill("Move", 63, 128, 1, false, false,
            [new(4, 1, 4, jump: jump ? SkillJump.Normal : SkillJump.None)], inAir: inAir, allowBots: true)]);
        var s = m.SaveState();
        s[0x651] |= 128;
        s[0x45A] = 0x81;
        s[0x487] = 0;
        s[0x47A] = order;
        m.LoadState(s);
        Press(m, 0);
        Press(m, 0);
        var frame = m.SaveState();
        Assert.Equal(s.Length + CustomSkillState.Size, frame.Length);
        Assert.Equal(inAir ? 1 : 2, frame[s.Length + 24 + 1]);
        Assert.Equal(jump || inAir, m.Ram[0x387] > 0);
    }

    [SkippableTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BotSlideCanTakeTheBallFromAStandingOwnerLikeTheBuiltInSlide(bool custom)
    {
        var m = Start();
        m.Teams![1].SetCustomSkills([new CustomSkill("Slide", 63, 128, 1, false, false,
            [new(5, 1, 4, attack: SkillAttack.Slide)], allowBots: custom)]);
        var s = Target(m, dx: 10);
        s[0x651] |= 128;
        s[0x47A] = 0x23;
        s[0x459] = 0x81;
        s[0x486] = 0x40;
        m.LoadState(s);
        Press(m, 0);
        Assert.Equal(1, m.Ram[0x4D6]);
        Assert.Equal(200, m.Ram[0x4E4]);
        Assert.Equal(s.Length, m.SaveState().Length);
    }

    [SkippableTheory]
    [InlineData(SkillAttack.Strike, true, true)]
    [InlineData(SkillAttack.Strike, false, false)]
    [InlineData(SkillAttack.Slide, true, false)]
    public void MidairAttackChecksAltitudeAndKeepsTheJumpArc(SkillAttack attack, bool sameHeight, bool hit)
    {
        var m = Start();
        m.Teams![0].SetCustomSkills([Leap(SkillJump.High), new CustomSkill("Air", 1, 64, 0, true, false,
            [new(4, 0, 0, attack: attack)], inAir: true)]);
        Press(m, 0xC1);
        for (int step = 1; step < 8; step++) Press(m, 0);
        Assert.True(Height(m) > 30);
        var s = Target(m, running: true);
        if (sameHeight)
        {
            s[0x45A] = 0xB0;
            s[0x487] |= 128;
            s[0x387] = s[0x386];
        }
        m.LoadState(s);
        Press(m, 0);
        int height = Height(m);
        m.LoadState(s);
        Press(m, 64);
        Assert.Equal(2, m.SaveState()[ClassicMatch.SnapshotSize]);
        Assert.Equal(height, Height(m));
        Assert.Equal(hit ? 48 : 50, m.Ram[0x4E5]);
        Assert.Equal(hit, (m.SaveState()[ClassicMatch.SnapshotSize + 12] & 64) != 0);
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
