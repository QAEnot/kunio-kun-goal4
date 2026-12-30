using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Net.Lobbies
{
    /// <summary>Server-owned roster and edit permissions around Core's validated configuration copy.</summary>
    internal static class ConfigEdit
    {
        // The sender supplies settings, never human assignments, team IDs or per-position levels.
        public static MatchConfig Settings(MatchConfig c, MatchConfig from, int? hostTeam = null) =>
            from.With(humans0: c.Humans(0), humans1: c.Humans(1), hostTeam: hostTeam,
                team0: c.Team(0), team1: c.Team(1), lineup0: c.Lineup(0), lineup1: c.Lineup(1),
                botSpeed1: from.BotSpeed, botLevels: c.BotLevels);

        // A competitive fixture with Japan on the left. Keep room timing, AI, weather and skill settings.
        public static MatchConfig Career(MatchConfig c, int rival) =>
            c.With(humans1: 0, mode: MatchMode.Minibattle, overtime: false, penalties: true, hostTeam: 0,
                selectSwitch: false, team0: Kunio.Game.Core.Flow.Teams.Japan1, team1: rival,
                autobanCount: 0, allowSameTeam: false, lineup1: TeamLineup.Default(1, 0),
                botSpeed1: c.BotSpeed, botLevels: default(BotLevels));

        public static MatchConfig Lineup(MatchConfig c, int team, TeamLineup lineup) =>
            team == 0 ? c.With(lineup0: lineup) : c.With(lineup1: lineup);

        /// <summary>The team's line-up with another captain (a human number of that team).</summary>
        public static MatchConfig Captain(MatchConfig c, int team, byte captain)
        {
            TeamLineup l = c.Lineup(team);
            return Lineup(c, team, new TeamLineup(l.Formation, l.Characters, l.Controllers, captain));
        }

        public static MatchConfig AddHuman(MatchConfig c, int team, int position, byte number)
        {
            var old = c.Lineup(team);
            byte[] controllers = old.Controllers.ToArray();
            controllers[position] = number;
            var lineup = new TeamLineup(old.Formation, old.Characters, controllers, old.Captain);
            return c.With(humans0: c.Humans(0) + (1 - team), humans1: c.Humans(1) + team,
                lineup0: team == 0 ? lineup : null, lineup1: team == 1 ? lineup : null);
        }

        public static MatchConfig Bots(MatchConfig c, int team, ReadOnlySpan<byte> levels) =>
            c.With(botLevels: c.BotLevels.WithTeam(team, levels));
    }
}
