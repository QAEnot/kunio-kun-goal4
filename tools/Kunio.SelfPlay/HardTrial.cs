using System.Diagnostics;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static class HardTrial
{
    private static readonly int[] Reference = [60000, 53000, 47000, 48000];
    private static readonly int[] Fresh = [5000, 6000, 7000, 8000];
    private const int Target = 432;

    internal static int Run(ResolvedContent content, string directory)
    {
        string dir = Path.GetFullPath(directory);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new IOException("Please use a new report directory.");
        Directory.CreateDirectory(dir);
        var training = new Training(content.Rom);
        var watch = Stopwatch.StartNew();
        var previous = CoachPlan.Aerial;
        var current = CoachPlan.Pressing;
        var plans = new[] { previous }.Concat(Enum.GetValues<ForwardPress>().Select(p => CoachPlan.WithPress(true, p))).ToArray();
        void Save(string filename, Result[] games) => File.WriteAllLines(Path.Combine(dir, filename + ".jsonl"),
            games.Select(g => JsonSerializer.Serialize(Report.Evaluation(g))));
        void CheckPairs()
        {
            if (training.Incomplete.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, training.Incomplete));
        }

        // Adjacent strength ranks for selection. Reproduce the frozen E46.g
        // preset here. The next comparison against it lives in SkillTrial.
        var practice = training.Evaluate(plans, [new("hard", null, BotSpeed.Hard)], 130, false, seedBase: 26000);
        CheckPairs();
        Save("selection", practice);
        var candidates = practice.GroupBy(g => g.Candidate).Select(Summary.From).ToArray();
        int winner = Enumerable.Range(0, plans.Length).OrderByDescending(i => candidates[i].Wins)
            .ThenBy(i => candidates[i].Losses).ThenByDescending(i => candidates[i].Scored - candidates[i].Conceded).First();
        if (JsonSerializer.Serialize(current) != JsonSerializer.Serialize(plans[winner]))
            throw new InvalidOperationException($"Candidate {winner} differs from the E46.g preset.");
        Console.WriteLine($"Selected {winner} from {practice.Length} games");

        // Same sides, seeds, clock and roster pool as E46.f. Never retry a loss
        // or silently replace a failed pair with a more favourable start.
        Result[] Series(string name, int[] starts)
        {
            var results = new List<Result>();
            foreach (int seed in starts)
            {
                var set = training.Evaluate([previous, current], [new(name, null, BotSpeed.Hard)], 60, true, seedBase: seed);
                CheckPairs();
                results.AddRange(set);
                Console.WriteLine($"{seed}: {Summary.From(set.Where(g => g.Candidate == 1))}");
            }
            return results.ToArray();
        }
        var original = Series("hard", Reference);
        var fresh = Series("fresh", Fresh);
        Result[] paired = [..original, ..fresh];
        var before = paired.Where(g => g.Candidate == 0).ToArray();
        var selected = paired.Where(g => g.Candidate == 1).ToArray();
        Save("paired", paired);
        var mirror = training.MirrorHard(current);
        var duel = training.Evaluate([current], [new("previous", previous)], 60, true, checkpoints: true, seedBase: 10000);
        var test = selected.Concat(mirror).Concat(duel).ToArray();
        Save("extra", [..mirror, ..duel]);
        var totals = test.GroupBy(g => g.Opponent).Select(Summary.From).ToArray();
        var baseline = before.GroupBy(g => g.Opponent).Select(Summary.From).ToArray();
        foreach (var total in totals) Console.WriteLine(total);
        bool passed = new[] { "hard", "fresh" }.All(id =>
        {
            var t = totals.Single(t => t.Opponent == id);
            return t.Wins + t.Draws + t.Losses == 480 && t.Wins >= Target;
        });

        // Rerun the same counted matches for viewing. CaptureHard checks the hash
        // and length. Include a draw and defeat when available to review mistakes.
        var clips = new List<(string Title, Fixture Game, Review[] Feedback)>();
        void Capture(Result g, CoachPlan plan, string label)
        {
            var game = training.CaptureHard(g, plan);
            clips.Add(($"{label} · ИИ {(g.Side == 0 ? "слева" : "справа")}", game, []));
        }
        foreach (int id in new[] { 0, winner })
            Capture(practice.First(g => g.Candidate == id), plans[id], $"Отбор · версия {(id == 0 ? 5 : 6)}");
        // Every schedule visits the same roster pairs in the same order.
        // Rotate the demonstration by one pair per schedule, irrespective of score.
        for (int i = 0; i < Fresh.Length; i++)
        {
            int seed = Fresh[i] + i;
            foreach (var g in selected.Where(g => g.Game.Seed == seed))
                Capture(g, current, $"Новая серия · старт {seed}");
        }
        foreach (var g in selected.Where(g => g.Game.Seed == 60034 && g.Side == 0))
        {
            Capture(before.Single(b => b.Game.Seed == g.Game.Seed && b.Side == g.Side), previous, "Версия 5 · старт 60034");
            Capture(g, current, "Версия 6 · старт 60034");
        }
        foreach (int sign in new[] { 0, -1 })
        {
            var g = selected.FirstOrDefault(g => g.Opponent == "fresh" && Math.Sign(g.Diff) == sign &&
                !clips.Any(c => c.Game.Seed == g.Game.Seed));
            if (g != null) Capture(g, current, sign == 0 ? "Разбор ничьей" : "Разбор поражения");
        }
        foreach (var g in duel.Where(g => g.Game.Frames.Count != 0))
            clips.Add(($"Очная игра · версия 6 {(g.Side == 0 ? "слева" : "справа")}", g.Game, []));

        int count = practice.Length + paired.Length + mirror.Length + duel.Length;
        var manifest = new
        {
            content.GameplayHash, training.Strengths, training.Incomplete, plans, winner, current, candidates,
            Reference, Fresh, Target, passed, totals, baseline, count, seconds = watch.Elapsed.TotalSeconds,
            replays = clips.Select(c => new { c.Title, c.Game.Seed, c.Game.Steps, Hash = c.Game.FinalHash.ToString("X16") })
        };
        File.WriteAllBytes(Path.Combine(dir, "run.json"), JsonSerializer.SerializeToUtf8Bytes(manifest));
        var report = new Report(dir, content, training);
        var page = report.HardPage(test, before, candidates, winner, count, Target);
        report.WriteCheckpoints(page, clips.ToArray(), test, before, HardName);
        Report.Launchers(dir, clips.Count);
        Console.WriteLine($"{count} games and {clips.Count} replays. Target reached on both schedules: {passed}");
        return passed ? 0 : 1;
    }

    internal static string HardName(string id) => id switch
    {
        "hard" => "Крутые · прежние старты",
        "fresh" => "Крутые · новые старты",
        "mirrorHard" => "Крутые · одинаковые сборные",
        "previous" => "Против версии 5",
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };
}
