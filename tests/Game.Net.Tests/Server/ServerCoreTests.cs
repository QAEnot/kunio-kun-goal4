using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Server.Health;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Net.Tests.Server;

/// <summary>E5.f: the server core of NETPLAY.md §6 (step clock, input arbiter, Confirmed with redundancy and hashes) over the in-memory
/// network, with a fake match (no ROM) and once with the real one.</summary>
public sealed class ServerCoreTests
{
    internal const string Version = "0.9.0", Key = "room-key";
    internal static readonly byte[] PackHash = Enumerable.Range(0, 32).Select(i => (byte)(i * 5 + 1)).ToArray();

    /// <summary>A match without the ROM: the state is a hash of every input and command; <see cref="Frames"/> per step.</summary>
    internal sealed class FakeMatch : INetMatch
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
        public bool Paused { get; set; }
        public bool Changeable => HeldBreak || Paused;

        /// <summary>E5.p: with controller commands, human n drives engine object n − 1 at the start (obj → human).</summary>
        public Dictionary<int, int>? Drivers { get; set; }

        public string Check(Command command) => command.Id switch
        {
            CommandId.EndBreak => HeldBreak ? "" : "no held break",
            CommandId.SwapPositions => HeldBreak ? "" : "not now",
            CommandId.SetController => Drivers == null ? "a classic line-up"
                : command.Args[2] != 0 && !Changeable ? "a human takes a position in a pause or a break" : "",
            _ => "",
        };

        public int PositionOf(int human)
        {
            if (Drivers == null) return -1;
            foreach (var d in Drivers) if (d.Value == human) return d.Key;
            return -1;
        }

        public int HumanAt(int obj) => Drivers == null ? -1 : Drivers.TryGetValue(obj, out int h) ? h : 0;

        public void Apply(Command command)
        {
            if (Check(command).Length > 0) throw new InvalidOperationException();
            Commands.Add((Inputs.Count, command));
            if (command.Id == CommandId.EndBreak) HeldBreak = false;
            if (command.Id == CommandId.SetController)
            {
                int obj = command.Args[0] + 2 * command.Args[1], human = command.Args[2];
                Dictionary<int, int> drivers = Drivers!;
                foreach (int o in drivers.Where(d => d.Value == human && human != 0).Select(d => d.Key).ToList()) drivers.Remove(o);
                if (human == 0) drivers.Remove(obj); else drivers[obj] = human;
            }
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
        public byte[] SaveState()                                       // a snapshot-sized state (State messages, E5.q)
        {
            var state = new byte[Kunio.Game.Core.ClassicMatch.SnapshotSize];
            BitConverter.GetBytes(_state).CopyTo(state, 0);
            return state;
        }
        public void LoadState(ReadOnlySpan<byte> state) => throw new NotSupportedException();

        /// <summary>E30.j: the half, clock and score the match reports (RoomInfo); null: none, as the interface's default.</summary>
        public MatchClock? Clock { get; set; }
    }

    /// <summary>A client: the handshake, then every message it receives.</summary>
    internal sealed class Client
    {
        public readonly MemoryTransport Transport;
        public readonly ClientHandshake Handshake;
        public readonly int Server;
        public readonly List<Message> Received = new();

        public Client(MemoryNetwork network, MemoryTransport server, string name, HelloRole role = HelloRole.Play)
        {
            Transport = network.CreateEndpoint();
            Server = network.Connect(Transport, server);
            Handshake = new ClientHandshake(Transport, Server, RoomKey.FromText(Key), Version, name, () => network.Now, null, role);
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

    internal sealed class Room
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

        public Client Join(string name, HelloRole role = HelloRole.Play)
        {
            var c = new Client(Network, ServerEnd, name, role);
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

        public void Request(Client c, LobbyAction action, int a = 0, int b = 0)
        {
            c.Send(new LobbyRequest(action, a, b));
            Pump(2 * Network.Default.LatencyMs + 2);
        }

        public void Edit(Client c, MenuEditKind kind, params byte[] payload)
        {
            c.Send(new MenuEdit(kind, Core.Lobby.Revision, payload));
            Pump(2 * Network.Default.LatencyMs + 2);
        }

        /// <summary>Two clients, numbers 1 (team 0, host) and 2 (team 1), teams 3 and 5, started; step 0 is due 100 ms later.</summary>
        public (Client A, Client B) Started(Action<Client, Client>? tactics = null)
        {
            Client a = Join("a"), b = Join("b");
            Request(a, LobbyAction.Ready);                                                    // E24: the first two are the captains
            Request(b, LobbyAction.Ready);
            Assert.Equal(LobbyPhase.TeamSelect, Core.Lobby.Phase);
            Edit(a, MenuEditKind.TeamPick, 0, 3);
            Request(a, LobbyAction.Ready);
            Edit(b, MenuEditKind.TeamPick, 1, 5);
            Request(b, LobbyAction.Ready);
            Assert.Equal(LobbyPhase.Tactics, Core.Lobby.Phase);
            tactics?.Invoke(a, b);
            Request(a, LobbyAction.Ready);
            Request(b, LobbyAction.Ready);
            Request(a, LobbyAction.StartMatch);
            Assert.Equal(LobbyPhase.Match, Core.Lobby.Phase);
            return (a, b);
        }
    }

    internal static void SendInput(Client c, int number, int step, params byte[] pads) =>
        c.Send(new Input(number, step, pads, step - 1));

    /// <summary>Pumps <paramref name="ms"/> with the given clients playing: an input for the server's next step + 1 every 50 ms
    /// (pad from <paramref name="pad"/> by step and human number) and a Ping every 250 ms.</summary>
    internal static void Play(Room room, int ms, Func<int, int, byte>? pad = null, params (Client Client, int Number)[] players)
    {
        int t = 0;
        room.Pump(ms, () =>
        {
            t++;
            int step = room.Core.NextStep + 1;
            foreach ((Client c, int n) in players)
            {
                if (t % 50 == 0) SendInput(c, n, step, pad?.Invoke(step, n) ?? (byte)0);
                if (t % 250 == 0) c.Send(new Ping((uint)room.Network.Now, 0, step));
            }
        });
    }

    [Fact]
    public void HealthTakeOverAndGiveBackAreCommands()
    {
        var room = new Room();
        (Client a, Client b) = room.Started();
        room.Fake.Drivers = new Dictionary<int, int> { [0] = 1, [1] = 2 };             // human 1: side 0 position 0; 2: side 1 position 0
        Play(room, 100 + 900, null, (a, 1), (b, 2));
        Assert.Equal(HealthState.Active, room.Core.HealthOf(2));

        int frozen = room.Core.NextStep;                                                    // b's game stops; its Pings do not
        for (int i = 0; i < 6; i++)
        {
            b.Send(new Ping((uint)room.Network.Now, 0, frozen));
            Play(room, 250, null, (a, 1));
        }

        Assert.Equal(HealthState.Stalled, room.Core.HealthOf(2));
        Assert.Contains(room.Fake.Commands, c => c.Command.Id == CommandId.SetController && c.Command.Args.ToArray().SequenceEqual(new byte[] { 1, 0, 0 }));
        Assert.Contains(a.Got<Players>(), p => p.Entries.Any(e => e.Name == "b" && e.Health == (int)HealthState.Stalled));

        // Back: active again, but the position returns only in a pause (developer 2026-11-27).
        Play(room, 500, null, (a, 1), (b, 2));
        Assert.Equal(HealthState.Active, room.Core.HealthOf(2));
        Assert.Equal(0, room.Fake.HumanAt(1));
        room.Fake.Paused = true;
        Play(room, 200, null, (a, 1), (b, 2));
        Assert.Equal(2, room.Fake.HumanAt(1));
        Assert.Equal(1, room.Fake.HumanAt(0));
        Assert.Equal((int)HealthState.Active, a.Got<Players>().Last().Entries.Single(e => e.Name == "b").Health);
    }

    [Fact]
    public void HealthSilenceIsDisconnectedAndAClassicLineupGetsNeutralInput()
    {
        var room = new Room();
        (Client a, Client b) = room.Started();
        Play(room, 100 + 1000, (s, n) => 5, (a, 1), (b, 2));
        Assert.Equal(5, room.Fake.Inputs[^1][1]);
        Play(room, 6000, (s, n) => 5, (a, 1));                                                   // b sends nothing at all
        Assert.Equal(HealthState.Disconnected, room.Core.HealthOf(2));
        Assert.Equal(HealthState.Active, room.Core.HealthOf(1));
        Assert.Equal(0, room.Fake.Inputs[^1][1]);                                           // not its last pad repeated
        Assert.Equal(5, room.Fake.Inputs[^1][0]);
        Assert.DoesNotContain(room.Fake.Commands, c => c.Command.Id == CommandId.SetController);
    }

    [Fact]
    public void HealthAwayAfterAMinuteWithoutButtons()
    {
        var room = new Room();
        (Client a, Client b) = room.Started();
        Play(room, 100 + 59_000, (s, n) => n == 1 ? (byte)(s / 20 % 2) : (byte)0, (a, 1), (b, 2));                  // a presses something now and then
        Assert.Equal(HealthState.Active, room.Core.HealthOf(2));
        Play(room, 2000, (s, n) => n == 1 ? (byte)(s / 20 % 2) : (byte)0, (a, 1), (b, 2));
        Assert.Equal(HealthState.Away, room.Core.HealthOf(2));
        Assert.Equal(HealthState.Active, room.Core.HealthOf(1));
        Play(room, 200, (s, n) => 8, (a, 1), (b, 2));                                            // any button
        Assert.Equal(HealthState.Active, room.Core.HealthOf(2));
    }

    [Fact]
    public void HeldBreakWaitsWithoutALimitByDefault()
    {
        var room = new Room();
        (Client a, Client b) = room.Started();
        room.Fake.BreakAfter = 5;
        Play(room, 100 + 50 * 7, null, (a, 1), (b, 2));
        Assert.Equal(5, room.Core.NextStep);
        int pongs = a.Got<Ping>().Count();
        Play(room, 10 * 60_000, null, (a, 1), (b, 2));                                      // ten minutes: still waiting, still answering
        Assert.Equal(5, room.Core.NextStep);
        Assert.True(a.Got<Ping>().Count() >= pongs + 2000);
        Assert.Equal(HealthState.Active, room.Core.HealthOf(2));                            // nobody stalls in a held break
    }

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
        Assert.Equal(room.Core.Lobby.Kits.ToBytes(), start.Kits.ToBytes());                    // E20.e: the lobby's kits
        long t0 = start.StepZeroTimeMs;

        room.Pump((int)(t0 - room.Network.Now) + 49);                                          // due(0) + 49 ms: not yet
        Assert.Equal(0, room.Core.NextStep);
        room.Pump(1);                                                                          // due(0) + 49.92 ms
        Assert.Equal(1, room.Core.NextStep);
        room.Pump(1000);
        Assert.Equal(21, room.Core.NextStep);                                                  // 1050 ms / 49.92 ms
    }

    /// <summary>E25.m: a step whose inputs are all in is confirmed at once (at most EarlySteps ahead of the deadline); Ping keeps
    /// the deadline's step.</summary>
    [Fact]
    public void AStepIsConfirmedAsSoonAsEveryInputIsIn()
    {
        var room = new Room(latencyMs: 10);
        (Client a, Client b) = room.Started();
        long t0 = Assert.Single(a.Got<Start>()).StepZeroTimeMs;
        room.Pump((int)(t0 - room.Network.Now) + 10);                                          // due(0) + 10 ms: the deadline is 40 ms off
        Assert.Equal(0, room.Core.NextStep);
        SendInput(a, 1, 0, 0x01, 0x02, 0x03, 0x04, 0x05);
        room.Pump(12);
        Assert.Equal(0, room.Core.NextStep);                                                   // b's are missing
        SendInput(b, 2, 0, 0x11, 0x12);
        room.Pump(12);
        Assert.Equal(2, room.Core.NextStep);                                                   // 0 and 1 at once, before their deadlines
        Assert.Equal(0, room.Core.DeadlineStep(room.Network.Now));
        Assert.Equal(0x02, room.Core.History[1].Inputs[0]);
        Assert.Equal(0x12, room.Core.History[1].Inputs[1]);
        SendInput(b, 2, 2, 0x13, 0x14, 0x15);
        room.Pump(12);
        Assert.Equal(3, room.Core.NextStep);                                                   // at most EarlySteps ahead of the deadline
        Assert.Equal(0, room.Core.DeadlineStep(room.Network.Now));
        room.Pump(20);                                                                          // due(0) + D passed
        Assert.Equal(4, room.Core.NextStep);
        Assert.Equal(1, room.Core.DeadlineStep(room.Network.Now));
        Assert.Equal(0, room.Core.LateInputs);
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
        room.Pump(100);
        for (int s = 0; s < 30; s++)                                                           // a keeps playing (E5.p: else stalled)
        {
            SendInput(a, 1, s, (byte)(s + 1));
            room.Pump(50);
        }

        room.Pump(50);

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

        Assert.Equal(2, got.Count(c => c.FirstStep + c.Steps.Count - 1 == 20));               // E25.o: sent again 25 ms later
        Confirmed at20 = got.First(c => c.FirstStep + c.Steps.Count - 1 == 20);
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
    public void OnlyTheInvitedSpectatorMayTakeTheVacantPositionOnAPause()
    {
        var room = new Room();
        var (a, b) = room.Started();
        var fan = room.Join("fan", HelloRole.Watch);
        var other = room.Join("other", HelloRole.Watch);
        var lobby = room.Core.Lobby;
        room.Fake.Drivers = new Dictionary<int, int> { [0] = 1, [1] = 2 };
        const MenuEditKind invite = MenuEditKind.SeatInvite;
        room.Edit(fan, invite, 0, (byte)other.PlayerId, 5);
        room.Edit(a, invite, 0, (byte)fan.PlayerId, 0);
        room.Edit(a, invite, 0, (byte)b.PlayerId, 5);
        Assert.Null(lobby.State.Invitation);
        room.Edit(b, invite, 0, (byte)fan.PlayerId, 5);
        var state = fan.Received.OfType<LobbyState>().Last();
        Assert.True(state.CanInvite(fan.PlayerId));
        Assert.Equal(1, state.Invitation!.Value.Team);
        room.Edit(a, invite, 1);
        room.Edit(other, invite, 1);
        Assert.False(lobby.State.Invitation!.Value.Accepted);
        room.Edit(fan, invite, 2);
        Assert.Null(lobby.State.Invitation);
        room.Edit(b, invite, 0, (byte)fan.PlayerId, 5);
        room.Edit(fan, invite, 1);
        room.Pump(400);
        Assert.True(lobby.State.Invitation!.Value.Accepted);
        Assert.True(lobby.IsSpectator(fan.PlayerId));
        room.Fake.Paused = true;
        room.Pump(200);
        Assert.Null(lobby.State.Invitation);
        Assert.False(lobby.IsSpectator(fan.PlayerId));
        Assert.Equal(fan.PlayerId, lobby.HolderOf(4));
        Assert.Equal(4, room.Fake.HumanAt(11));
        Assert.Equal(4, lobby.Config.Lineup(1).Controllers[5]);
        Assert.Equal(1, room.Fake.HumanAt(0));
        Assert.Equal(2, room.Fake.HumanAt(1));
        Assert.Contains(room.Fake.Commands, entry => entry.Command.Id == CommandId.SetController);
        room.Edit(a, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Rematch);
        room.Edit(b, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept);
        Assert.Equal(4, lobby.Config.Lineup(1).Controllers[5]);
    }

    [Fact]
    public void OccupiedLivePositionBlocksAnAcceptedInvite()
    {
        var room = new Room();
        var (a, _) = room.Started();
        var fan = room.Join("fan", HelloRole.Watch);
        var lobby = room.Core.Lobby;
        room.Fake.Drivers = new Dictionary<int, int> { [4] = 1, [1] = 2 };
        room.Edit(a, MenuEditKind.SeatInvite, 0, (byte)fan.PlayerId, 2);
        room.Edit(fan, MenuEditKind.SeatInvite, 1);
        room.Fake.Paused = true;
        room.Pump(400);
        Assert.Null(lobby.State.Invitation);
        Assert.True(lobby.IsSpectator(fan.PlayerId));
        Assert.Equal(1, room.Fake.HumanAt(4));
        Assert.Equal(0, lobby.HolderOf(3));
    }

    [Fact]
    public void RestartRebuildsTheSameFixtureOnlyAfterTheOpposingCaptainAgrees()
    {
        var room = new Room();
        var (a, b) = room.Started();
        var fan = room.Join("fan", HelloRole.Watch);
        var lobby = room.Core.Lobby;
        var before = lobby.Config.ToBytes();
        room.Pump(500);
        room.Edit(fan, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Rematch);
        Assert.Equal(0, lobby.State.ReturnAskedBy);
        room.Edit(b, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Rematch);
        Assert.True(a.Received.OfType<LobbyState>().Last().RematchRequested);
        room.Edit(b, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept);
        room.Edit(a, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Decline);
        Assert.False(lobby.State.RematchRequested);
        Assert.Single(room.Matches);
        room.Edit(a, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Rematch);
        room.Edit(b, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept);
        Assert.Equal(2, room.Matches.Count);
        Assert.Equal(0, room.Core.NextStep);
        Assert.Equal(LobbyPhase.Match, lobby.Phase);
        Assert.Equal(before, lobby.Config.ToBytes());
        Assert.Equal(before, fan.Received.OfType<Start>().Last().Config.ToBytes());
        Assert.Equal(0, lobby.Series.Games);
        Assert.Equal(3, lobby.Series.Pick(0));
        Assert.Equal(5, lobby.Series.Pick(1));
        Assert.Empty(a.Received.OfType<ReportChunk>());
        Assert.False(lobby.State.RematchRequested);
        room.Fake.OverAfter = 2;
        room.Pump(500);
        Assert.Equal(1, lobby.Series.Games);
    }

    [Fact]
    public void ReturnToSelectionNeedsBothCaptainsAndLeavesNoResult()
    {
        var room = new Room();
        var (a, b) = room.Started();
        var fan = room.Join("fan", HelloRole.Watch);
        var lobby = room.Core.Lobby;
        var before = lobby.Config.ToBytes();
        room.Edit(fan, MenuEditKind.ReturnToTeams, 0);
        Assert.Equal(0, lobby.State.ReturnAskedBy);
        room.Edit(a, MenuEditKind.ReturnToTeams, 0);
        Assert.Equal(a.PlayerId, b.Received.OfType<LobbyState>().Last().ReturnAskedBy);
        room.Edit(a, MenuEditKind.ReturnToTeams, 1);
        room.Edit(fan, MenuEditKind.ReturnToTeams, 1);
        room.Edit(b, MenuEditKind.ReturnToTeams, 0);
        room.Pump(500);
        Assert.True(room.Core.NextStep > 0);
        Assert.Equal(LobbyPhase.Match, lobby.Phase);
        room.Edit(b, MenuEditKind.ReturnToTeams, 1);
        Assert.Null(room.Core.Match);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.Equal(0, lobby.State.ReturnAskedBy);
        Assert.True(fan.Received.OfType<LobbyState>().Last().Reselecting);
        Assert.True(lobby.State.CanEditConditions(a.PlayerId));
        Assert.Equal(before, lobby.Config.ToBytes());
        Assert.Equal(0, lobby.Series.Games);
        Assert.False(lobby.Series.IsUsed(0, 3));
        Assert.False(lobby.Series.IsUsed(1, 5));
        Assert.Equal(-1, lobby.Series.Pick(0));
        Assert.Equal(-1, lobby.Series.Pick(1));
        Assert.Equal(a.PlayerId, lobby.HolderOf(1));
        Assert.Equal(b.PlayerId, lobby.HolderOf(2));
        Assert.All(lobby.State.Slots, slot => Assert.False(slot.Ready));
        Assert.Empty(a.Received.OfType<ReportChunk>());
        room.Edit(a, MenuEditKind.Settings, new MatchConfig(rain: 2).ToBytes());
        Assert.Equal(2, lobby.Config.Rain);
        room.Edit(a, MenuEditKind.TeamPick, 0, 7);
        room.Request(a, LobbyAction.Ready);
        room.Edit(b, MenuEditKind.TeamPick, 1, 8);
        room.Request(b, LobbyAction.Ready);
        room.Request(a, LobbyAction.Ready);
        room.Request(b, LobbyAction.Ready);
        room.Request(a, LobbyAction.StartMatch);
        Assert.Equal(2, room.Matches.Count);
        room.Fake.OverAfter = 2;
        room.Pump(500);
        Assert.Equal(LobbyPhase.Result, lobby.Phase);
        Assert.Equal(1, lobby.Series.Games);
        Assert.True(lobby.Series.IsUsed(0, 7));
        Assert.False(lobby.Series.IsUsed(0, 3));
        room.Edit(b, MenuEditKind.ReturnToTeams, 0);
        Assert.Equal(0, lobby.State.ReturnAskedBy);
    }

    [Fact]
    public void EndingAtHalfTimeTimesOutBeforeANewRequestCanBeAccepted()
    {
        var room = new Room();
        var (a, b) = room.Started();
        var lobby = room.Core.Lobby;
        room.Fake.BreakAfter = 10;
        room.Pump(800);
        Assert.True(lobby.BreakOpen);
        room.Edit(b, MenuEditKind.ReturnToTeams, (byte)ReturnAction.EndSeries);
        Assert.Equal(b.PlayerId, lobby.State.ReturnAskedBy);
        room.Pump(20_000);
        Assert.Equal(0, lobby.State.ReturnAskedBy);
        room.Edit(a, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept);
        Assert.True(lobby.BreakOpen);
        room.Edit(a, MenuEditKind.ReturnToTeams, (byte)ReturnAction.EndSeries);
        room.Edit(b, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept);
        Assert.Null(room.Core.Match);
        Assert.False(lobby.BreakOpen);
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.Equal(0, lobby.Series.Games);
        Assert.Empty(a.Got<ReportChunk>());
    }

    [Fact]
    public void ReturnAtHalfTimeCanBeDeclinedAndExpiresInTwentySeconds()
    {
        var room = new Room();
        var (a, b) = room.Started();
        var lobby = room.Core.Lobby;
        room.Fake.BreakAfter = 10;
        room.Pump(800);
        Assert.True(lobby.BreakOpen);
        room.Edit(b, MenuEditKind.ReturnToTeams, 0);
        var late = new MenuEdit(MenuEditKind.ReturnToTeams, lobby.Revision, new byte[] { 1 });
        room.Edit(a, MenuEditKind.ReturnToTeams, 2);
        Assert.Equal(0, lobby.State.ReturnAskedBy);
        room.Edit(b, MenuEditKind.ReturnToTeams, 0);
        a.Send(late);
        room.Pump(19_990);
        Assert.Equal(b.PlayerId, lobby.State.ReturnAskedBy);
        room.Pump(10);
        Assert.Equal(0, lobby.State.ReturnAskedBy);
        room.Edit(a, MenuEditKind.ReturnToTeams, 1);
        Assert.True(lobby.BreakOpen);
        Assert.Equal(LobbyPhase.Match, lobby.Phase);
        room.Edit(b, MenuEditKind.ReturnToTeams, 0);
        room.Edit(a, MenuEditKind.ReturnToTeams, 1);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.False(lobby.BreakOpen);
        Assert.Null(room.Core.Match);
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
        LobbySlot Captain(int side) => room.Core.Lobby.State.Slots[room.Core.Lobby.Config.Lineup(side).Captain - 1];
        a.Send(new CommandRequest(ready));
        room.Pump(200);
        Assert.Equal(10, room.Core.NextStep);                                                  // b's captain is not ready
        Assert.True(Captain(0).Ready);                                                         // E25.q: the clients see a's readiness
        Assert.False(Captain(1).Ready);
        b.Send(new CommandRequest(ready));
        room.Pump(3);
        room.Pump(60);
        Assert.Equal(11, room.Core.NextStep);                                                  // re-based: step 10 due now
        Assert.False(room.Core.Lobby.BreakOpen);
        Assert.False(Captain(0).Ready || Captain(1).Ready);                                    // cleared with the break

        (int step, Command end) = Assert.Single(room.Fake.Commands);
        Assert.Equal((10, CommandId.EndBreak), (step, end.Id));
        Assert.Equal(MatchCommands.EndBreak(room.Core.Lobby.Config).Args.ToArray(), end.Args.ToArray());
        Assert.Equal((byte)Formation.F122, end.Args[7]);                                       // side 1 = team 1 (host team 0)
        Confirmed c = b.Got<Confirmed>().Last(x => x.FirstStep + x.Steps.Count - 1 == 10);
        Assert.Equal(CommandId.EndBreak, Assert.Single(c.Steps[^1].Commands).Id);
    }

    [Fact]
    public void TheCaptainsTunesGoInBeforeStepZeroAndBeforeTheBreaksEnd()
    {
        // E25.s: b's captain chose in Tactics (one chose: his), a's in the break (both chose: one of the two, the server's pick).
        var room = new Room();
        (Client a, Client b) = room.Started((_, b) => room.Edit(b, MenuEditKind.Music, 1, 0x52));
        room.Fake.BreakAfter = 10;
        room.Pump(100 + 50 * 12);
        Assert.Equal(10, room.Core.NextStep);
        (int step, Command first) = room.Fake.Commands[0];
        Assert.Equal((0, CommandId.Music, (byte)0x52), (step, first.Id, first.Args[0]));

        room.Edit(a, MenuEditKind.Music, 0, 0x04);
        Assert.Equal(new byte[] { 0x04, 0x52 }, room.Core.Lobby.State.Music);
        Command ready = MatchCommands.EndBreak(room.Core.Lobby.Config);
        a.Send(new CommandRequest(ready));
        b.Send(new CommandRequest(ready));
        room.Pump(70);
        var atBreak = room.Fake.Commands.Where(c => c.Step == 10).Select(c => c.Command).ToList();
        Assert.Equal(new[] { CommandId.Music, CommandId.EndBreak }, atBreak.Select(c => c.Id));
        Assert.Contains(atBreak[0].Args[0], new byte[] { 0x04, 0x52 });
        a.Send(new CommandRequest(MatchCommands.Music(0x06)));                                 // the server's only
        room.Pump(100);
        Assert.DoesNotContain(room.Fake.Commands, c => c.Command.Id == CommandId.Music && c.Command.Args[0] == 0x06);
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

        MatchStart offline = MatchStarter.StartPlayable(start.Config, rom, start.Seed, null);
        ClassicMatch match = offline.Match(rom, MatchRules.ForNetplay(start.Config));
        match.ViewRule = start.Config.ViewRule;                                 // E5.r: the room's view rule, as the server
        Assert.Equal(start.StartStateHash, match.Hash());
        Assert.True(offline.Extended);
        var after = new List<ulong>();
        foreach (ConfirmedStep step in room.Core.History)
        {
            Assert.Empty(step.Commands);
            match.Step(step.Inputs);
            after.Add(match.Hash());
        }

        foreach ((int step, ulong hash) in hashed) Assert.Equal(after[step], hash);
        Assert.Equal(served!.Hash(), after[^1]);
    }
}
