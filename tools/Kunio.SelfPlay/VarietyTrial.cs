using System.Diagnostics;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static partial class VarietyTrial
{
    private static readonly CoachPlan[] Plans = [CoachPlan.Defence, CoachPlan.Trained];

    public static int Run(ResolvedContent content, string directory)
    {
        string dir = Path.GetFullPath(directory);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new IOException("Please use a new report directory.");
        Directory.CreateDirectory(dir);
        var watch = Stopwatch.StartNew();
        var results = new List<Result>();
        var training = new Training(content.Rom) { TrackVariety = true };
        int[] high = Enumerable.Range(0, MatchConfig.TeamCount).Select(team =>
        {
            var record = TeamRecord.FromClassic(content.Rom, Teams.EngineTeam(team));
            return Enumerable.Range(0, 6).Where(c => (record.Roster(Teams.Number(team, c)-1, 3) & 4) != 0)
                .Sum(c => 1 << c);
        }).ToArray();

        void Add(Result[] games)
        {
            if (training.Incomplete.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, training.Incomplete));
            results.AddRange(games);
            File.AppendAllLines(Path.Combine(dir, "games.jsonl"), games.Select(g => JsonSerializer.Serialize(new {
                Game = Report.Evaluation(g), g.Game.Variety!.Openings, g.Game.Variety.Pickups
            })));
        }

        foreach (var (key, start) in new[] { ("hard", 40000), ("control", 49000) })
        {
            for (int batch = 0; batch < 4; batch++)
                Add(training.Evaluate(Plans, [new(key, null, BotSpeed.Hard)], 60, true, seedBase: start + batch * 1000));
            foreach (var group in results.Where(g => g.Opponent == key).GroupBy(g => g.Candidate))
                Console.WriteLine(Summary.From(group));
        }
        foreach (var (key, seed, weather) in new[] { ("fresh", 37100, Conditions.Dry),
                     ("rain", 32200, Conditions.Rain), ("sand", 32400, Conditions.Sand) })
            Add(training.Evaluate(Plans, [new(key, null, BotSpeed.Hard)], key == "fresh" ? 120 : 60, true,
                weather: weather, seedBase: seed));

        // The non-adjacent balanced schedule misses several rosters. Mirror
        // every national team against itself, changing the controlled side.
        var mirrors = new Result[MatchConfig.TeamCount * 12 * Plans.Length];
        Parallel.For(0, mirrors.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
        {
            int side = i % 2, variant = i / 2 % Plans.Length, n = i / (2 * Plans.Length);
            int team = n % MatchConfig.TeamCount;
            var game = new Fixture(content.Rom, team, team, (ushort)(38000 + n), 120) { Variety = new VarietyAudit() };
            game.Play(side == 0 ? Plans[variant] : CoachPlan.Initial, side == 1 ? Plans[variant] : CoachPlan.Initial,
                cpu: 1-side, level: BotSpeed.Hard);
            mirrors[i] = new Result(variant, "mirror", side, game);
        });
        Add(mirrors);
        foreach (var (key, seed, rival) in new[] { ("twelve", 38200, Plans[0]), ("prime", 38400, Plans[1]) })
            Add(training.Evaluate([Plans[1]], [new(key, rival)], 60, false, seedBase: seed)
                .Where(g => key != "prime" || g.Side == 0).Select(g => g with { Candidate = 1 }).ToArray());

        var totals = results.GroupBy(g => (g.Candidate, g.Opponent))
            .Select(group => new { group.Key.Candidate, Score = Summary.From(group) }).ToArray();
        foreach (var t in totals) Console.WriteLine(t);
        var replays = Checkpoints(content, training, dir, results, high);
        File.WriteAllBytes(Path.Combine(dir, "run.json"), JsonSerializer.SerializeToUtf8Bytes(new {
            content.GameplayHash, training.Strengths, training.Incomplete, count = results.Count, Plans, totals,
            high, seconds = watch.Elapsed.TotalSeconds, replays
        }));
        Report.Launchers(dir, replays.Length);
        return totals.Where(t => t.Candidate == 1 && t.Score.Opponent is "hard" or "control" or "fresh")
            .All(t => t.Score.Wins * 10 >= 9 * (t.Score.Wins + t.Score.Draws + t.Score.Losses)) ? 0 : 1;
    }
}
