using System.Collections.Generic;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>
/// E25.r: the waiting screen of a held half break (developer's review 2026-12-15: "in the game's style"), on the room's info screen
/// (<see cref="RoomInfoScreen"/>): each human captain ready or still in the locker room (the slot's Ready, E25.q), the humans who are
/// not here (Players health, NETPLAY.md §10) with the rule and the own vote, and the actions: the vote (only while somebody is absent)
/// and Выйти из комнаты. A ready captain sees it after В игру; every other human for the whole break.
/// <para>E30.l: while nobody is absent (no vote to cast) and for a spectator (no vote at all) the break waits on the waiting screen
/// instead (<see cref="Info"/>: «Перерыв», the half, each captain ready or in the locker room under the side's figures); the vote brings
/// this screen back.</para>
/// </summary>
public static class BreakWait
{
    public const string Vote = "vote", Leave = "leave";

    /// <param name="vote">This client's vote in the break: null none, true wait, false play on.</param>
    public static void Fill(RoomInfoScreen info, NetClient client, Strings text, bool? vote)
    {
        info.Title = text["net.break_title"];
        var lines = new List<RoomInfoScreen.Line>();
        var actions = new List<(string, string)>();
        LobbyState? lobby = client.Lobby;
        IReadOnlyList<PlayerEntry> players = client.Players?.Entries ?? new List<PlayerEntry>();
        if (lobby != null)
            for (int team = 0; team < 2; team++)
            {
                int number = lobby.Config.Lineup(lobby.Config.HostTeam ^ team).Captain;   // the left side first
                if (number == 0) continue;
                LobbySlot slot = lobby.Slots[number - 1];
                string state = text[slot.Ready ? "net.break_ready" : "net.break_locker"];
                lines.Add(new(text.Format("net.break_captain", NameOf(players, slot.PlayerId), state), slot.Ready ? UiColors.Text : UiColors.Dim));
            }

        bool absent = false;
        foreach (PlayerEntry p in players)
        {
            if (p.Health == 0) continue;
            if (!absent) lines.Add(new(text["net.break_absent"], UiColors.Text));
            absent = true;
            lines.Add(new($"{p.Name} ({text[$"net.health.{p.Health}"]})", UiColors.Used));
        }
        if (absent)
        {
            lines.Add(new(text["net.break_rule"], UiColors.Other));
            if (vote is { } v) lines.Add(new(text.Format("net.break_my_vote", text[v ? "net.break_wait" : "net.break_go_on"]), UiColors.Text));
            if (client.HumanNumber != 0) actions.Add((Vote, text[vote == false ? "net.vote_wait" : "net.vote_go_on"]));
        }
        actions.Add((Leave, text["net.leave_room"]));
        info.Set(lines, actions);
    }

    private static string NameOf(IReadOnlyList<PlayerEntry> players, int playerId) => NetWaiting.NameOf(players, playerId);

    /// <summary>E30.l: this client has a vote to cast: a human, and somebody is not here.</summary>
    public static bool Votes(NetClient client)
    {
        if (client.HumanNumber == 0 || client.IsSpectator) return false;
        foreach (PlayerEntry p in client.Players?.Entries ?? new List<PlayerEntry>())
            if (p.Health != 0) return true;
        return false;
    }

    /// <summary>E30.l: the break on the waiting screen: «Перерыв» and the half above, each side's captain and «готов» / «в
    /// раздевалке» under its figures (the left side is the host team).</summary>
    public static WaitingInfo Info(NetClient client, Strings text, int half)
    {
        var header = new List<string> { text["net.break_title"], text.Format("locker.half", half) };
        var sides = new[] { new List<string>(), new List<string>() };
        IReadOnlyList<PlayerEntry> players = client.Players?.Entries ?? new List<PlayerEntry>();
        if (client.Lobby is { } lobby)
            for (int team = 0; team < 2; team++)
            {
                int number = lobby.Config.Lineup(lobby.Config.HostTeam ^ team).Captain;
                if (number == 0) continue;
                LobbySlot slot = lobby.Slots[number - 1];
                sides[team].Add(NameOf(players, slot.PlayerId) + " *");
                sides[team].Add(text[slot.Ready ? "net.break_ready" : "net.break_locker"]);
            }
        return new WaitingInfo(header, sides[0], sides[1], new List<string>());
    }
}
