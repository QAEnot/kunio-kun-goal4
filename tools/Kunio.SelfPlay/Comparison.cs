using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

// A paired two-by-two comparison after selection. Each cell plays both ends
// against Hard. The last two schedules are separate from practice and selection.
internal static class Comparison
{
    internal static void Run(ResolvedContent content, string path)
    {
        if (File.Exists(path) || Path.GetExtension(path) != ".json")
            throw new IOException("Please choose a new JSON file.");
        var training = new Training(content.Rom);
        var p = CoachPlan.Previous;
        var next = CoachPlan.Aerial;
        CoachPlan Combine(CoachPlan defence, CoachPlan attack) =>
            new(p.Range, p.Pressure, p.Support, p.Horizon, p.KeeperLead, p.Release, p.Depth, p.Jump,
                p.Tackle, p.KeeperJump, p.Tactics, p.Finishing, p.Keeping, p.Distribution,
                defence.AirLead, defence.AirOffset, defence.AirPass, attack.Window, attack.ShotDelay);
        CoachPlan[] plans = [p, Combine(next, p), Combine(p, next), next];
        string[] labels = ["previous", "defence", "attack", "both"];
        int[] schedules = [60000, 53000, 47000, 48000];
        var results = new List<Result>();
        foreach (int seed in schedules)
        {
            var set = training.Evaluate(plans, [new("hard", null, BotSpeed.Hard)], 60, true, seedBase: seed);
            if (training.Incomplete.Count > 0) throw new InvalidOperationException("Comparison requires matched seeds.");
            results.AddRange(set);
        }
        var rows = results.Select(g =>
        {
            var us = g.Game.Audit.Shots[g.Side];
            var against = g.Game.Audit.Shots[1 - g.Side];
            return new
            {
                Version = labels[g.Candidate], g.Game.Teams, g.Game.Seed, g.Side,
                Hash = g.Game.FinalHash.ToString("X16"), Scored = g.Us.Goals, Conceded = g.Them.Goals,
                Shots = us.Count, Direct = us.Count(x => x.Outcome == "goal"),
                Parries = against.Count(x => x.Outcome == "parry"),
                Recoveries = against.Count(x => x.AerialRecovery),
                FollowUps = against.Count(x => x.FollowUp),
                FollowUpGoals = against.Count(x => x.FollowUp && x.Outcome == "goal")
            };
        }).ToArray();
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        JsonSerializer.Serialize(output, new { content.GameplayHash, labels, plans, schedules, rows });
        Console.WriteLine($"{rows.Length} paired comparisons written to {path}");
    }
}
