using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal record Review(string Keep, string Improve, CoachPlan Next)
{
    // Each learner adjusts the jump lead and first touch independently after a match.
    public static CoachPlan Start(int trial) => WithAir(8 + 2 * (trial % 4), trial / 4 * 5 - 10, trial % 2 == 1);

    private static CoachPlan WithAir(int lead, int offset, bool pass)
    {
        var p = CoachPlan.Previous;
        return new CoachPlan(p.Range, p.Pressure, p.Support, p.Horizon, p.KeeperLead, p.Release, p.Depth, p.Jump,
            p.Tackle, p.KeeperJump, p.Tactics, p.Finishing, p.Keeping, p.Distribution, lead, offset, pass);
    }

    public static Review Learn(CoachPlan p, TeamLog us, TeamLog them, int trial,
        IReadOnlyList<ShotAudit.Attempt> shots, IReadOnlyList<ShotAudit.Attempt> against)
    {
        int lead = p.AirLead;
        bool pass = p.AirPass;
        var changes = new List<string>();
        int follow = against.Count(a => a.FollowUp);
        int goals = against.Count(a => a.FollowUp && a.Outcome == "goal");
        int recovered = against.Count(a => a.AerialRecovery);
        int taken = against.Count(a => a.NextPlayer >= 0 && (a.NextPlayer & 1) == a.Side && a.NextHeight > 0);
        if (taken > 0 || goals > 0)
        {
            lead = Math.Min(14, lead + (trial % 2 + 1));
            changes.Add("Прыгать раньше, пока соперник ещё не коснулся мяча");
        }
        else if (recovered == 0 && against.Count(a => a.Outcome == "parry") >= 2)
        {
            lead = Math.Max(7, lead - 1);
            changes.Add("Задержать прыжок до снижения мяча");
        }
        if (recovered > 0 && goals > 0)
        {
            pass = !pass;
            changes.Add(pass ? "Искать партнёра для паса в касание" : "Сначала принять мяч в воздухе");
        }
        var keep = new List<string>();
        if (recovered > 0) keep.Add($"Первые касания в воздухе после отбивания — {recovered}");
        int catches = against.Count(a => a.Outcome == "catch");
        if (catches != 0) keep.Add($"Вратарь поймал мяч {catches} раз");
        if (against.Any(a => a.Outcome == "parry") && follow == 0) keep.Add("Не дали добить после отбивания");
        if (shots.Any(s => s.HighGoal)) keep.Add($"Голы в верхнюю половину ворот — {shots.Count(s => s.HighGoal)}");
        if (shots.Any(s => s.FollowUp)) keep.Add($"Удары после отбивания — {shots.Count(s => s.FollowUp)}");
        if (us.Goals > 0) keep.Add($"Забито мячей — {us.Goals}");
        if (us.Completed > 0) keep.Add($"Передачи до партнёра — {us.Completed} из {us.Passes}");
        if (us.Saves > 0) keep.Add($"Вратарь остановил {us.Saves} уд.");
        if (them.Goals == 0) keep.Add("Сохранили ворота сухими");
        if (keep.Count == 0) keep.Add($"Контроль мяча — {us.Holds} шагов");
        if (changes.Count == 0) changes.Add("Продолжить проверку этой схемы");
        if (follow > 0) changes.Insert(0, $"Допустили повторных ударов — {follow}, голов с них — {goals}");
        return new Review(string.Join(". ", keep), string.Join(". ", changes), WithAir(lead, p.AirOffset, pass));
    }
}

internal record Sample(int Lane, int Round, Fixture Game, CoachPlan[] Plans, Review[] Reviews);
internal record Opponent(string Id, CoachPlan? Fixed, BotSpeed Speed = BotSpeed.Normal);
internal record Result(int Candidate, string Opponent, int Side, Fixture Game)
{
    public TeamLog Us => Game.Stats[Side];
    public TeamLog Them => Game.Stats[1 - Side];
    public int Diff => Us.Goals - Them.Goals;
}
internal record Summary(string Opponent, int Wins, int Draws, int Losses, int Scored, int Conceded, int Shots, int Passes, int Completed, int Saves)
{
    public static Summary From(IEnumerable<Result> games)
    {
        Result[] g = games.ToArray();
        return new Summary(g[0].Opponent, g.Count(m => m.Diff > 0), g.Count(m => m.Diff == 0), g.Count(m => m.Diff < 0),
            g.Sum(m => m.Us.Goals), g.Sum(m => m.Them.Goals), g.Sum(m => m.Us.Shots), g.Sum(m => m.Us.Passes),
            g.Sum(m => m.Us.Completed), g.Sum(m => m.Us.Saves));
    }
}

internal sealed class Training
{
    private readonly ClassicPrgRom _rom;
    private readonly ParallelOptions _parallel = new() { MaxDegreeOfParallelism = 6 };
    private readonly (int A, int B)[] _practice, _test;
    public const int Lanes = 6, Rounds = 20;
    public int[] Strengths { get; }
    public List<string> Incomplete { get; } = [];
    public bool TrackRecovery { get; init; }
    public bool TrackVariety { get; init; }
    public bool TrackZones { get; init; }
    public bool TrackTeamwork { get; init; }
    public bool TrackControl { get; init; }

    public Training(ClassicPrgRom rom)
    {
        _rom = rom;
        Strengths = Enumerable.Range(0, MatchConfig.TeamCount)
            .Select(t => CoachLineup.Strength(TeamRecord.FromClassic(rom, Teams.EngineTeam(t)), t)).ToArray();
        // Keep the closest neighbours for practice. Reserve other similarly rated
        // pairings for evaluation. Both policies play both rosters with the same seed.
        var ids = Enumerable.Range(0, Strengths.Length).OrderBy(i => Strengths[i]).ToArray();
        var pairs = (from i in ids from j in ids
                     where Array.IndexOf(ids, i) < Array.IndexOf(ids, j) && Strengths[j] * 100 <= Strengths[i] * 110
                     select (A: i, B: j)).ToArray();
        _practice = pairs.Where(pair => Array.IndexOf(ids, pair.B) - Array.IndexOf(ids, pair.A) == 1).ToArray();
        _test = pairs.Except(_practice).ToArray();
        if (_test.Length == 0 || _practice.Length == 0) throw new InvalidOperationException("Need distinct balanced pairings.");
    }

    public Sample[] Train()
    {
        var samples = new Sample[Lanes * Rounds];
        Parallel.For(0, Lanes, _parallel, lane =>
        {
            CoachPlan[] policy = [Review.Start(2 * lane), Review.Start(2 * lane + 1)];
            for (int r = 0; r < Rounds; r++)
            {
                var pair = _practice[(lane + r / 2) % _practice.Length];
                int s = r % 2;
                var game = new Fixture(_rom, pair.A, pair.B, (ushort)(1000 + lane * Rounds + r / 2), 120);
                CoachPlan[] plans = [policy[s], policy[s ^ 1]];
                game.Play(plans[0], plans[1], r is 0 or 4 or 10 or 17 or 19);
                var reviews = new Review[2];
                for (int side = 0; side < 2; side++)
                {
                    int learner = side ^ s;
                    reviews[side] = Review.Learn(plans[side], game.Stats[side], game.Stats[1 - side], 2 * lane + learner,
                        game.Audit.Shots[side], game.Audit.Shots[1 - side]);
                    policy[learner] = reviews[side].Next;
                }
                samples[lane * Rounds + r] = new Sample(lane, r, game, plans, reviews);
            }
        });
        return samples;
    }

    // Score frozen policies on paired games. No update, promotion or seed selection during the test.
    public Result[] Evaluate(CoachPlan[] plans, Opponent[] rivals, int pairs, bool test, bool checkpoints = false,
        Conditions weather = Conditions.Dry, int? seedBase = null, bool compareKeeper = false)
    {
        var pool = test ? _test : _practice;
        Result[] all = new Result[plans.Length * rivals.Length * pairs * 2];
        Parallel.For(0, all.Length / 2, _parallel, index =>
        {
            int n = index % pairs, r = index / pairs % rivals.Length;
            int candidate = index / pairs / rivals.Length;
            var pair = pool[n % pool.Length];
            CoachPlan policy = plans[candidate], opposing = rivals[r].Fixed ?? CoachPlan.Initial;
            // E28.e: a rare stock CPU team order lies outside the ported tables.
            // Never score a prefix. Retry BOTH legs with a reserved seed and record why.
            for (int attempt = 0; ; attempt++)
            {
                ushort seed = checked((ushort)((seedBase ?? (test ? 60000 : 33000)) + n + pairs * attempt));
                int side = 0;
                try
                {
                    for (; side < 2; side++)
                    {
                        var game = new Fixture(_rom, pair.A, pair.B, seed, 120, weather)
                        {
                            TrackControl = TrackControl,
                            Recovery = TrackRecovery ? new RecoveryAudit() : null,
                            Variety = TrackVariety ? new VarietyAudit() : null,
                            Zones = TrackZones ? new ZoneAudit() : null,
                            Teamwork = TrackTeamwork ? new TeamworkAudit() : null
                        };
                        // Predetermined pairs so the viewer covers different matchups.
                        int checkpoint = rivals[r].Id switch { "hard" => 2, "rain" => 3, "sand" => 5, _ => 0 };
                        bool capture = checkpoints && n == checkpoint && (rivals[r].Fixed != null || rivals[r].Speed == BotSpeed.Hard);
                        // Predetermined from E46.e. The left team conceded a follow-up here.
                        if (compareKeeper && rivals[r].Id == "hard" && n == 34 && side == 0) capture = true;
                        game.Play(side == 0 ? policy : opposing, side == 1 ? policy : opposing, capture,
                            cpu: rivals[r].Fixed == null ? side ^ 1 : -1, level: rivals[r].Speed);
                        all[2 * index + side] = new Result(candidate, rivals[r].Id, side, game);
                    }
                    break;
                }
                catch (NotSupportedException ex) when (rivals[r].Fixed == null && attempt < 3 &&
                    ex.Message == "Far call $00 (X=0) is not ported.")
                {
                    lock (Incomplete)
                        Incomplete.Add($"{pair.A}/{pair.B}, seed {seed}, candidate {candidate}, {rivals[r].Id}, leg {side + 1}: {ex.Message}");
                }
            }
        });
        return all;
    }

    // The balanced test pool does not include every national team. Check each
    // roster separately against itself, with the CPU still picking its lineup.
    public Result[] MirrorHard(CoachPlan selected)
    {
        var matches = new Result[2 * 10 * MatchConfig.TeamCount];
        Parallel.For(0, matches.Length, _parallel, index =>
        {
            int team = index / 2 % MatchConfig.TeamCount, side = index % 2;
            var game = new Fixture(_rom, team, team, (ushort)(9000 + index / 2), 120);
            game.Play(side == 0 ? selected : CoachPlan.Initial, side == 1 ? selected : CoachPlan.Initial,
                cpu: 1 - side, level: BotSpeed.Hard);
            matches[index] = new Result(0, "mirrorHard", side, game);
        });
        return matches;
    }

    // Five previously unused seeds for each national team. Both controllers play
    // the same roster from both ends. These games never select a candidate.
    public Result[] Mirror(CoachPlan selected)
    {
        var matches = new Result[2 * 5 * MatchConfig.TeamCount];
        Parallel.For(0, matches.Length, _parallel, index =>
        {
            int team = index / 2 % MatchConfig.TeamCount, side = index % 2;
            var game = new Fixture(_rom, team, team, (ushort)(63000 + index / 2), 120);
            game.Play(side == 0 ? selected : CoachPlan.Previous, side == 1 ? selected : CoachPlan.Previous,
                capture: index / 2 == Teams.Japan1);
            matches[index] = new Result(0, "mirror", side, game);
        });
        return matches;
    }

    // Keep match results primary. Reward the skill being trained across the whole
    // paired schedule, including losses. These are selection scores, never game rules.
    public static int Select(Result[] validation, bool defence) => validation.GroupBy(g => g.Candidate)
        .OrderByDescending(group => group.Sum(g => 3 * Math.Sign(g.Diff) + (defence
            ? g.Game.Audit.Shots[1 - g.Side].Sum(s => (s.AerialRecovery ? 1 : 0) - (s.FollowUp && s.Outcome == "goal" ? 2 : 0))
            : g.Game.Audit.Shots[g.Side].Count(s => s.Outcome == "goal"))))
        .ThenByDescending(group => group.Sum(g => g.Diff)).ThenBy(group => group.Key).First().Key;

    // Keep the winning defence fixed while comparing when to close the gap in the air.
    public static CoachPlan[] Finishes(CoachPlan p)
    {
        (ShotWindow window, int delay)[] choices = [
            (ShotWindow.Any, 0), (ShotWindow.Any, 5), (ShotWindow.Any, 9), (ShotWindow.KeeperDeep, 9),
            (ShotWindow.KeeperCentral, 7), (ShotWindow.KeeperCentral, 9), (ShotWindow.OutsideBox, 9),
            (ShotWindow.UnderPressure, 9), (ShotWindow.KeeperSet, 7), (ShotWindow.KeeperSet, 9)];
        return choices.Select(c => new CoachPlan(p.Range, p.Pressure, p.Support, p.Horizon, p.KeeperLead,
            p.Release, p.Depth, p.Jump, p.Tackle, p.KeeperJump, p.Tactics, p.Finishing, p.Keeping, p.Distribution,
            p.AirLead, p.AirOffset, p.AirPass, c.window, c.delay)).ToArray();
    }

    // Reproduce an already counted CPU fixture for the viewer. Selection is over.
    public Fixture CaptureHard(Result result, CoachPlan selected)
    {
        var source = result.Game;
        var game = new Fixture(_rom, source.Teams[0], source.Teams[1], source.Seed, source.Seconds);
        game.Play(result.Side == 0 ? selected : CoachPlan.Initial, result.Side == 1 ? selected : CoachPlan.Initial,
            capture: true, cpu: 1 - result.Side, level: BotSpeed.Hard);
        if (game.FinalHash != source.FinalHash || game.Steps != source.Steps)
            throw new InvalidOperationException("The selected example did not reproduce.");
        return game;
    }
}
