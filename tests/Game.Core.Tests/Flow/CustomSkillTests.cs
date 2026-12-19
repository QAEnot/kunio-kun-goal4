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
}
