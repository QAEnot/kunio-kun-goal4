using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static partial class AdaptiveTrial
{
    private static CoachPlan With(CoachOptions options) =>
        CoachPlan.WithTeamwork(520, 16, 11, CoachPlan.Variety.Options | options);

    public static int Run(ResolvedContent content, string directory, bool practice)
    {
        string dir = Path.GetFullPath(directory);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new IOException("Please use a new report directory.");
        Directory.CreateDirectory(dir);
        var training = new Training(content.Rom) { TrackVariety = true };
        var results = new List<Result>();
        const CoachOptions attack = CoachOptions.Flank | CoachOptions.AdaptStarts;
        CoachPlan[] plans = practice
            ? [CoachPlan.Variety, With(attack | CoachOptions.SecondWave),
                With(attack | CoachOptions.ReadPressure), CoachPlan.Adaptive]
            : [CoachPlan.Variety, CoachPlan.Adaptive];

        void Block(string name, CoachPlan? opponent, int n, int seed, Conditions weather = Conditions.Dry)
        {
            var games = training.Evaluate(plans, [new(name, opponent, opponent == null ? BotSpeed.Hard : BotSpeed.Normal)],
                n, !practice, weather: weather, seedBase: seed);
            if (training.Incomplete.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, training.Incomplete));
            results.AddRange(games);
            File.AppendAllLines(Path.Combine(dir, "games.jsonl"), games.Select(g => JsonSerializer.Serialize(new {
                Game = Report.Evaluation(g), g.Game.Variety!.Openings, g.Game.Variety.SupportSteps
            })));
            foreach (var group in games.GroupBy(g => g.Candidate))
            {
                var s = Summary.From(group);
                var shots = group.SelectMany(g => g.Game.Audit.Shots[g.Side]).ToArray();
                var follow = shots.Where(a => a.FollowUp).ToArray();
                Console.WriteLine($"{name} {group.Key} {s.Wins}/{s.Draws}/{s.Losses} {s.Scored}-{s.Conceded} " +
                    $"supers {shots.Count(a => a.Kind == "super")} follow {follow.Count(a => a.Outcome == "goal")}/{follow.Length} " +
                    $"support {group.Sum(g => g.Game.Variety!.SupportSteps[g.Side])}");
            }
        }

        if (practice)
        {
            Block("old", CoachPlan.Variety, 80, 46100);
            Block("hard", null, 80, 46500);
        }
        else
        {
            Block("old", CoachPlan.Variety, 120, 52100);
            Block("hard", null, 240, 52700);
            Block("rain", null, 60, 53500, Conditions.Rain);
            Block("sand", null, 60, 53900, Conditions.Sand);
        }
        var totals = results.GroupBy(r => (r.Candidate, r.Opponent))
            .Select(g => new { g.Key.Candidate, Score = Summary.From(g) }).ToArray();
        File.WriteAllBytes(Path.Combine(dir, "run.json"), JsonSerializer.SerializeToUtf8Bytes(new {
            content.GameplayHash, training.Strengths, training.Incomplete, practice, plans, totals
        }));
        if (!practice)
        {
            Checkpoints(content, training, dir, results);
            var dry = totals.Single(t => t.Candidate == 1 && t.Score.Opponent == "hard").Score;
            if (10 * dry.Wins < 9 * (dry.Wins + dry.Draws + dry.Losses)) return 1;
        }
        return 0;
    }
}
