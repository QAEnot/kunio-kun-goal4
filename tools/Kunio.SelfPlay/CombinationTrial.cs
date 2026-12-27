using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using static Kunio.Game.Net.Client.CoachOptions;

namespace Kunio.SelfPlay;

internal static partial class CombinationTrial
{
    internal static int Run(ResolvedContent content, string directory)
    {
        string dir = Path.GetFullPath(directory);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new IOException("Please use a new report directory.");
        Directory.CreateDirectory(dir);
        var training = new Training(content.Rom);
        var watch = Stopwatch.StartNew();
        var old = CoachPlan.Skilled;
        CoachOptions[] variants = [Repertoire, Repertoire | JumpFinish, Repertoire | Follow, All];
        var plans = variants.Select(CoachPlan.WithSkills).ToArray();
        void Check()
        {
            if (training.Incomplete.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, training.Incomplete));
        }
        var selection = training.Evaluate(plans, [new("hard", null, BotSpeed.Hard), new("seven", old)], 60, false, seedBase: 18000);
        Check();
        File.WriteAllLines(Path.Combine(dir, "selection.jsonl"), selection.Select(g => JsonSerializer.Serialize(Report.Evaluation(g))));
        var scores = selection.GroupBy(g => g.Candidate).Select(g => new {
            Options = variants[g.Key], Hard = Summary.From(g.Where(x => x.Opponent == "hard")),
            Seven = Summary.From(g.Where(x => x.Opponent == "seven")), Points = g.Sum(m => Math.Sign(m.Diff) * 3 + m.Diff)
        }).ToArray();
        foreach (var s in scores)
            Console.WriteLine($"{s.Options} Hard {s.Hard.Wins}/{s.Hard.Draws}/{s.Hard.Losses} {s.Hard.Scored}-{s.Hard.Conceded}  v7 {s.Seven.Wins}/{s.Seven.Draws}/{s.Seven.Losses} {s.Seven.Scored}-{s.Seven.Conceded}");
        var best = scores.Where(s => s.Hard.Wins >= 108).OrderByDescending(s => s.Points).First();
        var current = CoachPlan.Combinations;
        if (current.Options != best.Options) throw new InvalidOperationException($"Selected {best.Options} differs from client.");
        var plain = CoachPlan.WithSkills(current.Options & ~Wear);
        CoachPlan[] policies = [old, current, plain];
        var results = new List<Result>();
        foreach (var (key, start) in new[] { ("hard", 22000), ("control", 27000) })
        {
            for (int batch = 0; batch < 4; batch++)
            {
                var part = training.Evaluate(policies, [new(key, null, BotSpeed.Hard)], 60, true, seedBase: start + batch * 1000);
                Check();
                results.AddRange(part);
                Console.WriteLine(Summary.From(part.Where(g => g.Candidate == 1)));
            }
        }
        results.AddRange(training.Evaluate(policies, [new("seven", old)], 120, true, seedBase: 19000));
        results.AddRange(training.Evaluate([current], [new("practice", current)], 60, false, seedBase: 20000)
            .Select(g => g with { Candidate = 1 }));
        Check();
        File.WriteAllLines(Path.Combine(dir, "games.jsonl"), results.Select(r =>
        {
            var log = r.Game.Skills;
            return JsonSerializer.Serialize(new { Game = Report.Evaluation(r), log.Teams, log.Goals, log.Costs, log.Links });
        }));
        var totals = results.GroupBy(r => r.Candidate).Select(g => new {
            Candidate = g.Key, Series = g.GroupBy(r => r.Opponent).Select(Summary.From).ToArray()
        }).ToArray();
        foreach (var t in totals) foreach (var s in t.Series) Console.WriteLine($"{t.Candidate} {s}");
        var test = results.Where(g => g.Candidate == 1 && g.Opponent != "practice").ToArray();
        var study = KeeperStudy.Compare(test, current, old);
        File.WriteAllBytes(Path.Combine(dir, "study.json"), JsonSerializer.SerializeToUtf8Bytes(study));
        var first = study.Where(c => c.First).ToArray();
        Console.WriteLine($"First contacts {first.Length}, goals {first.Count(p => p.Scored)} vs {first.Count(p => p.WithoutCost)}");
        var clips = Checkpoints(content, training, dir, results, policies, study);
        int count = results.Count + selection.Length;
        File.WriteAllBytes(Path.Combine(dir, "run.json"), JsonSerializer.SerializeToUtf8Bytes(new {
            content.GameplayHash, training.Strengths, training.Incomplete, count, policies, scores, best, totals,
            window = KeeperStudy.Window, seconds = watch.Elapsed.TotalSeconds, replays = clips
        }));
        Report.Launchers(dir, clips.Length);
        Console.WriteLine($"{count} games and {clips.Length} replays.");
        return totals.Single(t => t.Candidate == 1).Series.Where(s => s.Opponent is "hard" or "control")
            .All(s => s.Wins >= 432) ? 0 : 1;
    }
}
