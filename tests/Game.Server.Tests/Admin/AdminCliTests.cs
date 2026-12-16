using System.Text.Json;

namespace Kunio.Game.Server.Tests.Admin;

/// <summary>E29.j, docs/ADMIN.md §7: the admin CLI against a test host.</summary>
public sealed class AdminCliTests
{
    private static string TokenFile(string token = MemoryRoom.Token)
    {
        string path = Path.Combine(Directory.CreateTempSubdirectory("kunio-cli-").FullName, "admin-token.txt");
        File.WriteAllText(path, token + "\n");
        return path;
    }

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        int code = AdminCli.Execute(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public async Task AdminCliStatusPlayersAndActions()
    {
        await using AdminServer s = await AdminServer.Start();
        s.OnLoop(r => r.Join("Петя"));
        string[] at = { "--port", s.Host.Port.ToString(), "--token-file", TokenFile() };

        var status = Run(at.Append("status").ToArray());
        Assert.Equal(0, status.Code);
        Assert.Contains("'Admin test', room", status.Out);
        Assert.DoesNotContain(MemoryRoom.Token, status.Out + status.Err);

        var players = Run(at.Append("players").ToArray());
        Assert.Contains("Петя", players.Out);

        var json = Run(at.Concat(new[] { "--json", "players" }).ToArray());
        Assert.Equal(2, JsonDocument.Parse(json.Out).RootElement.GetArrayLength());

        // A name resolves to its id; the kick is logged.
        var kick = Run(at.Concat(new[] { "kick", "петя", "flood" }).ToArray());
        Assert.Equal((0, "ok"), (kick.Code, kick.Out.Trim()));
        for (int i = 0; i < 200 && s.OnLoop(r => r.Core.AdminSnapshot().Players.Count) != 1; i++) await Task.Delay(10);
        Assert.Single(s.OnLoop(r => r.Core.AdminSnapshot().Players));

        // Refused by the server: exit 1 with its message; bad arguments: 2.
        var refused = Run(at.Concat(new[] { "kick", "99" }).ToArray());
        Assert.Equal(1, refused.Code);
        Assert.Contains("404 notFound: no such player", refused.Err);
        Assert.Equal(1, Run(at.Concat(new[] { "kick", "Коля" }).ToArray()).Code);
        Assert.Equal(1, Run(at.Concat(new[] { "settings", "halfSeconds=999" }).ToArray()).Code);
        var settings = Run(at.Concat(new[] { "settings", "halfSeconds=240", "botSpeed=hard", "overtime=false" }).ToArray());
        Assert.True(settings.Code == 0, settings.Err);
        Assert.Equal(240, s.OnLoop(r => r.Core.Lobby.Config.HalfSeconds));
        Assert.Equal(2, Run(at.Concat(new[] { "frobnicate" }).ToArray()).Code);
        Assert.Equal(2, Run(at.Concat(new[] { "shutdown", "700" }).ToArray()).Code);
        Assert.Equal(2, Run(at.Concat(new[] { "settings", "halfSeconds" }).ToArray()).Code);
        Assert.Equal(2, Run("--port", "x", "status").Code);

        Assert.Equal(0, Run(at.Concat(new[] { "say", "Привет", "всем" }).ToArray()).Code);
        Assert.Equal(0, Run(at.Concat(new[] { "reset-draft" }).ToArray()).Code);
        Assert.Equal(1, Run(at.Concat(new[] { "abort" }).ToArray()).Code);             // no match
        Assert.Equal(0, Run(at.Concat(new[] { "shutdown", "120" }).ToArray()).Code);
        Assert.Contains("shutdown at", Run(at.Append("status").ToArray()).Out);
        Assert.Equal(0, Run(at.Concat(new[] { "shutdown", "--cancel" }).ToArray()).Code);

        var log = Run(at.Concat(new[] { "log", "-n", "5" }).ToArray());
        Assert.Equal(0, log.Code);
        Assert.Contains("notice: Привет всем", log.Out);
    }

    [Fact]
    public async Task AdminCliUnreachableOrWrongToken()
    {
        await using AdminServer s = await AdminServer.Start();
        var wrong = Run("--port", s.Host.Port.ToString(), "--token-file", TokenFile("wrong-token-0123456789"), "status");
        Assert.Equal(3, wrong.Code);
        Assert.Contains("401", wrong.Err);
        Assert.DoesNotContain("wrong-token", wrong.Err);

        Assert.Equal(3, Run("--port", "1", "--token-file", TokenFile(), "status").Code);
        Assert.Equal(3, Run("--port", s.Host.Port.ToString(), "--token-file", Path.Combine(Path.GetTempPath(), "no-such-kunio-token.txt"), "status").Code);
    }

    [Fact]
    public void AdminCliReadsPortAndTokenFromTheConfig()
    {
        string dir = Directory.CreateTempSubdirectory("kunio-cli-").FullName;
        File.WriteAllText(Path.Combine(dir, "server.conf"), "admin-port 1\n");
        File.WriteAllText(Path.Combine(dir, "admin-token.txt"), MemoryRoom.Token + "\n");
        var r = Run("--config", Path.Combine(dir, "server.conf"), "status");
        Assert.Equal(3, r.Code);                                                       // port 1 from the config: nothing listens there
        Assert.Contains("127.0.0.1:1", r.Err);
        Assert.Equal(0, Run("--help").Code);
    }
}
