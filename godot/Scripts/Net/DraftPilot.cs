using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

internal enum DraftStep { Gather, Offer, Back, PickThree, WaitFour, Swap, Return, Owed, Reset, Answer, Redraft, Done }

/// <summary>Four-player smoke only. Observe each server update even when several arrive
/// between two presses. A successful local gesture is not a server acknowledgement.</summary>
internal sealed class DraftPilot
{
    private readonly List<string> _seen = new();
    private int _waitRevision = -1;
    private long _waitFrom;
    private DraftStep? _drag;

    internal DraftStep Step { get; private set; }
    internal string Trace => string.Join(",", _seen);

    internal void Observe(LobbyDraft d, int one, int three, int four)
    {
        if (one == 0 || three == 0 || four == 0) return;
        bool InList(int id) => d.List.Contains((byte)id);
        Step = Step switch
        {
            DraftStep.Gather when InList(three) && InList(four) && d.Captain(0) == one && d.Captain(1) != 0 => DraftStep.Offer,
            DraftStep.Offer when d.Captain(0) == three => Seen("handover", DraftStep.Back),
            DraftStep.Back when d.Captain(0) == one && d.At(0, 0) == one => DraftStep.PickThree,
            DraftStep.PickThree when d.Place(three).Side == 0 && d.Turn == 1 => Seen("pick", DraftStep.WaitFour),
            DraftStep.WaitFour when d.Place(four).Side == 1 && d.Turn == 0 => Seen("turns", DraftStep.Swap),
            DraftStep.Swap when d.At(0, 0) == three && d.Place(one).Side == 0 => Seen("swap", DraftStep.Return),
            DraftStep.Return when InList(three) && d.Owed(0) == 1 => Seen("return", DraftStep.Owed),
            DraftStep.Owed when d.Place(three).Side == 0 && d.Owed(0) == 0 => Seen("owed", DraftStep.Reset),
            DraftStep.Reset when d.ResetAskedBy == 0 => DraftStep.Answer,
            DraftStep.Answer when d.ResetAskedBy < 0 && InList(three) && InList(four) && d.At(0, 0) == one => Seen("reset", DraftStep.Redraft),
            DraftStep.Redraft when d.List.Count == 0 => Seen("redraft", DraftStep.Done),
            _ => Step,
        };
    }

    private DraftStep Seen(string action, DraftStep next)
    {
        _seen.Add(action);
        return next;
    }

    // The view synchronises after its parent. Wait for the displayed rows to match.
    // A drag includes a Select echo before Place, so wait for the full step
    // or the usual refusal timeout even if an intermediate revision arrives.
    internal bool CanAct(LobbyDraft displayed, LobbyState latest, long frame) =>
        ReferenceEquals(displayed, latest.Draft) &&
        (frame - _waitFrom >= 40 || (latest.Revision != _waitRevision && _drag != Step));

    internal void Sent(int revision, long frame, bool drag)
    {
        _waitRevision = revision;
        _waitFrom = frame;
        _drag = drag ? Step : null;
    }
}
