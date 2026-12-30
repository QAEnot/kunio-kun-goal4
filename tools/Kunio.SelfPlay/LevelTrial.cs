using System.Text;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Simulation;

namespace Kunio.SelfPlay;

// Paired games on the live button path. Keep the seed, stadium and rosters fixed
// and change only HostTeam. No learning or parameter selection during a trial.
internal static class LevelTrial
{
    private static readonly BotSpeed[] Levels = [BotSpeed.Normal, BotSpeed.Medium, BotSpeed.Hard, BotSpeed.R5, BotSpeed.Prime];
    private readonly record struct Fixture(BotSpeed A, BotSpeed B, int Team, ushort Seed, int Host);
    private readonly record struct Result(int A, int B, int Steps, ulong Hash, Counts StatsA, Counts StatsB);
    private record struct Counts(int Shots, int PassShots, int Passes, int HeldSteps, int AttackingSteps)
    {
        public string Csv => $"{Shots},{PassShots},{Passes},{HeldSteps},{AttackingSteps}";
    }

    internal static int Run(ResolvedContent content, string directory)
    {
        if (Directory.Exists(directory)) throw new IOException("Choose a new trial directory.");
        Directory.CreateDirectory(directory);
        var fixtures = (from a in Levels
                        from b in Levels
                        where Array.IndexOf(Levels, a) < Array.IndexOf(Levels, b)
                        from team in Enumerable.Range(0, MatchConfig.TeamCount)
                        from seed in new ushort[] { 7, 77, 321, 0x2468 }
                        from host in new[] { 0, 1 }
                        select new Fixture(a, b, team, seed, host)).ToArray();
        var results = new Result[fixtures.Length];
        Parallel.For(0, fixtures.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(6, Environment.ProcessorCount) },
            i => results[i] = Play(content.Rom, fixtures[i]));
        var pairings = fixtures.Select((item, index) => (Index: index, Item: item)).GroupBy(x => (x.Item.A, x.Item.B)).ToArray();
        // One independent repeat per pairing guards against shared state between workers.
        foreach (var group in pairings)
        {
            var (index, game) = group.First();
            if (Play(content.Rom, game) != results[index])
                throw new InvalidDataException($"Non-reproducible game {game}");
        }
        var games = new StringBuilder("A,B,team,seed,host,goalsA,goalsB,steps,hash,shotsA,passShotsA,passesA,heldA,attackA,shotsB,passShotsB,passesB,heldB,attackB\n");
        for (int i = 0; i < fixtures.Length; i++)
        {
            var f = fixtures[i];
            var r = results[i];
            games.AppendLine($"{f.A},{f.B},{f.Team},{f.Seed},{f.Host},{r.A},{r.B},{r.Steps},{r.Hash:X16},{r.StatsA.Csv},{r.StatsB.Csv}");
        }
        File.WriteAllText(Path.Combine(directory, "games.csv"), games.ToString());
        var summary = new StringBuilder("A,B,winsA,draws,winsB,goalsA,goalsB,pairsA,tiedPairs,pairsB\n");
        foreach (var group in pairings)
        {
            var all = group.Select(x => results[x.Index]).ToArray();
            var pairs = group.GroupBy(x => (x.Item.Team, x.Item.Seed)).Select(pair =>
            {
                if (!pair.Select(x => x.Item.Host).SequenceEqual(new[] { 0, 1 }))
                    throw new InvalidDataException("Incomplete pair");
                return pair.Sum(x => Math.Sign(results[x.Index].A - results[x.Index].B));
            }).ToArray();
            summary.AppendLine($"{group.Key.A},{group.Key.B},{all.Count(r => r.A > r.B)},{all.Count(r => r.A == r.B)},{all.Count(r => r.A < r.B)}," +
                $"{all.Sum(r => r.A)},{all.Sum(r => r.B)},{pairs.Count(v => v > 0)},{pairs.Count(v => v == 0)},{pairs.Count(v => v < 0)}");
        }
        Console.Write(summary);
        File.WriteAllText(Path.Combine(directory, "pairs.csv"), summary.ToString());
        Console.WriteLine($"Simulation {SimulationVersion.Current}, {results.Length} games, {results.Sum(x => x.Steps)} steps, 10 repeat checks.");
        return 0;
    }

    private static Result Play(ClassicPrgRom rom, Fixture f)
    {
        var config = new MatchConfig(0, 0, halfSeconds: 60, overtime: false, penalties: false,
            hostTeam: f.Host, team0: f.Team, team1: f.Team, allowSameTeam: true,
            botSpeed: f.A, botSpeed1: f.B, goalReplays: false);
        var records = MatchStarter.Records(config, rom);
        config = BotPads.Opening(config, records);
        var rules = MatchRules.ForPlay(config, holdsBreaks: true);
        var game = MatchStarter.StartPlayable(config, rom, f.Seed, records).Match(rom, rules);
        game.ViewRule = config.ViewRule;
        var bots = new BotPads(config, records, game.Ram);
        var inputs = new byte[HumanControl.Humans];
        game.Facts = [];
        var counts = new Counts[2];
        int steps = 0, breaks = 0;
        while (!game.Over)
        {
            if (++steps > 20000) throw new InvalidDataException($"Stalled game {f}");
            if (game.HalfBreak)
            {
                breaks++;
                config = bots.Break(config, game.Ram);
                game.EndBreak(ram =>
                {
                    for (int side = 0; side < 2; side++)
                        MatchRules.WriteLineup(ram, side, config.Lineup(side ^ f.Host), Teams.FirstCharacter(f.Team));
                });
                bots = new BotPads(config, records, game.Ram);
            }
            bots.Play(rules, game.Ram, game.Humans!, inputs, game.Pause != 0);
            game.Step(inputs);
            foreach (var fact in game.Facts)
            {
                ref var side = ref counts[(fact.Player & 1) ^ f.Host];
                if (fact.Action == MatchAction.Shot) side.Shots++;
                if (fact.Action == MatchAction.PassShot) side.PassShots++;
                if (fact.Action == MatchAction.Pass) side.Passes++;
            }
            var field = new ClassicFieldState(game.Ram);
            if (field.OnField && field.Carrier >= 0)
            {
                int side = field.Carrier & 1;
                ref var team = ref counts[side ^ f.Host];
                team.HeldSteps++;
                if (side == 0 ? field.Ball.X > 512 : field.Ball.X < 512) team.AttackingSteps++;
            }
        }
        if (breaks != 1) throw new InvalidDataException($"Expected two halves in {f}");
        var board = new ClassicScoreboard(game.Ram);
        return new Result(board.Goals(f.Host), board.Goals(f.Host ^ 1), steps, game.Hash(), counts[0], counts[1]);
    }
}
