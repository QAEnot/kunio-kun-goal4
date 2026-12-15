using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E6.e: a human set-piece taker is played by the AI until the set piece ends (research/notes/TWELVE_PLAYERS.md §3.4).</summary>
public sealed class HumanSetPieceTests(ITestOutputHelper output)
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static readonly byte[] Characters = { 0, 1, 2, 3, 4, 5 };

    /// <summary>6 v 6 matches of random pads: every set piece (sub-screen 6) ends within 600 steps; while it runs its outfield taker is
    /// the AI's, afterwards every outfield object a human drives is the human's again. 12 matches. (Natural takers are only some of 2-9:
    /// <see cref="EveryOutfieldTakerFinishes"/> generates the others.)</summary>
    [SkippableFact]
    public void HumanTakersAreTheAisForTheSetPiece()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(6, 6,
            lineup0: new TeamLineup(Formation.F212, Characters, new byte[] { 1, 3, 5, 7, 9, 11 }, 1),
            lineup1: new TeamLineup(Formation.F212, Characters, new byte[] { 2, 4, 6, 8, 10, 12 }, 2));
        var takers = new SortedDictionary<int, int>();
        int setPieces = 0, longest = 0, matches = 0, ended = 0;
        for (ushort seed = 0x6E; seed < 0x6E + 12; seed++)
        {
            matches++;
            ClassicMatch match = MatchStarter.Start(config, rom, seed).Match(rom, new MatchRules(config));
            var random = new Random(seed);
            var pads = new byte[12];
            int entered = -1, taker = -1;
            for (int s = 0; s < 30000 && !match.Over; s++)
            {
                if (s % 4 == 0) for (int h = 0; h < 12; h++) pads[h] = (byte)(random.Next(256) & 0xCF);
                bool before = match.Ram[0x59] == 6;
                match.Step(pads);
                bool now = match.Ram[0x59] == 6;
                if (now && !before)
                {
                    entered = s;
                    taker = match.Ram[0x4D6];
                    setPieces++;
                    takers[taker] = takers.TryGetValue(taker, out int n) ? n + 1 : 1;
                    if (taker < 0x0A) Assert.True(match.Ram[0x650 + taker] >= 0x80, $"seed {seed:X} step {s}: taker {taker} not the AI's");
                    for (int k = 0x0A; k <= 0x0B; k++)                          // E25.g: human keepers are the humans' unless one takes it
                        Assert.True((match.Ram[0x650 + k] >= 0x80) == (k == taker), $"seed {seed:X} step {s}: keeper {k:X} (taker {taker:X}) {match.Ram[0x650 + k]:X2}");
                }

                if (now) Assert.True(s - entered < 600, $"seed {seed:X}: the set piece from step {entered} (taker {taker}) still runs");
                if (before && !now)
                {
                    longest = Math.Max(longest, s - entered);
                    for (int x = 0; x < 0x0A; x++)
                        Assert.True(match.Ram[0x650 + x] < 0x80, $"seed {seed:X} step {s}: object {x} still the AI's after the set piece");
                }
            }

            if (match.Over) ended++;
            else output.WriteLine($"seed {seed:X} not over: 58={match.Ram[0x58]:X2} 59={match.Ram[0x59]:X2} 5C={match.Ram[0x5C]:X2} 57={match.Ram[0x57]:X2} half={match.Ram[0x559]} clock={match.Ram[0x5C1]}:{match.Ram[0x5C0]}{match.Ram[0x5BF]} kick={match.SaveState()[ClassicMatch.StateSize + 2]} owner={match.Ram[0x4D6]:X2} 650={string.Join("", match.Ram.Slice(0x650, 12).ToArray().Select(b => b.ToString("X2")))} 568={match.Ram[0x568]:X2}{match.Ram[0x569]:X2}{match.Ram[0x56A]:X2}{match.Ram[0x56B]:X2}");
        }

        output.WriteLine($"{matches} matches ({ended} to the end), {setPieces} set pieces, longest {longest} steps; takers " +
                         string.Join(", ", takers.Select(t => $"{t.Key:X}×{t.Value}")));
        Assert.True(takers.Keys.Count(k => k >= 2 && k <= 9) >= 4, "too few outfield takers");
    }

    /// <summary>Generated takers: at the first step of a set piece whose taker is an outfield object of the same side, the taker is
    /// replaced by each object 2-9 in turn (as 01:BE88 plus <see cref="HumanSetPiece.Take"/> would leave it); the set piece ends within
    /// 600 steps and the object is its human's again.</summary>
    [SkippableFact]
    public void EveryOutfieldTakerFinishes()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(6, 6,
            lineup0: new TeamLineup(Formation.F212, Characters, new byte[] { 1, 3, 5, 7, 9, 11 }, 1),
            lineup1: new TeamLineup(Formation.F212, Characters, new byte[] { 2, 4, 6, 8, 10, 12 }, 2));
        var report = new List<string>();
        for (int target = 2; target <= 9; target++)
        for (int attempt = 0; attempt < 6; attempt++)
        {
            ClassicMatch match = MatchStarter.Start(config, rom, (ushort)(0x70 + 16 * attempt + target)).Match(rom, new MatchRules(config));
            var random = new Random(16 * attempt + target);
            var pads = new byte[12];
            int entered = -1, s = 0;
            for (; s < 30000 && !match.Over; s++)
            {
                if (s % 4 == 0) for (int h = 0; h < 12; h++) pads[h] = (byte)(random.Next(256) & 0xCF);
                bool before = match.Ram[0x59] == 6;
                match.Step(pads);
                bool now = match.Ram[0x59] == 6;
                if (now && !before && entered < 0)
                {
                    int taker = match.Ram[0x4D6];
                    if (taker >= 0x0A || (taker & 1) != (target & 1)) continue;
                    byte[] state = match.SaveState();
                    state[0x650 + taker] &= 0x7F;
                    state[0x4D6] = (byte)target;
                    state[0x650 + target] |= 0x80;
                    match.LoadState(state);
                    entered = s;
                }

                if (entered >= 0 && before && !now)
                {
                    Assert.True(match.Ram[0x650 + target] < 0x80, $"object {target} still the AI's");
                    break;
                }

                if (entered >= 0) Assert.True(s - entered < 600, $"object {target}: the set piece from step {entered} still runs");
            }

            if (entered < 0)
            {
                Assert.True(attempt < 5, $"object {target}: no set piece of its side in 6 matches");
                continue;
            }

            report.Add($"{target:X}: {s - entered} steps");
            break;
        }

        output.WriteLine(string.Join(", ", report));
    }

    /// <summary>After a set piece the human drives the taker again: its pad's Right moves it.</summary>
    [SkippableFact]
    public void TheTakerIsTheHumansAfterwards()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(6, 6,
            lineup0: new TeamLineup(Formation.F212, Characters, new byte[] { 1, 3, 5, 7, 9, 11 }, 1),
            lineup1: new TeamLineup(Formation.F212, Characters, new byte[] { 2, 4, 6, 8, 10, 12 }, 2));
        ClassicMatch match = MatchStarter.Start(config, rom, 0x6E).Match(rom, new MatchRules(config));
        var random = new Random(0x6E);
        var pads = new byte[12];
        int taker = -1;
        for (int s = 0; s < 30000; s++)
        {
            if (s % 4 == 0) for (int h = 0; h < 12; h++) pads[h] = (byte)(random.Next(256) & 0xCF);
            bool before = match.Ram[0x59] == 6;
            match.Step(pads);
            if (!before && match.Ram[0x59] == 6) taker = match.Ram[0x4D6];
            if (before && match.Ram[0x59] == 2 && taker >= 2 && taker <= 9) break;
        }

        Assert.InRange(taker, 2, 9);
        int human = match.Humans!.HumanOf(taker);
        Array.Clear(pads);
        byte right = (byte)(match.Ram[0x4B0 + taker] < 0x80 ? 0x01 : 0x02);   // away from where it faces: a sure change of angle
        pads[human - 1] = right;
        int x0 = X(match.Ram, taker), moved = 0;
        for (int s = 0; s < 60; s++)
        {
            match.Step(pads);
            moved = Math.Max(moved, Math.Abs(X(match.Ram, taker) - x0));
        }

        output.WriteLine($"taker {taker} (human {human}) moved {moved:X} px");
        Assert.True(moved >= 0x10, $"moved {moved:X}");
    }

    private static int X(ReadOnlySpan<byte> ram, int obj) => ram[0x314 + obj] | ram[0x327 + obj] << 8;
}
