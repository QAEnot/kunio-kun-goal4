using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E32.k/l. Offsets count field steps from the first input after a running reception.</summary>
public sealed class ReceptionTests
{
    private const byte A = 0x80, B = 0x40, Right = 1;

    private static void Step(ClassicMatch m, int input) => m.Step(new byte[] { (byte)input, 0, 0, 0 });

    private static ClassicMatch Match(ClassicPrgRom rom, byte[] state, SkillRule rule = SkillRule.Original) =>
        new(rom, state) { Rules = new MatchRules(new MatchConfig(1, 0, team0: 0, team1: 3, skillRule: rule)) };

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    // Start from open play. Put a loose descending ball in the runner's path and isolate the
    // receiver. Let the usual collision code choose the reception, including its initial height.
    private static byte[] Receive(ClassicPrgRom rom, int height, bool run = true)
    {
        var config = new MatchConfig(1, 0, team0: 0, team1: 3, skillRule: SkillRule.Original);
        var match = Match(rom, MatchStarter.Start(config, rom, 0x2468).Ram.ToArray());
        for (int s = 0; s < 160; s++)
            Step(match, s is >= 120 and < 125 ? A : s >= 152 && (!run || s != 153) ? Right : 0);

        byte[] state = match.SaveState();
        for (int o = 1; o < 10; o++) { state[0x314 + o] = 0x20; state[0x327 + o] = 3; }
        int x = (state[0x314] | state[0x327] << 8) + 9;
        state[0x320] = (byte)x;
        state[0x333] = (byte)(x >> 8);
        state[0x359] = state[0x34D];
        state[0x36C] = state[0x360];
        state[0x465] = 6;
        state[0x392] = (byte)(height + 2);
        state[0x43A] = 0xFE;
        state[0x42C] = 0;
        state[0x3F4] = state[0x402] = state[0x410] = state[0x41E] = 0;
        var m = Match(rom, state);
        Step(m, Right);
        Assert.Equal((0, height, run ? 0x26 : 0x0B, run ? 0x15 : 9),
            ((int)m.Ram[0x4D6], (int)m.Ram[0x392], (int)m.Ram[0x459], (int)m.Ram[0x465]));
        return m.SaveState();
    }

    [SkippableTheory]
    [InlineData(5, 8)]
    [InlineData(8, 11)]
    [InlineData(9, -1)]
    [InlineData(10, -1)]
    [InlineData(11, -1)]
    public void RunningShotMatchesOriginalRouterAndObjectStep(int press, int release)
    {
        var rom = Rom();
        byte[] state = Receive(rom, 10);
        var match = Match(rom, state);
        match.Facts = [];
        var cpu = new SubroutineRunner(LocalAssets.Rom!);
        byte[] r = state[..0x800];
        bool swung = false;
        int shot = -1;
        for (int i = 0; i < 24; i++)
        {
            byte pad = (byte)(Right | (i >= press && i < press + 3 ? B : 0));
            r[8] = (byte)(pad & ~r[4]);
            r[4] = pad;
            cpu.Call(0xB4C9, r, new CpuRegisters(0, 0, 0), 0, 8, 9);
            cpu.Call(0xBD6A, r, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Step(match, pad);

            // Player action, subtype, possession, ball motion, height and juggle timer.
            Assert.Equal((r[0x459], r[0x46C], r[0x486], r[0x465], r[0x392], r[0x526]),
                (match.Ram[0x459], match.Ram[0x46C], match.Ram[0x486], match.Ram[0x465], match.Ram[0x392], match.Ram[0x526]));
            swung |= (r[0x459] & 127) == 9;
            if (release < 0 && i == 13)
                Assert.Equal((9, 6, 0), (r[0x459] & 127, r[0x465] & 127, r[0x486] & 0x40));
            if (r[0x465] != 0x85) continue;
            Assert.Contains(match.Facts, f => f.Player == 0 && f.Action == MatchAction.Shot);
            shot = i;
            break;
        }
        Assert.True(swung);
        Assert.Equal(release, shot);
    }

    [SkippableTheory]
    [InlineData(4, 6)]
    [InlineData(10, 9)]
    [InlineData(16, 11)]
    public void OriginalMissWindowDependsOnHeight(int height, int originalStart)
    {
        var rom = Rom();
        var state = Receive(rom, height);
        foreach (int dir in new[] { 0, (int)Right })
        for (int press = 0; press < 14; press++)
        {
            var match = Match(rom, state);
            match.Facts = [];
            bool shot = false;
            for (int i = 0; i < press + 20; i++)
            {
                Step(match, dir | (i >= press && i < press + 3 ? B : 0));
                if (!match.Facts.Any(f => f.Player == 0 && f.Action == MatchAction.Shot)) continue;
                shot = true;
                break;
            }
            // After expiry the same input can resolve as a loose-ball action.
            bool miss = press >= originalStart && press <= 11;
            Assert.True(shot != miss, $"height {height}, direction {dir}, B at {press}, shot {shot}");
        }
    }

    [SkippableTheory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(10)]
    [InlineData(16)]
    [InlineData(28)]
    public void HackCompletesKicksThroughoutTheJuggle(int height)
    {
        var rom = Rom();
        var state = Receive(rom, height);
        foreach (int dir in new[] { 0, 1, 2, 4, 8, 5, 6, 9, 10 })
        foreach ((int button, int hold) in new[] { (A, 1), (A, 14), (B, 1), (B, 3), (B, 14) })
        for (int press = 0; press < 14; press++)
        {
            var match = Match(rom, state, SkillRule.Hack);
            match.Facts = [];
            var expected = button == B ? MatchAction.Shot :
                hold == 1 || dir == 0 ? MatchAction.Pass : MatchAction.PassShot;
            MatchAction? actual = null;
            for (int i = 0; i < press + 20 && actual == null; i++)
            {
                Step(match, (i < press ? Right : dir) | (i >= press && i < press + hold ? button : 0));
                foreach (var fact in match.Facts)
                    if (fact.Player == 0 && fact.Action is MatchAction.Shot or MatchAction.Pass or MatchAction.PassShot)
                        actual = fact.Action;
            }
            Assert.True(actual == expected, $"height {height}, dir {dir}, press {press}, hold {hold}, expected {expected}, got {actual}");
        }
    }

    [SkippableTheory]
    [InlineData(13, 0x30)] // airborne interception at expiry
    [InlineData(14, 0x23)] // tackle after the ball settles
    public void OpponentCanStillTakeTheBallDuringASwing(int before, byte move)
    {
        var rom = Rom();
        var match = Match(rom, Receive(rom, 10), SkillRule.Hack);
        for (int i = 0; i < before; i++) Step(match, Right | (i == 11 ? B : 0));
        Assert.Equal(9, match.Ram[0x459] & 127);
        var state = match.SaveState();
        int x = (state[0x320] | state[0x333] << 8) + 8;
        state[0x315] = (byte)x;
        state[0x328] = (byte)(x >> 8);
        state[0x34E] = state[0x359];
        state[0x361] = state[0x36C];
        state[0x45A] = move;
        state[0x47A] = 0xFF;
        state[0x4A4] = 0x80;
        state[0xDA] = 1;
        state[0x651] &= 0x7F;
        var contested = Match(rom, state, SkillRule.Hack);
        contested.Facts = [];
        Step(contested, Right);
        Assert.Equal(1, contested.Ram[0x4D6]);
        Assert.Equal(0, contested.Ram[0x486] & 0x40);
        Assert.Equal(before == 13 ? 9 : 3, contested.Ram[0x465] & 127);
        for (int i = 0; i < 10; i++)
        {
            Step(contested, Right);
            Assert.DoesNotContain(contested.Facts, f => f.Player == 0 && f.Action == MatchAction.Shot);
        }
    }

    [SkippableTheory]
    [InlineData(0, 0)]
    [InlineData(A, 1)]
    [InlineData(A, 14)]
    [InlineData(B, 1)]
    public void LastStepReadsTheNonresidentOwnersGestureAndReplays(byte button, int hold)
    {
        var rom = Rom();
        var state = Receive(rom, 10);
        var humans = new HumanControl();
        humans.SetObject(1, 2);
        humans.SetObject(5, 4);
        humans.SetObject(7, 0); // shares slot 2 with resident human 5
        HumanSetup.Apply(state.AsSpan(0, ClassicMatch.StateSize), humans);
        var match = Match(rom, state, SkillRule.Hack);
        match.Humans = humans;
        var pads = new byte[HumanControl.Humans];
        pads[6] = Right;
        for (int i = 0; i < 13; i++) match.Step(pads);
        if (button == 0) pads[4] = B; // a teammate's gesture must not count
        pads[6] |= button;
        match.Step(pads);
        Assert.Equal(button == 0 ? 6 : 3, match.Ram[0x465] & 127);
        var replay = Match(rom, match.SaveState(), SkillRule.Hack);
        match.Facts = [];
        MatchAction? action = null;
        for (int i = 1; i < 14; i++)
        {
            pads[6] = (byte)(Right | (i < hold ? button : 0));
            match.Step(pads);
            replay.Step(pads);
            Assert.Equal(match.Hash(), replay.Hash());
            foreach (var fact in match.Facts)
                if (fact.Player == 0 && fact.Action is MatchAction.Shot or MatchAction.Pass or MatchAction.PassShot)
                    action = fact.Action;
        }
        if (button == 0) Assert.Null(action);
        else Assert.Equal(button == B ? MatchAction.Shot : hold == 1 ? MatchAction.Pass : MatchAction.PassShot, action);
    }

    [SkippableTheory]
    [InlineData(SkillRule.Original)]
    [InlineData(SkillRule.Hack)]
    public void WalkingReceptionSettlesAtFeetWhileRunningCanRepeatTheJuggle(SkillRule rule)
    {
        var rom = Rom();
        var walk = Match(rom, Receive(rom, 16, run: false), rule);
        var run = Match(rom, Receive(rom, 16), rule);
        for (int i = 0; i < 15; i++)
        {
            Step(walk, Right);
            Step(run, Right);
        }
        Assert.Equal(3, walk.Ram[0x465] & 127);
        Assert.Equal((0, 0x26, 0x15), ((int)run.Ram[0x4D6], (int)run.Ram[0x459], (int)run.Ram[0x465]));
    }
}
