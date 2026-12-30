using System.Net;

namespace Kunio.Game.Server.Tests.Admin;

/// <summary>E29.g: the panel's files come without a token, with a self-only CSP; the API still needs the token.</summary>
public sealed class AdminWebTests
{
    [Fact]
    public async Task AdminWebServesThePanelWithoutAToken()
    {
        await using AdminServer s = await AdminServer.Start();
        var anonymous = new HttpClient { BaseAddress = s.Http.BaseAddress };
        HttpResponseMessage page = await anonymous.GetAsync("");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);
        string html = await page.Content.ReadAsStringAsync();
        Assert.Contains("<script src=\"app.js\"", html);
        Assert.DoesNotContain("<script>", html);                                       // no inline script (CSP self)
        Assert.DoesNotContain("style=", html);
        Assert.StartsWith("default-src 'self'", page.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("no-store", page.Headers.CacheControl?.ToString());

        foreach ((string file, string type) in new[] { ("app.js", "text/javascript"), ("i18n.js", "text/javascript"), ("style.css", "text/css") })
        {
            HttpResponseMessage r = await anonymous.GetAsync(file);
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Equal(type, r.Content.Headers.ContentType?.MediaType);
            string body = await r.Content.ReadAsStringAsync();
            if (file == "app.js")
            {
                Assert.Contains("""["botSpeed", ["normal", "medium", "hard", "r5", "prime"]]""", body);
                Assert.Contains("""["simulationFps", [20, 30]]""", body);
            }
            if (file == "i18n.js")
            {
                Assert.Equal(2, body.Split("\"opt.r5\": \"R5\"").Length - 1);
                Assert.Contains("Скорость игры", body);
                Assert.Contains("Game speed", body);
            }
            Assert.DoesNotContain("http://", body);          // nothing external
        }

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("secret.txt")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("nothing.js")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("api/players")).StatusCode);
    }

    /// <summary>A demo host on 127.0.0.1:7790 for a screenshot of the panel, only with KUNIO_PANEL_DEMO=seconds.</summary>
    [Fact]
    public async Task AdminWebDemo()
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("KUNIO_PANEL_DEMO"), out int seconds)) return;
        string dir = Directory.CreateTempSubdirectory("kunio-panel-").FullName;        // E29.h: live config for the server tab
        string conf = Path.Combine(dir, "server.conf"), key = Path.Combine(dir, "key.txt"), allow = Path.Combine(dir, "allow.txt");
        File.WriteAllText(conf, "");
        File.WriteAllText(key, MemoryRoom.RoomKeyText + "\n");
        File.WriteAllText(allow, "127.0.0.0/8\n10.0.0.0/8\n");
        Assert.True(HostOptions.TryParse(new[] { "--config", conf, "--key-file", key, "--allow", allow }, out HostOptions o, out string error), error);
        Assert.True(Allowlist.TryParse(File.ReadAllText(allow), out Allowlist? list, out error), error);
        var live = new Kunio.Game.Server.Admin.LiveConfig(o, Kunio.Game.Net.Authentication.RoomKey.FromText(MemoryRoom.RoomKeyText), list,
            Banlist.Empty, _ => { });
        await using AdminServer s = await AdminServer.Start(live, port: 7790);
        s.OnLoop(r => { r.Join("Петя"); r.Join("Коля"); return 0; });
        await Task.Delay(TimeSpan.FromSeconds(seconds));
    }
}
