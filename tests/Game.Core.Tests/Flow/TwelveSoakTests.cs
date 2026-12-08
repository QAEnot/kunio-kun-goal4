using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>
/// E6.i: seeded matches with humans on any position (6 v 6, 4 v 2, 1 v 3), overtime and penalties on, run to the end: no stall or
/// exception, a second run has the same hash every 100 steps, snapshots taken at 5 random steps continue identically. Counts the AI's
/// behaviour towards human objects (research/notes/TWELVE_PLAYERS.md §5).
/// <para>Input: each human holds a direction (or nothing) for 4-30 steps and presses A or B now and then (no Start/Select). The
/// shootout's kicker runs right for 10 steps and shoots with B down-right, or 20 steps and up-right (random input never scores there, E6.f);
/// the defending keeper's human stands.
/// Half of the seeds keep the score level in play (goals taken back), so overtime and the shootout are reached.</para>
/// </summary>
public sealed class TwelveSoakTests(ITestOutputHelper output)
{
    private const int Seeds = 6, Limit = 60000, StallSteps = 3000, RoundTrips = 5, RoundTripSteps = 200;
    private static readonly byte[] Characters = { 0, 1, 2, 3, 4, 5 };

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static MatchConfig Lineup(string name) => name switch
    {
        "6v6" => Config(6, 6, new byte[] { 1, 3, 5, 7, 9, 11 }, 1, new byte[] { 2, 4, 6, 8, 10, 12 }, 2),
        "4v2" => Config(4, 2, new byte[] { 0, 1, 3, 5, 7, 0 }, 1, new byte[] { 0, 0, 2, 4, 0, 0 }, 2),
        "1v3" => Config(1, 3, new byte[] { 0, 0, 0, 1, 0, 0 }, 1, new byte[] { 0, 2, 4, 0, 6, 0 }, 2),
        _ => throw new ArgumentException(name),
    };

    private static MatchConfig Config(int h0, int h1, byte[] c0, byte captain0, byte[] c1, byte captain1) =>
        new(h0, h1, overtime: true, penalties: true, halfSeconds: MatchConfig.MinHalfSeconds, overtimeSeconds: MatchConfig.MinOvertimeSeconds,
            lineup0: new TeamLineup(Formation.F212, Characters, c0, captain0), lineup1: new TeamLineup(Formation.F212, Characters, c1, captain1));

    /// <summary>The seeded pads of the twelve humans.</summary>
    private sealed class Pads
    {
        private static readonly byte[] Directions = { 0, 0x01, 0x02, 0x04, 0x08, 0x09, 0x05, 0x0A, 0x06 };
        private readonly Random[] _random = new Random[HumanControl.Humans];
        private readonly byte[] _hold = new byte[HumanControl.Humans];
        private readonly int[] _left = new int[HumanControl.Humans];
        private readonly Random _kicks;
        private int _kickStep, _runUp;
        private bool _armed = true;
        private byte _aim;

        public Pads(int seed)
        {
            for (int h = 0; h < _random.Length; h++) _random[h] = new Random(seed * 31 + h);
            _kicks = new Random(seed);
        }

        public void Next(ReadOnlySpan<byte> ram, HumanControl humans, byte[] pads)
        {
            for (int h = 0; h < pads.Length; h++)
            {
                Random r = _random[h];
                if (--_left[h] <= 0) { _hold[h] = Directions[r.Next(Directions.Length)]; _left[h] = r.Next(4, 31); }
                int press = r.Next(12);
                pads[h] = (byte)(_hold[h] | (press == 0 ? 0x80 : press == 1 ? 0x40 : 0));
            }

            if ((ram[0x57] & 0x20) == 0 || ram[0x58] != 0 || ram[0x59] != 2) { _armed = true; return; }
            if (_armed)
            {
                // A new kick. Two shots that score most of the time against a standing keeper (probe: 11 of 16, 18 of 21).
                _armed = false;
                _kickStep = 0;
                (_runUp, _aim) = _kicks.Next(2) == 0 ? (10, (byte)0x05) : (20, (byte)0x09);
            }

            int keeper = humans.HumanOf((ram[0x5CC] & 1 ^ 1) | 0x0A);
            if (keeper != 0) pads[keeper - 1] = 0;                              // the keeper's human stands (random keepers save everything)
            int kicker = humans.HumanOf(ram[0x5CC]);
            if (kicker == 0) return;
            int k = _kickStep++;
            pads[kicker - 1] = k < _runUp ? (byte)0x01 : k < _runUp + 4 ? (byte)(_aim | 0x40) : _aim;
        }
    }

    private sealed record Run(int Steps, bool Over, string Score, int Overtimes, int Kicks, List<ulong> Hashes, string Stats);

    private sealed class Counts
    {
        public int AiToHuman, AiToAi, HumanToAi, OrdersToHumans, Orders, TargetsHuman, HumanAiInPlay;
    }

    private Run Play(ClassicPrgRom rom, MatchConfig config, int seed, bool level, Counts counts, bool roundTrips)
    {
        ClassicMatch match = MatchStarter.Start(config, rom, (ushort)(0x100 + seed)).Match(rom, new MatchRules(config));
        var pads = new Pads(seed);
        var bytes = new byte[HumanControl.Humans];
        var hashes = new List<ulong>();
        var trips = new SortedSet<int>();
        var copies = new List<(ClassicMatch Copy, int Until)>();
        var random = new Random(seed ^ 0x5A5A);
        while (roundTrips && trips.Count < RoundTrips) trips.Add(random.Next(300, 8000));
        int screen = -1, since = 0, overtimes = 0, kicks = 0, lastOwner = 0xFF;
        bool inKick = false;
        byte[] orders = match.Ram.Slice(0x65C, 12).ToArray();
        int s = 0;
        for (; s < Limit && !match.Over; s++)
        {
            ReadOnlySpan<byte> r = match.Ram;
            pads.Next(r, match.Humans!, bytes);
            if (trips.Contains(s)) copies.Add((Copy(rom, config, match), s + RoundTripSteps));
            match.Step(bytes);
            foreach (var (copy, _) in copies)
            {
                copy.Step(bytes);
                Assert.True(match.Hash() == copy.Hash(), $"seed {seed} step {s}: a snapshot's copy differs");
            }

            copies.RemoveAll(c => c.Until <= s);
            r = match.Ram;
            if (s % 100 == 0) hashes.Add(match.Hash());

            int now = r[0x58] << 8 | r[0x59];
            if (now != screen) { screen = now; since = s; }
            Assert.True(s - since < StallSteps, $"seed {seed}: screen {now:X3} since step {since}");

            bool series = (r[0x57] & 0x20) != 0;
            bool setup = r[0x58] == 0 && r[0x59] == 1 && series;
            if (setup && !inKick) kicks++;
            inKick = setup || (inKick && r[0x58] == 0 && r[0x59] != 0);
            if (r[0x58] == 0 && r[0x59] == 1 && r[0x559] >= 2 && !series && s == since) overtimes++;

            if (level && r[0x58] == 0 && r[0x59] == 2 && !series && r[0x52E] != r[0x52F])
            {
                foreach (ClassicMatch m in copies.Select(c => c.Copy).Prepend(match))
                {
                    byte[] state = m.SaveState();
                    state[0x52E] = state[0x52F] = 0;
                    m.LoadState(state);
                }

                r = match.Ram;
            }

            if (r[0x58] != 0 || r[0x59] != 2 || series) { lastOwner = 0xFF; orders = r.Slice(0x65C, 12).ToArray(); continue; }
            HumanControl humans = match.Humans!;                                // LoadState gives the match a new one
            for (int x = 0; x < 12; x++)
            {
                bool human = humans.HumanOf(x) != 0;
                if (human && r[0x650 + x] >= 0x80) counts.HumanAiInPlay++;
                if (r[0x65C + x] != orders[x]) { counts.Orders++; if (human) counts.OrdersToHumans++; }
            }

            orders = r.Slice(0x65C, 12).ToArray();
            for (int t = 0; t < 2; t++)
            {
                int target = r[0x67A + t] & 0x0F;
                if (target < 12 && humans.HumanOf(target) != 0) counts.TargetsHuman++;
            }

            int owner = r[0x4D6];
            if (owner < 12)
            {
                if (lastOwner < 12 && owner != lastOwner && (owner & 1) == (lastOwner & 1))
                {
                    bool fromAi = humans.HumanOf(lastOwner) == 0, toHuman = humans.HumanOf(owner) != 0;
                    if (fromAi && toHuman) counts.AiToHuman++;
                    else if (fromAi) counts.AiToAi++;
                    else if (!toHuman) counts.HumanToAi++;
                }

                lastOwner = owner;
            }
        }

        return new Run(s, match.Over, $"{match.Ram[0x52E]:X}:{match.Ram[0x52F]:X}", overtimes, kicks, hashes, "");
    }

    // A copy loaded from the match's snapshot: the same hash and the same snapshot.
    private static ClassicMatch Copy(ClassicPrgRom rom, MatchConfig config, ClassicMatch match)
    {
        byte[] state = match.SaveState();
        ClassicMatch copy = MatchStarter.Start(config, rom, 1).Match(rom, new MatchRules(config));
        copy.LoadState(state);
        Assert.Equal(match.Hash(), copy.Hash());
        Assert.Equal(state, copy.SaveState());
        return copy;
    }

    [SkippableTheory]
    [InlineData("6v6")]
    [InlineData("4v2")]
    [InlineData("1v3")]
    public void MatchesRunToTheEndDeterministically(string lineup)
    {
        ClassicPrgRom rom = Rom();
        MatchConfig config = Lineup(lineup);
        var counts = new Counts();
        int over = 0, steps = 0, overtimes = 0, shootouts = 0;
        for (int seed = 1; seed <= Seeds; seed++)
        {
            bool level = seed % 2 == 0;
            Run first = Play(rom, config, seed, level, counts, roundTrips: true);
            Run second = Play(rom, config, seed, level, new Counts(), roundTrips: false);
            output.WriteLine($"{lineup} seed {seed}{(level ? " level" : "")}: {first.Steps} steps, over {first.Over}, score {first.Score}, " +
                             $"overtime halves {first.Overtimes}, kicks {first.Kicks}");
            Assert.True(first.Over, $"seed {seed}: not over after {Limit} steps");
            Assert.Equal(first.Hashes, second.Hashes);
            over++;
            steps += first.Steps;
            if (first.Overtimes > 0) overtimes++;
            if (first.Kicks > 0) shootouts++;
        }

        output.WriteLine($"{lineup}: {over}/{Seeds} over, {steps} steps, {overtimes} with overtime, {shootouts} with a shootout; " +
                         $"same-side ball changes in play: AI→human {counts.AiToHuman}, AI→AI {counts.AiToAi}, human→AI {counts.HumanToAi}; " +
                         $"support orders changed {counts.Orders} (to human objects {counts.OrdersToHumans}); pass-target steps naming a human " +
                         $"{counts.TargetsHuman}; human objects the AI's in play {counts.HumanAiInPlay} object-steps");
        Assert.True(overtimes > 0, "no overtime reached");
        Assert.True(shootouts > 0, "no shootout reached");
    }

    /// <summary>The control for the counts: the classic 2 v 2 (humans on objects 0, 1, $0A, $0B, four pads), same input, no level score.</summary>
    [SkippableFact]
    public void ClassicControl()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(2, 2, overtime: true, penalties: true, halfSeconds: MatchConfig.MinHalfSeconds);
        int orders = 0, toHumans = 0, aiToHuman = 0, aiToAi = 0;
        for (int seed = 1; seed <= Seeds; seed += 2)
        {
            ClassicMatch match = MatchStarter.Start(config, rom, (ushort)(0x100 + seed)).Match(rom, new MatchRules(config));
            Assert.False(MatchStarter.Start(config, rom, 1).Extended);
            var pads = new Pads(seed);
            var bytes = new byte[HumanControl.Humans];
            var four = new byte[4];
            var control = new HumanControl();
            byte[] previous = match.Ram.Slice(0x65C, 12).ToArray();
            int lastOwner = 0xFF;
            for (int s = 0; s < 9000 && !match.Over && (match.Ram[0x57] & 0x20) == 0; s++)
            {
                pads.Next(match.Ram, control, bytes);
                Array.Copy(bytes, four, 4);
                match.Step(four);
                ReadOnlySpan<byte> r = match.Ram;
                if (r[0x58] != 0 || r[0x59] != 2) { lastOwner = 0xFF; previous = r.Slice(0x65C, 12).ToArray(); continue; }
                for (int x = 0; x < 12; x++)
                {
                    bool human = r.Slice(0x568, 4).IndexOf((byte)x) >= 0;
                    if (r[0x65C + x] != previous[x]) { orders++; if (human) toHumans++; }
                }

                previous = r.Slice(0x65C, 12).ToArray();
                int owner = r[0x4D6];
                if (owner >= 12) continue;
                if (lastOwner < 12 && owner != lastOwner && (owner & 1) == (lastOwner & 1) && r.Slice(0x568, 4).IndexOf((byte)lastOwner) < 0)
                {
                    if (r.Slice(0x568, 4).IndexOf((byte)owner) >= 0) aiToHuman++;
                    else aiToAi++;
                }

                lastOwner = owner;
            }
        }

        output.WriteLine($"classic 2 v 2, 3 seeds: support orders changed {orders} (to human objects {toHumans}); same-side ball changes AI→human {aiToHuman}, AI→AI {aiToAi}");
    }
}
