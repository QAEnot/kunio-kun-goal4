using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Content.Statistics;

/// <summary>One instance per authoritative match. No predictions, wall clock or network identifiers.</summary>
public sealed class MatchReferee : IMatchObserver, IMatchResultSource, IMatchPlayerTotals
{
    private readonly TeamSheet? _bench;

    public (int Goals, int Shots, int Assists) Totals(int human)
    {
        var rows = _rows.Values.Where(x => x.Who.Human == human);
        return (rows.Sum(x => x.Stats.Goals), rows.Sum(x => x.Stats.Shots), rows.Sum(x => x.Stats.Assists));
    }

    private sealed record Entry(Participant Who, Counters Stats);
    private sealed record Attempt(Entry Kicker, string Kind, Entry? Passer);

    private readonly string _id = Guid.NewGuid().ToString("N");
    private readonly string _series;
    private readonly int _game;
    private readonly MatchConfig _config;
    private readonly string[] _names;
    private readonly TeamSheet[] _sheets = new TeamSheet[2];
    private readonly SideReport[] _sides = new SideReport[2];
    private readonly Dictionary<(int Object, int Human, int Character, string Role), Entry> _rows = new();
    private readonly Entry[] _at = new Entry[12];
    private readonly List<JournalEntry> _events = new();
    private readonly Timeline _timeline = new();
    private MatchReview? _final;
    public string MatchId => _id;
    private readonly string _directory;
    public byte[] ExportResult()
    {
        if (_final == null) return Array.Empty<byte>();
        var review = _final;
        // A late joiner may not have received the earlier results.
        if (_bench == null && _config.Mode == MatchMode.Minibattle && _game >= _config.WinTarget)
        {
            var games = ReviewEntry.Archive(System.IO.Path.Combine(_directory, _series), _series)
                .Select(e => e.Report).ToArray();
            if (games.Length == _game && new ReviewTotals(games).Wins.Any(w => w >= _config.WinTarget))
                review = review with { Leaders = new MinibattleLeaders(games) };
        }
        return review.Encode();
    }
    private readonly MatchArchive _archive;
    private Entry? _owner, _passer, _receiver;
    private Entry? _penaltyKicker;
    private bool _lastShotSaved;
    private Attempt? _shot;
    private int _step = -1, _half, _seconds;
    private bool _shootout, _ended, _paused;

    public MatchReferee(string directory, TeamRegistry registry, Strings text, MatchConfig config, int[] mods, string[] names,
        Guid series, int game, bool career = false)
    {
        if (career) _bench = TeamSheet.Of(registry.Entries[Teams.Japan2], text);
        _directory = directory;
        _series = series.ToString("N");
        _game = game;
        _config = config;
        _names = names;
        for (int side = 0; side < 2; side++)
        {
            int team = side ^ config.HostTeam;
            var sheet = TeamSheet.Of(registry.Entries[mods[team] >= 0 ? mods[team] : config.Team(team)], text);
            _sheets[side] = sheet;
            _sides[side] = new SideReport(side, team, sheet.Entry.StableId, sheet.Name, (int)config.Lineup(team).Formation, 0, new());
        }
        _archive = new MatchArchive(directory, _series, _id);
    }

    public void Record(ReadOnlySpan<byte> ram, HumanControl? humans, IReadOnlyList<MatchFact> facts)
    {
        if (_ended) return;
        _step++;
        var state = new ClassicMatchState(ram);
        var scoreboard = state.Scoreboard;
        int half = scoreboard.Half;
        bool shootout = _config.Mode == MatchMode.PenaltyTournament || state.Shootout;
        bool newPeriod = _half != half || _shootout != shootout;
        if (newPeriod)
        {
            _half = half;
            _shootout = shootout;
            ResetPlay();
            _owner = null;
        }
        _seconds = scoreboard.Regulation.Seconds;
        if (_step == 0) Log("start");
        if (newPeriod && (shootout || state.Subscreen != 9)) Log(shootout ? "penaltyMode" : "half");
        Lineup(state, humans);

        for (int i = 0; i < facts.Count; i++)
        {
            var fact = facts[i];
            if ((uint)fact.Player >= _at.Length) continue;
            // A contact can precede a goal in this very ball step. It did not prevent that goal.
            if (fact.Action == MatchAction.Contact && i + 1 < facts.Count && facts[i + 1].Action == MatchAction.Goal) continue;
            Process(fact, _at[fact.Player]);
        }

        bool paused = state.PauseFlag;
        if (paused != _paused) Log(paused ? "pause" : "resume");
        _paused = paused;
        if (_penaltyKicker != null && (!shootout || (state.Flags & 0x40) != 0)) PenaltyMiss();
        bool live = state.OnField && state.Flags == 0;
        if (!paused)
        {
            var field = state.Fields;
            int movement = state.Movement(ClassicFieldState.BallIndex) & 0x7F;
            if (live && _shot != null && movement is 1 or 7 && (field.Ball.VelocityX | field.Ball.VelocityY) == 0)
                Miss();
            int carrier = field.Carrier;
            Entry? owner = live && !_shootout && movement != 0x10 && carrier >= 0 ? _at[carrier] : null;
            if (owner != _owner)
            {
                Log("possession", owner, _owner);
                _owner = owner;
            }
            if (owner != null)
            {
                Receive(owner);
                int frames = Math.Max(1, (int)state.FramesPerStep);
                owner.Stats.PossessionFrames += frames;
                _sides[owner.Who.Side].Stats.PossessionFrames += frames;
            }
            if (!live && state.Subscreen != 1 && state.Subscreen != 6) ResetPlay();
        }

        // Publish immediately on events and periodically while the clock or possession advances.
        if (_events.Count > 0 || _step % 10 == 0) Publish("live");
    }

    private void Lineup(ClassicMatchState state, HumanControl? humans)
    {
        for (int side = 0; side < 2; side++)
        {
            int score = state.Scoreboard.Goals(side);
            var team = _sides[side];
            int formation = (int)state.Team(side).Formation & 3; // 03:B12D. High bits change with the AI's orders.
            if (team.Score != score || team.Formation != formation)
                _sides[side] = team with { Score = score, Formation = formation };
        }
        for (int obj = 0; obj < 12; obj++)
        {
            int side = obj & 1, position = obj >> 1;
            int character = state.RosterIndex(obj) % (side == 0 && _bench != null ? 12 : TeamLineup.Positions);
            int human = humans?.HumanOf(obj) ?? ClassicHuman(state, obj);
            if (_shootout && humans != null && side != (state.ShootoutCounter & 1))
            {
                int keeper = Penalties.KeeperHuman(humans, side);
                if (position == TeamLineup.Goalkeeper) human = keeper;
                else if (human == keeper) human = 0;
            }
            // Same slots as TacticsScreen.Roles (01:BD00). Only slots 2 and 3 change line.
            string role = position switch
            {
                0 => "MF", 1 => "FW", 2 => _sides[side].Formation == (int)Formation.F221 ? "MF" : "FW",
                3 => _sides[side].Formation == (int)Formation.F122 ? "MF" : "DF", 4 => "DF", _ => "GK"
            };
            if (!_rows.TryGetValue((obj, human, character, role), out var entry))
            {
                var ch = character >= 6 ? _bench!.Characters[character - 6] : _sheets[side].Characters[character];
                int? number = _bench == null ? TeamLineup.PositionNumber(_sides[side].Team, position) : null;
                string name = ch.NumericFallback && number.HasValue ? $"#{number}" : ch.Name;
                var who = new Participant(_rows.Count + 1, side, human, human == 0 ? "CPU" : _names[human],
                    position, role, character, ch.Number, name) { MatchNumber = number };
                _rows.Add((obj, human, character, role), entry = new Entry(who, new Counters()));
            }
            if (_at[obj] == entry) continue;
            _events.Add(new(_step, _half, _seconds, "lineup", entry.Who.Id, _at[obj]?.Who.Id, null, null, _shootout, entry.Who));
            _at[obj] = entry;
        }
    }

    private int ClassicHuman(ClassicMatchState state, int obj)
    {
        // ClassicCareer sets the pad count directly. ClassicKickoffSetup assigns consecutive
        // slots starting at $0568, including both teammates in the two-player career.
        if (_bench != null)
        {
            for (int pad = 0; pad < _config.Humans(0); pad++)
                if (state.AssignedObject(pad) == obj) return pad + 1;
            return 0;
        }
        int team = (obj & 1) ^ _config.HostTeam;
        // The classic four-pad order alternates sides. The assignment bytes follow SELECT.
        if (state.Screen != 0 || state.Subscreen == 0)
            return _config.Lineup(team).Controllers[obj >> 1];
        for (int i = 0; i < _config.Humans(team); i++)
            if (state.AssignedObject((obj & 1) + 2 * i) == obj) return TeamLineup.HumanNumber(team, i);
        return 0;
    }

    private void Process(MatchFact fact, Entry actor)
    {
        Entry? other = (uint)fact.Other < _at.Length ? _at[fact.Other] : null;
        switch (fact.Action)
        {
            case MatchAction.ShootoutKick:
                PenaltyMiss();
                ResetPlay();
                _penaltyKicker = actor;
                _lastShotSaved = false;
                Count(actor, c => c.PenaltyMode.Attempts++);
                Log("shootoutKick", actor, other, detail: fact.Detail);
                break;
            case MatchAction.Pass:
                ResetPlay();
                _passer = actor;
                if (!_shootout) Count(actor, c => c.Passes++);
                Log("pass", actor);
                break;
            case MatchAction.Shot:
            case MatchAction.PassShot:
                Receive(actor);
                string kind = fact.Action == MatchAction.PassShot ? "passShot" : fact.Detail == 0 ? "normal" : "super";
                _shot = new Attempt(actor, kind, _receiver == actor ? _passer : null);
                _lastShotSaved = false;
                _passer = _receiver = null;
                if (_shootout) Count(actor, c => c.PenaltyMode.Shots++);
                else Count(actor, c => c.Shots++);
                Log("shot", actor, shot: kind, detail: fact.Detail);
                break;
            case MatchAction.Contact:
                Contact(actor, fact);
                break;
            case MatchAction.Goal:
                Goal(actor, fact.Detail);
                ResetPlay();
                break;
            case MatchAction.Frame:
                Miss();
                break;
            case MatchAction.ThrowIn:
            case MatchAction.GoalKick:
            case MatchAction.Corner:
                Miss();
                ResetPlay();
                if (fact.Action == MatchAction.ThrowIn)
                {
                    Count(actor, c => c.ThrowIns++);
                    if (other != null) Count(other, c => c.ThrowInsConceded++);
                    Log("throwIn", actor, other, detail: fact.Detail);
                }
                else if (fact.Action == MatchAction.GoalKick)
                {
                    Count(actor, c => c.GoalKicks++);
                    if (other != null) Count(other, c => c.GoalKicksConceded++);
                    Log("goalKick", actor, other, detail: fact.Detail);
                }
                else
                {
                    Count(actor, c => c.Corners++);
                    if (other != null) Count(other, c => c.CornersConceded++);
                    Log("corner", actor, other, detail: fact.Detail);
                }
                break;
            case MatchAction.FreeKickFoul:
            case MatchAction.PenaltyFoul:
                ResetPlay();
                bool penalty = fact.Action == MatchAction.PenaltyFoul;
                if (penalty) Count(actor, c => c.PenaltyFouls++);
                else Count(actor, c => c.FreeKickFouls++);
                Log(penalty ? "penaltyFoul" : "freeKickFoul", actor, other, detail: fact.Detail);
                break;
        }
    }

    private void Contact(Entry actor, MatchFact fact)
    {
        if (_shot is not { } shot)
        {
            // A rolling ball or an ordinary pass can also cross the line.
            if (!_shootout && fact.ThreatensGoal)
            {
                Count(actor, c => c.SuccessfulDefences++);
                Log("defence", actor, _passer);
            }
            Receive(actor);
            return;
        }
        if (actor.Who.Side == shot.Kicker.Who.Side)
        {
            _shot = null;
            if (shot.Kind == "passShot" && actor != shot.Kicker)
            {
                _passer = shot.Kicker;
                _receiver = actor;
            }
            return;
        }
        bool keeper = actor.Who.Position == TeamLineup.Goalkeeper && fact.Detail is 0x0F or 0x10 or 0x17;
        bool caught = fact.Detail == 0x0F;
        if (_shootout)
        {
            Count(shot.Kicker, c => c.PenaltyMode.SavedByOpponent++);
            if (caught) Count(actor, c => c.PenaltyMode.Caught++);
            else Count(actor, c => c.PenaltyMode.Deflected++);
            _lastShotSaved = true;
        }
        else
        {
            Count(shot.Kicker, c => c.BlockedByOpponent++);
            Count(actor, c =>
            {
                c.Blocks++;
                if (fact.ThreatensGoal) c.SuccessfulDefences++;
                if (keeper) (caught ? c.Caught : c.Deflected).Count(shot.Kind);
            });
        }
        Log(keeper ? caught ? "catch" : "deflect" : "block", actor, shot.Kicker, shot.Kind, fact.Detail);
        if (fact.ThreatensGoal) Log("defence", actor, shot.Kicker, shot.Kind);
        ResetPlay();
    }

    private void Receive(Entry actor)
    {
        if (_passer == null) return;
        if (actor == _passer || actor.Who.Side != _passer.Who.Side || (_receiver != null && actor != _receiver))
            _passer = _receiver = null;
        else _receiver = actor;
    }

    private void Goal(Entry last, int side)
    {
        var scorer = _shot?.Kicker ?? last;
        if (_shootout)
        {
            if (scorer.Who.Side == side) Count(scorer, c => c.PenaltyMode.Goals++);
            _penaltyKicker = null;
            Log("shootoutGoal", scorer, shot: _shot?.Kind, detail: side);
            return;
        }
        if (scorer.Who.Side != side)
        {
            Count(scorer, c => c.OwnGoals++);
            Log("ownGoal", scorer, detail: side);
            return;
        }
        var assist = _shot?.Passer ?? (_receiver == scorer ? _passer : null);
        Count(scorer, c => c.Goals++);
        if (assist != null) Count(assist, c => c.Assists++);
        Log("goal", scorer, assist, _shot?.Kind, side);
    }

    private void PenaltyMiss()
    {
        if (_penaltyKicker == null) return;
        // A kick can contain several shots on rebounds. Only the whistle ends the attempt.
        if (_lastShotSaved) Count(_penaltyKicker, c => c.PenaltyMode.AttemptsSaved++);
        else Count(_penaltyKicker, c => c.PenaltyMode.Missed++);
        Log(_lastShotSaved ? "shootoutSaved" : "shootoutMiss", _penaltyKicker);
        _penaltyKicker = null;
    }

    private void Miss()
    {
        if (_shot is not { } shot) return;
        if (_shootout) return; // settle the kick at the whistle
        Count(shot.Kicker, c => c.Missed++);
        Log("miss", shot.Kicker, shot: shot.Kind);
        _shot = null;
    }

    private void ResetPlay()
    {
        _shot = null;
        _receiver = _passer = null;
    }

    private void Count(Entry actor, Action<Counters> increment)
    {
        increment(actor.Stats);
        increment(_sides[actor.Who.Side].Stats);
    }

    private void Log(string name, Entry? actor = null, Entry? other = null, string? shot = null, int? detail = null) =>
        _events.Add(new(_step, _half, _seconds, name, actor?.Who.Id, other?.Who.Id, shot, detail, _shootout));

    private void Publish(string status)
    {
        var teams = _sides.Select(s => s with { Stats = s.Stats.Copy() }).ToArray();
        var rows = _rows.Values.Select(r => new Row(r.Who, _at[r.Who.Position * 2 + r.Who.Side] == r, r.Stats.Copy())).ToArray();
        string mode = _bench != null ? "career" : _config.Mode == MatchMode.PenaltyTournament ? "penaltyTournament" : "minibattle";
        var report = new MatchReport(_series, _game, mode, _id, status, _step, _half, _seconds, _shootout, teams, rows);
        foreach (var e in _events) _timeline.Add(e);
        if (status == "finished") _final = _timeline.Review(report);
        _archive.Enqueue(report, _events.ToArray(), _final);
        _events.Clear();
    }

    public void End(bool finished)
    {
        if (_ended) return;
        _ended = true;
        string status = finished ? "finished" : "aborted";
        Log(status);
        try { Publish(status); }
        finally { _archive.Dispose(); }
    }
}
