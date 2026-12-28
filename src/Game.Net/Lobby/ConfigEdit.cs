using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Net.Lobbies
{
    /// <summary>Copies of an immutable <see cref="MatchConfig"/> with parts replaced (the lobby edits it step by step). The client's
    /// screens have the same helper (`godot/Scripts/Ui/Screens/MatchConfigs.cs`); this one is engine-free.</summary>
    internal static class ConfigEdit
    {
        /// <summary>The settings of <paramref name="from"/> (mode, lengths, weather, flags, autoban, view rule, shot rule, skill rule); humans, teams and
        /// line-ups of <paramref name="c"/>.</summary>
        public static MatchConfig Settings(MatchConfig c, MatchConfig from) => new MatchConfig(
            c.Humans(0), c.Humans(1), from.Mode, from.Overtime, from.OvertimeSeconds, from.Penalties, from.HostTeam, from.SelectSwitch,
            from.HalfSeconds, from.BotSpeed, from.Humidity, from.Rain, from.Wind, from.Surface, from.Lightning, from.Tornado,
            c.Team(0), c.Team(1), from.Autoban, from.AutobanCount, from.CaptainMayMoveHumans, from.AllowSameTeam, from.ViewRule,
            c.Lineup(0), c.Lineup(1), from.ShotRule, from.SkillRule, from.SimulationFps, from.WinTarget, from.GoalReplays, from.ReplaySeconds, from.ReplaySlowdown);

        /// <summary>New human counts; a team whose count changed gets the default line-up.</summary>
        public static MatchConfig Humans(MatchConfig c, int humans0, int humans1) => Make(c, humans0, humans1, c.Team(0), c.Team(1),
            humans0 == c.Humans(0) ? c.Lineup(0) : TeamLineup.Default(0, humans0),
            humans1 == c.Humans(1) ? c.Lineup(1) : TeamLineup.Default(1, humans1));

        // A competitive fixture with Japan on the left. Keep room timing, AI, weather and skill settings.
        public static MatchConfig Career(MatchConfig c, int rival) => new MatchConfig(
            c.Humans(0), 0, MatchMode.Minibattle, false, c.OvertimeSeconds, true, 0, false, c.HalfSeconds, c.BotSpeed,
            c.Humidity, c.Rain, c.Wind, c.Surface, c.Lightning, c.Tornado, Kunio.Game.Core.Flow.Teams.Japan1, rival, false, 0,
            c.CaptainMayMoveHumans, false, c.ViewRule, c.Lineup(0), null, c.ShotRule, c.SkillRule, c.SimulationFps, c.WinTarget, c.GoalReplays, c.ReplaySeconds, c.ReplaySlowdown);

        public static MatchConfig Teams(MatchConfig c, int team0, int team1) =>
            Make(c, c.Humans(0), c.Humans(1), team0, team1, c.Lineup(0), c.Lineup(1));

        public static MatchConfig Lineup(MatchConfig c, int team, TeamLineup lineup) => Make(c, c.Humans(0), c.Humans(1), c.Team(0),
            c.Team(1), team == 0 ? lineup : c.Lineup(0), team == 1 ? lineup : c.Lineup(1));

        /// <summary>E24: human counts and both line-ups at once (the draft's numbers and controllers).</summary>
        public static MatchConfig People(MatchConfig c, int humans0, int humans1, TeamLineup lineup0, TeamLineup lineup1) =>
            Make(c, humans0, humans1, c.Team(0), c.Team(1), lineup0, lineup1);

        /// <summary>The team's line-up with another captain (a human number of that team).</summary>
        public static MatchConfig Captain(MatchConfig c, int team, byte captain)
        {
            TeamLineup l = c.Lineup(team);
            return Lineup(c, team, new TeamLineup(l.Formation, l.Characters, l.Controllers, captain));
        }

        private static MatchConfig Make(MatchConfig c, int humans0, int humans1, int team0, int team1, TeamLineup lineup0,
            TeamLineup lineup1) => new MatchConfig(
            humans0, humans1, c.Mode, c.Overtime, c.OvertimeSeconds, c.Penalties, c.HostTeam, c.SelectSwitch, c.HalfSeconds, c.BotSpeed,
            c.Humidity, c.Rain, c.Wind, c.Surface, c.Lightning, c.Tornado, team0, team1, c.Autoban, c.AutobanCount,
            c.CaptainMayMoveHumans, c.AllowSameTeam, c.ViewRule, lineup0, lineup1, c.ShotRule, c.SkillRule, c.SimulationFps, c.WinTarget, c.GoalReplays, c.ReplaySeconds, c.ReplaySlowdown,
            humans0 == 0 && humans1 == 0 ? c.BotSpeed1 : c.BotSpeed);
    }
}
