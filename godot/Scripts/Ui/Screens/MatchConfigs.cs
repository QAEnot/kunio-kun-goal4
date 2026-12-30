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
        MatchConfig Make(TeamLineup? first, TeamLineup? second) => c.With(
            humans0: humans0, humans1: humans1, mode: mode, overtime: overtime, penalties: penalties,
            hostTeam: hostTeam, selectSwitch: selectSwitch, team0: team0, team1: team1, autobanCount: autobanCount,
            halfSeconds: halfSeconds, botSpeed: botSpeed, humidity: humidity, rain: rain, wind: wind,
            surface: surface, lightning: lightning, tornado: tornado, lineup0: first, lineup1: second,
            viewRule: viewRule, shotRule: shotRule, skillRule: skillRule, simulationFps: simulationFps,
            winTarget: winTarget, goalReplays: goalReplays, replaySeconds: replaySeconds,
            replaySlowdown: replaySlowdown, botSpeed1: botSpeed1);
        try { return Make(lineup0, lineup1); }
        catch (ArgumentException e) when (e.ParamName is "lineup0" or "lineup1")
        {
            // The local menu can recover from a stale saved lineup. Server edits must fail validation.
            return Make(TeamLineup.Default(0, humans0 ?? c.Humans(0)), TeamLineup.Default(1, humans1 ?? c.Humans(1)));
        }
    }
}
