using System.Text;
using System.Text.Json;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Server.Admin;

namespace Kunio.Game.Server.Admin;

/// <summary>What the server tells about itself in <c>GET /api/status</c> (docs/ADMIN.md §4).</summary>
public sealed class AdminServerInfo
{
    public string Version { get; init; } = "";
    public int Protocol { get; init; }

    /// <summary>The UTC time of clock 0 (the snapshots' millisecond times count from it).</summary>
    public DateTime StartedAt { get; init; }
    public int Port { get; init; }
    public string Content { get; init; } = "";
    public string GameplayHash { get; init; } = "";

    /// <summary>The allowlist's entries now; null without an allowlist.</summary>
    public Func<int?> Allowlist { get; init; } = () => null;

    /// <summary>The bans now (E29.f); null when the server keeps none.</summary>
    public Func<int?> Bans { get; init; } = () => null;

    /// <summary>E29.i: the running countdown ("shutdown" or "restart", its UTC end), null without one.</summary>
    public Func<(string Kind, DateTime At)?> Countdown { get; set; } = () => null;
}

/// <summary>
/// E29.e: the JSON of docs/ADMIN.md §4, written by hand with <see cref="Utf8JsonWriter"/> (no reflection): camelCase names,
/// lower-case enumerations, UTC ISO-8601 times, durations in ms, absent values null.
/// </summary>
public static class AdminJson
{
    public static string Status(AdminServerInfo server, RoomSnapshot room) => Write(w => WriteStatus(w, server, room));

    public static string Players(AdminServerInfo server, RoomSnapshot room) => Write(w => WritePlayers(w, server, room));

    public static string Log(IReadOnlyList<AdminLogLine> lines, long next) => Write(w =>
    {
        w.WriteStartObject();
        w.WriteStartArray("lines");
        foreach (AdminLogLine l in lines) LogLine(w, l);
        w.WriteEndArray();
        w.WriteNumber("next", next);
        w.WriteEndObject();
    });

    public static string LogLine(AdminLogLine line) => Write(w => LogLine(w, line));

    /// <summary>The events stream's snapshot: <c>{ "status": …, "players": … }</c>.</summary>
    public static string Snapshot(AdminServerInfo server, RoomSnapshot room) => Write(w =>
    {
        w.WriteStartObject();
        w.WritePropertyName("status");
        WriteStatus(w, server, room);
        w.WritePropertyName("players");
        WritePlayers(w, server, room);
        w.WriteEndObject();
    });

    public static string Error(string code, string message) => Write(w =>
    {
        w.WriteStartObject();
        w.WriteString("error", code);
        w.WriteString("message", message);
        w.WriteEndObject();
    });

    public static string Ok(Action<Utf8JsonWriter>? extra = null) => Write(w =>
    {
        w.WriteStartObject();
        w.WriteBoolean("ok", true);
        extra?.Invoke(w);
        w.WriteEndObject();
    });

    public static string Bans(Banlist bans) => Write(w =>
    {
        w.WriteStartArray();
        for (int i = 0; i < bans.Bans.Count; i++)
        {
            Ban b = bans.Bans[i];
            w.WriteStartObject();
            w.WriteNumber("id", i + 1);
            w.WriteString("kind", b.Kind);
            w.WriteString("value", b.Value);
            if (b.Expires is DateTime e) w.WriteString("expires", Time(e)); else w.WriteNull("expires");
            w.WriteString("reason", b.Reason);
            w.WriteEndObject();
        }

        w.WriteEndArray();
    });

    public static string Allowlist(bool enabled, IReadOnlyList<string> lines) => Write(w =>
    {
        w.WriteStartObject();
        w.WriteBoolean("enabled", enabled);
        w.WriteStartArray("lines");
        foreach (string l in lines) w.WriteStringValue(l);
        w.WriteEndArray();
        w.WriteEndObject();
    });

    public static void Ids(Utf8JsonWriter w, string name, IEnumerable<int> ids)
    {
        w.WriteStartArray(name);
        foreach (int id in ids) w.WriteNumberValue(id);
        w.WriteEndArray();
    }

    /// <summary>An enumeration value as JSON shows it: the name with a lower-case first letter (TeamSelect → teamSelect).</summary>
    public static string Name<T>(T value) where T : struct, Enum
    {
        string s = value.ToString();
        return s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];
    }

    private static void LogLine(Utf8JsonWriter w, AdminLogLine l)
    {
        w.WriteStartObject();
        w.WriteNumber("seq", l.Seq);
        w.WriteString("time", Time(l.Time));
        w.WriteString("text", l.Text);
        w.WriteEndObject();
    }

    private static void WriteStatus(Utf8JsonWriter w, AdminServerInfo server, RoomSnapshot room)
    {
        w.WriteStartObject();
        w.WriteStartObject("server");
        w.WriteString("version", server.Version);
        w.WriteNumber("protocol", server.Protocol);
        w.WriteString("startedAt", Time(server.StartedAt));
        w.WriteNumber("uptimeMs", room.TakenAtMs);
        w.WriteNumber("port", server.Port);
        w.WriteString("content", server.Content);
        w.WriteString("gameplayHash", server.GameplayHash);
        Number(w, "allowlist", server.Allowlist());
        Number(w, "bans", server.Bans());
        if (server.Countdown() is (string kind, DateTime at))                           // E29.i
        {
            w.WriteString("shutdownAt", Time(at));
            w.WriteString("shutdownKind", kind);
        }
        else w.WriteNull("shutdownAt");
        w.WriteEndObject();

        int connected = room.Players.Count(p => p.KeptUntilMs < 0);
        w.WriteStartObject("room");
        w.WriteNumber("id", room.RoomId);
        w.WriteString("name", room.RoomName);
        w.WriteString("phase", Name(room.Phase));
        w.WriteNumber("revision", room.Revision);
        w.WriteBoolean("locked", room.Locked);
        w.WriteNumber("maxPlayers", room.MaxPlayers);
        Number(w, "hostPlayerId", room.HostPlayerId == 0 ? null : room.HostPlayerId);
        w.WriteNumber("players", connected);
        w.WriteNumber("humans", room.Players.Count(p => p.KeptUntilMs < 0 && p.Number != 0));
        w.WriteNumber("spectators", room.Players.Count(p => p.KeptUntilMs < 0 && p.Role == PlayerRole.Spectator));
        w.WriteNumber("keptSlots", room.Players.Count(p => p.KeptUntilMs >= 0));
        Settings(w, room.Config);
        w.WriteStartArray("teams");
        for (int t = 0; t < 2; t++)
        {
            TeamSnapshot team = room.Team(t);
            w.WriteStartObject();
            w.WriteNumber("team", team.Team);
            if (team.Team >= 0 && team.Team < TeamRegistry.ClassicNames.Count) w.WriteString("name", TeamRegistry.ClassicNames[team.Team]);
            else w.WriteNull("name");
            Number(w, "captain", team.Captain == 0 ? null : team.Captain);
            w.WriteBoolean("ready", team.Ready);
            w.WriteStartObject("kit");
            w.WriteNumber("field", team.Kit.Field);
            w.WriteNumber("keeper", team.Kit.Keeper);
            w.WriteEndObject();
            w.WriteEndObject();
        }

        w.WriteEndArray();
        w.WriteStartObject("series");
        w.WriteNumber("games", room.Games);
        w.WriteStartArray("wins");
        w.WriteNumberValue(room.Wins(0));
        w.WriteNumberValue(room.Wins(1));
        w.WriteEndArray();
        w.WriteEndObject();
        w.WriteEndObject();

        if (room.Match is MatchSnapshot m)
        {
            w.WriteStartObject("match");
            w.WriteNumber("step", m.Step);
            w.WriteBoolean("paused", m.Paused);
            w.WriteBoolean("breakHeld", m.BreakHeld);
            w.WriteStartArray("teamWaits");
            w.WriteBooleanValue(m.TeamWaits(0));
            w.WriteBooleanValue(m.TeamWaits(1));
            w.WriteEndArray();
            Number(w, "half", m.Clock?.Half);
            Number(w, "clockSeconds", m.Clock?.Seconds);
            if (m.Clock is { } c)
            {
                w.WriteStartArray("score");
                w.WriteNumberValue(c.Score0);
                w.WriteNumberValue(c.Score1);
                w.WriteEndArray();
            }
            else w.WriteNull("score");

            w.WriteNumber("lateInputs", m.LateInputs);
            w.WriteNumber("resyncs", m.Resyncs);
            w.WriteEndObject();
        }
        else w.WriteNull("match");

        w.WriteEndObject();
    }

    private static void Settings(Utf8JsonWriter w, MatchConfig c)
    {
        w.WriteStartObject("settings");
        w.WriteString("mode", Name(c.Mode));
        w.WriteNumber("halfSeconds", c.HalfSeconds);
        w.WriteBoolean("overtime", c.Overtime);
        w.WriteNumber("overtimeSeconds", c.OvertimeSeconds);
        w.WriteBoolean("penalties", c.Penalties);
        w.WriteString("botSpeed", Name(c.BotSpeed));
        w.WriteNumber("humidity", c.Humidity);
        w.WriteNumber("rain", c.Rain);
        w.WriteNumber("wind", c.Wind);
        w.WriteString("surface", Name(c.Surface));
        w.WriteNumber("lightning", c.Lightning);
        w.WriteNumber("tornado", c.Tornado);
        w.WriteBoolean("autoban", c.Autoban);
        w.WriteNumber("autobanCount", c.AutobanCount);
        w.WriteBoolean("captainMayMoveHumans", c.CaptainMayMoveHumans);
        w.WriteBoolean("allowSameTeam", c.AllowSameTeam);
        w.WriteString("view", Name(c.ViewRule));
        w.WriteString("shots", Name(c.ShotRule));
        w.WriteString("skills", Name(c.SkillRule));
        w.WriteBoolean("goalReplays", c.GoalReplays);
        w.WriteNumber("replaySeconds", c.ReplaySeconds);
        w.WriteNumber("replaySlowdown", c.ReplaySlowdown);
        w.WriteNumber("winTarget", c.WinTarget);
        w.WriteNumber("simulationFps", c.SimulationFps);
        w.WriteEndObject();
    }

    private static void WritePlayers(Utf8JsonWriter w, AdminServerInfo server, RoomSnapshot room)
    {
        w.WriteStartArray();
        foreach (PlayerSnapshot p in room.Players)
        {
            w.WriteStartObject();
            w.WriteNumber("id", p.Id);
            w.WriteString("name", p.Name);
            if (p.Address != null) w.WriteString("address", p.Address); else w.WriteNull("address");
            if (p.JoinedAtMs >= 0) w.WriteString("joinedAt", Time(server.StartedAt.AddMilliseconds(p.JoinedAtMs))); else w.WriteNull("joinedAt");
            Number(w, "number", p.Number == 0 ? null : p.Number);
            Number(w, "side", p.Side < 0 ? null : p.Side);
            Number(w, "position", p.Position < 0 ? null : p.Position);
            w.WriteBoolean("captain", p.Captain);
            w.WriteBoolean("host", p.Host);
            w.WriteString("role", Name(p.Role));
            w.WriteString("health", Name(p.Health));
            w.WriteBoolean("waitingToJoin", p.WaitingToJoin);
            w.WriteNumber("rttMs", p.RttMs);
            w.WriteBoolean("packMatches", p.PackMatches);
            if (p.KeptUntilMs >= 0) w.WriteString("keptUntil", Time(server.StartedAt.AddMilliseconds(p.KeptUntilMs))); else w.WriteNull("keptUntil");
            w.WriteEndObject();
        }

        w.WriteEndArray();
    }

    private static void Number(Utf8JsonWriter w, string name, int? value)
    {
        if (value is int v) w.WriteNumber(name, v); else w.WriteNull(name);
    }

    private static string Time(DateTime t) => t.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);

    private static string Write(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream))
            write(w);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
