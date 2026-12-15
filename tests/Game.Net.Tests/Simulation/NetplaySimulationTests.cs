using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Client.Timing;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Net.Tests.Simulation;

/// <summary>
/// E5.i, the acceptance test of the netcode (NETPLAY.md): a server and 2..12 clients over the in-memory network with latency, jitter
/// and loss play 2000 steps of the real match; every client's confirmed state hashes must equal the server's at every 20th step.
/// The clients are <see cref="MatchClient"/> (rollback session, step clock, timing) after a real handshake and lobby.
/// </summary>
public sealed class NetplaySimulationTests
{
    private const string Version = "0.9.0", Key = "room-key";
    private const int Steps = 2000;
    private static readonly byte[] PackHash = Enumerable.Range(0, 32).Select(i => (byte)(i * 7 + 3)).ToArray();

    private readonly ITestOutputHelper _output;

    public NetplaySimulationTests(ITestOutputHelper output) => _output = output;

    /// <summary>Human-like pads: a random value (no Start, no Select) held for 3..30 steps.</summary>
    internal sealed class Pads
    {
        private readonly Random _random;
        private byte _pad;
        private int _until = -1;

        public Pads(int seed) => _random = new Random(seed);

        public byte At(int step)
        {
            if (step < _until) return _pad;
            _pad = (byte)(_random.Next(256) & ~0x30);
            _until = step + 3 + _random.Next(28);
            return _pad;
        }
    }

    internal sealed class Peer
    {
        public readonly string Name;
        public readonly MemoryTransport Transport;
        public readonly ClientHandshake Handshake;
        public readonly int Server;
        public readonly ClientTiming Timing = new();
        public readonly Pads Pads;
        public readonly List<(int Step, ulong Hash)> Hashes = new();
        public MatchClient? Match;
        public Start? Start;
        public int Number;
        public int Desyncs;
        public int LastStateStep = -1;                                                       // the State being loaded (E5.j)
        public CloseReason? Left;
        public readonly List<string> Log = new();
        public Players? LastPlayers;
        public CloseReason? Rejected;
        public bool Gone;                                                                    // the connection was dropped (E5.k)
        public byte? Hold;                                                                   // a pad held instead of Pads (E5.k)
        public Func<int, byte>? PadSource;                                                   // pads by step instead of Pads (E25.l)
        private State? _early;                                                               // a State before the match client exists
        private readonly MemoryNetwork _network;
        private long _lastPing = -ClientTiming.PingIntervalMs;

        public Peer(MemoryNetwork network, MemoryTransport server, string name, int seed, byte[]? reconnectToken = null)
        {
            _network = network;
            Name = name;
            Pads = new Pads(seed);
            Transport = network.CreateEndpoint();
            Server = network.Connect(Transport, server);
            Handshake = new ClientHandshake(Transport, Server, RoomKey.FromText(Key), Version, name, () => network.Now);
            Transport.Connected += _ => Handshake.Begin();
            Handshake.Finished += _ =>
            {
                Send(new PeerInfo(PackHash, "classic"));
                if (reconnectToken != null) Send(new Reconnect(reconnectToken, -1));
            };
            Transport.Received += (peer, _, data) =>
            {
                if (Handshake.OnReceived(peer, data.Span)) return;
                Message m = MessageCodec.Read(data.Span);
                if (m is State state) LastStateStep = state.Step;
                if (m is Leave leave) Left = leave.Reason;
                if (m is Players players) LastPlayers = players;
                if (m is Reject reject) Rejected = reject.Reason;
                if (m is State early && Match == null)
                {
                    _early = early;
                    return;
                }

                if (Match != null && Match.OnMessage(m, network.Now)) return;
                if (m is Ping ping) Timing.OnPong(ping.EchoTimeMs, ping.SenderTimeMs, (uint)network.Now, ping.SenderStep, -1);
                else if (m is Start start) Start = start;
            };
        }

        /// <summary>A State that came before Start was handled (a reconnect): the match client takes it now.</summary>
        public void TakeEarlyState()
        {
            if (_early == null || Match == null) return;
            Match.OnMessage(_early, _network.Now);
            _early = null;
        }

        /// <summary>The connection drops (the server sees a disconnect); the peer stops.</summary>
        public void Drop()
        {
            Gone = true;
            Transport.Disconnect(Server);
        }

        public void Send(Message m) => Transport.Send(Server, m.Channel, MessageCodec.ToBytes(m));

        public void Tick()
        {
            long now = _network.Now;
            if (Left != null || Gone) return;                                                // disconnected
            if (Match != null)
            {
                int step = Match.Session.Present + Match.Session.Delay;
                byte pad = PadSource?.Invoke(step) ?? Pads.At(step);
                Match.Tick(now, Hold ?? pad);
                return;
            }

            if (Handshake.State == HandshakeState.Welcomed && now - _lastPing >= ClientTiming.PingIntervalMs)
            {
                _lastPing = now;
                Send(new Ping((uint)now, 0, -1));
            }
        }
    }

    internal sealed class Run
    {
        public readonly MemoryNetwork Network = new(11);
        public readonly MemoryTransport ServerEnd;
        public readonly ServerCore Core;
        public readonly List<Peer> Peers = new();
        public readonly List<(int Step, ulong Hash)> ServerHashes = new();
        public readonly List<string> Log = new();
        /// <summary>Wraps a client's match (E5.j: a corrupting decorator).</summary>
        public Func<Peer, INetMatch, INetMatch>? Wrap;
        private readonly ClassicPrgRom _rom;
        private readonly Random _random = new(1);

        /// <param name="config">The room's first config (null: the server's default, a Wide room).</param>
        public Run(ClassicPrgRom rom, MatchConfig? config = null)
        {
            _rom = rom;
            ServerEnd = Network.CreateEndpoint();
            var options = new ServerOptions(RoomKey.FromText(Key), Version, PackHash, () => Network.Now,
                (config, seed) => ClassicNetMatch.Create(rom, config, seed))
            {
                RoomName = "sim",
                Config = config,
                Random = _random.NextBytes,                                              // distinct tokens (E5.k)
            };
            Core = new ServerCore(ServerEnd, options);
            Core.Log += Log.Add;
            Core.Hashed += (s, h) => ServerHashes.Add((s, h));
        }

        public void Pump(int ms)
        {
            for (int i = 0; i < ms; i++)
            {
                Network.Advance(1);
                Core.Tick();
                foreach (Peer p in Peers)
                {
                    if (p.Gone) continue;
                    p.Transport.Poll();
                    if (p.Match == null && p.Start != null) Begin(p);
                    p.Tick();
                }
            }
        }

        internal void Begin(Peer p)
        {
            Start start = p.Start!;
            INetMatch match = ClassicNetMatch.Create(_rom, start.Config, start.Seed);
            if (Wrap != null) match = Wrap(p, match);
            p.Match = new MatchClient(match, start, p.Number, p.Timing, Network.Now, p.Send);
            p.Match.Log += p.Log.Add;
            p.TakeEarlyState();
            p.Match.Session.StepConfirmed += (s, h) => { if ((s + 1) % ServerCore.HashInterval == 0) p.Hashes.Add((s, h)); };
            p.Match.Session.Desync += (_, _, _) => p.Desyncs++;
        }

        public Peer Join(string name, LinkConditions link, byte[]? reconnectToken = null, int number = 0)
        {
            var p = new Peer(Network, ServerEnd, name, Peers.Count * 101 + 7, reconnectToken) { Number = number };
            Network.SetLink(p.Transport, ServerEnd, link);
            Peers.Add(p);
            for (int i = 0; i < 3000 && p.Handshake.State != HandshakeState.Welcomed; i++) Pump(1);
            Assert.Equal(HandshakeState.Welcomed, p.Handshake.State);
            Pump(400);                                                                       // PeerInfo arrives
            return p;
        }

        public void Request(Peer p, LobbyAction action, int a = 0, int b = 0)
        {
            p.Send(new LobbyRequest(action, a, b));
            Pump(400);
        }

        public void Edit(Peer p, MenuEditKind kind, params byte[] payload)
        {
            p.Send(new MenuEdit(kind, Core.Lobby.Revision, payload));
            Pump(400);
        }
    }

    /// <summary>Joins the peers, takes the human numbers, picks teams and starts the match (phase Match).</summary>
    internal static List<Peer> StartMatch(Run run, int humans, int spectators, Func<int, LinkConditions> link)
    {
        // E24: the humans join and the captains (the first two) draft them in turns; the spectators join after the draft (a player in
        // the list at the end of the draft would have to be picked while positions are free).
        var players = new List<Peer>();
        for (int i = 0; i < humans; i++) players.Add(run.Join($"h{i + 1}", link(i)));
        for (int n = 1; n <= humans; n++) players[n - 1].Number = n;
        for (int n = 3; n <= humans; n++)
        {
            Peer captain = players[(n - 1) % 2];
            run.Request(captain, LobbyAction.Select, players[n - 1].Handshake.PlayerId);
            run.Request(captain, LobbyAction.Place, (n - 1) % 2, (n - 1) / 2);
        }

        foreach (Peer p in players.Take(Math.Min(humans, 2))) run.Request(p, LobbyAction.Ready);
        Assert.Equal(LobbyPhase.TeamSelect, run.Core.Lobby.Phase);
        for (int i = humans; i < humans + spectators; i++) players.Add(run.Join($"s{i + 1 - humans}", link(i)));
        run.Edit(players[0], MenuEditKind.TeamPick, 0, 3);
        run.Request(players[0], LobbyAction.Ready);
        run.Edit(players[1], MenuEditKind.TeamPick, 1, 5);
        foreach (Peer p in players.Take(humans).Skip(1)) run.Request(p, LobbyAction.Ready);
        Assert.Equal(LobbyPhase.Tactics, run.Core.Lobby.Phase);
        foreach (Peer p in players.Take(humans)) run.Request(p, LobbyAction.Ready);
        run.Request(players[0], LobbyAction.StartMatch);
        Assert.Equal(LobbyPhase.Match, run.Core.Lobby.Phase);
        return players;
    }

    private void Play(int humans, int spectators, Func<int, LinkConditions> link)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var run = new Run(new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr));
        List<Peer> players = StartMatch(run, humans, spectators, link);

        while (run.Core.NextStep < Steps && run.Core.Match != null) run.Pump(50);
        run.Pump(1000);                                                                      // the last confirmations arrive
        Assert.True(run.Core.NextStep >= Steps, $"the match stopped at {run.Core.NextStep}");

        Dictionary<int, ulong> truth = run.ServerHashes.ToDictionary(x => x.Step, x => x.Hash);
        Assert.True(truth.Count >= Steps / ServerCore.HashInterval - 1);
        if (run.Core.Match is ClassicNetMatch net && net.Match.Humans != null)                // E5.k: nobody lost a position to the AI
            for (int h = 1; h <= humans; h++) Assert.True(net.PositionOf(h) >= 0, $"human {h} has no position");
        _output.WriteLine($"{humans} humans, {spectators} spectators; server: {run.Core.NextStep} steps, late inputs {run.Core.LateInputs}");
        foreach (Peer p in players)
        {
            MatchClient m = p.Match!;
            int compared = 0;
            foreach ((int step, ulong hash) in p.Hashes)
            {
                Assert.True(truth.TryGetValue(step, out ulong server), $"{p.Name}: no server hash for step {step}");
                Assert.True(server == hash, $"{p.Name}: step {step} hash {hash:X16}, server {server:X16}");
                compared++;
            }

            _output.WriteLine($"  {p.Name}: confirmed {m.Session.ConfirmedSteps}, hashes compared {compared}, rollbacks {m.Session.Rollbacks}, " +
                $"re-simulated {m.Session.ResimulatedSteps}, held {m.HeldSteps}, d {m.Session.Delay}, RTT {p.Timing.Rtt} ms, " +
                $"jitter {p.Timing.Jitter} ms, lead {p.Timing.TargetLead}, clock re-bases {m.Clock.Rebases}");
            Assert.Equal(0, p.Desyncs);
            Assert.True(compared >= truth.Count - 3, $"{p.Name}: only {compared} of {truth.Count} hashes compared");
            Assert.True(m.HeldSteps * 100 <= m.Session.ConfirmedSteps, $"{p.Name}: held {m.HeldSteps} of {m.Session.ConfirmedSteps} steps");
        }
    }

    [SkippableFact]
    public void TwoClientsAt30Ms() => Play(2, 0, i => new LinkConditions(30));

    [SkippableFact]
    public void FourClientsAt30To80MsWithLoss() => Play(4, 0, i => new LinkConditions(30 + i * 50 / 3, 0, 0.02));

    [SkippableFact]
    public void TwelveClientsAt80MsWithJitterAndLoss() => Play(4, 8, i => new LinkConditions(80, 15, 0.05));

    /// <summary>Beyond the card: twelve humans, 6 v 6 (the extended line-up of E6, 12 pad bytes per step).</summary>
    [SkippableFact]
    public void TwelveHumansAt80MsWithJitterAndLoss() => Play(12, 0, i => new LinkConditions(80, 15, 0.05));
}
