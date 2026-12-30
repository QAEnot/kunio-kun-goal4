using Kunio.Game.Core;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

// The survey records real releases and first contacts, never a requested input.
internal sealed class VarietyAudit
{
    internal sealed record Opening(int Side, int Step, int Frame)
    {
        public int Receiver { get; set; } = -1;
        public string Next { get; set; } = "";
        public int Choice { get; set; }
        public int Pressure { get; set; } = -1;
        public int Finish { get; set; } = -1;
        public int Half { get; set; }
    }
    internal sealed record Pickup(int Player, int Step, int Frame);
    public List<Opening> Openings { get; } = [];
    public int[] SupportSteps { get; } = new int[2];
    public List<Pickup> Pickups { get; } = [];
    private readonly int[] _closing = [-100, -100];
    private bool _kickoff;
    private Opening? _current;

    public void Observe(ReadOnlySpan<byte> ram, CoachTeam[] coaches, int step, List<MatchFact> facts, int frame)
    {
        var state = new ClassicMatchState(ram);
        bool previous = _kickoff;
        _kickoff = state.Screen == 0 && (state.Flags & 1) != 0;
        if (state.Screen != 0 || state.Subscreen > 2 || (_kickoff && !previous))
        {
            _current = null;
            Array.Fill(_closing, -100);
        }
        if (_current != null)
        {
            _current.Pressure = coaches[_current.Side].OpeningPressure;
            _current.Finish = coaches[_current.Side].OpeningChoice;
        }
        for (int s = 0; s < 2; s++)
        {
            if (coaches[s].Intent(0) == CoachIntent.SupportRun || coaches[s].Intent(2) == CoachIntent.SupportRun)
                SupportSteps[s]++;
            if (coaches[s].Intent(1) == CoachIntent.Collect) _closing[s] = step;
        }

        foreach (var fact in facts)
        {
            int o = fact.Player, side = o & 1;
            if (fact.Action == MatchAction.Contact)
            {
                if (o is 2 or 3 && step - _closing[side] <= 12)
                    Pickups.Add(new Pickup(o, step, frame));
                Array.Fill(_closing, -100);
            }
            if (previous && fact.Action is MatchAction.Pass or MatchAction.Shot or MatchAction.PassShot)
            {
                _current = new Opening(side, step, frame) { Choice = coaches[side].OpeningChoice, Half = state.Scoreboard.Half };
                Openings.Add(_current);
                previous = false;
                continue;
            }
            if (_current is not { } opening) continue;
            if (step - opening.Step > 60 || o >= 12 || side != opening.Side) { _current = null; continue; }
            if (fact.Action == MatchAction.Contact && opening.Receiver == -1) opening.Receiver = o;
            if (fact.Action is MatchAction.Shot or MatchAction.Pass or MatchAction.PassShot)
            {
                opening.Next = fact.Action == MatchAction.Shot && fact.Detail > 0 ? "Super" : fact.Action.ToString();
                _current = null;
            }
        }
    }
}
