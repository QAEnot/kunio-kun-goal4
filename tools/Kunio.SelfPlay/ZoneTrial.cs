using System.Diagnostics;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static partial class ZoneTrial
{
    private static readonly CoachPlan[] Plans = [CoachPlan.Recovery, CoachPlan.Spacing,
        CoachPlan.WithTeamwork(520, 16, 11, CoachPlan.Recovery.Options | CoachOptions.KeeperPressure)];

    private static ZoneAudit.Team Stats(Result g) => g.Game.Zones!.Teams[g.Side];

    private static Fixture Play(ResolvedContent c, int left, int right, ushort seed, int side, int candidate,
        string key, bool capture)
    {
        bool cpu = key is "hard" or "control";
        var rival = cpu ? CoachPlan.Initial : CoachPlan.Recovery;
        var plan = Plans[candidate];
        var f = new Fixture(c.Rom, left, right, seed, 120) { Zones = new ZoneAudit() };
        f.Play(side == 0 ? plan : rival, side == 1 ? plan : rival, capture, cpu ? 1 - side : -1,
            cpu || key == "corner" ? BotSpeed.Hard : BotSpeed.Normal);
        return f;
    }

    internal static int Run(ResolvedContent content, string directory)
    {
        string dir = Path.GetFullPath(directory);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new IOException("Please use a new report directory.");
        Directory.CreateDirectory(dir);
        var training = new Training(content.Rom) { TrackZones = true };
        var watch = Stopwatch.StartNew();
        var results = new List<Result>();
        void Add(IEnumerable<Result> games)
        {
            if (training.Incomplete.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, training.Incomplete));
            var part = games.ToArray();
            results.AddRange(part);
            File.AppendAllLines(Path.Combine(dir, "games.jsonl"), part.Select(g => JsonSerializer.Serialize(new {
                Game = Report.Evaluation(g), g.Game.Zones!.Teams, g.Game.Zones.Corners, g.Game.Zones.Distribution
            })));
            foreach (var group in part.GroupBy(g => g.Candidate))
                Console.WriteLine($"{group.Key} {Summary.From(group)}");
        }

        foreach (var (key, start) in new[] { ("hard", 40000), ("control", 49000) })
            for (int batch = 0; batch < 4; batch++)
                Add(training.Evaluate(Plans[..2], [new(key, null, BotSpeed.Hard)], 60, true, seedBase: start + batch * 1000));
        Add(training.Evaluate([Plans[1]], [new("ten", Plans[0])], 120, true, seedBase: 53000)
            .Select(g => g with { Candidate = 1 }));

        // Retain the match speed and initial squads of the reproduced sequence.
        // Repeat with the ordinary field speed to avoid relying on one restart timing.
        foreach (string key in new[] { "corner", "regular" })
        {
            var games = new Result[48 * Plans.Length];
            Parallel.For(0, games.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
            {
                int candidate = i / 48, side = i % 2, n = i % 48 / 2;
                ushort seed = (ushort)((key == "corner" ? 46000 + 2 * n : 54000 + n));
                var game = Play(content, 12 + side, 13 - side, seed, side, candidate, key, false);
                games[i] = new Result(candidate, key, side, game);
            });
            Add(games);
        }

        var totals = results.GroupBy(g => (g.Candidate, g.Opponent))
            .Select(group => new { group.Key.Candidate, Score = Summary.From(group) }).ToArray();
        foreach (var t in totals) Console.WriteLine(t);
        var replays = Checkpoints(content, training, dir, results);
        File.WriteAllBytes(Path.Combine(dir, "run.json"), JsonSerializer.SerializeToUtf8Bytes(new {
            content.GameplayHash, training.Strengths, training.Incomplete, count = results.Count, Plans, totals,
            seconds = watch.Elapsed.TotalSeconds, replays
        }));
        Report.Launchers(dir, replays.Length);
        return totals.Where(t => t.Candidate == 1 && t.Score.Opponent is "hard" or "control").All(t => t.Score.Wins >= 432) ? 0 : 1;
    }
}
