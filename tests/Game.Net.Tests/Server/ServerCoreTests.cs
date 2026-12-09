using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Net.Tests.Server;

/// <summary>E5.f: the server core of NETPLAY.md §6 (step clock, input arbiter, Confirmed with redundancy and hashes) over the in-memory
/// network, with a fake match (no ROM) and once with the real one.</summary>
public sealed class ServerCoreTests
{
    private const string Version = "0.9.0", Key = "room-key";
    private static readonly byte[] PackHash = Enumerable.Range(0, 32).Select(i => (byte)(i * 5 + 1)).ToArray();

    /// <summary>A match without the ROM: the state is a hash of every input and command; <see cref="Frames"/> per step.</summary>
    private sealed class FakeMatch : INetMatch
    {
        private ulong _state = 0xCBF29CE484222325UL;
        public readonly List<byte[]> Inputs = new();
        public readonly List<(int Step, Command Command)> Commands = new();
        public readonly List<ulong> Hashes = new();                     // after each step
        public int Frames { get; set; } = 3;
        public int OverAfter { get; set; } = int.MaxValue;
        public int BreakAfter { get; set; } = -1;
        public bool Over => Inputs.Count >= OverAfter;
        public int Winner => 1;
        public bool HeldBreak { get; private set; }
        public bool Changeable => HeldBreak;

        public string Check(Command command) => command.Id switch
        {
            CommandId.EndBreak => HeldBreak ? "" : "no held break",
            CommandId.SwapPositions => HeldBreak ? "" : "not now",
            _ => "",
        };

        public void Apply(Command command)
        {
            if (Check(command).Length > 0) throw new InvalidOperationException();
            Commands.Add((Inputs.Count, command));
            if (command.Id == CommandId.EndBreak) HeldBreak = false;
            Mix((byte)command.Id);
        }

        public void Step(ReadOnlySpan<byte> inputs)
        {
            if (HeldBreak) throw new InvalidOperationException("stepped in a held break");
            Inputs.Add(inputs.ToArray());
            foreach (byte b in inputs) Mix(b);
            Hashes.Add(_state);
            if (Inputs.Count == BreakAfter) HeldBreak = true;
        }

        private void Mix(byte b)
        {
            _state ^= b;
            _state *= 0x100000001B3UL;
        }

        public ulong Hash() => _state;
        public byte[] SaveState() => BitConverter.GetBytes(_state);
        public void LoadState(ReadOnlySpan<byte> state) => throw new NotSupportedException();
    }

    /// <summary>A client: the handshake, then every message it receives.</summary>
    private sealed class Client
    {
        public readonly MemoryTransport Transport;
        public readonly ClientHandshake Handshake;
        public readonly int Server;
        public readonly List<Message> Received = new();

        public Client(MemoryNetwork network, MemoryTransport server, string name)
        {
            Transport = network.CreateEndpoint();
            Server = network.Connect(Transport, server);
            Handshake = new ClientHandshake(Transport, Server, RoomKey.FromText(Key), Version, name, () => network.Now);
            Transport.Connected += _ => Handshake.Begin();
            Handshake.Finished += _ => Send(new PeerInfo(PackHash, "classic"));
            Transport.Received += (peer, _, data) =>
            {
                if (!Handshake.OnReceived(peer, data.Span)) Received.Add(MessageCodec.Read(data.Span));
            };
        }

        public byte PlayerId => Handshake.PlayerId;
        public void Send(Message m) => Transport.Send(Server, m.Channel, MessageCodec.ToBytes(m));
        public IEnumerable<T> Got<T>() where T : Message => Received.OfType<T>();
    }

    private sealed class Room
    {
        public readonly MemoryNetwork Network = new(5);
        public readonly MemoryTransport ServerEnd;
        public readonly ServerCore Core;
        public readonly List<Client> Clients = new();
        public readonly List<FakeMatch> Matches = new();
        public readonly List<string> Log = new();
        private readonly Func<MatchConfig, ushort, INetMatch>? _factory;
        private byte _random = 1;

        public Room(int latencyMs = 0, Func<MatchConfig, ushort, INetMatch>? factory = null, Action<ServerOptions>? setup = null)
        {
            Network.Default = new LinkConditions(latencyMs);
            ServerEnd = Network.CreateEndpoint();
            _factory = factory;
            var options = new ServerOptions(RoomKey.FromText(Key), Version, PackHash, () => Network.Now, Factory)
            {
                RoomName = "test",
                StartDelayMs = 100,
                Random = b => { for (int i = 0; i < b.Length; i++) b[i] = _random++; },
            };
            setup?.Invoke(options);
            Core = new ServerCore(ServerEnd, options);
            Core.Log += Log.Add;
        }

        private INetMatch Factory(MatchConfig config, ushort seed)
        {
            if (_factory != null) return _factory(config, seed);
            var m = new FakeMatch();
            Matches.Add(m);
            return m;
        }

        public FakeMatch Fake => Matches[^1];

        public Client Join(string name)
        {
            var c = new Client(Network, ServerEnd, name);
            Clients.Add(c);
            for (int i = 0; i < 500 && c.Handshake.State != HandshakeState.Welcomed; i++) Pump(1);
            Pump(Network.Default.LatencyMs * 2 + 2);                                       // PeerInfo arrives
            Assert.Equal(HandshakeState.Welcomed, c.Handshake.State);
            return c;
        }

        /// <summary>Advances the virtual time 1 ms at a time: the server ticks, the clients poll.</summary>
        public void Pump(int ms, Action? each = null)
        {
            for (int i = 0; i < ms; i++)
            {
                Network.Advance(1);
                Core.Tick();
                foreach (Client c in Clients) c.Transport.Poll();
                each?.Invoke();
            }
        }

        public void Request(Client c, LobbyAction action, int number = 0, int target = 0)
        {
            c.Send(new LobbyRequest(action, number, target));
            Pump(2 * Network.Default.LatencyMs + 2);
        }

        public void Edit(Client c, MenuEditKind kind, params byte[] payload)
        {
            c.Send(new MenuEdit(kind, Core.Lobby.Revision, payload));
            Pump(2 * Network.Default.LatencyMs + 2);
        }

        /// <summary>Two clients, numbers 1 (team 0, host) and 2 (team 1), teams 3 and 5, started; step 0 is due 100 ms later.</summary>
        public (Client A, Client B) Started()
        {
            Client a = Join("a"), b = Join("b");
            Request(a, LobbyAction.TakeHumanNumber, 1);
            Request(b, LobbyAction.TakeHumanNumber, 2);
            Request(a, LobbyAction.Ready);
            Request(b, LobbyAction.Ready);
            Assert.Equal(LobbyPhase.TeamSelect, Core.Lobby.Phase);
            Edit(a, MenuEditKind.TeamPick, 0, 3);
            Request(a, LobbyAction.Ready);
            Edit(b, MenuEditKind.TeamPick, 1, 5);
            Request(b, LobbyAction.Ready);
            Assert.Equal(LobbyPhase.Tactics, Core.Lobby.Phase);
            Request(a, LobbyAction.Ready);
            Request(b, LobbyAction.Ready);
            Request(a, LobbyAction.StartMatch);
            Assert.Equal(LobbyPhase.Match, Core.Lobby.Phase);
            return (a, b);
        }
    }

    private static void SendInput(Client c, int number, int step, params byte[] pads) =>
        c.Send(new Input(number, step, pads, step - 1));

    [Fact]
    public void StepClockIsExact()
    {
        var clock = new StepClock(1000);
        for (int k = 0; k < 20; k++) clock.Advance(3);
        Assert.Equal(20, clock.Step);
        Assert.Equal(1000 * StepClock.UnitsPerMs + 60 * StepClock.UnitsPerFrame, clock.DueUnits);
        Assert.Equal(1999, clock.DueMs);                                                         // 60 frames = 998.36 ms
        Assert.False(clock.Reached(1998, 0));
        Assert.True(clock.Reached(1999, 0));
        for (int k = 0; k < 72_000 - 20; k++) clock.Advance(3);                                  // an hour of steps: no drift
        Assert.Equal(1000 * StepClock.UnitsPerMs + 216_000 * StepClock.UnitsPerFrame, clock.DueUnits);
        Assert.Equal(1000 + 3_594_082, clock.DueMs);                                             // 216 000 / 60.0988 Hz = 3 594 081.75 ms
    }

    [Fact]
    public void StartIsSentToEveryPeerAndStepsFollowTheClock()
    {
        var room = new Room();
        (Client a, Client b) = room.Started();
        Start start = Assert.Single(a.Got<Start>());
        Assert.Single(b.Got<Start>());
        Assert.Equal(room.Fake.Hash(), start.StartStateHash);
        Assert.NotEqual(0, start.Seed);
        Assert.Equal(3, start.Config.Team(0));
        long t0 = start.StepZeroTimeMs;

        room.Pump((int)(t0 - room.Network.Now) + 49);                                          // due(0) + 49 ms: not yet
        Assert.Equal(0, room.Core.NextStep);
        room.Pump(1);                                                                          // due(0) + 49.92 ms
        Assert.Equal(1, room.Core.NextStep);
        room.Pump(1000);
        Assert.Equal(21, room.Core.NextStep);                                                  // 1050 ms / 49.92 ms
    }

    [Fact]
    public void LateInputIsReplacedByPrediction()
    {
        var room = new Room(latencyMs: 10);
        (Client a, _) = room.Started();
        SendInput(a, 1, 0, 0x10, 0x10);                                                        // steps 0 and 1
        room.Pump(150 + 50 * 4);
        Assert.True(room.Core.NextStep >= 4);
        SendInput(a, 1, 2, 0x80);                                                              // step 2 was confirmed long ago
        SendInput(a, 1, room.Core.NextStep + 1, 0x40);                                         // on time
        int onTime = room.Core.NextStep + 1;
        room.Pump(200);

        IReadOnlyList<ConfirmedStep> h = room.Core.History;
        Assert.Equal(0x10, h[0].Inputs[0]);
        Assert.Equal(0x10, h[2].Inputs[0]);                                                    // the prediction: the last confirmed byte
        Assert.Equal(0x10, h[onTime - 1].Inputs[0]);
        Assert.Equal(0x40, h[onTime].Inputs[0]);
        Assert.Equal(0x40, h[onTime + 1].Inputs[0]);                                           // repeated again
        Assert.Equal(1, room.Core.LateInputs);
        Assert.All(h, s => Assert.Equal(0, s.Inputs[1]));                                      // b never sent: 0
        Assert.All(h, s => Assert.Equal(0, s.Inputs[2]));                                      // nobody holds 3
    }

    [Fact]
    public void ASilentClientDoesNotStallTheServer()
    {
        var room = new Room(latencyMs: 20);
        (_, Client b) = room.Started();
        room.Network.SetLink(b.Transport, room.ServerEnd, new LinkConditions(20, 0, 1.0));      // b's packets are all lost
        room.Pump(100 + 50 * 40);
        Assert.InRange(room.Core.NextStep, 39, 41);
    }

    [Fact]
    public void ConfirmedCarriesRedundantSteps()
    {
        var room = new Room();
        (Client a, Client b) = room.Started();
        for (int s = 0; s < 30; s++) SendInput(a, 1, s, (byte)(s + 1));
        room.Pump(100 + 50 * 30);

        List<Confirmed> got = b.Got<Confirmed>().ToList();
        Assert.True(got.Count >= 29);
        IReadOnlyList<ConfirmedStep> history = room.Core.History;
        foreach (Confirmed c in got)
        {
            int last = c.FirstStep + c.Steps.Count - 1;
            Assert.Equal(Math.Max(0, last - 7), c.FirstStep);
            Assert.Equal(Math.Min(last + 1, 8), c.Steps.Count);
            for (int i = 0; i < c.Steps.Count; i++)
                Assert.Equal(history[c.FirstStep + i].Inputs.ToArray(), c.Steps[i].Inputs.ToArray());
        }

        Confirmed at20 = got.Single(c => c.FirstStep + c.Steps.Count - 1 == 20);
        Assert.Equal(Enumerable.Range(14, 7).Select(s => (byte)(s)).ToArray(), at20.Steps.Take(7).Select(x => x.Inputs[0]).ToArray());
    }

    [Fact]
    public void HashEveryTwentySteps()
    {
        var room = new Room();
        (Client a, Client b) = room.Started();
        var hashed = new List<(int Step, ulong Hash)>();
        room.Core.Hashed += (s, h) => hashed.Add((s, h));
        room.Pump(100 + 50 * 65);

        Assert.Equal(new[] { 19, 39, 59 }, hashed.Select(x => x.Step).ToArray());
        foreach ((int step, ulong hash) in hashed) Assert.Equal(room.Fake.Hashes[step], hash);  // the state after step k

        foreach (Confirmed c in b.Got<Confirmed>())
        {
            int last = c.FirstStep + c.Steps.Count - 1;
            int expected = (last + 1) / 20 * 20 - 1;                                           // the newest hashed step ≤ last
            if (expected >= c.FirstStep)
            {
                Assert.NotNull(c.Hash);
                Assert.Equal(expected, c.Hash!.Value.Step);
                Assert.Equal(room.Fake.Hashes[expected], c.Hash.Value.Hash);
            }
            else Assert.Null(c.Hash);
        }
    }

    [Fact]
    public void HeldBreakWaitsForTheCaptainsThenEndsWithTheirLineups()
    {
        var room = new Room();
        (Client a, Client b) = room.Started();
        room.Fake.BreakAfter = 10;
        room.Pump(100 + 50 * 12);
        Assert.Equal(10, room.Core.NextStep);
        Assert.True(room.Core.Lobby.BreakOpen);
        room.Pump(1000);
        Assert.Equal(10, room.Core.NextStep);                                                  // held

        TeamLineup l = room.Core.Lobby.Config.Lineup(1);
        var moved = new TeamLineup(Formation.F122, new byte[] { 1, 0, 2, 3, 4, 5 }, l.Controllers, l.Captain);
        room.Edit(b, MenuEditKind.Lineup, new[] { (byte)1, (byte)moved.Formation }.Concat(moved.Characters.ToArray())
            .Concat(moved.Controllers.ToArray()).Append(moved.Captain).ToArray());
        Assert.Equal(Formation.F122, room.Core.Lobby.Config.Lineup(1).Formation);

        Command ready = MatchCommands.EndBreak(room.Core.Lobby.Config);
        a.Send(new CommandRequest(ready));
        room.Pump(200);
        Assert.Equal(10, room.Core.NextStep);                                                  // b's captain is not ready
        b.Send(new CommandRequest(ready));
        room.Pump(3);
        room.Pump(60);
        Assert.Equal(11, room.Core.NextStep);                                                  // re-based: step 10 due now
        Assert.False(room.Core.Lobby.BreakOpen);

        (int step, Command end) = Assert.Single(room.Fake.Commands);
        Assert.Equal((10, CommandId.EndBreak), (step, end.Id));
        Assert.Equal(MatchCommands.EndBreak(room.Core.Lobby.Config).Args.ToArray(), end.Args.ToArray());
        Assert.Equal((byte)Formation.F122, end.Args[7]);                                       // side 1 = team 1 (host team 0)
        Confirmed c = b.Got<Confirmed>().Last(x => x.FirstStep + x.Steps.Count - 1 == 10);
        Assert.Equal(CommandId.EndBreak, Assert.Single(c.Steps[^1].Commands).Id);
    }

    [Fact]
    public void HeldBreakEndsAfterTheTimeLimit()
    {
        var room = new Room(setup: o => o.BreakLimitMs = 500);
        room.Started();
        room.Fake.BreakAfter = 5;
        room.Pump(100 + 50 * 7);
        Assert.Equal(5, room.Core.NextStep);
        room.Pump(600);
        Assert.True(room.Core.NextStep > 5);
        Assert.Contains(room.Log, l => l.Contains("time limit"));
    }

    [Fact]
    public void MatchOverGoesToTheResult()
    {
        var room = new Room();
        room.Started();
        room.Fake.OverAfter = 30;
        room.Pump(100 + 50 * 35);
        Assert.Null(room.Core.Match);
        Assert.Equal(LobbyPhase.Result, room.Core.Lobby.Phase);
        Assert.Equal(1, room.Core.Lobby.Series.Wins(1));
        Assert.Equal(30, room.Core.History.Count);
    }

    [Fact]
    public void PlayersAndCommandRightsAreEnforced()
    {
        var room = new Room();
        (Client a, Client b) = room.Started();
        Players players = b.Got<Players>().Last();
        Assert.Equal(new[] { ("a", true), ("b", true) }, players.Entries.Select(e => (e.Name, e.Matches)).ToArray());

        Client watcher = room.Join("watcher");                                                 // a spectator gets Confirmed too
        room.Pump(300);
        Assert.NotEmpty(watcher.Got<Confirmed>());
        Assert.Equal(3, watcher.Got<Players>().Last().Entries.Count);

        a.Send(new CommandRequest(MatchCommands.ReleasePause()));                              // server only
        watcher.Send(new CommandRequest(MatchCommands.SwapPositions(0, 0, 1)));               // not a captain
        SendInput(watcher, 1, room.Core.NextStep + 1, 0xFF);                                   // not its number
        room.Pump(100);
        Assert.Contains(room.Log, l => l.Contains("ReleasePause") || l.Contains("only the server"));
        Assert.Contains(room.Log, l => l.Contains("only a captain"));
        Assert.All(room.Core.History, s => Assert.NotEqual(0xFF, s.Inputs[0]));
        Assert.Empty(room.Fake.Commands);
    }

    /// <summary>The server's match against the same inputs replayed offline through <see cref="ClassicMatch"/> (four pads by
    /// <see cref="MatchStart.PadHumans"/>): same hash after every step.</summary>
    [SkippableFact]
    public void ServerSimulationMatchesOfflineReplay()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        ClassicNetMatch? served = null;
        var room = new Room(factory: (config, seed) => served = ClassicNetMatch.Create(rom, config, seed));
        var hashed = new List<(int Step, ulong Hash)>();
        room.Core.Hashed += (s, h) => hashed.Add((s, h));
        (Client a, Client b) = room.Started();
        Start start = a.Got<Start>().Single();

        var random = new Random(3);
        int sent = 0;
        room.Pump(100 + 50 * 300, () =>
        {
            while (sent < room.Core.NextStep + 2)                                              // a sends on time, b is often late
            {
                SendInput(a, 1, sent, (byte)random.Next(256));
                if (random.Next(3) > 0) SendInput(b, 2, sent, (byte)random.Next(256));
                sent++;
            }
        });
        Assert.NotNull(served);
        Assert.True(room.Core.History.Count >= 290);
        Assert.True(hashed.Count >= 14);

        MatchStart offline = MatchStarter.Start(start.Config, rom, start.Seed);
        ClassicMatch match = offline.Match(rom, new MatchRules(start.Config, true));
        Assert.Equal(start.StartStateHash, match.Hash());
        var pads = new byte[4];
        var after = new List<ulong>();
        foreach (ConfirmedStep step in room.Core.History)
        {
            Assert.Empty(step.Commands);
            for (int p = 0; p < 4; p++) pads[p] = offline.PadHumans[p] == 0 ? (byte)0 : step.Inputs[offline.PadHumans[p] - 1];
            match.Step(pads);
            after.Add(match.Hash());
        }

        foreach ((int step, ulong hash) in hashed) Assert.Equal(after[step], hash);
        Assert.Equal(served!.Hash(), after[^1]);
    }
}
