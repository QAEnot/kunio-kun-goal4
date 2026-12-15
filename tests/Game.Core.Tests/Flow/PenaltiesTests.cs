using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E13.e: the shootout of a match with <see cref="MatchRules"/> and the two PK modes.</summary>
public sealed class PenaltiesTests(ITestOutputHelper output)
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static ClassicMatch Start(ClassicPrgRom rom, MatchConfig config, ushort seed = 0x1357) =>
        new(rom, MatchStarter.Start(config, rom, seed).Ram) { Rules = new MatchRules(config) };

    private static void Poke(ClassicMatch match, params (int Address, int Value)[] bytes)
    {
        byte[] state = match.SaveState();
        foreach (var (a, v) in bytes) state[a] = (byte)v;
        match.LoadState(state);
    }

    private static int[] Order(int team, int kicks, params int[] humans) =>
        Enumerable.Range(0, kicks).Select(k => Penalties.Kicker(team, k, humans)).ToArray();

    [Fact]
    public void BotsKickInSlotOrderWithTheGoalkeeperSixth()
    {
        Assert.Equal(new[] { 0, 2, 4, 6, 8, 10, 0, 2 }, Order(0, 8));
        Assert.Equal(new[] { 1, 3, 5, 7, 9, 11, 1 }, Order(1, 7));
    }

    [Fact]
    public void OneHumanTakesEveryKickOfTheTeam()
    {
        // E13.i (developer, 2026-12-08): bots never kick for a team with a human.
        Assert.Equal(Enumerable.Repeat(0, 12), Order(0, 12, 0));
        Assert.Equal(Enumerable.Repeat(5, 12), Order(1, 12, 5));
        Assert.Equal(Enumerable.Repeat(10, 12), Order(0, 12, 10));
    }

    [Fact]
    public void TwoOrMoreHumansKickInTurnInTheOrderOfTheirNumbers()
    {
        Assert.Equal(new[] { 0, 10, 0, 10, 0, 10 }, Order(0, 6, 0, 10));
        Assert.Equal(new[] { 1, 11, 3, 1, 11, 3, 1 }, Order(1, 7, 1, 11, 3));
        Assert.Equal(new[] { 4, 0, 2, 6, 8, 10, 4 }, Order(0, 7, 4, 0, 2, 6, 8, 10));
    }

    [Fact]
    public void KickerArgumentsAreChecked()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Penalties.Kicker(2, 0, Array.Empty<int>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => Penalties.Kicker(0, -1, Array.Empty<int>()));
        Assert.Throws<ArgumentException>(() => Penalties.Kicker(0, 0, new[] { 1 }));
        Assert.Throws<ArgumentException>(() => Penalties.Kicker(1, 0, new[] { 13 }));
    }

    [Fact]
    public void KickNumbersRepeatWithoutChangingTheOrder()
    {
        Assert.Equal(1, Penalties.Next(0));
        Assert.Equal(Penalties.Kicks, Penalties.Next(Penalties.LastKick));
        Assert.Throws<ArgumentOutOfRangeException>(() => Penalties.Next(Penalties.LastKick + 1));
        // The period keeps the team and every kicker cycle: kick n and n + Cycle have the same kicker.
        foreach (int[] humans in new[] { Array.Empty<int>(), new[] { 2 }, new[] { 0, 4 }, new[] { 0, 2, 4 }, new[] { 0, 2, 4, 6 }, new[] { 0, 2, 4, 6, 8 }, new[] { 0, 2, 4, 6, 8, 10 } })
            for (int n = Penalties.Kicks; n < Penalties.Kicks + 2; n += 2)
                Assert.Equal(Penalties.Kicker(0, n >> 1, humans), Penalties.Kicker(0, (n + Penalties.Cycle) >> 1, humans));
    }

    private sealed record Kick(int Kicker, int KickerAi, int KeeperAi, string Pads, int KickerX, string Clock);

    /// <summary>Plays (the pads press A now and then) until the match is over or <paramref name="limit"/> kicks have started; records each kick
    /// at its setup, where <paramref name="before"/> may change the state; <paramref name="during"/> runs after every step of a kick.</summary>
    private List<Kick> Shootout(ClassicMatch match, int limit, Action<int>? before = null, Action<int>? during = null)
    {
        var kicks = new List<Kick>();
        bool inKick = false;
        for (int s = 0; s < 200000 && !match.Over && kicks.Count < limit; s++)
        {
            byte press = (byte)(s % 30 == 0 ? 0x80 : s % 30 < 20 ? 0x01 : 0);
            match.Step(new[] { press, press, press, press });
            byte[] r = match.Ram.ToArray();
            bool setup = r[0x58] == 0 && r[0x59] == 1 && (r[0x57] & 0x20) != 0;
            if (setup && !inKick)
            {
                int kicker = r[0x5CC], keeper = (kicker & 1 ^ 1) | 0x0A;
                var k = new Kick(kicker, r[0x650 + kicker] >> 7, r[0x650 + keeper] >> 7, Convert.ToHexString(r, 0x568, 4),
                    r[0x314 + kicker] | r[0x327 + kicker] << 8, $"{r[0x5BE]:X2}{r[0x5BF]:X2}{r[0x5C0]:X2}{r[0x5C1]:X2}");
                output.WriteLine($"{kicks.Count}: {k} {r[0x52E]}-{r[0x52F]}");
                kicks.Add(k);
                before?.Invoke(kicks.Count - 1);
            }
            inKick = setup || (inKick && r[0x58] == 0 && r[0x59] != 0);
            if (inKick && !setup) during?.Invoke(kicks.Count - 1);
        }

        return kicks;
    }

    [SkippableFact]
    public void TournamentAlternatesTwelveKicksWithoutAnEarlyEnd()
    {
        ClassicMatch match = Start(Rom(), new MatchConfig(mode: MatchMode.PenaltyTournament));
        Assert.Equal(MatchStarter.TournamentMode, match.Ram[0x57]);
        // 5-0 after five kicks (decided on paper), 2-0 before the last: the series still runs to the twelfth kick.
        List<Kick> kicks = Shootout(match, 20, k =>
        {
            if (k == 5) Poke(match, (0x52E, 5), (0x52F, 0));
            if (k == 11) Poke(match, (0x52E, 2), (0x52F, 0));
        });
        Assert.True(match.Over);
        Assert.Equal(new[] { 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1 }, kicks.Select(k => k.Kicker));
        Assert.All(kicks, k => Assert.Equal("00000100", k.Clock));                     // 0:10
        Assert.All(kicks, k => Assert.Equal(0x2E8, k.KickerX));
        // Each human kicks every kick of their team and keeps goal against the other (E13.i); the other pads rest.
        Assert.Equal(new[] { "000BFFFF", "0A01FFFF", "000BFFFF" }, kicks.Take(3).Select(k => k.Pads));
        Assert.All(kicks, k => Assert.Equal((0, 0), (k.KickerAi, k.KeeperAi)));
        Assert.Equal(1, match.Ram[0x52A]);
        Assert.Equal(0, match.SaveState()[ClassicMatch.StateSize + 2]);
    }

    /// <summary>E25.i: goalkeepers who kick are keepers outside their zone and never end their kick by
    /// catching the ball; the defending keeper stays a keeper.</summary>
    [SkippableFact]
    public void AGoalkeeperWhoKicksDoesNotCatchTheBall()
    {
        ClassicMatch match = Start(Rom(), new MatchConfig(0, 0, mode: MatchMode.PenaltyTournament));
        int keeperSteps = 0;
        List<Kick> kicks = Shootout(match, 12, during: k =>
        {
            int kicker = match.Ram[0x5CC] & 0x0F;
            if (kicker != 0x0A && kicker != 0x0B) return;
            keeperSteps++;
            Assert.Equal(0x80, match.Ram[0x67C + kicker]);
            Assert.Equal(0, match.Ram[0x67C + (kicker ^ 1)]);
            Assert.False(match.Ram[0x5C] == 0x40 && match.Ram[0x4D6] == kicker, $"kick {k}: the kicking keeper caught the ball");
        });
        Assert.Contains(kicks, k => k.Kicker == 0x0A);
        Assert.Contains(kicks, k => k.Kicker == 0x0B);
        Assert.True(keeperSteps > 0);
    }

    [SkippableFact]
    public void ALevelScoreAfterTwelveGoesOnByPairs()
    {
        ClassicMatch match = Start(Rom(), new MatchConfig(mode: MatchMode.PenaltyTournament));
        // Level through kick 13 (goals are taken back), then 2-0 at kick 14: decided after the pair 14-15.
        List<Kick> kicks = Shootout(match, 30, k => { if (k == 14) Poke(match, (0x52E, 2), (0x52F, 0)); },
            k => { if (k < 14 && (match.Ram[0x52E] | match.Ram[0x52F]) != 0) Poke(match, (0x52E, 0), (0x52F, 0)); });
        Assert.True(match.Over);
        Assert.Equal(16, kicks.Count);
        Assert.Equal(new[] { 0, 1, 0, 1, 0, 1, 0, 1, 0, 1 }, kicks.Skip(6).Select(k => k.Kicker));
    }

    [SkippableFact]
    public void AgainstTheCpuTheHumanTakesEveryKickAndKeepsGoal()
    {
        // E13.i (developer, 2026-12-08): a human against the CPU kicks all six kicks of their team and keeps goal against the CPU's
        // kicks; the CPU's bots kick in slot order, their goalkeeper sixth from the spot.
        ClassicMatch match = Start(Rom(), new MatchConfig(1, 0, mode: MatchMode.PenaltyTournament));
        List<Kick> kicks = Shootout(match, 12, k => Poke(match, (0x52E, 0), (0x52F, 0)));
        Assert.Equal(new[] { 0, 1, 0, 3, 0, 5, 0, 7, 0, 9, 0, 11 }, kicks.Select(k => k.Kicker));
        foreach (Kick k in kicks.Where(k => k.Kicker == 0))
            Assert.Equal(("00FFFFFF", 0, 1), (k.Pads, k.KickerAi, k.KeeperAi));                  // the human kicks, the CPU keeps
        foreach (Kick k in kicks.Where(k => k.Kicker != 0))
            Assert.Equal(("0AFFFFFF", 1, 0), (k.Pads, k.KickerAi, k.KeeperAi));                  // a bot kicks, the human keeps
        Kick keeper = kicks[11];
        Assert.Equal((11, 0x2E8), (keeper.Kicker, keeper.KickerX));
    }

    [SkippableFact]
    public void TwoHumansKickInTurnAndTheHumanGoalkeeperKeepsGoal()
    {
        // Team 0: humans 1 (pad 0, position 0) and 3 (pad 2, the goalkeeper); team 1: human 2 (pad 1).
        ClassicMatch match = Start(Rom(), new MatchConfig(2, 1, mode: MatchMode.PenaltyTournament));
        List<Kick> kicks = Shootout(match, 6, k => Poke(match, (0x52E, 0), (0x52F, 0)));
        Assert.Equal(new[] { 0, 1, 10, 1, 0, 1 }, kicks.Select(k => k.Kicker));
        // Team 1's only human keeps goal from pad 1 (E13.i); team 0 defends with its human keeper's pad 2.
        Assert.Equal(new[] { "000BFFFF", "FF010AFF", "FF0B0AFF", "FF010AFF" }, kicks.Take(4).Select(k => k.Pads));
        Assert.All(kicks, k => Assert.Equal(0, k.KeeperAi));
        Assert.Equal((0, 0x2E8), (kicks[2].KickerAi, kicks[2].KickerX));
    }

    [SkippableFact]
    public void TrainingNeverEndsAndAKickHasTenMinutes()
    {
        ClassicMatch match = Start(Rom(), new MatchConfig(1, 0, mode: MatchMode.PenaltyTraining));
        Assert.Equal(MatchStarter.TrainingMode, match.Ram[0x57]);
        List<Kick> kicks = Shootout(match, 16, k =>
        {
            if (k == 11) Poke(match, (0x52E, 3), (0x52F, 0));
            // T358's bytes: the first tick shows 9:59; then a short clock so that the test does not wait 10 minutes a kick.
            for (int s = 0; match.Ram[0x5BF] == 0xFF; s++) { Assert.True(s < 100); match.Step(new byte[4]); }
            Assert.Equal((9, 5, 9), (match.Ram[0x5C1], match.Ram[0x5C0], match.Ram[0x5BF]));
            Poke(match, (0x5BF, 1), (0x5C0, 0), (0x5C1, 0));
        });
        Assert.False(match.Over);
        Assert.Equal(16, kicks.Count);
        Assert.All(kicks, k => Assert.Equal("00FF0000", k.Clock));
        Assert.Equal(new[] { 0, 1, 0, 3, 0, 5, 0, 7, 0, 9, 0, 11, 0, 1, 0, 3 }, kicks.Select(k => k.Kicker));
    }

    [SkippableFact]
    public void ALevelMatchStartsTheShootoutAtTheFirstKick()
    {
        ClassicMatch match = Start(Rom(), new MatchConfig(overtime: false));
        for (int s = 0; s < 60000 && (match.Ram[0x57] & 0x20) == 0; s++)
        {
            byte press = (byte)(s % 40 == 0 ? 0x80 : 0);
            match.Step(new byte[] { press, press, 0, 0 });
            if (match.Ram[0x58] == 0 && match.Ram[0x59] == 2 && (match.Ram[0x52E] | match.Ram[0x52F]) != 0)
                Poke(match, (0x52E, 0), (0x52F, 0));
        }

        Assert.NotEqual(0, match.Ram[0x57] & 0x20);
        Assert.Equal(0, match.SaveState()[ClassicMatch.StateSize + 2]);
        List<Kick> kicks = Shootout(match, 3);
        Assert.Equal(new[] { 0, 1, 0 }, kicks.Select(k => k.Kicker));
        Assert.Equal(3, match.SaveState()[ClassicMatch.StateSize + 2] + 1);
    }

    [SkippableFact]
    public void TheKickNumberIsInSnapshotsAndTheHash()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch match = Start(rom, new MatchConfig(mode: MatchMode.PenaltyTournament));
        Shootout(match, 2);
        byte[] saved = match.SaveState();
        Assert.Equal(ClassicMatch.SnapshotSize, saved.Length);
        Assert.Equal(1, saved[ClassicMatch.StateSize + 2]);
        ulong hash = match.Hash();
        Assert.Equal(ClassicMatch.Hash(saved.AsSpan(0, ClassicMatch.StateSize + 3)), hash);   // nothing held (E17.a)

        var copy = new ClassicMatch(rom, saved) { Rules = match.Rules };
        Assert.Equal(hash, copy.Hash());
        var pads = new byte[4];
        for (int s = 0; s < 500; s++) { match.Step(pads); copy.Step(pads); }
        Assert.Equal(match.Hash(), copy.Hash());

        // A snapshot without the byte (E13.f) is kick 0; an unknown kick number is rejected.
        copy.LoadState(saved.AsSpan(0, ClassicMatch.StateSize + 2));
        Assert.Equal(0, copy.SaveState()[ClassicMatch.StateSize + 2]);
        Assert.NotEqual(hash, copy.Hash());
        saved[ClassicMatch.StateSize + 2] = Penalties.LastKick + 1;
        Assert.Throws<ArgumentException>(() => copy.LoadState(saved));
    }
}
