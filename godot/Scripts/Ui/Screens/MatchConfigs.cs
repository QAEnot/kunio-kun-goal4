using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>Copies of a <see cref="MatchConfig"/> with some settings changed (the screens edit the config step by step).</summary>
public static class MatchConfigs
{
    public static MatchConfig With(MatchConfig c, int? humans0 = null, int? humans1 = null, MatchMode? mode = null, bool? overtime = null,
        bool? penalties = null, int? hostTeam = null, bool? selectSwitch = null, int? team0 = null, int? team1 = null, int? autobanCount = null,
        int? halfSeconds = null, BotSpeed? botSpeed = null, int? humidity = null, int? rain = null, int? wind = null, FieldSurface? surface = null,
        int? lightning = null, int? tornado = null, TeamLineup? lineup0 = null, TeamLineup? lineup1 = null, Kunio.Game.Core.ClassicViewRule? viewRule = null,
        ShotRule? shotRule = null, SkillRule? skillRule = null, int? simulationFps = null, int? winTarget = null, bool? goalReplays = null,
        int? replaySeconds = null, int? replaySlowdown = null, BotSpeed? botSpeed1 = null)
    {
        if (c is null) throw new ArgumentNullException(nameof(c));
        int h0 = humans0 ?? c.Humans(0), h1 = humans1 ?? c.Humans(1);
        bool duel = (mode ?? c.Mode) == MatchMode.Minibattle && h0 == 0 && h1 == 0;
        int bans = autobanCount ?? c.AutobanCount;
        TeamLineup? l0 = lineup0 ?? (Humans(c.Lineup(0)) == h0 ? c.Lineup(0) : null), l1 = lineup1 ?? (Humans(c.Lineup(1)) == h1 ? c.Lineup(1) : null);
        MatchConfig Make(TeamLineup? a, TeamLineup? b) => new(h0, h1, mode ?? c.Mode, overtime ?? c.Overtime, c.OvertimeSeconds,
            penalties ?? c.Penalties, hostTeam ?? c.HostTeam, selectSwitch ?? c.SelectSwitch, halfSeconds ?? c.HalfSeconds, botSpeed ?? c.BotSpeed,
            humidity ?? c.Humidity, rain ?? c.Rain, wind ?? c.Wind, surface ?? c.Surface, lightning ?? c.Lightning, tornado ?? c.Tornado, team0 ?? c.Team(0), team1 ?? c.Team(1), bans > 0, bans, c.CaptainMayMoveHumans, c.AllowSameTeam,
            viewRule ?? c.ViewRule, a, b, shotRule ?? c.ShotRule, skillRule ?? c.SkillRule, simulationFps ?? c.SimulationFps, winTarget ?? c.WinTarget, goalReplays ?? c.GoalReplays,
            replaySeconds ?? c.ReplaySeconds, replaySlowdown ?? c.ReplaySlowdown,
            duel ? botSpeed1 ?? botSpeed ?? c.BotSpeed1 : null);
        try { return Make(l0, l1); }
        catch (ArgumentException) { return Make(null, null); }                 // a kept line-up that does not fit: the default ones
    }

    private static int Humans(TeamLineup lineup)
    {
        int n = 0;
        foreach (byte controller in lineup.Controllers) if (controller != TeamLineup.Ai) n++;
        return n;
    }
}
