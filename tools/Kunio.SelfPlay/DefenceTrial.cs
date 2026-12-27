using System.Diagnostics;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static partial class DefenceTrial
{
    private static readonly CoachPlan[] Plans = [CoachPlan.Spacing, CoachPlan.Defence,
        CoachPlan.WithTeamwork(520, 16, 11, CoachPlan.Spacing.Options | CoachOptions.SuperTiming)];

    private static string Name(string key) => key switch
    {
        "hard" => "Крутые · архив A",
        "control" => "Крутые · архив Б",
        "fresh" => "Крутые · новые старты",
        "rain" => "Крутые · мокрая трава",
        "sand" => "Крутые · песок и ветер",
        "eleven" => "Против Прайма 11",
        _ => throw new ArgumentOutOfRangeException(nameof(key))
    };

    private static IEnumerable<ShotAudit.Attempt> Against(Result g) => g.Game.Audit.Shots[1 - g.Side];
    private static IEnumerable<ZoneAudit.Exit> Exits(Result g) => g.Game.Zones!.Exits.Where(e => (e.Player & 1) == g.Side);
    private static bool Cut(ZoneAudit.Exit e) => e.Receiver >= 0 && (e.Receiver & 1) != (e.Player & 1);
    private static bool Received(ZoneAudit.Exit e) => e.Receiver >= 0 && e.Player != e.Receiver && !Cut(e);
    private static bool DryHard(Result g) => g.Opponent is "hard" or "control" or "fresh";

    public static int Run(ResolvedContent content, string directory)
    {
        string dir = Path.GetFullPath(directory);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new IOException("Please use a new report directory.");
        Directory.CreateDirectory(dir);
        var watch = Stopwatch.StartNew();
        var results = new List<Result>();
        var training = new Training(content.Rom) { TrackZones = true };

        void Add(Result[] games)
        {
            if (training.Incomplete.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, training.Incomplete));
            results.AddRange(games);
            File.AppendAllLines(Path.Combine(dir, "games.jsonl"), games.Select(g => JsonSerializer.Serialize(new {
                Game = Report.Evaluation(g), g.Game.Zones!.Teams, g.Game.Zones.Distribution, g.Game.Zones.Exits
            })));
        }

        // Recreate both E46.o schedules. The third block has different starts.
        foreach (var (key, start) in new[] { ("hard", 40000), ("control", 49000), ("fresh", 61000) })
        {
            for (int batch = 0; batch < 4; batch++)
                Add(training.Evaluate(key == "hard" ? Plans : Plans[..2], [new(key, null, BotSpeed.Hard)], 60, true, seedBase: start + batch * 1000));
            foreach (var group in results.Where(g => g.Opponent == key).GroupBy(g => g.Candidate))
                Console.WriteLine($"{group.Key} {Summary.From(group)}");
        }
        foreach (var (key, seed, weather) in new[] { ("rain", 32200, Conditions.Rain), ("sand", 32400, Conditions.Sand) })
            Add(training.Evaluate(Plans[..2], [new(key, null, BotSpeed.Hard)], 60, true, weather: weather, seedBase: seed));
        Add(training.Evaluate([Plans[1]], [new("eleven", Plans[0])], 120, true, seedBase: 32600)
            .Select(g => g with { Candidate = 1 }).ToArray());

        var totals = results.GroupBy(g => (g.Candidate, g.Opponent))
            .Select(group => new { group.Key.Candidate, Score = Summary.From(group) }).ToArray();
        foreach (var t in totals) Console.WriteLine(t);
        var replays = Checkpoints(content, training, dir, results);
        File.WriteAllBytes(Path.Combine(dir, "run.json"), JsonSerializer.SerializeToUtf8Bytes(new {
            content.GameplayHash, training.Strengths, training.Incomplete, count = results.Count, Plans, totals,
            seconds = watch.Elapsed.TotalSeconds, replays
        }));
        Report.Launchers(dir, replays.Length);
        return totals.Where(t => t.Candidate == 1 && t.Score.Opponent is "hard" or "control" or "fresh")
            .All(t => t.Score.Wins >= 432) ? 0 : 1;
    }

    private static Fixture Capture(ResolvedContent content, Result g)
    {
        var f = g.Game;
        bool cpu = g.Opponent != "eleven";
        var rival = cpu ? CoachPlan.Initial : Plans[0];
        var plan = Plans[g.Candidate];
        var tape = new Fixture(content.Rom, f.Teams[0], f.Teams[1], f.Seed, f.Seconds, f.Weather) { Zones = new ZoneAudit() };
        tape.Play(g.Side == 0 ? plan : rival, g.Side == 1 ? plan : rival, true, cpu ? 1 - g.Side : -1,
            cpu ? BotSpeed.Hard : BotSpeed.Normal);
        if (tape.FinalHash != f.FinalHash || tape.Steps != f.Steps) throw new InvalidOperationException("Checkpoint mismatch.");
        return tape;
    }
}
