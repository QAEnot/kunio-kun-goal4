using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Kunio.Game.Content;
using Kunio.Game.Content.Packs;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Xunit.Abstractions;

namespace Kunio.Game.Server.Tests.Admin;

/// <summary>
/// E29.l: the admin path end to end with the real pack (built from the local ROM into a temp folder): <c>host</c> with an admin port
/// on a thread, two <see cref="LobbyPilot"/> bots over UDP walk to a match, the CLI reads status and players, says something, kicks a
/// bot (Leave(Kicked), the AI plays its number), aborts, changes a setting, and <c>shutdown 5</c> stops the server with the notice
/// seen by the other bot. Skipped without the ROM.
/// </summary>
public sealed class AdminSmokeTests
{
    private const string RomRelative = "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes";
    private readonly ITestOutputHelper _out;

    public AdminSmokeTests(ITestOutputHelper output) => _out = output;

    private static string? RepositoryRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "Kunio.sln"))) return d.FullName;
        return null;
    }

    private static int FreePort(bool udp)
    {
        if (udp)
        {
            using var u = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            return ((IPEndPoint)u.Client.LocalEndPoint!).Port;
        }
        var t = new TcpListener(IPAddress.Loopback, 0);
        t.Start();
        int port = ((IPEndPoint)t.LocalEndpoint).Port;
        t.Stop();
        return port;
    }

    [SkippableFact]
    public void AdminSmokeDrivesARoomThroughTheCli()
    {
        string? root = RepositoryRoot();
        string? rom = root == null ? null : Path.Combine(root, RomRelative);
        Skip.If(rom == null || !File.Exists(rom), "the local ROM is not available");
        var total = Stopwatch.StartNew();

        // The pack and the server folder, outside the repository.
        string dir = Directory.CreateTempSubdirectory("kunio-admin-smoke-").FullName;
        string pack = Path.Combine(dir, "packs", "classic");
        ClassicPackBuilder.Build(ClassicRomImage.Load(rom!), File.ReadAllText(Path.Combine(root!, "data", "rom-ranges.json")), pack);
        ResolvedContent content = ContentPack.LoadSet(pack);
        int udp = FreePort(true), tcp = FreePort(false);
        string conf = Path.Combine(dir, "server.conf");
        File.WriteAllText(Path.Combine(dir, "key.txt"), "smoke-room-key\n");
        File.WriteAllText(conf, $"port {udp}\nkey-file key.txt\npack packs/classic\nname Smoke\nadmin-port {tcp}\nreferee stats\n");

        var inner = new StringWriter();
        var log = TextWriter.Synchronized(inner);
        string Log() { lock (log) return inner.ToString(); }                            // SyncTextWriter locks itself
        int exit = -1;
        var host = new Thread(() => exit = HostCommand.Execute(new[] { "--config", conf }, log, log)) { IsBackground = true };
        host.Start();
        var clock = Stopwatch.StartNew();
        bool Wait(Func<bool> done, int ms, Action? pump = null)
        {
            long until = clock.ElapsedMilliseconds + ms;
            while (!done() && clock.ElapsedMilliseconds < until) { pump?.Invoke(); Thread.Sleep(2); }
            return done();
        }

        (int Code, string Out, string Err) Cli(params string[] args)
        {
            var o = new StringWriter();
            var e = new StringWriter();
            int code = AdminCli.Execute(new[] { "--config", conf }.Concat(args).ToArray(), o, e);
            _out.WriteLine($"$ admin {string.Join(' ', args)}  → {code}\n{o}{e}".TrimEnd());
            return (code, o.ToString(), e.ToString());
        }

        try
        {
            Assert.True(Wait(() => Log().Contains("admin API on"), 20_000), Log());

            // Two bots walk to a match.
            byte[] hash = Convert.FromHexString(content.GameplayHash);
            var notices = new List<ServerNotice>();
            NetClient Bot(string name)
            {
                var c = new NetClient(LiteNetTransport.Connect("127.0.0.1", udp, RoomKey.FromText("smoke-room-key")), RoomKey.FromText("smoke-room-key"), Hello.CurrentGameVersion,
                    name, hash, content.PackList, () => clock.ElapsedMilliseconds, start => ClassicNetMatch.Create(content.Rom, start.Config, start.Seed));
                c.NoticeReceived += n => { lock (notices) notices.Add(n); };
                return c;
            }

            var bots = new List<NetClient>();
            var pilots = new List<LobbyPilot>();
            void Pump()
            {
                foreach (NetClient c in bots) if (c.Stage != NetClientStage.Closed) c.Tick(0);
                foreach (LobbyPilot p in pilots) p.Step();
            }

            NetClient a = Bot("alpha");                                                  // alpha first: player 1, the host, number 1
            bots.Add(a);
            Assert.True(Wait(() => a.Lobby != null, 10_000, Pump), Log());
            NetClient b = Bot("beta");
            bots.Add(b);
            Assert.True(Wait(() => b.Lobby != null, 10_000, Pump), Log());
            pilots.Add(new LobbyPilot(a, 1, 3));
            pilots.Add(new LobbyPilot(b, 2, 5));

            Assert.True(Wait(() => a.Match != null && b.Match != null && a.Match.Session.ConfirmedSteps > 60, 30_000, Pump),
                $"a {a.Stage}, b {b.Stage}\n{Log()}");

            var status = Cli("--json", "status");
            Assert.Equal(0, status.Code);
            JsonElement s = JsonDocument.Parse(status.Out).RootElement;
            Assert.Equal("match", s.GetProperty("room").GetProperty("phase").GetString());
            Assert.Equal("Smoke", s.GetProperty("room").GetProperty("name").GetString());
            Assert.Contains("beta", Cli("players").Out);

            Assert.Equal(0, Cli("say", "смоук").Code);
            Assert.True(Wait(() => { lock (notices) return notices.Count >= 2; }, 5000, Pump));
            lock (notices) Assert.All(notices, n => Assert.Equal((NoticeKind.Info, "смоук"), (n.Kind, n.Text)));

            // Kick beta: Leave(Kicked), its number 2 goes to the AI (no human holds it), the match runs on.
            Assert.Equal(0, Cli("kick", "beta", "smoke").Code);
            Assert.True(Wait(() => b.Stage == NetClientStage.Closed, 5000, Pump));
            Assert.Equal(CloseReason.Kicked, b.CloseReason);                             // Leave(Kicked) after the handshake
            JsonElement players = JsonDocument.Parse(Cli("--json", "players").Out).RootElement;
            Assert.DoesNotContain(players.EnumerateArray(), p => p.GetProperty("name").GetString() == "beta");
            int step = a.Match!.Session.ConfirmedSteps;
            Assert.True(Wait(() => a.Match != null && a.Match.Session.ConfirmedSteps > step + 60, 10_000, Pump), "the match stopped after the kick");

            // A setting is refused in the match, accepted after abort.
            Assert.Equal(1, Cli("settings", "halfSeconds=180").Code);
            Assert.Equal(0, Cli("abort").Code);
            using var report = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir, "stats", "current.json")));
            var result = report.RootElement;
            Assert.Equal("aborted", result.GetProperty("status").GetString());
            Assert.True(result.GetProperty("step").GetInt32() >= step);
            Assert.Contains(result.GetProperty("rows").EnumerateArray(),
                row => row.GetProperty("participant").GetProperty("player").GetString() == "beta");
            Assert.DoesNotContain("smoke-room-key", result.GetRawText());
            Assert.True(Wait(() => a.Lobby?.Phase == LobbyPhase.Room, 5000, Pump));
            Assert.Equal(0, Cli("settings", "halfSeconds=180").Code);
            Assert.True(Wait(() => a.Lobby?.Config.HalfSeconds == 180, 5000, Pump));

            // shutdown 5: the notice, then Leave(ServerShutdown) and exit 0.
            Assert.Equal(0, Cli("shutdown", "5").Code);
            Assert.True(Wait(() => { lock (notices) return notices.Any(n => n.Kind == NoticeKind.Shutdown && n.Seconds == 5); }, 3000, Pump));
            Assert.True(Wait(() => a.Stage == NetClientStage.Closed, 10_000, Pump), a.Stage.ToString());
            Assert.Equal(CloseReason.ServerShutdown, a.CloseReason);
            Assert.True(host.Join(5000));
            Assert.Equal(0, exit);
            Assert.Contains("stopping (admin shutdown)", Log());
            Assert.Equal(3, Cli("status").Code);                                         // the API went with the server
            _out.WriteLine($"total {total.ElapsedMilliseconds} ms");
            Assert.True(total.ElapsedMilliseconds < 60_000);
        }
        finally
        {
            if (host.IsAlive) Cli("shutdown", "0");
            host.Join(5000);
            _out.WriteLine(string.Join('\n', Log().Split('\n').Where(l => !l.Contains("ping", StringComparison.Ordinal)).Take(80)));
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
