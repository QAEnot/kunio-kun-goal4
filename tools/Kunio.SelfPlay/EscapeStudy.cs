using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

// Separate exercise. Two old teams create the situation through normal play.
// A fresh Prime controller can take over one threatened keeper for 40 steps.
// The rest of the pads and both lineups remain with their original controllers.
internal sealed class EscapeStudy
{
    private readonly byte[] _pads = new byte[12];
    private CoachTeam? _replacement;
    private int _remaining;
    private int _keeper = -1;
    public int Side => _keeper & 1;
    public int Frame { get; private set; } = -1;
    public bool Jumped { get; private set; }
    public bool High { get; private set; }
    public bool Released { get; private set; }

    public void Input(ClassicMatch match, Fixture game, byte[] pads, TeamRecord[] records)
    {
        if (_replacement == null)
        {
            var ram = match.Ram;
            var state = new ClassicMatchState(ram);
            int obj = state.LastOwner, side = obj & 1;
            if (!state.OnField || state.Flags != 0 || !state.Held || obj is not (10 or 11)) return;
            var lineup = state.HalfIndex == 0 ? game.First : game.Second;
            var coach = new CoachTeam(side, records[side], game.Teams[side], lineup[side], CoachPlan.Recovery);
            coach.Play(ram, match.Humans!, _pads);
            if (coach.Intent(5) != CoachIntent.KeeperEscape) return;
            _replacement = coach;
            _keeper = obj;
            Frame = game.Frames.Count;
            _remaining = 40;
        }
        else if (_remaining == 0) return;
        else _replacement.Play(match.Ram, match.Humans!, _pads);
        int slot = match.Humans!.HumanOf(_keeper) - 1;
        pads[slot] = _pads[slot];
    }

    public void Observe(ReadOnlySpan<byte> ram, List<MatchFact> facts)
    {
        if (_remaining == 0) return;
        _remaining--;
        var state = new ClassicMatchState(ram);
        bool holds = state.Fields.Carrier == _keeper;
        int move = state.Movement(_keeper) & 127;
        if (holds && move is 0x30 or 0x57 && state.HeightLow(_keeper) > 0)
        {
            Jumped = true;
            High |= move == 0x57;
        }
        if (Jumped && facts.Any(f => f.Player == _keeper && f.Action is MatchAction.Pass or MatchAction.PassShot or MatchAction.Shot))
            Released = true;
        if (!holds) _remaining = 0;
    }
}
