using System;
using System.Linq;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Boot;

internal static class StadiumChoice
{
    internal static StadiumFile? Selected { get; private set; }
    internal static bool Chosen { get; private set; }
    internal static void Choose(StadiumFile? design) { Selected = design; Chosen = true; }
    internal static void Reset() { Selected = null; Chosen = false; }

    internal static StadiumSkin? Skin(StadiumFile? design) => design == null ? null :
        new StadiumSkin(design.Field, design.Stands, design.Colours, design.Pattern);

    internal static string Home(MatchConfig config, int[]? netTeams = null)
    {
        int team = config.HostTeam;
        if (netTeams == null && TeamChoice.Id(config, team) is { } id) return id;
        int index = netTeams?[team] is >= MatchConfig.TeamCount ? netTeams[team] : config.Team(team);
        return KunioSession.Content?.Teams.Entries.ElementAtOrDefault(index)?.StableId ?? "";
    }
}
