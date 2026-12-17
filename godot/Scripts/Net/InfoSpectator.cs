using System.Collections.Generic;
using System.Linq;
using Kunio.Client.Boot;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Net;

/// <summary>
/// E30.j (docs/UPDATES.md §5, §6): what an info spectator (a client of another protocol or simulation that declined or could not take
/// the update) reads on the waiting screen from the server's RoomInfo: the room's name, the teams with the score, the half and its
/// clock (header), what the room is doing (the message above the ball), the names under each side's figures, the list and spectator
/// counts and the version note (footer). A field the server did not send is left out. Classic teams are named in this client's language
/// (field 11), others by the server's name (field 4).
/// </summary>
public static class InfoSpectator
{
    public const int ClassicTeams = 14;

    /// <summary>The message above the ball for <paramref name="r"/> (null: the locker room's, <see cref="WaitingScreen.MessageId"/>).</summary>
    public static string? Message(RoomInfoRecord? r, Strings text, string serverVersion)
    {
        if (r == null) return text.Format("net.update.watching", serverVersion);
        return r.Waiting switch
        {
            WaitingReason.TeamSelect or WaitingReason.LockerRoom or WaitingReason.Break => null,
            WaitingReason.Start => text["net.info.start"],
            _ => r.Phase switch
            {
                LobbyPhase.Room => text["net.info.draft"],
                LobbyPhase.Match => text["net.info.match"],
                LobbyPhase.Result => text["net.info.result"],
                _ => null,
            },
        };
    }

    public static string TeamName(RoomInfoRecord r, Strings text, int team)
    {
        if (r.Teams is { } numbers && numbers[team] < ClassicTeams) return text[$"team.{numbers[team]}"];
        return r.TeamNames?[team] ?? "";
    }

    /// <summary>E30.u: the two teams' figures (team 0 left, as the names and the score), in the default kits (RoomInfo has none); a side
    /// is null when the server named no team yet, or a mod team this client lacks: its registry number (field 11) must hold a team of the
    /// name the server sent (field 4), as another client's mods number other teams.</summary>
    public static (LockerFigures? Left, LockerFigures? Right) Figures(RoomInfoRecord? r) => (Figures(r, 0), Figures(r, 1));

    private static LockerFigures? Figures(RoomInfoRecord? r, int team)
    {
        if (r?.Teams is not { } numbers || numbers[team] == RoomInfoRecord.NoTeam) return null;
        int image = numbers[team];
        if (image >= ClassicTeams)
        {
            if (KunioSession.Content?.Teams.Entries is not { } entries || image >= entries.Count) return null;
            TeamEntry entry = entries[image];
            string name = r.TeamNames?[team] ?? "";
            if (entry.Names is not { } names || !names.Values.Any(n => RoomInfoRecord.Fit(n) == name)) return null;
            image = KunioSession.ArtTeam(entry) is var art and >= 0 ? art : entry.ClassicIndex;
        }
        TeamLineup lineup = new MatchConfig().Lineup(team);
        return new LockerFigures(image, KitPick.Default(team), lineup.Characters[0], lineup.Characters[TeamLineup.Goalkeeper]);
    }

    public static WaitingInfo Info(RoomInfoRecord r, Strings text, string serverVersion)
    {
        var header = new List<string>();
        string phase = r.Phase is LobbyPhase p ? text[$"net.phase.{(int)p}"] : "";
        header.Add(r.RoomName is { Length: > 0 } name ? (phase.Length > 0 ? $"{name}: {phase}" : name) : phase);
        if (r.TeamNames != null || r.Teams != null)
        {
            string a = TeamName(r, text, 0), b = TeamName(r, text, 1);
            header.Add(r.Score is { } s ? $"{a} {s[0]}:{s[1]} {b}" : $"{a} - {b}");
        }
        if (r.Half != null || r.ClockSeconds != null)
        {
            string halfText = r.Half is int h ? text.Format("locker.half", h) : "";
            string clock = r.ClockSeconds is int c ? $"{c / 60}:{c % 60:00}" : "";
            header.Add($"{halfText} {clock}".Trim());
        }

        IReadOnlyList<RoomInfoPlayer> people = r.Players ?? new List<RoomInfoPlayer>();
        List<string> Side(int side) => people.Where(x => x.Side == side).OrderByDescending(x => x.Captain)
            .Select(x => x.Name + (x.Captain ? " *" : "") + (x.Dropped ? " (" + text["net.health.3"] + ")" : "")).ToList();
        var footer = new List<string>();
        int list = people.Count(x => x.Side == RoomInfoPlayer.ListSide);
        if (r.Spectators != null || list > 0) footer.Add(text.Format("net.info.people", list, r.Spectators ?? 0));
        footer.Add(text.Format("net.info.version", r.GameVersion ?? serverVersion));
        return new WaitingInfo(header, Side(0), Side(1), footer);
    }
}
