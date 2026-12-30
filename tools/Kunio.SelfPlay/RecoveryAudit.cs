using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

// Read-only measurements after a step. Only the referee sees the movement numbers.
internal sealed class RecoveryAudit
{
    internal sealed class Side
    {
        public int Exits { get; set; }
        public int CarryExits { get; set; }
        public int OutsideSteps { get; set; }
        public int OutsideWithBall { get; set; }
        public int Releases { get; set; }
        public int Runs { get; set; }
        public int JumpsAway { get; set; }
        public int Landings { get; set; }
        public int ProneSteps { get; set; }
        public int Long { get; set; }
        public int Longest { get; set; }
        public int Repeats { get; set; }
        public int PromptRises { get; set; }
        public int Attempts { get; set; }
    }

    public Side[] Teams { get; } = [new(), new()];
    public Dictionary<(int Side, string Event), int> Frames { get; } = [];
    private readonly int[] _movement = new int[12], _down = new int[10], _escape = new int[2];
    private readonly bool[] _inside = new bool[2];

    public void Observe(ReadOnlySpan<byte> ram, CoachTeam[] coaches, List<MatchFact> facts, int frame)
    {
        void Mark(int s, string key, int offset = 0)
        {
            if (frame >= 0) Frames.TryAdd((s, key), Math.Max(0, frame - offset));
        }

        var state = new ClassicMatchState(ram);
        if (!state.OnField || state.Flags != 0)
        {
            Array.Clear(_movement);
            Array.Clear(_down);
            Array.Clear(_inside);
            Array.Clear(_escape);
            return;
        }
        int owner = state.Held ? state.LastOwner : -1;
        foreach (var fact in facts)
        {
            if (fact.Player is 10 or 11 && fact.Action is MatchAction.Pass or MatchAction.PassShot or MatchAction.Shot)
            {
                Teams[fact.Player & 1].Releases++;
                Mark(fact.Player & 1, "release");
            }
        }
        for (int o = 0; o < 12; o++)
        {
            int s = o & 1, move = state.Movement(o) & 127, old = _movement[o];
            _movement[o] = move;
            var t = Teams[s];
            if (o < 10)
            {
                if (coaches[s].Intent(o / 2) == CoachIntent.RepeatDive) t.Attempts++;
                if (old == 0x31 && move == 3)
                {
                    t.Landings++;
                    _down[o] = 1;
                }
                else if (_down[o] == 0) continue;
                else if (move is 3 or 0x27 or 0x2A) _down[o]++;
                else
                {
                    if (move == 0x31) { t.Repeats++; Mark(s, "repeat"); }
                    if (move == 2 && _down[o] <= 7) { t.PromptRises++; Mark(s, "rise", _down[o]); }
                    _down[o] = 0;
                    continue;
                }
                t.ProneSteps++;
                if (_down[o] == 13) { t.Long++; Mark(s, "crawl", 12); }
                t.Longest = Math.Max(t.Longest, _down[o]);
                continue;
            }

            // Same asymmetric edge pixels as FieldBand. Do not write to its scratch bytes.
            var keeper = state.Fields.Player(o);
            int x = keeper.X, y = keeper.Y;
            bool inside = y > CornerGuard.AreaTop && y <= CornerGuard.AreaBottom &&
                (s == 0 ? x <= CornerGuard.Front(s, y) : x > CornerGuard.Front(s, y));
            if (!inside)
            {
                t.OutsideSteps++;
                if (owner == o) t.OutsideWithBall++;
                if (_inside[s])
                {
                    t.Exits++;
                    if (owner == o) { t.CarryExits++; Mark(s, "exit"); }
                }
            }
            _inside[s] = inside;
            if (move is 0x21 or 0x1D && old is not (0x21 or 0x1D))
            {
                t.Runs++;
                Mark(s, "run");
            }
            if (coaches[s].Intent(5) == CoachIntent.KeeperEscape) _escape[s] = 5;
            if (_escape[s] == 0) continue;
            _escape[s]--;
            if (move is 0x30 or 0x57 && old != move && owner == o)
            {
                t.JumpsAway++;
                Mark(s, "jump");
                _escape[s] = 0;
            }
        }
    }
}
