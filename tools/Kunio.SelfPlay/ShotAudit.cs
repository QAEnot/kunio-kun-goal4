using Kunio.Game.Core;

namespace Kunio.SelfPlay;

/// <summary>
/// Post-step diagnostics for Fixture. One row per released Shot or PassShot, grouped by the
/// shooter's engine side. A button, an interrupted wind-up and an ordinary pass are not shots.
/// Only the first terminal event is attributed to the attempt, as in MatchReferee.Process.
/// A later goal from a rebound or pass can therefore have no open attempt. Count it separately
/// instead of assigning it to the last shooter. Never feed these observations to a controller.
/// </summary>
internal sealed class ShotAudit
{
    // $BB89..$BB98, ClassicBallBounds.GoalBox. The playable opening is 164 < Y <= 228,
    // Z <= 47. HighGoal splits its 48 pixel height in two. EndY < 196 means the far
    // side of the pitch in the diagram, independent of the ball's height.
    private const int PostTop = 164, PostBottom = 228, Bar = 48;
    private const int Ball = 12;

    // Step counts calls starting at zero. Frame is the diagram index or -1. Player and Other
    // are object numbers. Character is the local roster index at release, even after a swap.
    // Distance (longitudinal), Y and Z describe the shooter. The other coordinates describe
    // the opposite keeper or ball. All are samples AFTER the step, potentially after motion,
    // contact or clamping, not exact launch coordinates, aim, or an interpolated crossing.
    public sealed record Attempt(
        int Side, int Player, int Character, int Half, int Step, int Frame,
        string Kind, int Super, int Move, int Distance, int Y, int Z, int BallZ, int KeeperY, bool FollowUp)
    {
        public string Outcome { get; internal set; } = "pending";
        public string Reason { get; internal set; } = "";
        public int Other { get; internal set; } = -1;
        public int EndStep { get; internal set; }
        public int EndFrame { get; internal set; }
        public int EndX { get; internal set; }
        public int EndY { get; internal set; }
        public int EndZ { get; internal set; }
        // Threat is Core's straight-flight estimate only at a recorded contact.
        public bool Threat { get; internal set; }
        public bool HighGoal => Outcome == "goal" && EndZ >= Bar / 2 && EndZ < Bar;
        // First later contact or release during the parry window. The player's
        // post-step height allows counting airborne touches without inferring possession.
        public int NextPlayer { get; internal set; } = -1;
        public int NextHeight { get; internal set; }
        public int NextFrame { get; internal set; } = -1;
        public int NextStep { get; internal set; } = -1;
        public bool OutletPass { get; internal set; }
        public bool OutletReceived { get; internal set; }
        public int NextX { get; internal set; }
        public int NextY { get; internal set; }
        public bool AerialRecovery => NextPlayer is >= 0 and < 10 && (NextPlayer & 1) != Side && NextHeight > 0;
    }

    public List<Attempt>[] Shots { get; } = [[], []];
    public int[] GoalsWithoutShot { get; } = new int[2];
    private Attempt? _open;
    private Attempt? _pickup;
    private int _passDeadline;
    internal int Step => _step;
    private int _step = -1, _reboundSide = -1, _reboundUntil;

    private static int X(ReadOnlySpan<byte> ram, int o) => ram[0x314 + o] | ram[0x327 + o] << 8;
    private static int Y(ReadOnlySpan<byte> ram, int o) => ram[0x34D + o] | ram[0x360 + o] << 8;
    private static int Z(ReadOnlySpan<byte> ram, int o) => (short)(ram[0x386 + o] | ram[0x399 + o] << 8);

    public void Record(ReadOnlySpan<byte> ram, List<MatchFact> facts, int frame)
    {
        _step++;
        int half = ram[0x559] + 1;
        bool live = ram[0x58] == 0 && ram[0x59] == 2 && ram[0x5C] == 0;
        if (_open != null && _open.Half != half) Finish();
        if (!live || _step > _reboundUntil) _reboundSide = -1;
        if (!live || _step > _passDeadline) _pickup = null;
        if (_open == null && facts.Count == 0) return;

        Observe(ram, frame);
        for (int i = 0; i < facts.Count; i++)
        {
            var fact = facts[i];
            int player = fact.Player, side = player & 1;
            if (_reboundSide >= 0 && (uint)player < Ball &&
                fact.Action is MatchAction.Contact or MatchAction.Pass or MatchAction.PassShot or MatchAction.Shot)
            {
                var parry = Shots[_reboundSide][^1];
                if (parry.NextPlayer < 0 && _step > parry.EndStep)
                {
                    parry.NextPlayer = player;
                    parry.NextHeight = Z(ram, player);
                    parry.NextFrame = frame;
                    parry.NextStep = _step;
                    parry.NextX = X(ram, player);
                    parry.NextY = Y(ram, player);
                    if (player < 10 && side != parry.Side)
                    {
                        _pickup = parry;
                        _passDeadline = _step + 16;
                    }
                }
            }
            // The flight to the first defender often consumes 30 of the
            // 40 steps. Give the first outlet its own clock after pickup.
            if (_pickup != null)
            {
                if (fact.Action == MatchAction.Pass && player == _pickup.NextPlayer && !_pickup.OutletPass)
                {
                    _pickup.OutletPass = true;
                    _passDeadline = _step + 48;
                }
                else if (fact.Action == MatchAction.Contact && player != _pickup.NextPlayer)
                {
                    _pickup.OutletReceived = _pickup.OutletPass && (uint)player < Ball && side != _pickup.Side;
                    _pickup = null;
                }
                else if (fact.Action is MatchAction.Pass or MatchAction.Shot or MatchAction.PassShot or
                    MatchAction.ThrowIn or MatchAction.GoalKick or MatchAction.Corner or MatchAction.Goal or
                    MatchAction.PenaltyFoul or MatchAction.FreeKickFoul) _pickup = null;
            }
            switch (fact.Action)
            {
                case MatchAction.Shot or MatchAction.PassShot when (uint)player < Ball:
                    Close("interrupted", "newShot", player);
                    string kind = fact.Action == MatchAction.PassShot ? "passShot" : fact.Detail == 0 ? "normal" : "super";
                    _open = new Attempt(side, player, ram[0x532 + player] % 6, half, _step, frame,
                        kind, fact.Detail, ram[0x459 + player] & 127,
                        side == 0 ? 912 - X(ram, player) : X(ram, player) - 112,
                        Y(ram, player), Z(ram, player), Z(ram, Ball), Y(ram, 11 - side), _reboundSide == side);
                    Shots[side].Add(_open);
                    _reboundSide = -1;
                    Observe(ram, frame);
                    break;
                case MatchAction.Goal:
                    if (_open != null) Close(_open.Side == fact.Detail ? "goal" : "ownGoal", "score");
                    else if ((uint)fact.Detail < 2) GoalsWithoutShot[fact.Detail]++;
                    _reboundSide = -1;
                    break;
                case MatchAction.Contact when _open != null && (uint)player < Ball:
                    // As in MatchReferee.Record, the last touch immediately preceding a
                    // goal in this very ball step did not stop the shot.
                    if (i + 1 < facts.Count && facts[i + 1].Action == MatchAction.Goal) break;
                    _open.Threat = fact.ThreatensGoal;
                    if (side == _open.Side)
                        Close("teammate", player == _open.Player ? "self" : "redirect", player);
                    else if (player >= 10 && fact.Detail == 0x0F)
                        Close("catch", "keeper", player);
                    else if (player >= 10 && fact.Detail is 0x10 or 0x17)
                    {
                        // Same proxy as Fixture: the very next shot, by the attacking
                        // side, within 40 live steps. It can include an intervening pass.
                        _reboundSide = _open.Side;
                        _reboundUntil = _step + 40;
                        Close("parry", fact.Detail == 0x10 ? "deflect" : "rebound", player);
                    }
                    else Close("block", player >= 10 ? "keeperOutfield" : "outfield", player);
                    break;
                case MatchAction.Frame when _open != null:
                    // GoalBox sets its frame bit above Z=47 only for the bar. The
                    // post-step ApplyBounds on this path clamps X/Y but leaves Z intact.
                    Close("frame", _open.EndZ >= Bar ? "bar" : "post");
                    break;
                case MatchAction.GoalKick or MatchAction.Corner when _open != null:
                    // The restart establishes a miss. The exit band below only describes
                    // the observed position. An arcing shot can be both high and wide.
                    bool wide = _open.EndY is <= PostTop or > PostBottom;
                    bool high = _open.EndZ >= Bar;
                    Close("miss", (wide, high) switch
                    {
                        (true, true) => "highWide",
                        (true, false) => "wide",
                        (false, true) => "over",
                        _ => "endLine"
                    });
                    break;
                case MatchAction.ThrowIn:
                    Close("miss", "touchline");
                    break;
                case MatchAction.Pass:
                    Close("interrupted", "pass", player);
                    break;
                case MatchAction.FreeKickFoul or MatchAction.PenaltyFoul:
                    Close("interrupted", "foul", player);
                    break;
            }
        }
        if (_open == null || (ram[0x5C] & 0x80) != 0) return;
        // MatchReferee.Record also allows an attempt to continue as a rolling ball.
        if (live && (ram[0x465] & 127) is 1 or 7 && (ram[0x3F4] | ram[0x402] | ram[0x410] | ram[0x41E]) == 0)
            Close("miss", "stopped");
        else if (live && (ram[0x492] & 64) != 0 && (ram[0x465] & 127) != 0x10 && ram[0x4D6] < Ball)
            Close("interrupted", "possession", ram[0x4D6]);
        else if (ram[0x58] != 0 || ram[0x59] is not (1 or 2 or 6)) Finish();
    }

    private void Observe(ReadOnlySpan<byte> ram, int frame)
    {
        if (_open == null) return;
        _open.EndStep = _step;
        _open.EndFrame = frame;
        _open.EndX = X(ram, Ball);
        _open.EndY = Y(ram, Ball);
        _open.EndZ = Z(ram, Ball);
    }

    private void Close(string outcome, string reason, int other = -1)
    {
        if (_open == null) return;
        _open.Outcome = outcome;
        _open.Reason = reason;
        _open.Other = other;
        _open = null;
    }

    public void Finish()
    {
        Close("end", "period");
        _reboundSide = -1;
    }
}
