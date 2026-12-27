using System.Diagnostics;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static partial class RecoveryTrial
{
    private static readonly CoachPlan[] Plans = [CoachPlan.Teamwork, CoachPlan.Recovery];
    private static RecoveryAudit.Side Stats(Result g) => g.Game.Recovery!.Teams[g.Side];

    internal static int Run(ResolvedContent content, string directory)
    {
        string dir = Path.GetFullPath(directory);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new IOException("Please use a new report directory.");
        Directory.CreateDirectory(dir);
        var training = new Training(content.Rom) { TrackRecovery = true };
        var watch = Stopwatch.StartNew();
        var results = new List<Result>();
        void Add(IEnumerable<Result> games)
        {
            if (training.Incomplete.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, training.Incomplete));
            var part = games.ToArray();
            results.AddRange(part);
            File.AppendAllLines(Path.Combine(dir, "games.jsonl"), part.Select(g => JsonSerializer.Serialize(new {
                Game = Report.Evaluation(g), g.Game.Recovery!.Teams
            })));
            foreach (var group in part.GroupBy(g => g.Candidate))
                Console.WriteLine($"{group.Key} {Summary.From(group)} exits {group.Sum(g => Stats(g).CarryExits)} " +
                    $"long {group.Sum(g => Stats(g).Long)}/{group.Sum(g => Stats(g).Landings)}");
        }

        foreach (var (key, start) in new[] { ("hard", 34000), ("control", 40000) })
            for (int batch = 0; batch < 4; batch++)
                Add(training.Evaluate(Plans, [new(key, null, BotSpeed.Hard)], 60, true, seedBase: start + batch * 1000));
        Add(training.Evaluate([Plans[1]], [new("nine", Plans[0])], 120, true, seedBase: 44000)
            .Select(g => g with { Candidate = 1 }));

        var totals = results.GroupBy(g => (g.Candidate, g.Opponent))
            .Select(group => new { group.Key.Candidate, Score = Summary.From(group) }).ToArray();
        foreach (var t in totals) Console.WriteLine(t);
        var drills = results.Where(g => g.Opponent == "nine" && g.Side == 0).Take(36).Select((g, i) =>
        {
            var f = new Fixture(content.Rom, g.Game.Teams[0], g.Game.Teams[1], (ushort)(45000 + i), 120)
                { Drill = new EscapeStudy() };
            f.Play(Plans[0], Plans[0], capture: true);
            return f;
        }).ToArray();
        var replays = Checkpoints(content, training, dir, results, drills);
        File.WriteAllBytes(Path.Combine(dir, "run.json"), JsonSerializer.SerializeToUtf8Bytes(new {
            content.GameplayHash, training.Strengths, training.Incomplete, count = results.Count, Plans, totals,
            seconds = watch.Elapsed.TotalSeconds, replays,
            exercises = drills.Select(f => new { f.Seed, f.Teams, f.Drill })
        }));
        Report.Launchers(dir, replays.Length);
        Console.WriteLine($"{results.Count} games and {replays.Length} replays.");
        return totals.Where(t => t.Candidate == 1 && t.Score.Opponent != "nine").All(t => t.Score.Wins >= 432) ? 0 : 1;
    }
}
