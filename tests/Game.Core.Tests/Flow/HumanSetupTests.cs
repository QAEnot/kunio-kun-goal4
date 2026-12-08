using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E6.d: extended line-ups from <see cref="MatchStarter"/>; the control bytes after the start, every kickoff setup and the
/// half setup (research/notes/TWELVE_PLAYERS.md §3.3).</summary>
public sealed class HumanSetupTests(ITestOutputHelper output)
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static readonly byte[] Characters = { 0, 1, 2, 3, 4, 5 };

    private static TeamLineup Lineup(byte[] controllers, byte captain, Formation formation = Formation.F212) =>
        new(formation, Characters, controllers, captain);

    // name, config, the objects humans drive (engine side: object & 1), the objects of slots 0-3 ($0568..$056B: the captains of sides 0
    // and 1, then each side's lowest-numbered other human; $FF none).
    public static IEnumerable<object[]> Cases()
    {
        // 6 v 6: everyone; captains human 5 (team 0, position 2 → object 4) and human 12 (team 1, keeper → $0B).
        yield return new object[] { "6v6", new MatchConfig(6, 6,
            lineup0: Lineup(new byte[] { 1, 3, 5, 7, 9, 11 }, 5), lineup1: Lineup(new byte[] { 2, 4, 6, 8, 10, 12 }, 12)),
            new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }, new[] { 0x04, 0x0B, 0x00, 0x01 } };
        // 3 v 1 with the host on team 1: team 1 (human 2, captain) plays the left side (object 0); team 0 on the right: human 1 (captain)
        // at position 0 (object 1), 3 in goal ($0B), 5 at position 1 (object 3).
        yield return new object[] { "3v1 host 1", new MatchConfig(3, 1, hostTeam: 1),
            new[] { 0, 1, 3, 0x0B }, new[] { 0x00, 0x01, 0xFF, 0x0B } };
        // 0 v 2: a computer team 0; team 1's humans on positions 2 and 4.
        yield return new object[] { "0v2", new MatchConfig(0, 2, lineup1: Lineup(new byte[] { 0, 0, 2, 0, 4, 0 }, 4)),
            new[] { 5, 9 }, new[] { 0xFF, 0x09, 0xFF, 0x05 } };
    }

    [SkippableTheory]
    [MemberData(nameof(Cases))]
    public void ControllersSurviveKickoffsAndHalves(string name, MatchConfig config, int[] human, int[] slots)
    {
        ClassicPrgRom rom = Rom();
        MatchStart start = MatchStarter.Start(config, rom, 0x6D);
        Assert.True(start.Extended);
        ClassicMatch match = start.Match(rom, new MatchRules(config));
        Check(name, "start", match.Ram, human, slots);

        var random = new Random(0xE6D);
        var pads = new byte[12];
        int kickoffs = 0, secondHalf = 0;
        bool waiting = false;
        for (int s = 0; s < 20000 && !match.Over && secondHalf < 1; s++)
        {
            if (s % 4 == 0) for (int h = 0; h < 12; h++) pads[h] = (byte)(random.Next(256) & 0xCF);
            match.Step(pads);
            int taker = match.Ram[0x4D6];
            if (match.Ram[0x59] == 6 && taker < 12 && match.Ram[0x650 + taker] < 0x80)
            {
                // Until E6.e a human set-piece taker stalls the match (E6.a probe): the AI takes it, as E6.e will do.
                byte[] state = match.SaveState();
                state[0x650 + taker] |= 0x80;
                match.LoadState(state);
            }

            bool now = match.Ram[0x59] == 1 && (match.Ram[0x5C] & 1) != 0;       // after 00:BB13, waiting for the kickoff
            if (now && !waiting)
            {
                kickoffs++;
                if (match.Ram[0x559] != 0) secondHalf++;
                Check(name, $"kickoff {kickoffs} (step {s}, half {match.Ram[0x559]})", match.Ram, human, slots);
            }

            waiting = now;
        }

        output.WriteLine($"{name}: {kickoffs} kickoffs checked, {secondHalf} in the second half");
        Assert.True(kickoffs >= 2, $"{kickoffs} kickoffs");               // the first and the second half's (3v1 and 0v2 also after goals)
        Assert.True(secondHalf >= 1, "no kickoff after half time");
    }

    private static void Check(string name, string when, ReadOnlySpan<byte> ram, int[] human, int[] slots)
    {
        for (int x = 0; x < 12; x++)
            Assert.True((ram[0x650 + x] < 0x80) == (Array.IndexOf(human, x) >= 0), $"{name} {when}: $0650+{x:X} = {ram[0x650 + x]:X2}");
        Assert.True(ram[0x68C] == (ram[0x65A] & 0x80) && ram[0x68D] == (ram[0x65B] & 0x80), $"{name} {when}: $068C/D");
        for (int slot = 0; slot < 4; slot++)
            Assert.True(ram[0x568 + slot] == slots[slot], $"{name} {when}: slot {slot} = {ram[0x568 + slot]:X2}");
    }
}
