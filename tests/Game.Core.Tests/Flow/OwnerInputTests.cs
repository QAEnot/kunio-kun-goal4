using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class OwnerInputTests
{
    private const byte A = 0x80, B = 0x40;

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static ClassicMatch Match(ClassicPrgRom rom, byte[] state, SkillRule rule, bool online)
    {
        var config = new MatchConfig(1, 0, team0: 0, team1: 3, skillRule: rule);
        return new ClassicMatch(rom, state) { Rules = online ? MatchRules.ForNetplay(config) : new MatchRules(config) };
    }

    private static void Step(ClassicMatch m, byte input) => m.Step(new byte[] { input, 0, 0, 0 });

    private static void ExpectKick(ClassicMatch m, byte input, MatchAction expected)
    {
        for (int i = 0; i < 12 && !m.Facts!.Any(f => f.Player == 0 && f.Action == expected); i++)
            Step(m, input);
        Assert.Contains(m.Facts!, f => f.Player == 0 && f.Action == expected);
    }

    // A loose ball at the player's feet. Team 0 still has bot 2 as its command target.
    private static byte[] Pickup(ClassicPrgRom rom)
    {
        var state = BallShotFromTheBallTests.Holding(rom);
        state[0x4D6] = 1;
        state[0x492] = 0;
        state[0x52A] &= 0x7F;
        state[0x486] &= 0xBF;
        state[0x465] = 7;
        state[0x392] = state[0x3A5] = 0;
        state[0x67A] = 0xF2;
        state[0x300] &= 0xFE; // next step is team 1's turn to refresh its target
        return state;
    }

    [SkippableTheory]
    [InlineData(SkillRule.Hack, B, 9)]
    [InlineData(SkillRule.Original, B, 9)]
    [InlineData(SkillRule.Hack, A, 10)]
    [InlineData(SkillRule.Original, A, 10)]
    public void TapResolvesOnFirstPollWithBall(SkillRule rule, byte button, int action)
    {
        var rom = Rom();
        var state = Pickup(rom);
        foreach (bool online in new[] { false, true })
        {
            var m = Match(rom, state, rule, online);
            Step(m, button);
            Assert.Equal((0, 64, 2), ((int)m.Ram[0x4D6], m.Ram[0x492] & 64, m.Ram[0x67A] & 15));
            m.Facts = [];
            Step(m, 0);
            Assert.Equal(online ? action : 0x11, m.Ram[0x459] & 127);
            if (online) ExpectKick(m, 0, button == B ? MatchAction.Shot : MatchAction.Pass);
        }
    }

    [SkippableTheory]
    [InlineData(SkillRule.Hack)]
    [InlineData(SkillRule.Original)]
    public void LastTouchAloneStillAllowsCalling(SkillRule rule)
    {
        var rom = Rom();
        var state = Pickup(rom);
        state[0x4D6] = 0; // previous toucher, ball loose
        state[0x333]++;
        var m = Match(rom, state, rule, true);
        Step(m, B);
        Assert.Equal((0, 0, 2), ((int)m.Ram[0x4D6], m.Ram[0x492] & 64, m.Ram[0x67A] & 15));
        Step(m, 0);
        Assert.Equal(0x11, m.Ram[0x459] & 127);
    }

    [SkippableFact]
    public void HighReceptionReplacesCallWithoutLosingItsOwnAnimation()
    {
        var rom = Rom();
        var state = Pickup(rom);
        state[0x459] = 0x11;
        state[0x465] = 6;
        state[0x392] = 12;
        state[0x43A] = 0xFE;
        var m = Match(rom, state, SkillRule.Hack, true);
        Step(m, 0);
        Assert.Equal((0, 0x0B, 9, 0), ((int)m.Ram[0x4D6], m.Ram[0x459] & 127, m.Ram[0x465] & 127, m.Ram[0x74] & 127));
    }

    [SkippableTheory]
    [InlineData(SkillRule.Hack)]
    [InlineData(SkillRule.Original)]
    public void HeldDirectionalPassStillBecomesAPassShot(SkillRule rule)
    {
        var rom = Rom();
        var state = Pickup(rom);
        state[0x574] = A >> 1;
        state[0x578] = (byte)(rule == SkillRule.Hack ? T358Skills.PairWindow - 2 : 0);
        var m = Match(rom, state, rule, true);
        m.Facts = [];
        Step(m, A | 1);
        Assert.Equal((0, 64, 2), ((int)m.Ram[0x4D6], m.Ram[0x492] & 64, m.Ram[0x67A] & 15));
        Step(m, A | 1);
        Assert.Equal(10, m.Ram[0x459] & 127);
        ExpectKick(m, A | 1, MatchAction.PassShot);
    }

    [SkippableFact]
    public void GuestInSharedPadSlotShootsOnPickup()
    {
        var rom = Rom();
        var state = Pickup(rom);
        var humans = new HumanControl();
        humans.SetObject(1, 4);
        humans.SetObject(5, 6);
        humans.SetObject(7, 0);
        HumanSetup.Apply(state.AsSpan(0, ClassicMatch.StateSize), humans);
        var m = Match(rom, state, SkillRule.Hack, true);
        m.Humans = humans;
        var pads = new byte[HumanControl.Humans];
        pads[6] = B;
        m.Step(pads);
        Assert.Equal((0, 64, 2), ((int)m.Ram[0x4D6], m.Ram[0x492] & 64, m.Ram[0x67A] & 15));
        pads[6] = 0;
        m.Step(pads);
        Assert.Equal(9, m.Ram[0x459] & 127);
    }

    [SkippableTheory]
    [InlineData(SkillRule.Hack)]
    [InlineData(SkillRule.Original)]
    public void ReceivingWhileCallingClosesMouthOnContact(SkillRule rule)
    {
        var rom = Rom();
        var state = Pickup(rom);
        state[0x459] = 0x11;
        foreach (bool online in new[] { false, true })
        {
            var m = Match(rom, state, rule, online);
            Step(m, 0);
            Assert.Equal((0, 64), ((int)m.Ram[0x4D6], m.Ram[0x492] & 64));
            Assert.Equal(online ? 1 : 0x11, m.Ram[0x459] & 127);
            if (!online) continue;
            Assert.Equal(0, m.Ram[0x74] & 127);
            Step(m, B);
            Step(m, 0);
            Assert.Equal(9, m.Ram[0x459] & 127);
        }
    }
}
