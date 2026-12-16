using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Kunio.Game.Net.Messages;
using Kunio.Game.Server.Admin;

namespace Kunio.Game.Server.Tests.Admin;

/// <summary>E29.i, docs/ADMIN.md §5, §9: notices, the shutdown and restart countdowns.</summary>
public sealed class AdminNoticeTests
{
    private static async Task<(HttpStatusCode Status, JsonElement Body)> Send(HttpClient http, HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body != null) request.Content = JsonContent.Create(body);
        HttpResponseMessage r = await http.SendAsync(request);
        string text = await r.Content.ReadAsStringAsync();
        return (r.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
    }

    private static List<(string Name, ServerNotice Notice)> Notices(AdminServer s) => s.OnLoop(r =>
        r.Got.Where(g => g.Message is ServerNotice).Select(g => (g.Name, (ServerNotice)g.Message)).ToList());

    private static async Task Until(Func<bool> done)
    {
        for (int i = 0; i < 500 && !done(); i++) await Task.Delay(10);
        Assert.True(done());
    }

    [Fact]
    public async Task AdminNoticeReachesEveryPeer()
    {
        await using AdminServer s = await AdminServer.Start();
        s.OnLoop(r => r.Join("Петя"));
        s.OnLoop(r => { r.Got.Clear(); return 0; });

        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Post, "api/notice", new { text = "Рестарт в 20:00" })).Status);
        await Until(() => Notices(s).Count == 2);
        Assert.All(Notices(s), n => Assert.Equal((NoticeKind.Info, 0, "Рестарт в 20:00"), (n.Notice.Kind, n.Notice.Seconds, n.Notice.Text)));
        Assert.Equal(new[] { "Вася", "Петя" }, Notices(s).Select(n => n.Name).OrderBy(n => n).ToArray());

        Assert.Equal(HttpStatusCode.BadRequest, (await Send(s.Http, HttpMethod.Post, "api/notice", new { text = " " })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(s.Http, HttpMethod.Post, "api/notice", new { text = new string('я', 65) })).Status);
    }

    [Fact]
    public async Task AdminShutdownCountsDownAndCancels()
    {
        await using AdminServer s = await AdminServer.Start();
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(s.Http, HttpMethod.Post, "api/shutdown", new { seconds = 601 })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(s.Http, HttpMethod.Delete, "api/shutdown")).Status);

        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Post, "api/shutdown", new { seconds = 120 })).Status);
        JsonElement server = (await Send(s.Http, HttpMethod.Get, "api/status")).Body.GetProperty("server");
        Assert.Equal("shutdown", server.GetProperty("shutdownKind").GetString());
        Assert.True(DateTime.Parse(server.GetProperty("shutdownAt").GetString()!).ToUniversalTime() > DateTime.UtcNow.AddSeconds(100));
        await Until(() => Notices(s).Any(n => n.Notice.Kind == NoticeKind.Shutdown && n.Notice.Seconds == 120));

        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Delete, "api/shutdown")).Status);
        await Until(() => Notices(s).Any(n => n.Notice.Kind == NoticeKind.Cancelled));
        Assert.Equal(JsonValueKind.Null, (await Send(s.Http, HttpMethod.Get, "api/status")).Body.GetProperty("server").GetProperty("shutdownAt").ValueKind);
        Assert.Empty(s.OnLoop(_ => s.Ends.ToList()));

        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Post, "api/shutdown", new { seconds = 0 })).Status);
        await Until(() => s.OnLoop(_ => s.Ends.Count) == 1);
        Assert.Equal(CountdownEnd.Stop, s.OnLoop(_ => s.Ends[0]));
    }

    [Fact]
    public async Task AdminRestartClosesTheRoom()
    {
        await using AdminServer s = await AdminServer.Start();
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Http, HttpMethod.Post, "api/room/restart", new { seconds = 0 })).Status);
        await Until(() => s.OnLoop(r => r.Got.Any(g => g.Message is Leave { Reason: CloseReason.ServerShutdown })));
        Assert.Equal(CountdownEnd.Restart, s.OnLoop(_ => s.Ends.Single()));
        Assert.True(s.OnLoop(r => r.Core.Closed));
        Assert.Contains(s.OnLoop(r => r.Got.Select(g => g.Message).OfType<ServerNotice>().ToList()), n => n.Kind == NoticeKind.Restart && n.Seconds == 0);
    }

    [Fact]
    public void AdminCountdownMarks()
    {
        long now = 0;
        var countdown = new AdminCountdown(() => now);
        var room = new MemoryRoom();
        room.Got.Clear();
        Assert.Equal("", countdown.Start(room.Core, NoticeKind.Shutdown, 45));
        var sent = new List<int>();
        for (now = 0; now <= 45_000; now += 100)
        {
            Assert.Equal(now < 45_000 ? CountdownEnd.None : CountdownEnd.Stop, countdown.Tick(room.Core));
            room.Pump(1);
        }
        sent.AddRange(room.Got.Select(g => g.Message).OfType<ServerNotice>().Select(n => n.Seconds));
        Assert.Equal(new[] { 45, 30, 10, 5 }, sent);
        Assert.Null(countdown.Running);
    }
}
