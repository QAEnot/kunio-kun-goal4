using System.Diagnostics;
using Kunio.Game.Content;
using Kunio.Game.Content.Packs;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;

namespace Kunio.Game.Server.Tests;

public sealed class MednafenHostTests
{
    [Fact]
    public void RelayOptionsAndConflicts()
    {
        Assert.True(HostOptions.TryParse(["--mednafen", "localhost"], out var host, out var error), error);
        Assert.Equal(4046, host.Port);
        Assert.True(HostOptions.TryParse(["--port", "7777", "--mednafen", "localhost"], out host, out error), error);
        Assert.Equal(7777, host.Port);
        Assert.False(HostOptions.TryParse(["--mednafen-password-file", "pw"], out _, out _));
        foreach (string option in new[] { "--allow", "--admin-port", "--update" })
            Assert.False(HostOptions.TryParse(["--mednafen", "localhost", option, "4321"], out _, out _));
    }

    [SkippableFact]
    public void DedicatedMatchSurvivesFirstPlayerDisconnect()
    {
        Skip.IfNot(int.TryParse(Environment.GetEnvironmentVariable("KUNIO_MEDNAFEN_TEST_PORT"), out int port),
            "Set KUNIO_MEDNAFEN_TEST_PORT for a local Mednafen-Server.");
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Kunio.sln"))) root = root.Parent;
        string rom = Path.Combine(root!.FullName, "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes");
        Skip.IfNot(File.Exists(rom), "the local ROM is not available");

        string dir = Directory.CreateTempSubdirectory("kunio-mednafen-").FullName;
        string pack = Path.Combine(dir, "classic");
        ClassicPackBuilder.Build(ClassicRomImage.Load(rom), File.ReadAllText(Path.Combine(root.FullName, "data", "rom-ranges.json")), pack);
        var content = ContentPack.LoadSet(pack);
        string secret = Guid.NewGuid().ToString("N");
        string config = Path.Combine(dir, "server.conf");
        File.WriteAllText(Path.Combine(dir, "key.txt"), secret);
        File.WriteAllText(config, $"mednafen 127.0.0.1\nport {port}\nkey-file key.txt\npack classic\n");

        var inner = new StringWriter();
        var output = TextWriter.Synchronized(inner);
        string Log() { lock (output) return inner.ToString(); }
        using var stop = new CancellationTokenSource();
        int exit = -1;
        var thread = new Thread(() => exit = HostCommand.Execute(["--config", config], output, output, stop.Token)) { IsBackground = true };
        var clock = Stopwatch.StartNew();
        var bots = new List<NetClient>();
        var pilots = new List<LobbyPilot>();
        void Until(Func<bool> done)
        {
            long until = clock.ElapsedMilliseconds + 15000;
            while (!done())
            {
                if (!thread.IsAlive || clock.ElapsedMilliseconds > until)
                    throw new TimeoutException(string.Join(", ", bots.Select(c => $"{c.PlayerId}/{c.Stage}/{c.Lobby?.Phase}/{c.Lobby?.Revision}/{c.HumanNumber}")) + "\n" + Log());
                foreach (var c in bots) { c.Tick(0); Assert.True(c.Stage != NetClientStage.Closed, c.CloseText); }
                foreach (var p in pilots) p.Step();
                Thread.Sleep(2);
            }
        }
        NetClient Join(string name, byte[]? token = null)
        {
            var c = new NetClient(MednafenTransport.Connect("127.0.0.1", port, secret), RoomKey.FromText(secret),
                Hello.CurrentGameVersion, name, Convert.FromHexString(content.GameplayHash), content.PackList,
                () => clock.ElapsedMilliseconds, start => ClassicNetMatch.Create(content.Rom, start.Config, start.Seed), token);
            bots.Add(c);
            Until(() => c.SameGameplay);
            return c;
        }

        thread.Start();
        try
        {
            Until(() => Log().Contains("Mednafen room ready"));
            var first = Join("alpha");
            var second = Join("beta");
            Until(() => bots.All(c => c.Lobby?.Draft.Captain(1) == second.PlayerId));
            Assert.True(first.IsHost);
            pilots.Add(new LobbyPilot(first, 1, 3));
            pilots.Add(new LobbyPilot(second, 2, 5));
            Until(() => second.Match?.Session.ConfirmedSteps >= 25);
            pilots.Clear();
            var ongoing = second.Match!;
            int step = ongoing.Session.ConfirmedSteps;
            var token = first.ReconnectToken;
            bots.Remove(first);
            first.Dispose();
            Until(() => second.IsHost && ongoing.Session.ConfirmedSteps >= step + 25);
            var rejoined = Join("alpha", token);
            Until(() => rejoined.HumanNumber == 1 && rejoined.Match?.Session.ConfirmedSteps >= step + 50);
            Assert.Same(ongoing, second.Match);
            Assert.True(second.IsHost);
            Assert.Equal(0, ongoing.ResyncRequests);
            Assert.Equal(0, rejoined.Match!.ResyncRequests);
            Assert.DoesNotContain(secret, Log());
        }
        finally
        {
            foreach (var bot in bots) bot.Dispose();
            stop.Cancel();
            Assert.True(thread.Join(5000), Log());
            Directory.Delete(dir, recursive: true);
        }
        Assert.Equal(0, exit);
    }
}
