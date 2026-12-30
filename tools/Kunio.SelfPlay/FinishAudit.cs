using Kunio.Game.Core;

namespace Kunio.SelfPlay;

// Independent referee. Includes failed visits that never led to a shot.
// A teammate following a deflection is part of the same attacking visit.
internal sealed class FinishAudit(int side)
{
    private int _age, _held, _failed, _start;
    private bool _tight, _later, _changed, _trailing;
    public int TightGoal { get; private set; } = -1;
    public int TightLoss { get; private set; } = -1;
    public int ChangedGoal { get; private set; } = -1;
    public int ChangedLoss { get; private set; } = -1;

    public void Reset() => _age = _held = _failed = 0;

    private int Depth(int x) => side == 0 ? x - 112 : 912 - x;

    public void Observe(ReadOnlySpan<byte> ram, int owner, List<MatchFact> facts, TeamLog team, bool changed, int frame, bool trailing)
    {
        foreach (var fact in facts)
        {
            if (fact.Action != MatchAction.Goal) continue;
            if (fact.Detail == side && _age != 0)
            {
                Goal(team.Attacks);
                if (_trailing) Goal(team.Trailing);
                if (_tight && TightGoal < 0) TightGoal = _start;
                if (_changed && ChangedGoal < 0) ChangedGoal = _start;
            }
            Reset();
            return;
        }
        var state = new ClassicMatchState(ram);
        if (!state.OnField || state.Flags != 0) { _age = _held = 0; return; }
        var field = state.Fields;
        bool ours = owner >= 0 && (owner & 1) == side;
        if (_age > 0)
        {
            if (changed && !_changed)
            {
                _changed = true;
                team.Attacks.Switched++;
                if (_trailing) team.Trailing.Switched++;
            }
            _held = !ours && owner >= 0 ? _held + 1 : 0;
            if (_held == 3)
            {
                _failed++;
                if (_tight && TightLoss < 0) TightLoss = _start;
                if (_changed && ChangedLoss < 0) ChangedLoss = _start;
                _age = 0;
            }
            else if (++_age > 120 || Depth(field.Ball.X) < 400) _age = 0;
            return;
        }
        if (!ours || owner >= 10) return;
        var carrier = field.Player(owner);
        int depth = Depth(carrier.X);
        if (depth < 445 || depth >= 800) return;
        _age = 1;
        _held = 0;
        _start = frame;
        _later = _failed >= 2;
        _changed = changed;
        _trailing = trailing;
        _tight = false;
        int y = carrier.Y;
        for (int o = 1 - side; o < 10; o += 2)
        {
            var opponent = field.Player(o);
            int dx = Depth(opponent.X) - depth;
            if (dx >= -8 && dx <= 96 && Math.Abs(opponent.Y - y) <= 42) _tight = true;
        }
        Visit(team.Attacks);
        if (_trailing) Visit(team.Trailing);
    }

    private void Visit(VisitLog log)
    {
        log.Visits++;
        if (_changed) log.Switched++;
        if (_tight) log.Tight++;
        if (_later) log.Later++;
        if (_tight && _later) log.LaterTight++;
    }

    private void Goal(VisitLog log)
    {
        log.Finished++;
        if (_tight) log.Converted++;
        if (_later) log.Recovered++;
        if (_tight && _later) log.LaterConverted++;
        if (_changed) log.ScoreAfterSwitch++;
    }
}
