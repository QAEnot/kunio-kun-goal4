using System.Collections.Generic;
using Kunio.Client.Boot;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>
/// E30.l (docs/UPDATES.md §6): who only waits sees the waiting screen (<see cref="WaitingView"/>: the locker room's figures of both
/// teams, the ball rolling in place, «Команды в раздевалках делают что то важное») instead of the captains' screens: a client that is
/// not a captain (a player without the captaincy, a list player, a spectator) in Team select (not the host while a side has no humans:
/// it picks that side's team) and in the locker room, everybody but a
/// host captain once every human is ready and the host is about to start, and anybody while the room's mods download (E7.w, with the
/// progress line). <see cref="LobbyScreen"/> shows it; <see cref="NetSmoke"/> builds the same view for its non-captain "three".
/// </summary>
public static class NetWaiting
{
    public enum Kind { None, Teams, Locker, Start, Mods }

    /// <summary>What <paramref name="c"/> waits for now (<see cref="Kind.None"/>: it has a screen of its own).</summary>
    public static Kind Of(NetClient c, bool downloading)
    {
        if (downloading) return Kind.Mods;
        if (c.Lobby is not { } lobby) return Kind.None;
        bool captain = IsCaptain(c, lobby);
        return lobby.Phase switch
        {
            LobbyPhase.TeamSelect => captain || c.IsHost && ComputerSide(lobby) ? Kind.None : Kind.Teams,   // the host picks its team
            LobbyPhase.Tactics when AllReady(lobby) && !lobby.KitClash && (!captain || !c.IsHost) => Kind.Start,
            LobbyPhase.Tactics => captain ? Kind.None : Kind.Locker,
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
            _ => null,                                                          // wait.locker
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
            string name = NameOf(players, slot.PlayerId);
            if (slot.Captain) side.Insert(0, name + " *");
            else side.Add(name);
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
