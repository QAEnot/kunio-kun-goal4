using System.Diagnostics;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.SelfPlay;

if (args.Length != 2 && !(args.Length == 4 && args[0] == "--review") &&
    !(args.Length == 3 && args[0] is "--control" or "--control-train" or "--finish" or "--finish-train") &&
    !(args.Length == 3 && args[0] is "--levels" or "--compare" or "--hard" or "--skills" or "--combinations" or "--teamwork" or "--recovery" or "--zones" or "--defence" or "--penalties" or "--variety" or "--practice" or "--adaptive" or "--returns" or "--returns-train" or "--field" or "--field-train"))
{
    Console.Error.WriteLine("Usage: Kunio.SelfPlay <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --review <classic pack> <challenge.json> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --levels <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --compare <classic pack> <new comparison.json>");
    Console.Error.WriteLine("       Kunio.SelfPlay --hard <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --skills <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --combinations <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --teamwork <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --recovery <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --zones <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --penalties <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --variety <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --practice|--adaptive <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --returns-train|--returns <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --field-train|--field <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --control-train|--control <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --finish-train|--finish <classic pack> <new report directory>");
    Console.Error.WriteLine("       Kunio.SelfPlay --defence <classic pack> <new report directory>");
    return 2;
}
try { return Run(args); }
catch (Exception error)
{
    Console.Error.WriteLine(error.GetBaseException().Message);
    return 1;
}

static int Run(string[] args)
{
    if (args.Length == 3 && args[0] == "--levels")
        return LevelTrial.Run(ContentPack.LoadSet(args[1]), args[2]);
    if (args.Length == 3 && args[0] is "--finish" or "--finish-train")
        return ReturnTrial.Run(ContentPack.LoadSet(args[1]), args[2], args[0] == "--finish-train", control: true, finish: true);
    if (args.Length == 3 && args[0] is "--control" or "--control-train")
        return ReturnTrial.Run(ContentPack.LoadSet(args[1]), args[2], args[0] == "--control-train", control: true);
    if (args.Length == 3 && args[0] is "--field" or "--field-train")
        return ReturnTrial.Run(ContentPack.LoadSet(args[1]), args[2], args[0] == "--field-train", field: true);
    if (args.Length == 3 && args[0] is "--returns" or "--returns-train")
        return ReturnTrial.Run(ContentPack.LoadSet(args[1]), args[2], args[0] == "--returns-train");
    if (args.Length == 3 && args[0] is "--practice" or "--adaptive")
        return AdaptiveTrial.Run(ContentPack.LoadSet(args[1]), args[2], args[0] == "--practice");
    if (args.Length == 3 && args[0] == "--penalties")
        return PenaltyTrial.Run(ContentPack.LoadSet(args[1]), args[2]);
    if (args.Length == 3 && args[0] == "--variety")
        return VarietyTrial.Run(ContentPack.LoadSet(args[1]), args[2]);
    if (args.Length == 3 && args[0] == "--defence")
        return DefenceTrial.Run(ContentPack.LoadSet(args[1]), args[2]);
    if (args.Length == 3 && args[0] == "--zones")
        return ZoneTrial.Run(ContentPack.LoadSet(args[1]), args[2]);
    if (args.Length == 3 && args[0] == "--recovery")
        return RecoveryTrial.Run(ContentPack.LoadSet(args[1]), args[2]);
    if (args.Length == 3 && args[0] == "--teamwork")
        return TeamworkTrial.Run(ContentPack.LoadSet(args[1]), args[2]);
    if (args.Length == 3 && args[0] == "--combinations")
        return CombinationTrial.Run(ContentPack.LoadSet(args[1]), args[2]);
    if (args.Length == 3 && args[0] == "--skills")
        return SkillTrial.Run(ContentPack.LoadSet(args[1]), args[2]);
    if (args.Length == 3 && args[0] == "--hard")
        return HardTrial.Run(ContentPack.LoadSet(args[1]), args[2]);
    if (args.Length == 3)
    {
        Comparison.Run(ContentPack.LoadSet(args[1]), args[2]);
        return 0;
    }
    if (args.Length == 4)
    {
        ChallengeReview.Run(ContentPack.LoadSet(args[1]), args[2], args[3]);
        return 0;
    }
    var content = ContentPack.LoadSet(args[0]);
    string dir = Path.GetFullPath(args[1]);
    if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
        throw new IOException("Please use a new report directory.");
    Directory.CreateDirectory(dir);
    var training = new Training(content.Rom);
    var watch = Stopwatch.StartNew();
    var samples = training.Train();
    Console.WriteLine($"Training: {samples.Length} matches in {watch.Elapsed.TotalSeconds:F2}s");
    CoachPlan[] candidates = samples.Where(s => s.Round == Training.Rounds - 1).SelectMany(s => s.Reviews.Select(r => r.Next)).ToArray();
    Opponent[] rivals = [new("previous", CoachPlan.Previous),
        new("normal", null), new("hard", null, BotSpeed.Hard)];
    Result[] SelectGames(CoachPlan[] plans, int seed) => [
        ..training.Evaluate(plans, rivals, 40, false, seedBase: seed),
        ..training.Evaluate(plans, [new("rain", CoachPlan.Previous)], 16, false, weather: Conditions.Rain, seedBase: seed),
        ..training.Evaluate(plans, [new("sand", CoachPlan.Previous)], 16, false, weather: Conditions.Sand, seedBase: seed)];
    Result[] validation = SelectGames(candidates, 31000);
    int best = Training.Select(validation, defence: true);
    foreach (var group in validation.GroupBy(g => g.Candidate))
        Console.WriteLine($"{group.Key} {JsonSerializer.Serialize(candidates[group.Key])} " +
            string.Join(" ", group.GroupBy(g => g.Opponent).Select(g => $"{g.Key} {g.Sum(x => Math.Sign(x.Diff)):+0;-0;0}")));
    Console.WriteLine($"Selected {best} after {validation.Length} paired validation games");
    var attacks = Training.Finishes(candidates[best]);
    // Normal is nearly saturated. For finishing use a second independent Hard schedule.
    Result[] finishing = [
        ..training.Evaluate(attacks, [rivals[0], rivals[2]], 40, false, seedBase: 42000),
        ..training.Evaluate(attacks, [new("fresh", null, BotSpeed.Hard)], 40, false, seedBase: 43500),
        ..training.Evaluate(attacks, [new("rain", CoachPlan.Previous)], 16, false, weather: Conditions.Rain, seedBase: 42000),
        ..training.Evaluate(attacks, [new("sand", CoachPlan.Previous)], 16, false, weather: Conditions.Sand, seedBase: 42000)];
    var selected = attacks[Training.Select(finishing, defence: false)];
    foreach (var group in finishing.GroupBy(g => g.Candidate))
        Console.WriteLine($"{group.Key} window {attacks[group.Key].Window} delay {attacks[group.Key].ShotDelay} " +
            string.Join(" ", group.GroupBy(g => g.Opponent).Select(g => $"{g.Key} {g.Sum(x => Math.Sign(x.Diff)):+0;-0;0}")));
    Console.WriteLine($"Selected {JsonSerializer.Serialize(selected)}");
    Result[] Fresh(CoachPlan plan) => training.Evaluate([plan], [new("fresh", null, BotSpeed.Hard)], 60, true, seedBase: 53000);
    Result[] test = [
        ..training.Evaluate([selected], rivals, 60, true, checkpoints: true, compareKeeper: true),
        ..training.Evaluate([selected], [new("rain", CoachPlan.Previous)], 30, true, true, Conditions.Rain),
        ..training.Evaluate([selected], [new("sand", CoachPlan.Previous)], 30, true, true, Conditions.Sand),
        ..training.Mirror(selected), ..Fresh(selected)];
    var totals = test.GroupBy(g => g.Opponent).Select(Summary.From).ToArray();
    foreach (var result in totals) Console.WriteLine(result);
    Result[] before = [..training.Evaluate([CoachPlan.Previous], rivals[1..], 60, true, compareKeeper: true),
        ..Fresh(CoachPlan.Previous)];
    foreach (var result in before.GroupBy(g => g.Opponent).Select(Summary.From)) Console.WriteLine($"Before: {result}");
    watch.Stop();
    foreach (string item in training.Incomplete) Console.WriteLine(item);
    int count = samples.Length + validation.Length + finishing.Length + test.Length + before.Length;
    Console.WriteLine($"Total: {count} in {watch.Elapsed.TotalSeconds:F2}s, {count * 60 / watch.Elapsed.TotalSeconds:F0} matches/min");
    new Report(dir, content, training).Write(samples, candidates, validation, best, finishing, attacks, selected,
        test, before, count, watch.Elapsed.TotalSeconds);
    return 0;
}
