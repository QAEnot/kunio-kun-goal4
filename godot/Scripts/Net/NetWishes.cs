using System;
using Kunio.Client.Boot;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Net;

/// <summary>
/// E20.m: what this client's captain wants the lobby to have in Tactics: the side's line-up, its kit, ready or not. One wish is sent
/// at a time, in that order, again after <see cref="Retry"/> ms or a new LobbyState, until the LobbyState has it (an edit on a revision
/// the server has moved past is refused as stale). Shared by the locker room, its Kit and Tactics screens (they come and go).
/// </summary>
public sealed class NetWishes
{
    public const int Retry = 400;

    private readonly NetClient _client;
    private int _sentOn = -1;
    private long _sentAt;

    public NetWishes(NetClient client) => _client = client ?? throw new ArgumentNullException(nameof(client));

    public TeamLineup? Lineup { get; set; }
    public KitPick? Kit { get; set; }
    public bool? Ready { get; set; }

    /// <summary>Sends the first wish the lobby does not have yet (Tactics phase only); a human who is not a captain is made ready.</summary>
    public void Tick()
    {
        if (_client.Lobby is not { Phase: LobbyPhase.Tactics } lobby || _client.Stage != NetClientStage.Lobby) return;
        int own = _client.HumanNumber;
        if (own == 0) return;
        if (lobby.Revision == _sentOn && NetSession.Now - _sentAt < Retry) return;
        LobbySlot slot = lobby.Slots[own - 1];
        int side = NetSession.SideOf(own);
        if (!slot.Captain)
        {
            if (!slot.Ready) Send(lobby, () => _client.Request(LobbyAction.Ready));
            return;
        }
        if (Lineup is { } lineup)
        {
            if (Same(lobby.Config.Lineup(side), lineup)) Lineup = null;
            else { Send(lobby, () => _client.Edit(MenuEditKind.Lineup, Payload(side, lineup))); return; }
        }
        if (Kit is { } kit)
        {
            if (lobby.Pick(side) == kit) Kit = null;
            else { Send(lobby, () => _client.Edit(MenuEditKind.Kit, MatchKitChoice.NetPayload(side, kit))); return; }
        }
        if (Ready is { } ready)
        {
            if (slot.Ready == ready) Ready = null;
            else Send(lobby, () => _client.Request(ready ? LobbyAction.Ready : LobbyAction.NotReady));
        }
    }

    private void Send(LobbyState lobby, Action send)
    {
        _sentOn = lobby.Revision;
        _sentAt = NetSession.Now;
        send();
    }

    /// <summary>NETPLAY.md §5 MenuEdit 5: B side, B formation, 6 B characters, 6 B controllers, B captain.</summary>
    public static byte[] Payload(int side, TeamLineup lineup)
    {
        var b = new byte[2 + 2 * TeamLineup.Positions + 1];
        b[0] = (byte)side;
        b[1] = (byte)lineup.Formation;
        lineup.Characters.CopyTo(b.AsSpan(2));
        lineup.Controllers.CopyTo(b.AsSpan(2 + TeamLineup.Positions));
        b[^1] = lineup.Captain;
        return b;
    }

    private static bool Same(TeamLineup a, TeamLineup b) =>
        a.Formation == b.Formation && a.Captain == b.Captain && a.Characters.SequenceEqual(b.Characters) && a.Controllers.SequenceEqual(b.Controllers);
}
