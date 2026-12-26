using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class KneeTests
{
    private const byte A = 0x80, B = 0x40, Right = 1;

    private static void Step(ClassicMatch m, int input) => m.Step(new byte[] { (byte)input, 0, 0, 0 });

    private static ClassicMatch Match(ClassicPrgRom rom, byte[] state, SkillRule rule = SkillRule.Hack) =>
        new(rom, state) { Rules = new MatchRules(new MatchConfig(1, 0, team0: 0, team1: 3, skillRule: rule)) };

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    // Give the second human the ball nearby, out of contact range. Pad 0 is the defender.
    private static byte[] Defending(ClassicPrgRom rom)
    {
        var state = BallShotFromTheBallTests.Holding(rom);
        int x = (state[0x314] | state[0x327] << 8) - 52;
        state[0x315] = (byte)x;
        state[0x328] = (byte)(x >> 8);
        state[0x34E] = state[0x34D];
        state[0x361] = state[0x360];
        state[0x67A] = 0xFF;
        state[0x4D6] = 1;
        state[0x486] &= 0xBF;
        state[0x487] |= 0x40;
        state[0x52A] &= 0x7F;
        state[0x52B] |= 0x80;
        state[0x569] = 1;
        state[0x651] &= 0x7F;
        state[0x45A] = 1;
        state[0x47A] = 0xFF;
        state[0x4F1] = 0x40;
        var m = Match(rom, state);
        Step(m, 0);
        return m.SaveState();
    }

    private static ClassicMatch Attack(ClassicPrgRom rom, int button, SkillRule rule = SkillRule.Hack, bool skill = true)
    {
        byte[] state = Defending(rom);
        if (!skill) state[0x4F1] &= 0xBF;
        var match = Match(rom, state, rule);
        Step(match, button | Right);
        Step(match, 0);
        Assert.Equal(button == B ? 0xA2 : 0xA3, match.Ram[0x459]);
        return match;
    }

    [SkippableFact]
    public void FreshBWorksOnEverySlideStepAndStopsAtTheTransition()
    {
        var rom = Rom();
        var attack = Attack(rom, A);
        for (int i = 0; i < 7; i++)
        {
            Assert.Equal(0xA3, attack.Ram[0x459]);
            var state = attack.SaveState();
            foreach (int dir in new[] { 0, 1, 2, 4, 8, 5, 6, 9, 10 })
            {
                var m = Match(rom, state);
                Step(m, B | dir);
                Assert.Equal(0xD8, m.Ram[0x459]);
                Assert.True(m.Ram[0x386] > 0);
                int angle = dir == 0 ? state[0x4A3] | 0x40 :
                    rom.ReadByte(ClassicRomAddress.Source(4, (ushort)(0xB727 + dir)));
                Assert.Equal(angle, m.Ram[0x496]);
            }
            Step(attack, 0);
        }
        Assert.Equal(2, attack.Ram[0x459]);
        Step(attack, B);
        for (int i = 0; i < 10; i++)
        {
            Assert.NotEqual(0x58, attack.Ram[0x459] & 127);
            Step(attack, 0);
        }
    }

    [SkippableFact]
    public void NoChainWithoutTheSkillOrInOriginal()
    {
        var rom = Rom();
        foreach (var m in new[] { Attack(rom, A, skill: false), Attack(rom, A, SkillRule.Original) })
        {
            for (int i = 0; i < 12; i++)
            {
                Step(m, i == 0 ? B : 0);
                Assert.NotEqual(0x58, m.Ram[0x459] & 127);
            }
        }
    }

    [SkippableTheory]
    [InlineData(A, A, 7)]
    [InlineData(B, A, 6)]
    [InlineData(B, B, 6)]
    public void NoKneeOnSlideAOrEitherButtonDuringAnElbow(int button, int followUp, int steps)
    {
        var rom = Rom();
        var attack = Attack(rom, button);
        for (int i = 0; i < steps; i++)
        {
            Assert.Equal(button == B ? 0xA2 : 0xA3, attack.Ram[0x459]);
            var m = Match(rom, attack.SaveState());
            for (int j = 0; j < 10; j++)
            {
                Step(m, j == 0 ? followUp : 0);
                Assert.NotEqual(0x58, m.Ram[0x459] & 127);
            }
            Step(attack, 0);
        }
    }

    [SkippableFact]
    public void NewBAfterHeldSlideButNotAFreshChord()
    {
        var rom = Rom();
        var m = Match(rom, Defending(rom));
        for (int i = 0; i < 5; i++) Step(m, A);
        Assert.Equal(0xA3, m.Ram[0x459]);
        Step(m, B | A);
        Assert.Equal(0xD8, m.Ram[0x459]);
        var chord = Attack(rom, A);
        Step(chord, A | B);
        Assert.NotEqual(0x58, chord.Ram[0x459] & 127);
    }

    [SkippableFact]
    public void FreshAWithBHeldDuringAnElbowNoLongerStartsAKnee()
    {
        var rom = Rom();
        var m = Match(rom, Defending(rom));
        for (int i = 0; i < 5; i++) Step(m, B);
        Assert.Equal(0xA2, m.Ram[0x459]);
        Step(m, B | A);
        Assert.NotEqual(0x58, m.Ram[0x459] & 127);
    }

    [SkippableFact]
    public void HeldBRequiresReleaseAndRepressDuringSlide()
    {
        var rom = Rom();
        var state = Attack(rom, A).SaveState();
        state[0x04] = B; // ClassicPadPoll: B was already down on the preceding poll.
        var m = Match(rom, state);
        Step(m, B);
        Assert.Equal(0xA3, m.Ram[0x459]);
        Step(m, 0);
        Step(m, B);
        Assert.Equal(0xD8, m.Ram[0x459]);
    }

    [SkippableTheory]
    [InlineData(SkillRule.Original, 0x58)]
    [InlineData(SkillRule.Hack, 0x19)]
    public void LandingBStillUsesTheKneeOnlyInOriginal(SkillRule rule, int expected)
    {
        var rom = Rom();
        var m = Match(rom, Defending(rom), rule);
        for (int i = 0; i <= 16; i++) Step(m, i == 0 ? A | B : 0);
        Assert.Equal(2, m.Ram[0x459]);
        Step(m, 0);
        Step(m, 0);
        Step(m, B);
        Step(m, 0);
        Assert.Equal(expected, m.Ram[0x459] & 127);
    }

    [SkippableFact]
    public void ReplayReadsTheOwnerOfASharedPadSlot()
    {
        var rom = Rom();
        var state = Attack(rom, A).SaveState();
        var humans = new HumanControl();
        humans.SetObject(1, 2);
        humans.SetObject(5, 4);
        humans.SetObject(7, 0);
        HumanSetup.Apply(state.AsSpan(0, ClassicMatch.StateSize), humans);
        var m = Match(rom, state);
        m.Humans = humans;
        var pads = new byte[HumanControl.Humans];
        pads[4] = B;
        m.Step(pads);
        Assert.Equal(0xA3, m.Ram[0x459]);
        var replay = Match(rom, m.SaveState());
        for (int i = 0; i < 10; i++)
        {
            pads[6] = i == 0 ? (byte)(B | Right) : (byte)0;
            m.Step(pads);
            replay.Step(pads);
            if (i == 0) Assert.Equal(0xD8, m.Ram[0x459]);
            Assert.Equal(m.Hash(), replay.Hash());
        }
    }
}
