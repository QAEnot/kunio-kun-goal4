using System.Text.Json;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Simulation;

namespace Kunio.SelfPlay;

// The referee observes completed actions. None of its data goes back to a live controller.
internal sealed class PlayerLog
{
    public int Holds { get; set; }
    public int Passes { get; set; }
    public int Completed { get; set; }
    public int Received { get; set; }
    public int Intercepted { get; set; }
    public int Shots { get; set; }
    public int Supers { get; set; }
    public int Goals { get; set; }
    public int Blocks { get; set; }
    public int Saves { get; set; }
    public int Fouls { get; set; }
    public int Slides { get; set; }
    public int Elbows { get; set; }
    public int Drives { get; set; }
    public int Dives { get; set; }
    public int PassShots { get; set; }
    public int AirShots { get; set; }
    public int CloseShots { get; set; }
    public int Catches { get; set; }
    public int FollowUps { get; set; }
}

internal sealed class VisitLog
{
    public int Visits { get; set; }
    public int Finished { get; set; }
    public int Tight { get; set; }
    public int Converted { get; set; }
    public int Later { get; set; }
    public int Recovered { get; set; }
    public int LaterTight { get; set; }
    public int LaterConverted { get; set; }
    public int Switched { get; set; }
    public int ScoreAfterSwitch { get; set; }
}

internal sealed class TeamLog
{
    public PlayerLog[] Players { get; } = Enumerable.Range(0, 6).Select(_ => new PlayerLog()).ToArray();
    public int Goals { get; set; }
    public int AttackingSteps { get; set; }
    public int ForwardHigh { get; set; }
    public int OpenSteps { get; set; }
    public int LastManHome { get; set; }
    public int High { get; set; }
    public int Pressed { get; set; }
    public int Lost { get; set; }
    public int Kept { get; set; }
    public int Escaped { get; set; }
    public VisitLog Attacks { get; } = new();
    public VisitLog Trailing { get; } = new();
    public int Holds => Players.Sum(p => p.Holds);
    public int Shots => Players.Sum(p => p.Shots);
    public int Supers => Players.Sum(p => p.Supers);
    public int Passes => Players.Sum(p => p.Passes);
    public int Completed => Players.Sum(p => p.Completed);
    public int Saves => Players.Sum(p => p.Saves);
    public override string ToString() => $"goals {Goals}, shots {Shots}, passes {Completed}/{Passes}, saves {Saves}, territory {AttackingSteps}";
}

internal record Tape(byte[] Config, ushort Seed, byte[] Second, byte[] Pads, string FinalHash);

internal enum Conditions { Dry, Rain, Sand }

internal sealed class Fixture(ClassicPrgRom rom, int left, int right, ushort seed, int seconds, Conditions weather = Conditions.Dry)
{
    public VarietyAudit? Variety { get; init; }
    public bool TrackControl { get; init; }
    public int[] LossFrame { get; } = [-1, -1];
    public int[] KeptFrame { get; } = [-1, -1];
    public FinishAudit[] Attacks { get; } = [new(0), new(1)];
    public TeamLog[] Stats { get; } = [new(), new()];
    public ShotAudit Audit { get; } = new();
    public SkillAudit Skills { get; } = new();
    public TeamworkAudit? Teamwork { get; init; }
    public RecoveryAudit? Recovery { get; init; }
    public ZoneAudit? Zones { get; init; }
    public EscapeStudy? Drill { get; init; }
    public List<int[]> Frames { get; } = [];
    public List<(int Index, int Object, string Move)> Highlights { get; } = [];
    public bool[] Coached { get; } = new bool[2];
    public bool[] Roles { get; } = new bool[2];
    private readonly List<byte> _inputs = [];
    private readonly List<int> _frameSteps = [];

    public (int Step, int Frame) FirstDifference(Fixture alternate)
    {
        int n = Math.Min(_inputs.Count, alternate._inputs.Count);
        for (int i = 0; i < n; i++)
            if (_inputs[i] != alternate._inputs[i])
            {
                int step = i / 12;
                int frame = _frameSteps.FindIndex(s => s >= step);
                if (frame < 0 || frame != alternate._frameSteps.FindIndex(s => s >= step))
                    throw new InvalidOperationException("Checkpoint clocks differ before the first changed pad.");
                return (step, frame);
            }
        throw new InvalidOperationException("The tapes have no input difference.");
    }
    public TeamLineup[] First { get; } = new TeamLineup[2];
    public TeamLineup[] Second { get; } = new TeamLineup[2];
    public int[] Teams { get; } = [left, right];
    public ushort Seed => seed;
    public int Seconds => seconds;
    public Conditions Weather => weather;
    public int RainSteps { get; private set; }
    public int WindSteps { get; private set; }
    public ulong FinalHash { get; private set; }
    public long Steps { get; private set; }
    private MatchConfig? _config;
    private int _pass = -1, _shot = -1;
    private int _lastOwner = -1, _under = -1, _age;
    private bool _tested;

    // Referee only. Count one test per field possession. Follow loose
    // passes to the next owner, keeping shots and stoppages separate.
    private void ObservePressure(ReadOnlySpan<byte> ram, bool live, int owner, List<MatchFact> facts)
    {
        if (!live) { _lastOwner = _under = -1; return; }
        if (_under >= 0)
        {
            var log = Stats[_under & 1];
            if (facts.Exists(f => f.Action is MatchAction.Shot or MatchAction.PassShot))
                _under = -1;
            else if (owner >= 0 && owner != _under)
            {
                bool kept = (owner & 1) == (_under & 1);
                var frames = kept ? KeptFrame : LossFrame;
                if (frames[_under & 1] < 0) frames[_under & 1] = Frames.Count;
                if (kept) log.Kept++;
                else log.Lost++;
                _under = -1;
            }
            else if (++_age >= 30)
            {
                if (owner == _under) log.Escaped++;
                _under = -1;
            }
        }
        if (owner != _lastOwner) _tested = false;
        _lastOwner = owner;
        if (owner < 0 || owner >= 10) return;
        int side = owner & 1, x = X(ram, owner), y = ram[0x34D + owner] | ram[0x360 + owner] << 8;
        int depth = side == 0 ? x - 112 : 912 - x;
        if (depth > 400) Stats[side].High++;
        if (_tested || _under >= 0 || depth > 510 || ram[0x386 + owner] > 10) return;
        int closest = 999, next = 999;
        for (int o = 1 - side; o < 10; o += 2)
        {
            int dx = Math.Abs(x - X(ram, o));
            int dy = Math.Abs(y - (ram[0x34D + o] | ram[0x360 + o] << 8));
            int dist = Math.Max(dx, dy) + Math.Min(dx, dy) / 2;
            if (dist < closest) { next = closest; closest = dist; }
            else next = Math.Min(next, dist);
        }
        if (closest > 32 && (closest > 52 || next > 84)) return;
        _under = owner;
        _age = 0;
        _tested = true;
        Stats[side].Pressed++;
    }
    private readonly int[] _movement = new int[12];
    private int _reboundSide = -1, _reboundLife;
    private static int X(ReadOnlySpan<byte> ram, int o) => ram[0x314 + o] | ram[0x327 + o] << 8;
    private static int Goals(ReadOnlySpan<byte> ram, int side) => 10 * (ram[0x52E + side] >> 4) + (ram[0x52E + side] & 15);

    public void Play(CoachPlan a, CoachPlan b, bool capture = false, int cpu = -1, BotSpeed level = BotSpeed.Normal)
        => Run(a, b, capture, cpu, level, null);

    // A laboratory continuation always gets a separate, disposable fixture.
    // It cannot enter scoring, export a checkpoint or alter the original game.
    public SkillAudit.Goal? CompareCatch(CoachPlan a, CoachPlan b, int cpu, SkillAudit.Catch contact, bool restore)
    {
        var copy = new Fixture(rom, left, right, seed, seconds, weather);
        var study = new KeeperStudy(contact, restore);
        copy.Run(a, b, false, cpu, _config!.BotSpeed, study);
        if (!study.Matched) throw new InvalidOperationException("Failed to reproduce keeper contact.");
        return study.Next;
    }

    private void Run(CoachPlan a, CoachPlan b, bool capture, int cpu, BotSpeed level, KeeperStudy? study)
    {
        TeamRecord[] records = Teams.Select(t => TeamRecord.FromClassic(rom, Kunio.Game.Core.Flow.Teams.EngineTeam(t))).ToArray();
        CoachTeam[] coaches = new CoachTeam[2];
        for (int s = 0; s < 2; s++)
        {
            var plan = s == 0 ? a : b;
            Coached[s] = cpu != s && plan.AirLead > 0;
            Roles[s] = cpu != s && plan.Tactics != 0;
            First[s] = cpu == s ? TeamLineup.Default(s, 0) : CoachLineup.Pick(records[s], Teams[s], s, 0, Roles[s]);
            coaches[s] = new CoachTeam(s, records[s], Teams[s], First[s], plan);
        }
        var config = Config(First, cpu, level);
        _config = config;
        var start = MatchStarter.Start(config, rom, seed, records);
        var match = start.Match(rom, new MatchRules(config, holdsBreaks: true));
        if (cpu >= 0) First[cpu] = CpuLineup(match.Ram, cpu);
        for (int s = 0; s < 2; s++)
            coaches[s].Scout(records[1 - s], Teams[1 - s], First[1 - s]);
        match.ViewRule = config.ViewRule;
        match.Facts = [];
        // Keep earlier historical benchmark modes replayable. In the control
        // trial apply the same foul-kick overlay as PrimePads to coached pads.
        var penalties = TrackControl ? new PrimePenalties(config.ViewRule) : null;
        var pads = new byte[12];
        while (!match.Over)
        {
            if (match.Steps > 200 * seconds + 10000)
                throw new InvalidOperationException($"Stalled: {left} vs {right}, seed {seed}, screen {match.Ram[0x59]:X}, state {match.Ram[0x5C]:X}, taker {match.Ram[0x4D6]}, CPU {cpu} {level}, {JsonSerializer.Serialize(a)}, {JsonSerializer.Serialize(b)}, frame {string.Join(',',Frame(match.Ram))}");
            if (match.HalfBreak)
            {
                foreach (var attack in Attacks) attack.Reset();
                _pass = _shot = -1;
                for (int s = 0; s < 2; s++) Second[s] = cpu == s ? First[s] : coaches[s].Break(match.Ram);
                Resume(match, config, Second);
                if (cpu >= 0) Second[cpu] = CpuLineup(match.Ram, cpu);
                for (int s = 0; s < 2; s++) coaches[s].UpdateOpposition(Second[1 - s]);
            }
            for (int s = 0; s < 2; s++) if (s != cpu) coaches[s].Play(match.Ram, match.Humans!, pads);
            penalties?.Play(match.Ram, match.Humans!, match.Humans!, pads, false);
            Drill?.Input(match, this, pads, records);
            if (capture) _inputs.AddRange(pads);
            Skills.Before(match.Ram, coaches, Audit);
            match.Step(pads);
            // Count the actual effects in open play, not the forecast options. See
            // ClassicMatchClock.ChooseWeather ($0466) and ClassicWind.Update ($05FD).
            if (match.Ram[0x58] == 0 && match.Ram[0x59] == 2)
            {
                if ((match.Ram[0x466] & 0x7F) == 2) RainSteps++;
                if (match.Ram[0x5FD] != 0) WindSteps++;
            }
            bool frame = capture && match.Ram[0x58] == 0 && match.Ram[0x59] is 1 or 2 or 3 or 6 && X(match.Ram, 12) > 0;
            Record(match.Ram, match.Facts, frame);
            if (TrackControl)
                for (int s = 0; s < 2; s++)
                    Attacks[s].Observe(match.Ram, Owner(match.Ram), match.Facts, Stats[s],
                        s != cpu && coaches[s].ChangedFinish, Frames.Count, Goals(match.Ram, s) < Goals(match.Ram, 1-s));
            Audit.Record(match.Ram, match.Facts, frame ? Frames.Count : -1);
            Variety?.Observe(match.Ram, coaches, Audit.Step, match.Facts, frame ? Frames.Count : -1);
            Zones?.Observe(match.Ram, coaches, Audit, match.Facts, frame ? Frames.Count : -1, match.Humans!, pads);
            Skills.After(match.Ram, match.Facts, Audit, frame ? Frames.Count : -1, Highlights);
            Drill?.Observe(match.Ram, match.Facts);
            Recovery?.Observe(match.Ram, coaches, match.Facts, frame ? Frames.Count : -1);
            Teamwork?.Observe(match.Ram, coaches, Audit, match.Facts, frame ? Frames.Count : -1, Highlights);
            if (study != null && study.Complete(match, Skills, Audit.Step)) return;
            if (frame)
            {
                for (int side = 0; side < 2; side++)
                {
                    var shots = Audit.Shots[side];
                    if (shots.Count != 0 && shots[^1].AerialRecovery && shots[^1].NextFrame == Frames.Count)
                        Highlights.Add((Frames.Count, shots[^1].NextPlayer, "Подбор в воздухе"));
                }
            }
            if (frame)
            {
                _frameSteps.Add(Audit.Step);
                Frames.Add(Frame(match.Ram));
            }
        }
        if (study != null) return;
        Audit.Finish();
        for (int s = 0; s < 2; s++) Stats[s].Goals = Goals(match.Ram, s);
        Steps = match.Steps;
        FinalHash = match.Hash();
    }

    private MatchConfig Config(TeamLineup[] lineups, int cpu = -1, BotSpeed level = BotSpeed.Normal)
    {
        // The same initial settings go into both tape records. Core alone evolves the
        // weather from the match seed and updates wetness at the half-time transition.
        var (surface, humidity, rain, wind) = Weather switch
        {
            Conditions.Dry => (FieldSurface.Ground, 0, 0, 0),
            Conditions.Rain => (FieldSurface.Grass, 100, 4, 0),
            Conditions.Sand => (FieldSurface.Sand, 0, 0, 4),
            _ => throw new ArgumentOutOfRangeException(nameof(weather))
        };
        return new MatchConfig(cpu == 0 ? 0 : 6, cpu == 1 ? 0 : 6, botSpeed: level, team0: left, team1: right,
            surface: surface, humidity: humidity, rain: rain, wind: wind, allowSameTeam: left == right,
            lineup0: cpu == 0 ? null : lineups[0], lineup1: cpu == 1 ? null : lineups[1],
            halfSeconds: seconds, overtime: false, penalties: false, goalReplays: false);
    }

    // The built-in CPU chooses its own formation at the start of each half.
    private static TeamLineup CpuLineup(ReadOnlySpan<byte> ram, int side)
    {
        var characters = new byte[6];
        for (int p = 0; p < 6; p++) characters[p] = (byte)(ram[0x532 + side + p * 2] % 6);
        return new TeamLineup((Formation)(ram[0x530 + side] & 3), characters, new byte[6], 0);
    }

    private static void Resume(ClassicMatch match, MatchConfig config, TeamLineup[] lineup) =>
        match.EndBreak(ram =>
        {
            for (int s = 0; s < 2; s++)
                if (config.Humans(s) != 0) MatchRules.WriteLineup(ram, s, lineup[s], Kunio.Game.Core.Flow.Teams.FirstCharacter(config.Team(s)));
        });

    // Re-run the human inputs alone. No controllers, no fact collection, no loaded snapshots.
    public void SaveAndVerify(string path)
    {
        var original = _config ?? throw new InvalidOperationException("Run the match before recording.");
        int cpu = original.Humans(0) == 0 ? 0 : original.Humans(1) == 0 ? 1 : -1;
        var tape = new Tape(original.ToBytes(), Seed, Config(Second, cpu, original.BotSpeed).ToBytes(), _inputs.ToArray(), FinalHash.ToString("X16"));
        File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(tape));
        tape = JsonSerializer.Deserialize<Tape>(File.ReadAllBytes(path))!;
        var config = MatchConfig.Read(tape.Config);
        var second = MatchConfig.Read(tape.Second);
        var start = MatchStarter.Start(config, rom, tape.Seed);
        var replay = start.Match(rom, new MatchRules(config, holdsBreaks: true));
        replay.ViewRule = config.ViewRule;
        byte[] stream = tape.Pads;
        for (int i = 0; i < stream.Length; i += 12)
        {
            if (replay.HalfBreak) Resume(replay, config, [second.Lineup(0), second.Lineup(1)]);
            replay.Step(stream.AsSpan(i, 12));
        }
        if (!replay.Over || replay.Hash().ToString("X16") != tape.FinalHash || Frames[^1][2] != Stats[0].Goals || Frames[^1][3] != Stats[1].Goals)
            throw new InvalidOperationException("Checkpoint failed replay verification.");
    }

    private static int Owner(ReadOnlySpan<byte> ram) => (ram[0x492] & 64) != 0 && ram[0x4D6] < 12 ? ram[0x4D6] : -1;
    internal static int[] Frame(ReadOnlySpan<byte> ram)
    {
        int[] f = new int[5 + 13 * 3];
        f[0] = ram[0x5C1] * 60 + ram[0x5C0] * 10 + ram[0x5BF];
        f[1] = ram[0x559] + 1;
        f[2] = Goals(ram, 0);
        f[3] = Goals(ram, 1);
        f[4] = Owner(ram);
        for (int o = 0; o < 13; o++)
        {
            f[5 + 3 * o] = X(ram, o);
            f[6 + 3 * o] = ram[0x34D + o] | ram[0x360 + o] << 8;
            f[7 + 3 * o] = (short)(ram[0x386 + o] | ram[0x399 + o] << 8);
        }
        return f;
    }

    private PlayerLog Player(int obj, int half) => Stats[obj & 1].Players[(half == 0 ? First : Second)[obj & 1].Characters[obj / 2]];

    private void Record(ReadOnlySpan<byte> ram, List<MatchFact> facts, bool capture)
    {
        void Mark(int obj, string move)
        {
            if (capture && Roles[obj & 1]) Highlights.Add((Frames.Count, obj, move));
        }
        int half = ram[0x559], owner = Owner(ram);
        bool live = ram[0x59] == 2 && ram[0x58] == 0 && ram[0x5C] == 0;
        if (TrackControl) ObservePressure(ram, live, owner, facts);
        if (!live || --_reboundLife <= 0) _reboundSide = -1;
        if (live)
        {
            for (int s = 0; s < 2; s++)
            {
                Stats[s].OpenSteps++;
                if (s == 0 ? X(ram, 2) > 512 : X(ram, 3) < 512) Stats[s].ForwardHigh++;
                if (s == 0 ? X(ram, 8) < 512 : X(ram, 9) > 512) Stats[s].LastManHome++;
            }
        }
        for (int obj = 0; obj < 10; obj++)
        {
            int move = ram[0x459 + obj] & 127;
            int previous = _movement[obj];
            _movement[obj] = move;
            if (!live || move == previous) continue;
            switch (move)
            {
                case 0x22: Player(obj, half).Elbows++; Mark(obj, "Силовой приём"); break;
                case 0x23: Player(obj, half).Slides++; Mark(obj, "Подкат"); break;
                case 0x24 or 0x2F when owner == obj: Player(obj, half).Drives++; Mark(obj, "Уход с мячом"); break;
                case 0x31: Player(obj, half).Dives++; Mark(obj, "Нырок"); break;
            }
        }
        if (ram[0x59] == 2 && ram[0x58] == 0 && ram[0x5C] == 0 && owner >= 0)
        {
            Player(owner, half).Holds++;
            int x = X(ram, owner);
            if ((owner % 2 == 0 ? x : 1024 - x) >= 672) Stats[owner & 1].AttackingSteps++;
        }
        foreach (var fact in facts)
        {
            int o = fact.Player;
            if ((uint)o >= 12) continue;
            var actor = Player(o, half);
            switch (fact.Action)
            {
                case MatchAction.Pass:
                    actor.Passes++;
                    if (Zones != null) Zones.Distribution[o].Attempts++;
                    _pass = o;
                    _shot = -1;
                    break;
                case MatchAction.Shot:
                case MatchAction.PassShot:
                    actor.Shots++;
                    if (fact.Action == MatchAction.PassShot) { actor.PassShots++; Mark(o, "Пас-удар"); }
                    if (ram[0x386 + o] > 0) actor.AirShots++;
                    if ((o % 2 == 0 ? 912 - X(ram, o) : X(ram, o) - 112) <= 180) actor.CloseShots++;
                    if (_reboundSide == (o & 1)) { actor.FollowUps++; Mark(o, "Повторный удар"); }
                    _reboundSide = -1;
                    if (fact.Action == MatchAction.Shot && fact.Detail != 0) { actor.Supers++; Mark(o, "Супер"); }
                    else if (ram[0x386 + o] > 0 && Math.Abs(X(ram, o) - ((o & 1) == 0 ? 912 : 112)) <= 180)
                        Mark(o, "Удар в прыжке вблизи ворот");
                    _shot = o;
                    _pass = -1;
                    break;
                case MatchAction.Contact:
                    if (_pass >= 0 && o != _pass)
                    {
                        if (Zones != null)
                        {
                            if ((_pass & 1) == (o & 1)) Zones.Distribution[_pass].Completed++;
                            else Zones.Distribution[_pass].Cut++;
                        }
                        if ((_pass & 1) == (o & 1)) { Player(_pass, half).Completed++; actor.Received++; }
                        else actor.Intercepted++;
                    }
                    if (_shot >= 0 && (_shot & 1) != (o & 1))
                    {
                        actor.Blocks++;
                        if (o >= 10 && fact.Detail is 0x0F or 0x10 or 0x17)
                        {
                            actor.Saves++;
                            Mark(o, fact.Detail == 0x0F ? "Ловля" : "Отбивание");
                            if (fact.Detail == 0x0F) actor.Catches++;
                            else { _reboundSide = _shot & 1; _reboundLife = 41; }
                        }
                    }
                    _pass = _shot = -1;
                    break;
                case MatchAction.Goal:
                    int scorer = _shot >= 0 ? _shot : o;
                    if ((scorer & 1) == fact.Detail) Player(scorer, half).Goals++;
                    _pass = _shot = -1;
                    break;
                default:
                    if (fact.Action is MatchAction.FreeKickFoul or MatchAction.PenaltyFoul) actor.Fouls++;
                    _pass = _shot = -1;
                    break;
            }
        }
    }
}
