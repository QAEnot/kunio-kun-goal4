using System.Collections.Generic;
using System.Linq;
using Kunio.Client.Boot;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>
/// Spectators and unassigned clients wait while seated players follow their team.
/// Content downloads still take precedence over the menu.
/// </summary>
public static class NetWaiting
{
    public enum Kind { None, Teams, Locker, Start, Mods }

    /// <summary>What <paramref name="c"/> waits for now (<see cref="Kind.None"/>: it has a screen of its own).</summary>
    public static Kind Of(NetClient c, bool downloading)
    {
        if (downloading) return Kind.Mods;
        if (c.Lobby is not { } lobby) return Kind.None;
        bool seated = !c.IsSpectator && c.HumanNumber is > 0 and <= LobbyState.Humans;
        return lobby.Phase switch
        {
            LobbyPhase.TeamSelect => seated || c.IsHost && ComputerSide(lobby) ? Kind.None : Kind.Teams,   // the host picks its team
            LobbyPhase.Tactics when !seated && AllReady(lobby) && !lobby.KitClash => Kind.Start,
            LobbyPhase.Tactics => seated ? Kind.None : Kind.Locker,
            _ => Kind.None,
        };
    }

    public static bool IsCaptain(NetClient c, LobbyState lobby) =>
        !c.IsSpectator && c.HumanNumber is > 0 and <= LobbyState.Humans && lobby.Slots[c.HumanNumber - 1].Captain;

    /// <summary>A side without humans: the host steers its team on the team select screen (E20.l), captain or not.</summary>
    public static bool ComputerSide(LobbyState lobby)
    {
        MatchConfig config = lobby.Config;
        return config.Humans(0) == 0 || config.Humans(1) == 0;
    }

    /// <summary>Every human in a slot is ready (and there is one): the host starts the match (<see cref="LobbyScreen"/>).</summary>
    public static bool AllReady(LobbyState lobby)
    {
        bool any = false;
        foreach (LobbySlot slot in lobby.Slots)
        {
            if (slot.PlayerId == 0) continue;
            if (!slot.Ready) return false;
            any = true;
        }
        return any;
    }

    // E42.f: keep the current actor, the current server revision and any open
    // confirmation in sync. A role can change without rebuilding the screen.
    internal sealed class Hint(NetClient client, UiScreen screen) : UiElement
    {
        public override void Draw(UiCanvas canvas, bool focused)
        {
            if (screen is DraftScreen { Question: true } or LockerRoomScreen { Refused: true }) return;
            int y = screen switch
            {
                DraftScreen => 20,                 // between title and column headings
                CoopScreen => canvas.Height - 9,    // below the local button hint
                LockerRoomScreen => 110,           // above the choice box
                _ => -1,
            };
            if (y >= 0 && Action(client, screen.Text) is { } line)
                canvas.Centred(y, line, UiColors.Tab);
        }
    }

    private static string? Action(NetClient c, Strings text)
    {
        if (c.Lobby is not { } l) return null;
        if (!c.SameGameplay) return text["net.next.pack"];
        var players = c.Players?.Entries;
        string Actor(string key, int id)
        {
            if (id == 0) id = l.HostPlayerId;
            string name = players == null ? "#" + id : NameOf(players, id);
            return text.Format(key, DraftScreen.Short(name, 10));
        }
        bool own = c.HumanNumber is > 0 and <= LobbyState.Humans;
        var draft = l.Draft;
        if (l.Phase == LobbyPhase.Room)
        {
            if (!NetSession.BotsPresent) return text["net.next.bots"];
            if (c.IsSpectator) return text["net.next.watch"];
            if (l.Career is { } season)
            {
                if (season.OfferedBy != 0) return Actor("net.next.offer", season.OfferedTo);
                if (!own) return text["net.next.seat"];
                if (!l.Slots[c.HumanNumber - 1].Ready) return text["net.next.ready"];
                foreach (var slot in l.Slots)
                    if (slot.PlayerId != 0 && !slot.Ready) return Actor("net.next.wait", slot.PlayerId);
                return text["net.next.locker"];
            }
            if (draft.ResetAskedBy >= 0) return null;
            int side = draft.Captain(0) == c.PlayerId ? 0 : draft.Captain(1) == c.PlayerId ? 1 : -1;
            bool Full(int team)
            {
                for (int p = 0; p < LobbyDraft.Positions; p++)
                    if (draft.At(team, p) == 0) return false;
                return true;
            }
            bool unplaced = draft.List.Any(id => players == null || players.Any(p => p.PlayerId == id && p.Matches));
            if (side >= 0 && !draft.Ready(side))
            {
                if (draft.Selected(side) != 0) return text["net.next.place"];
                if (Full(side) || !unplaced) return text["net.next.draft_ready"];
                if (draft.Turn == side || draft.Owed(side) > 0) return text["net.next.pick"];
            }
            if (unplaced && !Full(draft.Turn)) return Actor("net.next.picking", draft.Captain(draft.Turn));
            for (int i = 0; i < 2; i++)
                if (draft.Captain(i) != 0 && !draft.Ready(i)) return Actor("net.next.wait", draft.Captain(i));
            return text["net.next.teams"];
        }
        if (l.Phase == LobbyPhase.TeamSelect)
        {
            for (int side = 0; side < 2; side++)
            {
                int captain = l.Config.Lineup(side).Captain;
                if (l.Series.Pick(side) < 0 || captain != 0 && !l.Slots[captain - 1].Ready)
                    return Actor("net.next.team", captain == 0 ? l.HostPlayerId : l.Slots[captain - 1].PlayerId);
            }
            return text["net.next.locker"];
        }
        if (l.Phase != LobbyPhase.Tactics) return null;
        if (l.KitClash) return text[IsCaptain(c, l) ? "net.next.kit" : "net.next.clash"];
        if (IsCaptain(c, l) && !l.Slots[c.HumanNumber - 1].Ready) return text["net.next.play"];
        foreach (var slot in l.Slots)
            if (slot.Captain && !slot.Ready) return Actor("net.next.captain", slot.PlayerId);
        return text[AllReady(l) ? "net.info.start" : "net.next.sync"];
    }

    /// <summary>Show each side only once picked, including when it took the opponent's previous team.</summary>
    private static LockerFigures? Figures(LobbyState lobby, MatchConfig config, int side)
    {
        if (lobby.SelectedTeam(side) is not { } team) return null;
        int image = team.Look;
        if (team.Number >= MatchConfig.TeamCount && KunioSession.Content?.Teams.Entries is { } entries &&
            team.Number < entries.Count && entries[team.Number].ClassicIndex == team.Look &&
            KunioSession.ArtTeam(entries[team.Number]) is var art and >= 0) image = art;
        TeamLineup lineup = config.Lineup(side);
        return new LockerFigures(image, lobby.Pick(side), lineup.Characters[0], lineup.Characters[TeamLineup.Goalkeeper]);
    }

    /// <summary>A new waiting view for <paramref name="c"/> (filled by <see cref="Fill"/>).</summary>
    public static WaitingView View(NetClient c, Kind kind, Strings text)
    {
        var view = new WaitingView();
        Fill(view, c, kind, text);
        return view;
    }

    /// <summary>The message, the progress and the room's lines for <paramref name="kind"/> now (each frame).</summary>
    public static void Fill(WaitingView view, NetClient c, Kind kind, Strings text)
    {
        if (c.Lobby is { } lobby)
        {
            MatchConfig config = lobby.Config;
            int host = config.HostTeam;
            view.SetFigures(Figures(lobby, config, host), Figures(lobby, config, host ^ 1));
        }
        else view.SetFigures(null, null);
        var download = NetSession.Download;
        view.Message = kind switch
        {
            Kind.Mods => text["net.mods.downloading"],
            Kind.Start => text["net.info.start"],
            Kind.Teams or Kind.Locker => Action(c, text),
            _ => null,
        };
        view.Progress = kind == Kind.Mods && download != null ? (download.Received, download.Total) : null;
        view.Info = kind == Kind.Mods ? null : Info(c, text);
    }

    /// <summary>The room and its phase above, each side's humans (the captain first, «*») under its figures.</summary>
    public static WaitingInfo? Info(NetClient c, Strings text)
    {
        if (c.Lobby is not { } lobby) return null;
        var header = new List<string> { $"{lobby.RoomName}: {text[$"net.phase.{(int)lobby.Phase}"]}" };
        int host = lobby.Config.HostTeam;
        var sides = new[] { new List<string>(), new List<string>() };
        IReadOnlyList<PlayerEntry> players = c.Players?.Entries ?? new List<PlayerEntry>();
        for (int i = 0; i < lobby.Slots.Count; i++)
        {
            LobbySlot slot = lobby.Slots[i];
            if (slot.PlayerId == 0) continue;
            List<string> side = sides[NetSession.SideOf(i + 1) == host ? 0 : 1];
            int ms = c.PingMs(slot.PlayerId);
            string suffix = (slot.Captain ? " * " : " ") + (ms < 0 ? "-" : ms + text["net.ping.unit"]);
            string line = DraftScreen.Short(NameOf(players, slot.PlayerId), System.Math.Max(1, 15 - suffix.Length)) + suffix;
            if (slot.Captain) side.Insert(0, line);
            else side.Add(line);
        }
        return new WaitingInfo(header, sides[0], sides[1], new List<string>());
    }

    public static string NameOf(IReadOnlyList<PlayerEntry> players, int playerId)
    {
        foreach (PlayerEntry p in players)
            if (p.PlayerId == playerId) return p.Name;
        return "#" + playerId;
    }
}
