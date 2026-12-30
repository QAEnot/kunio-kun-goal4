using System;
using Kunio.Client.Boot;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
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
    public LockerMirror Mirror { get; } = new();

    public NetClient Client { get; }
    private int _sentOn = -1;
    private long _sentAt;

    public NetWishes(NetClient client) => Client = client ?? throw new ArgumentNullException(nameof(client));

    public TeamLineup? Lineup { get; set; }
    public KitPick? Kit { get; set; }
    public byte[]? Bots { get; set; }
    public bool? Ready { get; set; }

    /// <summary>E25.s: the captain's tune for the match (MenuEdit 7), in Tactics and in a break.</summary>
    public byte? Music { get; set; }
    public string Track { get; set; } = "";

    /// <summary>Sends the first wish the lobby does not have yet (Tactics phase; E25.q: or a held half break, <paramref name="inBreak"/>);
    /// a human who is not a captain is made ready in Tactics. In a break the line-up goes out as MenuEdit 5 too, ready as CommandRequest
    /// EndBreak (the server shows it as the slot's Ready until the break ends; there is no way back), and there is no kit.</summary>
    public void Tick(bool inBreak = false)
    {
        if (inBreak ? Client.Lobby is not { Phase: LobbyPhase.Match } || Client.Stage != NetClientStage.Match
            : Client.Lobby is not { Phase: LobbyPhase.Tactics } || Client.Stage != NetClientStage.Lobby) return;
        LobbyState lobby = Client.Lobby!;
        int own = Client.HumanNumber;
        if (own == 0) return;
        if (lobby.Revision == _sentOn && NetSession.Now - _sentAt < Retry) return;
        LobbySlot slot = lobby.Slots[own - 1];
        int side = NetSession.SideOf(own);
        if (!slot.Captain)
        {
            if (!slot.Ready && !inBreak) Send(lobby, () => Client.Request(LobbyAction.Ready));
            return;
        }
        if (!inBreak && Bots is { } levels)
        {
            if (slot.Ready) { Send(lobby, () => Client.Request(LobbyAction.NotReady)); return; }
            for (int p = 0; p < levels.Length; p++)
                if (lobby.Config.BotLevels.Code(side, p) != levels[p])
                {
                    Send(lobby, () => Client.Edit(MenuEditKind.BotLevels, [(byte)side, .. levels]));
                    return;
                }
            Bots = null;
        }
        if (Lineup is { } lineup)
        {
            if (Same(lobby.Config.Lineup(side), lineup)) Lineup = null;
            else { Send(lobby, () => Client.Edit(MenuEditKind.Lineup, Payload(side, lineup))); return; }
        }
        if (inBreak) Kit = null;                                                   // one kit per match
        if (Kit is { } kit)
        {
            if (lobby.Pick(side) == kit) Kit = null;
            else { Send(lobby, () => Client.Edit(MenuEditKind.Kit, MatchKitChoice.NetPayload(side, kit))); return; }
        }
        if (Music is { } tune)
        {
            if (lobby.Music[side] == tune && lobby.Tracks[side] == Track) Music = null;
            else
            {
                byte[] payload = new byte[2 + Track.Length];
                payload[0] = (byte)side;
                payload[1] = tune;
                System.Text.Encoding.ASCII.GetBytes(Track).CopyTo(payload, 2);
                Send(lobby, () => Client.Edit(MenuEditKind.Music, payload));
                return;
            }
        }
        if (Ready is { } ready)
        {
            if (slot.Ready == ready || inBreak && !ready) Ready = null;
            else if (inBreak) Send(lobby, () => Client.Command(MatchCommands.EndBreak(lobby.Config)));
            else Send(lobby, () => Client.Request(ready ? LobbyAction.Ready : LobbyAction.NotReady));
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
