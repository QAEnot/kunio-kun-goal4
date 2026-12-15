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

    private static string NameOf(IReadOnlyList<PlayerEntry> players, int playerId)
    {
        foreach (PlayerEntry p in players)
            if (p.PlayerId == playerId) return p.Name;
        return "#" + playerId;
    }
}
