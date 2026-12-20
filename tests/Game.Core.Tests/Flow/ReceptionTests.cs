using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E32.k. Offsets count field steps from the first input after a running reception.</summary>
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
    [InlineData(4, 6, 5)]
    [InlineData(10, 9, 8)]
    [InlineData(16, 11, 10)]
    public void MissWindowDependsOnHeightAndInputDelay(int height, int originalStart, int hackStart)
    {
        var rom = Rom();
        var state = Receive(rom, height);
        foreach (var rule in new[] { SkillRule.Original, SkillRule.Hack })
        foreach (int dir in new[] { 0, (int)Right })
        for (int press = 0; press < 14; press++)
        {
            var match = Match(rom, state, rule);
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
            bool miss = rule == SkillRule.Original ? press >= originalStart && press <= 11 : press >= hackStart && press <= 10;
            Assert.True(shot != miss, $"{rule}, height {height}, direction {dir}, B at {press}, shot {shot}");
        }
    }

    [SkippableFact]
    public void WalkingReceptionSettlesAtFeetWhileRunningCanRepeatTheJuggle()
    {
        var rom = Rom();
        var walk = Match(rom, Receive(rom, 16, run: false));
        var run = Match(rom, Receive(rom, 16));
        for (int i = 0; i < 15; i++)
        {
            Step(walk, Right);
            Step(run, Right);
        }
        Assert.Equal(3, walk.Ram[0x465] & 127);
        Assert.Equal((0, 0x26, 0x15), ((int)run.Ram[0x4D6], (int)run.Ram[0x459], (int)run.Ram[0x465]));
    }
}
