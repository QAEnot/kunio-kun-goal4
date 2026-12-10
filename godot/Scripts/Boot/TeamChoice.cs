using Kunio.Game.Content.Text;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Boot;

/// <summary>
/// E7.o: the mod teams picked on team select (docs/CONTENT_PACKS.md §3.19). <see cref="MatchConfig"/> keeps each side's classic team
/// (0-13, the look of the team until E7.g: <see cref="TeamEntry.ClassicIndex"/>); this holds the stable id beside it. A choice applies
/// only while the config's team is still its look, so a config changed elsewhere (network, captures) plays the classic team.
/// </summary>
public static class TeamChoice
{
    private static readonly string?[] Ids = new string?[2];
    private static readonly int[] Looks = { -1, -1 };

    /// <summary>The teams of <paramref name="config"/> (config team 0/1): a mod team's stable id or null for a classic team.</summary>
    public static void Set(MatchConfig config, string? team0, string? team1)
    {
        for (int t = 0; t < 2; t++)
        {
            Ids[t] = t == 0 ? team0 : team1;
            Looks[t] = Ids[t] == null ? -1 : config.Team(t);
        }
    }

    /// <summary>E7.x: the teams of a network match or lobby: <paramref name="modTeams"/> are config teams 0 and 1's registry numbers
    /// (LobbyState/Start <c>ModTeams</c>, -1: the classic team); a number this client's registry does not have, or whose look is not the
    /// config's team, plays the classic team.</summary>
    public static void SetNet(MatchConfig config, int[]? modTeams)
    {
        var ids = new string?[2];
        if (KunioSession.Content?.Teams is { } teams && modTeams is { Length: 2 })
            for (int t = 0; t < 2; t++)
                if (modTeams[t] >= MatchConfig.TeamCount && modTeams[t] < teams.Entries.Count && teams.Entries[modTeams[t]].ClassicIndex == config.Team(t))
                    ids[t] = teams.Entries[modTeams[t]].StableId;
        Set(config, ids[0], ids[1]);
    }

    public static void Clear() => Set(new MatchConfig(), null, null);

    /// <summary>The picked mod team of config team <paramref name="team"/>, or null.</summary>
    public static TeamEntry? Entry(MatchConfig config, int team)
    {
        if (Ids[team] is not { } id || Looks[team] != config.Team(team)) return null;
        return KunioSession.Content?.Teams.Find(id);
    }

    /// <summary>E7.u: the sprite image's team that draws config team <paramref name="team"/>: a mod team's own art, or -1 (its look).</summary>
    public static int ArtTeam(MatchConfig config, int team) => Entry(config, team) is { } e ? KunioSession.ArtTeam(e) : -1;

    /// <summary>E7.u: <see cref="ArtTeam"/>, or the config's classic team.</summary>
    public static int ImageTeam(MatchConfig config, int team) => ArtTeam(config, team) is var a and >= 0 ? a : config.Team(team);

    /// <summary>The stable id of config team <paramref name="team"/>, or null for a classic team.</summary>
    public static string? Id(MatchConfig config, int team) => Entry(config, team)?.StableId;

    /// <summary>The name of config team <paramref name="team"/>.</summary>
    public static string Name(Strings text, MatchConfig config, int team) =>
        Entry(config, team) is { } e ? e.Name(text) : text[$"team.{config.Team(team)}"];

    /// <summary>The records of a match (left = the host's team, as <see cref="MatchStarter.Records"/>), or null when both are classic.</summary>
    public static TeamRecord[]? Records(MatchConfig config, ClassicPrgRom rom)
    {
        TeamEntry? a = Entry(config, config.HostTeam), b = Entry(config, config.HostTeam ^ 1);
        if (a == null && b == null) return null;
        TeamRecord[] records = MatchStarter.Records(config, rom);
        if (a != null) records[0] = a.MatchRecord();
        if (b != null) records[1] = b.MatchRecord();
        return records;
    }
}
