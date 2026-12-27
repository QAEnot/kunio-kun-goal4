using System.Diagnostics;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using static Kunio.Game.Net.Client.CoachPlan;

namespace Kunio.SelfPlay;

internal static partial class TeamworkTrial
{
    internal static int Run(ResolvedContent content, string directory)
    {
        string dir = Path.GetFullPath(directory);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new IOException("Please use a new report directory.");
        Directory.CreateDirectory(dir);
        var training = new Training(content.Rom) { TrackTeamwork = true };
        var watch = Stopwatch.StartNew();
        CoachPlan[] plans = [Combinations, WithTeamwork(435, 16, 11), WithTeamwork(520, 16, 11),
            WithTeamwork(490, 24, 9), WithTeamwork(560, 24, 12), WithTeamwork(605, 18, 9)];
        var selection = training.Evaluate(plans, [new("hard", null, BotSpeed.Hard), new("eight", Combinations)],
            50, false, seedBase: 32000);
        void Check()
        {
            if (training.Incomplete.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, training.Incomplete));
        }
        void Save(string file, IEnumerable<Result> rows) =>
            File.WriteAllLines(Path.Combine(dir, file), rows.Select(r => JsonSerializer.Serialize(new {
                Game = Report.Evaluation(r), r.Game.Teamwork!.Attacks, r.Game.Skills.Teams
            })));
        Check();
        Save("selection.jsonl", selection);
        var scores = selection.GroupBy(g => g.Candidate).Select(g => new {
            Candidate = g.Key, Hard = Summary.From(g.Where(x => x.Opponent == "hard")),
            Eight = Summary.From(g.Where(x => x.Opponent == "eight")), Points = g.Sum(m => Math.Sign(m.Diff) * 3 + m.Diff)
        }).ToArray();
        var best = scores.Where(s => s.Hard.Wins >= 90).OrderByDescending(s => s.Points).First();
        var chosen = plans[best.Candidate];
        if ((chosen.RunFrom, chosen.DiveLead, chosen.ReturnLead) != (Teamwork.RunFrom, Teamwork.DiveLead, Teamwork.ReturnLead))
            throw new InvalidOperationException($"Selected {best.Candidate} differs from client.");
        Console.WriteLine($"Selected {best.Candidate} with {best.Points} points");
        CoachPlan[] policies = [Combinations, Teamwork];
        var results = new List<Result>();
        foreach (var (key, start) in new[] { ("hard", 27000), ("control", 34000) })
        {
            for (int batch = 0; batch < 4; batch++)
            {
                var part = training.Evaluate(policies, [new(key, null, BotSpeed.Hard)], 60, true, seedBase: start + batch * 1000);
                Check();
                results.AddRange(part);
                Console.WriteLine(Summary.From(part.Where(g => g.Candidate == 1)));
            }
        }
        results.AddRange(training.Evaluate([Teamwork], [new("eight", Combinations)], 120, true, seedBase: 21000)
            .Select(g => g with { Candidate = 1 }));
        results.AddRange(training.Evaluate([Teamwork], [new("practice", Teamwork)], 60, false, seedBase: 38000)
            .Select(g => g with { Candidate = 1 }));
        Check();
        Save("games.jsonl", results);
        var totals = results.GroupBy(r => r.Candidate).Select(g => new {
            Candidate = g.Key, Series = g.GroupBy(r => r.Opponent).Select(Summary.From).ToArray()
        }).ToArray();
        foreach (var t in totals) foreach (var s in t.Series) Console.WriteLine($"{t.Candidate} {s}");
        var clips = Checkpoints(content, training, dir, results, policies);
        int count = results.Count + selection.Length;
        File.WriteAllBytes(Path.Combine(dir, "run.json"), JsonSerializer.SerializeToUtf8Bytes(new {
            content.GameplayHash, training.Strengths, training.Incomplete, count, plans, policies, scores, best, totals,
            seconds = watch.Elapsed.TotalSeconds, replays = clips
        }));
        Report.Launchers(dir, clips.Length);
        Console.WriteLine($"{count} games and {clips.Length} replays.");
        return totals.Single(t => t.Candidate == 1).Series.Where(s => s.Opponent is "hard" or "control")
            .All(s => s.Wins >= 432) ? 0 : 1;
    }
}
