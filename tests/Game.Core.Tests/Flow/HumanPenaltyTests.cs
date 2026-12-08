using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E6.f: the shootout of a match with <see cref="HumanControl"/>: the kicker order by human numbers, the kicker's and keeper's
/// humans in the slots, the other humans resting (research/notes/TWELVE_PLAYERS.md §3.6).</summary>
public sealed class HumanPenaltyTests(ITestOutputHelper output)
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static readonly byte[] Characters = { 0, 1, 2, 3, 4, 5 };

    private static MatchConfig Config(int humans0, int humans1, byte[] controllers0, byte captain0, byte[] controllers1, byte captain1) =>
        new(humans0, humans1, mode: MatchMode.PenaltyTournament,
            lineup0: new TeamLineup(Formation.F212, Characters, controllers0, captain0),
            lineup1: new TeamLineup(Formation.F212, Characters, controllers1, captain1));

    private static MatchConfig SixAgainstSix() =>
        Config(6, 6, new byte[] { 1, 3, 5, 7, 9, 11 }, 1, new byte[] { 2, 4, 6, 8, 10, 12 }, 2);

    private static ClassicMatch Start(ClassicPrgRom rom, MatchConfig config)
    {
        MatchStart start = MatchStarter.Start(config, rom, 0x1357);
        Assert.True(start.Extended);
        return start.Match(rom, new MatchRules(config));
    }

    private static void Poke(ClassicMatch match, params (int Address, int Value)[] bytes)
    {
        byte[] state = match.SaveState();
        foreach (var (a, v) in bytes) state[a] = (byte)v;
        match.LoadState(state);
    }

    private sealed record Kick(int Kicker, int KickerAi, int KeeperAi, string Pads, string Ai, int KickerX);

    /// <summary>Plays the shootout (every human's pad presses A now and then and Right otherwise) with the score kept level until
    /// <paramref name="limit"/> kicks have started; records each kick at its setup.</summary>
    private List<Kick> Shootout(ClassicMatch match, int limit, Action<int>? before = null)
    {
        var kicks = new List<Kick>();
        bool inKick = false;
        var pads = new byte[HumanControl.Humans];
        for (int s = 0; s < 200000 && !match.Over && kicks.Count < limit; s++)
        {
            Array.Fill(pads, (byte)(s % 30 == 0 ? 0x80 : s % 30 < 20 ? 0x01 : 0));
            match.Step(pads);
            byte[] r = match.Ram.ToArray();
            if ((r[0x52E] | r[0x52F]) != 0) { Poke(match, (0x52E, 0), (0x52F, 0)); r = match.Ram.ToArray(); }
            bool setup = r[0x58] == 0 && r[0x59] == 1 && (r[0x57] & 0x20) != 0;
            if (setup && !inKick)
            {
                int kicker = r[0x5CC], keeper = (kicker & 1 ^ 1) | 0x0A;
                var k = new Kick(kicker, r[0x650 + kicker] >> 7, r[0x650 + keeper] >> 7, Convert.ToHexString(r, 0x568, 4),
                    string.Concat(r.Skip(0x650).Take(12).Select(b => (b >> 7).ToString())), r[0x314 + kicker] | r[0x327 + kicker] << 8);
                output.WriteLine($"{kicks.Count}: {k}");
                kicks.Add(k);
                before?.Invoke(kicks.Count - 1);
            }

            inKick = setup || (inKick && r[0x58] == 0 && r[0x59] != 0);
        }

        return kicks;
    }

    // The positions of the twelve objects after the steps, pads by human number from pad(step, human).
    private static string Play(ClassicPrgRom rom, MatchConfig config, byte[] state, int steps, Func<int, int, byte> pad)
    {
        ClassicMatch match = Start(rom, config);
        match.LoadState(state);
        var pads = new byte[HumanControl.Humans];
        for (int s = 0; s < steps; s++)
        {
            for (int h = 1; h <= HumanControl.Humans; h++) pads[h - 1] = pad(s, h);
            match.Step(pads);
        }

        byte[] r = match.Ram.ToArray();
        return string.Join(" ", Enumerable.Range(0, 12).Select(x => $"{r[0x327 + x]:X2}{r[0x314 + x]:X2}/{r[0x360 + x]:X2}{r[0x34D + x]:X2}"));
    }

    /// <summary>6 v 6: the kickers in the order of the humans' numbers on each side (1, 3, 5, 7, 9, 11 / 2, 4, …, the goalkeepers
    /// sixth, from the spot), each kick with the kicker in its team's slot and the defending keeper in the other, everybody else the AI's.</summary>
    [SkippableFact]
    public void SixAgainstSixKickInTheOrderOfTheNumbers()
    {
        ClassicMatch match = Start(Rom(), SixAgainstSix());
        List<Kick> kicks = Shootout(match, 14);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 0, 1 }, kicks.Select(k => k.Kicker));
        for (int i = 0; i < kicks.Count; i++)
        {
            Kick k = kicks[i];
            int team = k.Kicker & 1, keeper = (team ^ 1) | 0x0A;
            byte[] slots = { 0xFF, 0xFF, 0xFF, 0xFF };
            slots[team] = (byte)k.Kicker;
            slots[team ^ 1] = (byte)keeper;
            Assert.Equal(Convert.ToHexString(slots), k.Pads);
            Assert.Equal(string.Concat(Enumerable.Range(0, 12).Select(x => x == k.Kicker || x == keeper ? '0' : '1')), k.Ai);
        }

        Assert.Equal(0x2E8, kicks[10].KickerX);
        Assert.Equal(0x2E8, kicks[11].KickerX);
    }

    /// <summary>6 v 6, the first kick (object 0 of human 1 against keeper $0B of human 12): the other ten humans' pads change nothing;
    /// the kicker's and the keeper's do.</summary>
    [SkippableFact]
    public void OnlyTheKickersAndTheKeepersHumansPlay()
    {
        ClassicPrgRom rom = Rom();
        MatchConfig config = SixAgainstSix();
        ClassicMatch match = Start(rom, config);
        byte[]? state = null;
        Shootout(match, 1, _ => state = match.SaveState());
        Assert.Equal(0, match.Ram[0x5CC]);

        byte Moves(int s) => (byte)(s % 3 == 0 ? 0x08 : s % 3 == 1 ? 0x02 : 0x81);                 // Up, Left, Right + A
        string still = Play(rom, config, state!, 150, (_, _) => 0);
        string others = Play(rom, config, state!, 150, (s, h) => h is 1 or 12 ? (byte)0 : Moves(s));
        string kicker = Play(rom, config, state!, 150, (s, h) => h == 1 ? Moves(s) : (byte)0);
        string keeper = Play(rom, config, state!, 150, (s, h) => h == 12 ? (byte)0x08 : (byte)0);
        output.WriteLine($"still  {still}\nothers {others}\nkicker {kicker}\nkeeper {keeper}");
        Assert.Equal(still, others);
        Assert.NotEqual(still, kicker);
        Assert.NotEqual(still, keeper);
    }

    /// <summary>2 v 1: team 0's humans 1 and 3 (positions 2 and 4: objects 4 and 8) kick in turn; team 1's only human (2, position 1:
    /// object 3) takes every kick of the team (E13.i); the defending side's captain keeps goal (humans 1 and 2: no human goalkeepers).</summary>
    [SkippableFact]
    public void TwoAgainstOneKickInACircle()
    {
        MatchConfig config = Config(2, 1, new byte[] { 0, 0, 1, 0, 3, 0 }, 1, new byte[] { 0, 2, 0, 0, 0, 0 }, 2);
        List<Kick> kicks = Shootout(Start(Rom(), config), 12);
        Assert.Equal(new[] { 4, 3, 8, 3, 4, 3, 8, 3, 4, 3, 8, 3 }, kicks.Select(k => k.Kicker));
        Assert.Equal(new[] { "040BFFFF", "0A03FFFF", "080BFFFF", "0A03FFFF" }, kicks.Take(4).Select(k => k.Pads));
        Assert.All(kicks, k => Assert.Equal((0, 0), (k.KickerAi, k.KeeperAi)));
    }

    /// <summary>A human goalkeeper (human 2 on team 1's position 5, object $0B) keeps goal against team 0 and kicks in turn from the
    /// spot; their pad moves the keeper. Team 0's only human (1, object 0) takes every kick and keeps goal against team 1 (E13.i).</summary>
    [SkippableFact]
    public void AHumanGoalkeeperKeepsGoalAndKicksFromTheSpot()
    {
        ClassicPrgRom rom = Rom();
        MatchConfig config = Config(1, 2, new byte[] { 1, 0, 0, 0, 0, 0 }, 1, new byte[] { 0, 0, 0, 4, 0, 2 }, 2);
        ClassicMatch match = Start(rom, config);
        byte[]? state = null;
        byte[]? second = null;
        List<Kick> kicks = Shootout(match, 8, k => { if (k == 0) state = match.SaveState(); if (k == 1) second = match.SaveState(); });
        Assert.Equal(new[] { 0, 0x0B, 0, 7, 0, 0x0B, 0, 7 }, kicks.Select(k => k.Kicker));
        Assert.Equal(new[] { "000BFFFF", "0A0BFFFF", "000BFFFF", "0A07FFFF" }, kicks.Take(4).Select(k => k.Pads));
        Assert.All(kicks, k => Assert.Equal((0, 0), (k.KickerAi, k.KeeperAi)));
        Assert.Equal((0, 0x2E8), (kicks[1].KickerAi, kicks[1].KickerX));

        Assert.NotEqual(Play(rom, config, state!, 150, (_, _) => 0), Play(rom, config, state!, 150, (_, h) => h == 2 ? (byte)0x08 : (byte)0));
        // Kick 1 (human 2 kicks with the goalkeeper): human 1's pad moves team 0's goalkeeper, object $0A.
        Assert.NotEqual(Play(rom, config, second!, 150, (_, _) => 0), Play(rom, config, second!, 150, (_, h) => h == 1 ? (byte)0x08 : (byte)0));
    }
}
