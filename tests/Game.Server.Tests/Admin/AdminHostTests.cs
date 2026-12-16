using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Transport;
using Kunio.Game.Server.Admin;

namespace Kunio.Game.Server.Tests.Admin;

/// <summary>E29.e, docs/ADMIN.md §1-5: the admin host's options, token, log, guard and read endpoints, over loopback HTTP.</summary>
public sealed class AdminHostTests
{
    private const string Token = "test-token-0123456789abcdef", RoomKeyText = "secret-room-key-42";

    /// <summary>A room on a memory network with one welcomed player, ticked by the test.</summary>
    private sealed class MemoryRoom
    {
        public readonly MemoryNetwork Network = new(3);
        public readonly ServerCore Core;
        private readonly MemoryTransport _client;

        public MemoryRoom()
        {
            MemoryTransport server = Network.CreateEndpoint();
            var options = new ServerOptions(RoomKey.FromText(RoomKeyText), "0.9.0", new byte[32], () => Network.Now,
                (_, _) => throw new NotSupportedException()) { RoomName = "Admin test" };
            Core = new ServerCore(server, options);
            _client = Network.CreateEndpoint();
            int peer = Network.Connect(_client, server);
            var handshake = new ClientHandshake(_client, peer, RoomKey.FromText(RoomKeyText), "0.9.0", "Вася", () => Network.Now);
            _client.Connected += _ => handshake.Begin();
            _client.Received += (p, _, data) => handshake.OnReceived(p, data.Span);
            for (int i = 0; i < 200 && handshake.State != HandshakeState.Welcomed; i++) Pump(1);
            Assert.Equal(HandshakeState.Welcomed, handshake.State);
        }

        public void Pump(int ms)
        {
            for (int i = 0; i < ms; i++)
            {
                Network.Advance(1);
                Core.Tick();
                _client.Poll();
            }
        }
    }

    private static async Task<(AdminHost Host, HttpClient Http, MemoryRoom Room)> Start(AdminLog? log = null)
    {
        var room = new MemoryRoom();
        var info = new AdminServerInfo
        {
            Version = "0.9.0", Protocol = 6, StartedAt = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc), Port = 7777,
            Content = "classic@1.0.0", GameplayHash = new string('0', 64), Allowlist = () => 3,
        };
        var host = new AdminHost("127.0.0.1", 0, Token, info, log ?? new AdminLog());
        await host.StartAsync();
        host.Publish(room.Core.AdminSnapshot());
        var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{host.Port}/"), Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        return (host, http, room);
    }

    [Fact]
    public void AdminOptionsParse()
    {
        Assert.True(HostOptions.TryParse(new[] { "--admin-port", "7780", "--admin-bind", "::1", "--admin-token-file", "t.txt" },
            out HostOptions o, out string error), error);
        Assert.Equal(7780, o.AdminPort);
        Assert.Equal("::1", o.AdminBind);
        Assert.Equal("t.txt", o.AdminTokenFile);

        Assert.True(HostOptions.TryParse(Array.Empty<string>(), out o, out _));
        Assert.Null(o.AdminPort);
        Assert.Equal("127.0.0.1", o.AdminBind);
        Assert.Equal("admin-token.txt", o.AdminTokenFile);

        string dir = Directory.CreateTempSubdirectory("kunio-admin-").FullName;
        string config = Path.Combine(dir, "server.conf");
        File.WriteAllText(config, "admin-port 7781\n");
        Assert.True(HostOptions.TryParse(new[] { "--config", config }, out o, out error), error);
        Assert.Equal(7781, o.AdminPort);
        Assert.Equal(Path.Combine(dir, "admin-token.txt"), o.AdminTokenFile);           // next to the config

        Assert.False(HostOptions.TryParse(new[] { "--admin-port", "0" }, out _, out error));
        Assert.Contains("--admin-port", error);
        Assert.False(HostOptions.TryParse(new[] { "--admin-bind", "localhost" }, out _, out error));
        Assert.Contains("--admin-bind", error);
        Assert.Contains("--admin-port", HostOptions.Usage);
    }

    [Fact]
    public void AdminTokenIsCreatedOnceAndNeverLogged()
    {
        string path = Path.Combine(Directory.CreateTempSubdirectory("kunio-admin-").FullName, "admin-token.txt");
        var lines = new List<string>();
        Assert.True(AdminToken.TryLoad(path, lines.Add, out string token, out string error), error);
        Assert.Equal(43, token.Length);
        Assert.Matches("^[A-Za-z0-9_-]+$", token);
        Assert.Single(lines);
        Assert.DoesNotContain(token, lines[0]);
        Assert.Contains(path, lines[0]);
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));

        Assert.True(AdminToken.TryLoad(path, lines.Add, out string again, out _));
        Assert.Equal(token, again);
        Assert.Single(lines);

        File.WriteAllText(path, "short\n");
        Assert.False(AdminToken.TryLoad(path, lines.Add, out _, out error));
        Assert.Contains("shorter than 16", error);
    }

    [Fact]
    public void AdminLogKeepsTheLastLines()
    {
        var log = new AdminLog();
        for (int i = 1; i <= AdminLog.Capacity + 5; i++) log.Add(DateTime.UtcNow, $"line {i}");
        Assert.Equal(AdminLog.Capacity + 5, log.Last);
        IReadOnlyList<AdminLogLine> lines = log.After(0, 3);
        Assert.Equal(new long[] { 6, 7, 8 }, lines.Select(l => l.Seq));                 // the first 5 are gone
        Assert.Equal("line 6", lines[0].Text);
        Assert.Equal(new long[] { AdminLog.Capacity + 5 }, log.After(AdminLog.Capacity + 4, 10).Select(l => l.Seq));
        Assert.Empty(log.After(log.Last, 10));
    }

    [Fact]
    public async Task AdminHostGuardsTokenAndHost()
    {
        (AdminHost host, HttpClient http, _) = await Start();
        await using (host)
        {
            var anonymous = new HttpClient { BaseAddress = http.BaseAddress };
            HttpResponseMessage r = await anonymous.GetAsync("api/status");
            Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
            Assert.Equal("token", JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("error").GetString());
            Assert.Equal("no-store", r.Headers.CacheControl?.ToString());

            var rebinding = new HttpRequestMessage(HttpMethod.Get, "api/status");
            rebinding.Headers.Host = $"evil.example:{host.Port}";
            Assert.Equal(HttpStatusCode.MisdirectedRequest, (await http.SendAsync(rebinding)).StatusCode);

            var localhost = new HttpRequestMessage(HttpMethod.Get, "api/status");
            localhost.Headers.Host = $"localhost:{host.Port}";
            Assert.Equal(HttpStatusCode.OK, (await http.SendAsync(localhost)).StatusCode);

            anonymous.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "wrong-token-wrong-token");
            HttpStatusCode last = HttpStatusCode.OK;
            for (int i = 0; i < 11; i++) last = (await anonymous.GetAsync("api/status")).StatusCode;
            Assert.Equal((HttpStatusCode)429, last);                                    // 1 + 10 wrong tries in the window
        }
    }

    [Fact]
    public async Task AdminHostServesStatusPlayersAndLog()
    {
        var log = new AdminLog();
        log.Add(DateTime.UtcNow, "room 1: player 1 (Вася) joined");
        (AdminHost host, HttpClient http, MemoryRoom room) = await Start(log);
        await using (host)
        {
            string status = await http.GetStringAsync("api/status");
            Assert.DoesNotContain(Token, status);
            Assert.DoesNotContain(RoomKeyText, status);
            JsonElement s = JsonDocument.Parse(status).RootElement;
            Assert.Equal("0.9.0", s.GetProperty("server").GetProperty("version").GetString());
            Assert.Equal(3, s.GetProperty("server").GetProperty("allowlist").GetInt32());
            JsonElement r = s.GetProperty("room");
            Assert.Equal("Admin test", r.GetProperty("name").GetString());
            Assert.Equal("room", r.GetProperty("phase").GetString());
            Assert.Equal(1, r.GetProperty("players").GetInt32());
            Assert.False(r.GetProperty("locked").GetBoolean());
            Assert.Equal("minibattle", r.GetProperty("settings").GetProperty("mode").GetString());
            Assert.Equal(JsonValueKind.Null, s.GetProperty("match").ValueKind);

            JsonElement players = JsonDocument.Parse(await http.GetStringAsync("api/players")).RootElement;
            JsonElement p = Assert.Single(players.EnumerateArray());
            Assert.Equal("Вася", p.GetProperty("name").GetString());
            Assert.StartsWith("10.0.0.", p.GetProperty("address").GetString());
            Assert.True(p.GetProperty("host").GetBoolean());
            Assert.Equal("active", p.GetProperty("health").GetString());
            Assert.EndsWith("Z", p.GetProperty("joinedAt").GetString());

            JsonElement lines = JsonDocument.Parse(await http.GetStringAsync("api/log?after=0&limit=5")).RootElement;
            Assert.Equal("room 1: player 1 (Вася) joined", lines.GetProperty("lines")[0].GetProperty("text").GetString());
            Assert.Equal(2, lines.GetProperty("next").GetInt64());

            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("api/nothing")).StatusCode);
        }
    }

    [Fact]
    public async Task AdminHostEventsDeliverASnapshotAndLogLines()
    {
        var log = new AdminLog();
        (AdminHost host, HttpClient http, _) = await Start(log);
        await using (host)
        {
            using var response = await http.GetAsync("api/events", HttpCompletionOption.ResponseHeadersRead);
            Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            Assert.Equal("event: snapshot", await reader.ReadLineAsync(timeout.Token));
            string data = (await reader.ReadLineAsync(timeout.Token))!;
            Assert.StartsWith("data: ", data);
            JsonElement snapshot = JsonDocument.Parse(data["data: ".Length..]).RootElement;
            Assert.Equal("Admin test", snapshot.GetProperty("status").GetProperty("room").GetProperty("name").GetString());
            Assert.Equal(1, snapshot.GetProperty("players").GetArrayLength());

            log.Add(DateTime.UtcNow, "admin: lock the room");
            string? line;
            do line = await reader.ReadLineAsync(timeout.Token); while (line != null && line != "event: log");
            Assert.Contains("admin: lock the room", await reader.ReadLineAsync(timeout.Token));
        }
    }

    [Fact]
    public async Task AdminQueueRunsOnTheLoopThread()
    {
        (AdminHost host, _, MemoryRoom room) = await Start();
        await using (host)
        {
            int loop = -1, ran = -1;
            using var stop = new CancellationTokenSource();
            var thread = new Thread(() =>
            {
                loop = Environment.CurrentManagedThreadId;
                while (!stop.IsCancellationRequested)
                {
                    room.Pump(1);
                    if (host.Queue.Drain(room.Core) > 0) host.Publish(room.Core.AdminSnapshot());
                    Thread.Sleep(1);
                }
            });
            thread.Start();
            string? result = await host.Queue.Run(core =>
            {
                ran = Environment.CurrentManagedThreadId;
                return core.Admin(Kunio.Game.Net.Server.Admin.AdminAction.Lock(true));
            });
            Assert.Equal("", result);
            Assert.Equal(loop, ran);
            Assert.True(room.Core.Locked);
            stop.Cancel();
            thread.Join();

            Assert.Null(await host.Queue.Run(_ => ""));                                   // nobody drains: timeout
        }
    }
}
