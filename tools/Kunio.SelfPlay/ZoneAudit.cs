using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal sealed class ZoneAudit
{
    internal record Corner(int Side, int Step, int Frame);
    public List<Corner> Corners { get; } = [];
    public sealed class Team
    {
        public int Open { get; set; }
        public int Close { get; set; }
        public int Three { get; set; }
        public int SameHalf { get; set; }
        public int AllBehind { get; set; }
        public int Vacant { get; set; }
        public int Challenges { get; set; }
        public int Elbows { get; set; }
        public int Crowds { get; set; }
        public int CrowdActions { get; set; }
        public int Steered { get; set; }
        public int Opening { get; set; }
        public int OpeningWide { get; set; }
        public int ReceivedCorners { get; set; }
    }

    public Team[] Teams { get; } = [new(), new()];
    // Index by field object, not by the character occupying it this half.
    public sealed class Passing
    {
        public int Attempts { get; set; }
        public int Completed { get; set; }
        public int Cut { get; set; }
    }

    public Passing[] Distribution { get; } = Enumerable.Range(0, 12).Select(_ => new Passing()).ToArray();
    public sealed record Exit(int Player, int Step, int Frame, int Pressure)
    {
        public int Contact { get; set; } = -1;
        public int Receiver { get; set; } = -1;
        public int Goal { get; set; } = -1;
    }

    public List<Exit> Exits { get; } = [];
    private Exit? _outlet, _turnover;

    // Measure the first contact with a pass from the defensive half. Link
    // only the last cut before a goal, within one continuous passage of play.
    // The referee can see all positions. None of this is exposed to CoachTeam.
    private void ReadExit(ClassicFieldState field, MatchFact fact, int step, int frame)
    {
        int o = fact.Player;
        if (fact.Action == MatchAction.Goal && _turnover is { } lost && (lost.Player & 1) != fact.Detail &&
            step - lost.Contact <= 75) lost.Goal = step;
        if (fact.Action == MatchAction.Contact && (uint)o < 12 && _outlet is { } pass)
        {
            pass.Contact = step;
            pass.Receiver = o;
            if ((o & 1) != (pass.Player & 1)) _turnover = pass;
        }
        _outlet = null;
        if (fact.Action != MatchAction.Pass || o is < 6 or >= 12) return;
        var passer = field.Player(o);
        int x = passer.X, y = passer.Y;
        if (((o & 1) == 0 ? x : 1024 - x) > 512) return;
        int pressure = int.MaxValue;
        for (int i = 1 - (o & 1); i < 12; i += 2)
        {
            var opponent = field.Player(i);
            int dx = Math.Abs(x - opponent.X), dy = Math.Abs(y - opponent.Y);
            pressure = Math.Min(pressure, Math.Max(dx, dy) + Math.Min(dx, dy) / 2);
        }
        _outlet = new Exit(o, step, frame, pressure);
        Exits.Add(_outlet);
    }
    public Dictionary<(int Side, string Name), int> Frames { get; } = [];
    private readonly int[] _movement = new int[12], _pending = new int[12];

    private readonly int[] _steered = [-1, -1];
    private readonly ShotAudit.Attempt?[] _opening = new ShotAudit.Attempt?[2];
    private int _restart = -1000;
    private int _lowerTaker = -1;
    private bool _delivered;

    public void Observe(ReadOnlySpan<byte> ram, CoachTeam[] coaches, ShotAudit audit, List<MatchFact> facts, int frame,
        HumanControl humans, byte[] pads)
    {
        var state = new ClassicMatchState(ram);
        var field = state.Fields;
        if (state.Screen == 0 && (state.Subscreen == 6 || (state.Flags & 0x61) != 0)) _restart = audit.Step;
        for (int s = 0; s < 2; s++)
        {
            if (_opening[s] is { } shot && shot.Outcome != "pending")
            {
                if (shot.Reason is "wide" or "highWide" or "touchline") Teams[s].OpeningWide++;
                _opening[s] = null;
            }
            if (audit.Shots[s].Count == 0) continue;
            var last = audit.Shots[s][^1];
            if (last.Step == audit.Step && audit.Step - _restart < 90)
            {
                Teams[s].Opening++;
                _opening[s] = last;
                _restart = -1000;
            }
            int h = humans.HumanOf(last.Player);
            if (last.Kind == "super" || last.Step == _steered[s] || last.Step >= audit.Step ||
                last.Outcome != "pending" || h == 0 || (pads[h - 1] & 207) is not (4 or 8)) continue;
            _steered[s] = last.Step;
            Teams[s].Steered++;
            if (frame >= 0) Frames.TryAdd((s, "curve"), frame);
        }
        foreach (var fact in facts)
        {
            ReadExit(field, fact, audit.Step, frame);
            if (fact.Action == MatchAction.Corner)
            {
                Corners.Add(new Corner(fact.Player & 1, audit.Step, frame));
                _lowerTaker = fact.Detail == 1 ? fact.Player : -1;
                _delivered = false;
            }
            else if (_lowerTaker >= 0)
            {
                // The scripted taker touches the ball before the cross is released.
                if (!_delivered && fact.Action == MatchAction.Contact && fact.Player == _lowerTaker) continue;
                if (!_delivered && fact.Action == MatchAction.Pass && fact.Player == _lowerTaker)
                {
                    _delivered = true;
                    continue;
                }
                int side = _lowerTaker & 1;
                if (_delivered && fact.Action == MatchAction.Contact && fact.Player == side &&
                    fact.Player != _lowerTaker && audit.Step - Corners[^1].Step < 220)
                {
                    Teams[side].ReceivedCorners++;
                    if (frame >= 0) Frames.TryAdd((side, "receive"), Corners[^1].Frame);
                }
                _lowerTaker = -1;
            }
        }
        if (_turnover is { } lost && field.Carrier >= 0 && (field.Carrier & 1) == (lost.Player & 1)) _turnover = null;
        if (!state.OnField || state.Flags != 0)
        {
            _outlet = _turnover = null;
            Array.Clear(_pending);
            Array.Clear(_movement);
            return;
        }
        for (int s = 0; s < 2; s++)
        {
            var t = Teams[s];
            int ahead = 0, near = 0;
            t.Open++;
            for (int o = s; o < 12; o += 2)
            {
                if (o < 10)
                {
                    var player = field.Player(o);
                    if (s == 0 ? player.X > 512 : player.X < 512) ahead++;
                    int count = 0;
                    for (int k = s; k < 10; k += 2)
                    {
                        if (o == k) continue;
                        var teammate = field.Player(k);
                        if (Math.Abs(player.X - teammate.X) < 24 && Math.Abs(player.Y - teammate.Y) < 16) count++;
                    }
                    near = Math.Max(near, count);
                }
                var intent = coaches[s].Intent(o / 2);
                if (intent == CoachIntent.KeeperChallenge) { t.Challenges++; _pending[o] = 8; }
                if (intent == CoachIntent.CrowdChallenge) { t.Crowds++; _pending[o] = 8; }
                int move = state.Movement(o) & 127;
                if (_pending[o] > 0 && move != _movement[o] && move is 0x22 or 0x23 or 0x31)
                {
                    if (o < 10) t.CrowdActions++;
                    else if (move == 0x22) t.Elbows++;
                    if (frame >= 0) Frames.TryAdd((s, o < 10 ? "crowd" : "keeper"), frame);
                    _pending[o] = 0;
                }
                _movement[o] = move;
                if (_pending[o] > 0) _pending[o]--;
            }
            if (near >= 1) t.Close++;
            if (near >= 2)
            {
                t.Three++;
                if (frame >= 0) Frames.TryAdd((s, "three"), frame);
            }
            if (ahead is 0 or 5) t.SameHalf++;
            if (ahead == 0) t.AllBehind++;
            if (s == 0 ? field.Player(8).X > 352 : field.Player(9).X < 672) t.Vacant++;
        }
    }
}
