using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Server.Admin;

namespace Kunio.Game.Server.Tests.Admin;

/// <summary>E29.f, docs/ADMIN.md §1, §5-6: bans, live config, admin-state.json and the action endpoints.</summary>
public sealed class AdminActionTests
{
    private static (HostOptions Options, string Dir) Options(string confText = "", params string[] cli)
    {
        string dir = Directory.CreateTempSubdirectory("kunio-admin-").FullName;
        string conf = Path.Combine(dir, "server.conf");
        File.WriteAllText(conf, confText);
        File.WriteAllText(Path.Combine(dir, "key.txt"), MemoryRoom.RoomKeyText + "\n");
        File.WriteAllText(Path.Combine(dir, "allow.txt"), "10.0.0.0/8\n");
        Assert.True(HostOptions.TryParse(new[] { "--config", conf, "--key-file", Path.Combine(dir, "key.txt"),
            "--allow", Path.Combine(dir, "allow.txt") }.Concat(cli).ToArray(), out HostOptions o, out string error), error);
        return (o, dir);
    }

    private static LiveConfig Live(HostOptions o, List<string>? log = null) =>
        new(o, RoomKey.FromText(MemoryRoom.RoomKeyText), null, Banlist.Empty, l => log?.Add(l));

    private static async Task<(HttpStatusCode Status, JsonElement Body)> Send(HttpClient http, HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body != null) request.Content = JsonContent.Create(body);
        HttpResponseMessage r = await http.SendAsync(request);
        string text = await r.Content.ReadAsStringAsync();
        return (r.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
    }

    [Fact]
    public void BanlistParsesMatchesAndExpires()
    {
        DateTime now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(Banlist.TryParse("ip 203.0.113.7 # spam\nip 198.51.100.0/24 expires 2026-12-16T13:00:00Z\n\nname Troll\n" +
                                     "name old expires 2026-12-01T00:00:00Z # gone\n", out Banlist? bans, out string error), error);
        Assert.Equal(4, bans!.Bans.Count);
        Assert.Equal("spam", bans.Of(1)!.Reason);
        Assert.True(bans.Blocks(IPAddress.Parse("203.0.113.7"), now));
        Assert.True(bans.Blocks(IPAddress.Parse("::ffff:198.51.100.9"), now));                // mapped IPv4, CIDR
        Assert.False(bans.Blocks(IPAddress.Parse("198.51.100.9"), now.AddHours(2)));         // expired
        Assert.True(bans.Blocks("  troll ", now));                                            // trimmed, any case
        Assert.False(bans.Blocks("old", now));
        Assert.Equal(3, bans.Active(now).Bans.Count);
        Assert.True(Banlist.TryParse(bans.Text(), out Banlist? again, out _));
        Assert.Equal(bans.Text(), again!.Text());
        Assert.Equal(3, bans.Without(2).Bans.Count);

        Assert.False(Banlist.TryParse("ip 1.2.3.4\nip nonsense\n", out _, out error));
        Assert.StartsWith("line 2:", error);
        Assert.False(Banlist.TryParse("user bob\n", out _, out error));
        Assert.Contains("not ip or name", error);
        Assert.False(Banlist.TryParse("ip 1.2.3.4 expires tomorrow\n", out _, out _));
        Assert.False(Banlist.TryMake("name", "two words", null, "", out _, out _));
    }

    [Fact]
    public void AdminStateRoundTripAndPrecedence()
    {
        (HostOptions o, string dir) = Options("name FromConf\nmax-players 20\n");
        LiveConfig live = Live(o);
        Assert.Equal("FromConf", live.RoomName);
        var room = new MemoryRoom();
        Assert.Equal("", live.SetRoom(room.Core, "Ночная", true, 12));
        Assert.Equal("Ночная", room.Core.Lobby.RoomName);
        Assert.True(room.Core.Locked);
        string state = File.ReadAllText(Path.Combine(dir, LiveConfig.StateFile));
        Assert.Contains("\"maxPlayers\": 12", state);
        Assert.Equal("FromConf", File.ReadLines(Path.Combine(dir, "server.conf")).First()[5..]);   // server.conf is not rewritten

        LiveConfig restarted = Live(o);                                                    // admin-state.json over server.conf
        Assert.Equal(("Ночная", 12, true), (restarted.RoomName, restarted.MaxPlayers, restarted.Locked));

        Assert.True(HostOptions.TryParse(new[] { "--config", Path.Combine(dir, "server.conf"), "--name", "FromCli" }, out HostOptions cli, out _));
        LiveConfig withCli = Live(cli);                                                    // the command line over admin-state.json
        Assert.Equal(("FromCli", 12), (withCli.RoomName, withCli.MaxPlayers));

        Assert.Equal("", restarted.ResetState());
        Assert.False(File.Exists(Path.Combine(dir, LiveConfig.StateFile)));
        Assert.Equal("FromConf", Live(o).RoomName);
    }

    /// <summary>E32.f: the room's skill rule: server.conf's `skills` (default hack), the admin settings edit, kept in admin-state.json.</summary>
    [Fact]
    public void SkillRuleOptionAndAdminState()
    {
        Assert.Equal(Kunio.Game.Core.Flow.SkillRule.Hack, Options().Options.Skills);
        Assert.False(HostOptions.TryParse(new[] { "--skills", "maybe" }, out _, out string error));
        Assert.Contains("--skills", error);
        (HostOptions o, string dir) = Options("skills original\n");
        LiveConfig live = Live(o);
        Assert.Equal(Kunio.Game.Core.Flow.SkillRule.Original, live.Skills);
        var room = new MemoryRoom();
        using JsonDocument body = JsonDocument.Parse("{\"skills\": \"hack\"}");
        Assert.Equal("", live.ChangeSettings(room.Core, AdminSettings.Apply(room.Core.Lobby.Config, body.RootElement)));
        Assert.Equal(Kunio.Game.Core.Flow.SkillRule.Hack, room.Core.Lobby.Config.SkillRule);
        Assert.Contains("\"skills\": \"hack\"", File.ReadAllText(Path.Combine(dir, LiveConfig.StateFile)));
        Assert.Equal(Kunio.Game.Core.Flow.SkillRule.Hack, Live(o).Skills);                  // admin-state.json over server.conf
    }

    [Fact]
    public void GoalReplaySettingSurvivesUnrelatedRoomEdits()
    {
        var room = new MemoryRoom();
        var live = Live(Options().Options);
        using var disable = JsonDocument.Parse("{\"goalReplays\":false,\"replaySeconds\":0,\"replaySlowdown\":3}");
        using var rain = JsonDocument.Parse("{\"rain\":2}");
        foreach (var body in new[] { disable, rain })
        {
            Assert.Equal("", live.ChangeSettings(room.Core, AdminSettings.Apply(room.Core.Lobby.Config, body.RootElement)));
            Assert.False(room.Core.Lobby.Config.GoalReplays);
            Assert.Equal((0, 3), (room.Core.Lobby.Config.ReplaySeconds, room.Core.Lobby.Config.ReplaySlowdown));
        }
    }

    [Fact]
    public void SimulationRateOptionAndAdminState()
    {
        Assert.Equal(20, Options().Options.SimulationFps);
        Assert.False(HostOptions.TryParse(new[] { "--simulation-fps", "45" }, out _, out _));
        var (options, _) = Options("simulation-fps 30\n");
        LiveConfig live = Live(options);
        Assert.Equal(30, live.SimulationFps);
        var room = new MemoryRoom();
        using JsonDocument body = JsonDocument.Parse("{\"simulationFps\":60}");
        Assert.Equal("", live.ChangeSettings(room.Core, AdminSettings.Apply(room.Core.Lobby.Config, body.RootElement)));
        Assert.Equal(60, room.Core.Lobby.Config.SimulationFps);
        Assert.Equal(60, Live(options).SimulationFps);
    }

    [Fact]
    public async Task AdminActionEndpointsMapResults()
    {
        await using AdminServer s = await AdminServer.Start();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(s.Http, HttpMethod.Post, "api/players/99/kick", new { reason = "x" })).Status);
        (HttpStatusCode status, JsonElement body) = await Send(s.Http, HttpMethod.Post, "api/room/force-start");
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Equal("refused", body.GetProperty("error").GetString());
        Assert.Contains(s.Log, l => l.StartsWith("admin: POST /api/room/force-start refused: not in tactics"));

        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Put, "api/room/settings", new { halfSeconds = 150, surface = "sand" })).Status);
        Assert.Equal(150, s.OnLoop(r => r.Core.Lobby.Config.HalfSeconds));
        (status, body) = await Send(s.Http, HttpMethod.Put, "api/room/settings", new { halfSeconds = 5 });
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("invalid", body.GetProperty("error").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(s.Http, HttpMethod.Put, "api/room/settings", new { bogus = 1 })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(s.Http, HttpMethod.Post, "api/players/1/captain", new { side = "left" })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Post, "api/players/1/host")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(s.Http, HttpMethod.Put, "api/room", new { locked = true })).Status);   // no live config
    }

    [Fact]
    public async Task AdminBansKickAndRefuse()
    {
        (HostOptions o, string dir) = Options();
        await using AdminServer s = await AdminServer.Start(Live(o));
        (HttpStatusCode status, JsonElement body) = await Send(s.Http, HttpMethod.Post, "api/bans", new { kind = "name", value = "вася", reason = "spam" });
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(1, body.GetProperty("id").GetInt32());
        Assert.Equal(1, body.GetProperty("kicked")[0].GetInt32());
        Assert.Contains("name вася # spam", File.ReadAllText(Path.Combine(dir, LiveConfig.DenyFile)));
        Assert.False(s.OnLoop(r => r.Core.Lobby.HasPlayer(1)));
        Assert.Equal(CloseReason.Banned, s.OnLoop(r => r.Join("Вася").RejectReason));
        Assert.Null(s.OnLoop(r => r.Join("Петя").RejectReason));

        JsonElement list = (await Send(s.Http, HttpMethod.Get, "api/bans")).Body;
        Assert.Equal("name", list[0].GetProperty("kind").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(s.Http, HttpMethod.Post, "api/bans", new { kind = "ip", value = "999.1.1.1" })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Post, "api/bans", new { kind = "ip", value = "10.0.0.0/8", minutes = 5 })).Status);
        Assert.Equal("banned", s.Live!.Refuses(IPAddress.Parse("10.0.0.9")));
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Delete, "api/bans/2")).Status);
        Assert.Null(s.Live.Refuses(IPAddress.Parse("10.0.0.9")));
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Delete, "api/bans/1")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(s.Http, HttpMethod.Delete, "api/bans/1")).Status);
        Assert.Null(s.OnLoop(r => r.Join("Вася").RejectReason));
    }

    [Fact]
    public async Task AdminKeyRotationAllowlistAndRoom()
    {
        (HostOptions o, string dir) = Options();
        await using AdminServer s = await AdminServer.Start(Live(o));
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Post, "api/room/key", new { key = "new-key-2026" })).Status);
        Assert.Equal("new-key-2026\n", File.ReadAllText(Path.Combine(dir, "key.txt")));
        Assert.Equal(CloseReason.BadKey, s.OnLoop(r => r.Join("old", MemoryRoom.RoomKeyText).RejectReason));
        Assert.Equal(HandshakeState.Welcomed, s.OnLoop(r => r.Join("new", "new-key-2026").State));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(s.Http, HttpMethod.Post, "api/room/key", new { key = "" })).Status);
        Assert.DoesNotContain(s.Log, l => l.Contains("new-key-2026"));

        (HttpStatusCode status, JsonElement body) = await Send(s.Http, HttpMethod.Put, "api/allowlist", new { lines = new[] { "192.168.0.0/16", "nonsense" } });
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("line 2", body.GetProperty("message").GetString());
        Assert.Equal("10.0.0.0/8\n", File.ReadAllText(Path.Combine(dir, "allow.txt")));     // refused: the file stays
        (status, body) = await Send(s.Http, HttpMethod.Put, "api/allowlist", new { lines = new[] { "192.168.0.0/16 # lan" } });
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains(1, body.GetProperty("notCovered").EnumerateArray().Select(e => e.GetInt32()));
        Assert.Equal("192.168.0.0/16 # lan", (await Send(s.Http, HttpMethod.Get, "api/allowlist")).Body.GetProperty("lines")[0].GetString());

        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Put, "api/room", new { name = "Вечер", locked = true, maxPlayers = 8 })).Status);
        Assert.Equal(("Вечер", true, 8), s.OnLoop(r => (r.Core.Lobby.RoomName, r.Core.Locked, r.Core.MaxPlayers)));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(s.Http, HttpMethod.Put, "api/room", new { maxPlayers = 40 })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Delete, "api/state")).Status);
        Assert.False(File.Exists(Path.Combine(dir, LiveConfig.StateFile)));
    }
}
