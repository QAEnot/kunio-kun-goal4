using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Presentation;
using Kunio.Game.Presentation.Modern;

// Inputs stay in the developer's ignored artifacts directory. The private E46 tapes use
// MatchConfig v8. Their final hash is a historical control, not a new physics expectation.
if (args.Length != 2 && !(args.Length == 3 && args[2] == "--matrix") &&
    !(args.Length == 4 && args[2] == "--checkpoint"))
    throw new ArgumentException("SurfaceParity <classic-pack> <artifacts> [--matrix | --checkpoint <new.json>]");
bool matrix = args.Length == 3;
var content = ContentPack.LoadSet(args[0]);
string root = args[1];
var rom = content.Rom;
Console.WriteLine($"Simulation {SimulationVersion.Current}");
if (args.Length == 4)
{
    // Re-record only a complete match on this simulation, using the original input
    // prefix. Preserve the historical file and never extend an incomplete recording.
    var source = JsonSerializer.Deserialize<Tape>(File.ReadAllText(Path.Combine(root, "Coach18-review/match-17.json")))!;
    var result = Run(source.Seed, MatchConfig.Read(source.Config), source, null);
    if (result.Scored < 0) throw new InvalidDataException("Recording ended before the match");
    var current = source with { Pads = source.Pads[..(12 * result.Steps)], FinalHash = result.Hash.ToString("X16") };
    using var output = new FileStream(args[3], FileMode.CreateNew);
    JsonSerializer.Serialize(output, current);
    return;
}
var trials = File.ReadLines(Path.Combine(root, "Coach18-review/games.jsonl"))
    .Select(line => JsonSerializer.Deserialize<Trial>(line)!)
    .Where(t => t.Opponent is "rain" or "hard" or "sand").ToArray();
var examples = new[] { (31530, 0), (31709, 1), (31000, 0) };
if (matrix)
{
    var originals = new[] { "events.txt", "dry.txt" }
        .SelectMany(file => File.ReadLines(Path.Combine(root, "Coach18-conditions", file)))
        .Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Split(','))
        .ToDictionary(parts => string.Join(",", parts.Take(4)));
    if (originals.Count != 1440 || trials.Length != originals.Count ||
        trials.Select(t => t.Key).Distinct().Count() != trials.Length ||
        trials.Any(t => !originals.ContainsKey(t.Key)))
        throw new InvalidDataException("Expected the 1440 distinct E46.v cases");
    int total = 0, failed = 0, historicalChanges = 0;
    foreach (var group in trials.GroupBy(t => t.Opponent).OrderBy(g => g.Key))
    {
        int errors = 0, changes = 0;
        long steps = 0;
        Parallel.ForEach(group, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(10, Environment.ProcessorCount) }, t =>
        {
            try
            {
                var result = Play(t);
                var old = originals[t.Key];
                Interlocked.Add(ref steps, result.Steps);
                if (result.Steps != int.Parse(old[9]) || result.Scored != int.Parse(old[6]) ||
                    result.Conceded != int.Parse(old[7]))
                    Interlocked.Increment(ref changes);
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref errors);
                Console.Error.WriteLine($"{t.Key}: {ex.Message}");
            }
            int done = Interlocked.Increment(ref total);
            if (done % 120 == 0) Console.WriteLine($"Checked {done}/{trials.Length}");
        });
        Console.WriteLine($"{group.Key} starts={group.Count()} steps={steps} differences={errors} vsPriorClient={changes}");
        failed += errors;
        historicalChanges += changes;
    }
    if (failed + historicalChanges != 0) throw new InvalidDataException("Review the reported differences");
    return;
}
foreach (var surface in new[] { FieldSurface.Ground, FieldSurface.Grass, FieldSurface.Sand })
    foreach (int fps in new[] { 20, 30, 60 })
        SurfaceRollback.Check(rom, surface, fps);
for (int repeat = 0; repeat < 2; repeat++)
{
    foreach (var (file, seed, length) in new[]
    {
        ("Coach18-review/match-17.json", 31700, 7746),
        ("Coach13-field/match-10.json", 32400, 7474)
    })
    {
        var tape = JsonSerializer.Deserialize<Tape>(File.ReadAllText(Path.Combine(root, file)))!;
        if (tape.Seed != seed || tape.Pads.Length != length * 12)
            throw new InvalidDataException($"Unexpected input recording for {seed}");
        var result = Run(tape.Seed, MatchConfig.Read(tape.Config), tape, null);
        if ((seed == 31700 && result.Scored < 0) || (seed == 32400 && result.Steps != length))
            throw new InvalidDataException($"Incomplete historical check for {seed} at step {result.Steps}");
    }
    foreach ((int seed, int side) in examples)
        Play(trials.Single(t => t.Seed == seed && t.Side == side && t.Candidate == 0));
}

Result Play(Trial t)
{
    int side = t.Side;
    int team = t.Teams[side];
    var record = TeamRecord.FromClassic(rom, Teams.EngineTeam(team));
    var lineup = CoachLineup.Pick(record, team, side, 0, true);
    bool wet = t.Opponent == "rain", sand = t.Opponent == "sand";
    var config = new MatchConfig(side == 0 ? 6 : 0, side == 1 ? 6 : 0,
        team0: t.Teams[0], team1: t.Teams[1], botSpeed: BotSpeed.Hard,
        lineup0: side == 0 ? lineup : null, lineup1: side == 1 ? lineup : null,
        halfSeconds: 120, overtime: false, penalties: false, goalReplays: false,
        surface: wet ? FieldSurface.Grass : sand ? FieldSurface.Sand : FieldSurface.Ground,
        humidity: wet ? 100 : 0, rain: wet ? 4 : 0, wind: sand ? 4 : 0);
    return Run(t.Seed, config, null, t);
}

Result Run(ushort seed, MatchConfig config, Tape? tape, Trial? trial)
{
    int side = config.Humans(0) == 0 ? 1 : 0, cpu = 1 - side;
    var start = MatchStarter.Start(config, rom, seed);
    var core = start.Match(rom, new MatchRules(config, true));
    core.ViewRule = config.ViewRule;
    var view = new ClassicPresentation(content.PresentationChr)
    {
        Quiet = true, Field = new FieldLayer(), Sprites = new SpriteLayer(), ConsoleFieldLines = false
    };
    view.State.SpriteLimit = false;
    var state = view.StepState;
    state.ViewRule = config.ViewRule;
    state.Rules = new MatchRules(config, true);
    state.Teams = start.Teams;
    state.Humans = start.Humans();
    var ram = start.Ram.ToArray();
    view.InterruptsFromState(ram);
    var apu = new ClassicApu();
    var coach = new CoachTeam(side, start.Teams[side], config.Team(side), config.Lineup(side),
        trial?.Candidate == 0 ? CoachPlan.Control : CoachPlan.Trained);
    var penalty = new PrimePenalties(config.ViewRule);
    TeamLineup Cpu() => new((Formation)(ram[0x530 + cpu] & 3),
        Enumerable.Range(0, 6).Select(p => (byte)(ram[0x532 + cpu + 2 * p] % 6)).ToArray(), new byte[6], 0);
    coach.Scout(start.Teams[cpu], config.Team(cpu), Cpu());
    var pads = new byte[12];
    int step = 0, firstQueue = 0;
    while (!core.Over && !MatchRules.IsOver(ram))
    {
        if (core.HalfBreak != MatchRules.Held(state)) throw new InvalidDataException("Break mismatch");
        if (core.HalfBreak)
        {
            var next = tape == null ? coach.Break(ram) : MatchConfig.Read(tape.Second).Lineup(side);
            void Resume(Span<byte> data) => MatchRules.WriteLineup(data, side, next, Teams.FirstCharacter(config.Team(side)));
            Resume(ram);
            state.Rules.EndBreak(ram, rom, state);
            coach.UpdateOpposition(Cpu());
            core.EndBreak(Resume);
        }
        if (tape == null)
        {
            coach.Play(ram, state.Humans!, pads);
            penalty.Play(ram, state.Humans!, state.Humans!, pads, false);
        }
        else if (step * 12 == tape.Pads.Length)
        {
            // The old 32400 tape ends during play. Do not invent further inputs.
            Console.WriteLine($"{seed} side={side} agreed through all {step} recorded inputs, no end on either path");
            return new Result(step, -1, -1);
        }
        else tape.Pads.AsSpan(step * 12, 12).CopyTo(pads);
        if (++step > 34000) throw new InvalidDataException("No result");
        bool restore = (seed, step) is (31700, 7054) or (32400, 6092) or (31530, 3194) or (31709, 3951);
        var before = !matrix || restore ? core.SaveState() : null;
        if (!matrix && seed == 31700 && step is 22 or 23 or 24 or 7054)
            Console.WriteLine($"step {step} pre core {DecisionTrace.Queue(core.Ram)} view {DecisionTrace.Queue(ram)}");
        byte previous = ram[0x5EC];
        core.Step(pads);
        view.Step(ram, rom, pads, null, apu);
        if (!matrix && seed == 31700 && step is 22 or 23 or 24 or 7054)
            Console.WriteLine($"step {step} post core {DecisionTrace.Queue(core.Ram)} view {DecisionTrace.Queue(ram)}");
        if (firstQueue == 0 && core.Ram[0x5F0] != ram[0x5F0]) firstQueue = step;
        bool equal = Equal(core.Ram, ram);
        if (equal && !restore) continue;
        if (before == null) throw new InvalidDataException($"First gameplay difference at {step}, first queue difference at {firstQueue}");
        var check = new ClassicMatch(rom, before)
        {
            Teams = start.Teams, Rules = new MatchRules(config, true), ViewRule = config.ViewRule
        };
        check.Step(pads);
        if (check.Hash() != core.Hash()) throw new InvalidDataException("Restore mismatch");
        if (equal) continue;
        DecisionTrace.Compare(before, previous, seed, step);
        string changes = string.Join(" ", Enumerable.Range(0x314, 0x200)
            .Where(i => core.Ram[i] != ram[i]).Take(8).Select(i => $"{i:X3}={core.Ram[i]:X2}/{ram[i]:X2}"));
        Console.WriteLine($"{seed} side={side} queue={firstQueue} first={step} pre 5EC={before[0x5EC]:X2}/{previous:X2} {changes} restore=ok");
        throw new InvalidDataException($"Diverged on seed {seed} step {step}");
    }
    if (!core.Over || !MatchRules.IsOver(ram)) throw new InvalidDataException("Duration mismatch");
    if (!matrix) Console.WriteLine($"{seed} side={side} agreed={step} score={ram[0x52E]:X2}-{ram[0x52F]:X2} queue={firstQueue}");
    int Goals(int s) => 10 * (ram[0x52E+s] >> 4) + (ram[0x52E+s] & 15);
    return new Result(step, Goals(side), Goals(cpu), core.Hash());
}

static bool Equal(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b) =>
    a.Slice(0x314, 0x200).SequenceEqual(b.Slice(0x314, 0x200)) &&
    a.Slice(0x52E, 2).SequenceEqual(b.Slice(0x52E, 2)) &&
    a.Slice(0x5BE, 8).SequenceEqual(b.Slice(0x5BE, 8));

record Trial(int Candidate, string Opponent, int Side, int[] Teams, ushort Seed)
{
    public string Key => $"{Opponent},{Candidate},{Seed},{Side}";
}
record Result(int Steps, int Scored, int Conceded, ulong Hash = 0);
record Tape(byte[] Config, ushort Seed, byte[] Second, byte[] Pads, string FinalHash);
