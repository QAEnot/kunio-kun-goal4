using System.Text.Json;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core;

namespace Kunio.Game.Server.Admin;

/// <summary>
/// E29.f: <c>PUT /api/room/settings</c>: any subset of the settings fields of docs/ADMIN.md §4 over the room's config. Throws
/// <see cref="ArgumentException"/> for an unknown field, a wrong type or a value <see cref="MatchConfig"/> refuses.
/// </summary>
public static class AdminSettings
{
    public static MatchConfig Apply(MatchConfig c, JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object) throw new ArgumentException("the body is a JSON object");
        MatchMode mode = c.Mode;
        bool overtime = c.Overtime, penalties = c.Penalties, autoban = c.Autoban, captainMayMove = c.CaptainMayMoveHumans, sameTeam = c.AllowSameTeam;
        int half = c.HalfSeconds, overtimeSeconds = c.OvertimeSeconds, humidity = c.Humidity, rain = c.Rain, wind = c.Wind;
        int lightning = c.Lightning, tornado = c.Tornado, autobanCount = c.AutobanCount;
        BotSpeed bots = c.BotSpeed;
        FieldSurface surface = c.Surface;
        ClassicViewRule view = c.ViewRule;
        ShotRule shots = c.ShotRule;
        bool goalReplays = c.GoalReplays;
        int replaySeconds = c.ReplaySeconds, replaySlowdown = c.ReplaySlowdown;
        SkillRule skills = c.SkillRule;
        int simulationFps = c.SimulationFps, winTarget = c.WinTarget;
        foreach (JsonProperty p in body.EnumerateObject())
        {
            JsonElement v = p.Value;
            switch (p.Name)
            {
                case "mode": mode = Enum<MatchMode>(p); break;
                case "halfSeconds": half = Int(p); break;
                case "overtime": overtime = Bool(p); break;
                case "overtimeSeconds": overtimeSeconds = Int(p); break;
                case "penalties": penalties = Bool(p); break;
                case "botSpeed": bots = Enum<BotSpeed>(p); break;
                case "humidity": humidity = Int(p); break;
                case "rain": rain = Int(p); break;
                case "wind": wind = Int(p); break;
                case "surface": surface = Enum<FieldSurface>(p); break;
                case "lightning": lightning = Int(p); break;
                case "tornado": tornado = Int(p); break;
                case "autoban": autoban = Bool(p); break;
                case "autobanCount": autobanCount = Int(p); break;
                case "captainMayMoveHumans": captainMayMove = Bool(p); break;
                case "allowSameTeam": sameTeam = Bool(p); break;
                case "view": view = Enum<ClassicViewRule>(p); break;
                case "shots": shots = Enum<ShotRule>(p); break;
                case "winTarget": winTarget = Int(p); break;
                case "simulationFps": simulationFps = Int(p); break;
                case "goalReplays": goalReplays = Bool(p); break;
                case "replaySeconds": replaySeconds = Int(p); break;
                case "replaySlowdown": replaySlowdown = Int(p); break;
                case "skills": skills = Enum<SkillRule>(p); break;
                default: throw new ArgumentException($"unknown field '{p.Name}'");
            }
        }

        // Only the settings matter (ConfigEdit.Settings keeps the room's humans, teams and line-ups).
        return new MatchConfig(humans0: 0, humans1: 0, mode: mode, overtime: overtime, overtimeSeconds: overtimeSeconds, penalties: penalties,
            hostTeam: c.HostTeam, selectSwitch: c.SelectSwitch, halfSeconds: half, botSpeed: bots, humidity: humidity, rain: rain, wind: wind,
            surface: surface, lightning: lightning, tornado: tornado, autoban: autoban, autobanCount: autobanCount,
            captainMayMoveHumans: captainMayMove, allowSameTeam: sameTeam, viewRule: view, shotRule: shots, skillRule: skills, simulationFps: simulationFps, winTarget: winTarget, goalReplays: goalReplays,
            replaySeconds: replaySeconds, replaySlowdown: replaySlowdown);
    }

    private static int Int(JsonProperty p) =>
        p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetInt32(out int v) ? v : throw new ArgumentException($"'{p.Name}' is a whole number");

    private static bool Bool(JsonProperty p) =>
        p.Value.ValueKind is JsonValueKind.True or JsonValueKind.False ? p.Value.GetBoolean() : throw new ArgumentException($"'{p.Name}' is true or false");

    private static T Enum<T>(JsonProperty p) where T : struct, Enum
    {
        if (p.Value.ValueKind == JsonValueKind.String)
            foreach (T value in System.Enum.GetValues<T>())
                if (AdminJson.Name(value) == p.Value.GetString()) return value;
        throw new ArgumentException($"'{p.Name}' is one of {string.Join(", ", System.Enum.GetValues<T>().Select(AdminJson.Name))}");
    }
}
