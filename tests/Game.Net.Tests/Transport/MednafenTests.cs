using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Net.Tests.Transport;

public sealed class MednafenTests(ITestOutputHelper output)
{
    private const string Address = "127.0.0.1";

    // Measure both time spent in the client and time outside the polling loop.
    // No logging while a connection is being established.
    private void WaitForRelay(string stage, Func<bool> ready, Action tick, Func<string> progress,
        int timeout = 4000, int sleep = 1, Func<bool>? closed = null)
    {
        var watch = Stopwatch.StartNew();
        long last = 0, maxGap = 0, maxTick = 0;
        int polls = 0;
        string Details() => $"WAIT {stage} ms={watch.ElapsedMilliseconds} polls={polls} gap={maxGap} tick={maxTick} {progress()}";
        while (!ready())
        {
            long now = watch.ElapsedMilliseconds;
            maxGap = Math.Max(maxGap, now - last);
            if (closed?.Invoke() == true) throw new InvalidOperationException($"Client closed. {Details()}");
            if (now >= timeout) throw new TimeoutException(Details());
            tick();
            polls++;
            last = watch.ElapsedMilliseconds;
            maxTick = Math.Max(maxTick, last - now);
            Thread.Sleep(sleep);
        }
        output.WriteLine(Details());
    }

    private static void Until(Func<bool> done, Action tick, int timeout = 4000,
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        var clock = Stopwatch.StartNew();
        while (!done())
        {
            if (clock.ElapsedMilliseconds > timeout) throw new TimeoutException($"Mednafen loopback timed out at line {line}.");
            tick();
            Thread.Sleep(1);
        }
    }

    // A scripted protocol 3 peer keeps these tests independent of an installed server.
    private sealed class Wire : IDisposable
    {
        private readonly TcpClient _tcp;
        private readonly NetworkStream _stream;
        public byte[] Login { get; }
        public void RosterEcho(ITransport endpoint)
        {
            Until(() => _tcp.Available >= 6, endpoint.Poll);
            Assert.Equal(new byte[] { 0x94, 1, 0, 0, 0, 1 }, Read(6));
        }
        public byte[] Nick { get; }

        public Wire(TcpListener server, ITransport endpoint)
        {
            Until(server.Pending, endpoint.Poll);
            _tcp = server.AcceptTcpClient();
            _tcp.ReceiveTimeout = 2000;
            _stream = _tcp.GetStream();
            Until(() => _tcp.Available >= 4, endpoint.Poll);
            Login = Read(BitConverter.ToInt32(Read(4)));
            Nick = Login[97..(Login.Length - BitConverter.ToInt32(Login, 36))];
        }

        public byte[] Read(int count)
        {
            var bytes = new byte[count];
            _stream.ReadExactly(bytes);
            return bytes;
        }

        public byte[] Packet(ITransport endpoint)
        {
            while (true)
            {
                Until(() => _tcp.Available >= 5, endpoint.Poll);
                var header = Read(5);
                var data = Read(BitConverter.ToInt32(header, 1));
                if (header[0] == 0x94) { Write(Frame(0x94, data)); continue; }
                Assert.Equal(0x80, header[0]);
                return data;
            }
        }

        public void Write(byte[] data) => _stream.Write(data);
        public static byte[] Frame(byte command, byte[] payload) =>
            BitConverter.GetBytes(payload.Length).Append(command).Concat(payload).ToArray();
        public byte[] Player(byte command) => Frame(command, new byte[8].Concat(Nick).ToArray());
        public void Dispose() => _tcp.Dispose();
    }

    [Fact]
    public void BroadcastRequiresAuthoritySignatureAndRejectsReplayAndOldKeys()
    {
        using var host = MednafenBroadcast.Create(out var keys);
        using var reader = MednafenBroadcast.Open(keys)!;
        using var replacement = MednafenBroadcast.Create(out var newKeys);
        using var newReader = MednafenBroadcast.Open(newKeys)!;
        byte[] data = Encoding.ASCII.GetBytes("confirmed step");
        var first = host.Packet(data, 7)[5..];
        var next = host.Packet(data, 8)[5..];
        Assert.True(first.AsSpan().IndexOf(data) < 0);
        Assert.Null(reader.Read(next));
        var forged = first.ToArray();
        forged[^1] ^= 1;
        Assert.Null(reader.Read(forged));
        var plain = reader.Read(first)!;
        Assert.Equal(7, BitConverter.ToInt32(plain));
        Assert.Equal(data, plain[4..]);
        Assert.Null(reader.Read(first));
        Assert.NotNull(reader.Read(next));
        Assert.Null(newReader.Read(first));
        var rotated = replacement.Packet(data, 9)[5..];
        Assert.Null(reader.Read(rotated));
        Assert.NotNull(newReader.Read(rotated));
    }

    [Fact]
    public void FragmentedRosterPrivateTrafficTamperReplayAndDeparture()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        const string key = "test room secret";
        using var server = MednafenTransport.Host(Address, port, key);
        using var host = new Wire(listener, server);
        using var first = MednafenTransport.Connect(Address, port, key, "password");
        using var a = new Wire(listener, first);
        using var second = MednafenTransport.Connect(Address, port, key);
        using var b = new Wire(listener, second);
        Assert.Equal(host.Login[..16], a.Login[..16]);
        Assert.Equal("5F4DCC3B5AA765D61D8327DEB882CF99", Convert.ToHexString(a.Login[16..32]));
        Assert.Equal(3, a.Login[32]);
        Assert.Equal(1, a.Login[33]);
        Assert.Equal(4, a.Login[48]);
        Assert.Equal(0, a.Login[96]);
        Assert.DoesNotContain(key, Encoding.ASCII.GetString(a.Login));
        Assert.False(a.Nick.SequenceEqual(b.Nick));

        var ids = new List<int>();
        server.Connected += ids.Add;
        int one = -1, two = -1;
        first.Connected += p => one = p;
        second.Connected += p => two = p;
        var h = host.Player(0xb0);
        host.Write(h[..3]);
        server.Poll();
        Assert.Empty(ids);
        host.Write(h[3..].Concat(Wire.Frame(0x81, [])).Concat(a.Player(0xa0)).Concat(b.Player(0xa0)).ToArray());
        // The relay can put us in a free slot before the host, even with a fragmented list.
        a.Write(a.Player(0xb0));
        a.RosterEcho(first);
        Assert.Null(first.Failure);
        a.Write(host.Player(0xa0).Concat(Wire.Frame(0x94, [1])).ToArray());
        b.Write(host.Player(0xa0).Concat(a.Player(0xa0)).Concat(b.Player(0xb0)).ToArray());
        void Pump() { server.Poll(); first.Poll(); second.Poll(); }
        Until(() => ids.Count == 3 && one >= 0 && two >= 0, Pump);

        byte[] token = Encoding.ASCII.GetBytes("private reconnect value");
        var received = new List<byte[]>();
        first.Received += (_, _, data) => received.Add(data.ToArray());
        int leaked = 0;
        second.Received += (_, _, _) => leaked++;
        int deliveries = 0;
        server.Received += (_, _, _) => deliveries++;
        server.Send(ids[1], Channels.Reliable, token);
        var encrypted = host.Packet(server);
        Assert.True(encrypted.AsSpan().IndexOf(token) < 0);
        byte[] valid = Wire.Frame(0x80, encrypted);
        var corrupt = valid.ToArray();
        corrupt[^1] ^= 1;
        b.Write(valid);
        host.Write(valid);
        a.Write(corrupt.Concat(valid).Concat(valid).ToArray());
        Until(() => received.Count != 0, Pump);
        Assert.Equal(token, Assert.Single(received));
        first.Send(one, Channels.Unreliable, new byte[] { 1, 2 });
        var reply = Wire.Frame(0x80, a.Packet(first));
        int from = -1;
        server.Received += (p, channel, data) =>
        {
            Assert.Equal(Channels.Unreliable, channel);
            Assert.Equal(new byte[] { 1, 2 }, data.ToArray());
            from = p;
        };
        host.Write(reply);
        Until(() => from >= 0, Pump);
        Assert.Equal(ids[1], from);
        Assert.Equal(0, leaked);
        Assert.Equal(1, deliveries);
        server.Confirm(ids, token, 3);
        byte[] Share() => Wire.Frame(0x80, host.Packet(server));
        var group = Share().Concat(Share()).Concat(Share()).ToArray();
        a.Write(group);
        b.Write(group);
        Until(() => received.Count == 2 && leaked == 1, Pump);
        Assert.Equal(3, second.LateInputs);
        server.Confirm(ids.Take(2).ToArray(), token, 5);
        var rotated = Share().Concat(Share()).ToArray();
        a.Write(rotated);
        b.Write(rotated);
        Until(() => received.Count == 3, Pump);
        Assert.Equal(5, first.LateInputs);
        Assert.Equal(3, second.LateInputs);
        Assert.Equal(1, leaked);
        string? failure = null;
        first.Disconnected += (_, why) => failure = why;
        a.Write(host.Player(0xa1));
        Until(() => failure != null, Pump);
        Assert.Equal("net.med.left", failure);
    }

    [Fact]
    public void LoginProgressDistinguishesSilentRelayFromIncompleteRosterAndClosedRoom()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var guest = MednafenTransport.Connect(Address, ((IPEndPoint)listener.LocalEndpoint).Port, "room");
        using var wire = new Wire(listener, guest);
        void WaitForGuest(int timeout) => WaitForRelay("scripted", () => guest.Ready, guest.Poll,
            () => guest.LoginProgress, timeout, closed: () => guest.Failure != null);

        var silent = Assert.Throws<TimeoutException>(() => WaitForGuest(25));
        Assert.Contains("WAIT scripted", silent.Message);
        Assert.Matches(@"tcp=\d+ login=\d+ rx=-1 roster=-1 status=pending", silent.Message);

        wire.Write(wire.Player(0xb0));
        wire.RosterEcho(guest);
        Assert.Matches(@"rx=\d+ roster=-1 status=pending", guest.LoginProgress);

        wire.Write(Wire.Frame(0x94, [1]));
        var closed = Assert.Throws<InvalidOperationException>(() => WaitForGuest(4000));
        Assert.Matches(@"roster=\d+ status=net\.med\.absent", closed.Message);
    }

    [Theory]
    [InlineData(true, "net.med.protocol")]
    [InlineData(false, "net.med.absent")]
    public void InvalidLengthOrMissingHostClosesBeforeHandshake(bool oversized, string expected)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var guest = MednafenTransport.Connect(Address, ((IPEndPoint)listener.LocalEndpoint).Port, "room");
        using var wire = new Wire(listener, guest);
        string? failure = null;
        guest.Disconnected += (_, why) => failure = why;
        wire.Write(oversized ? new byte[] { 255, 255, 255, 255, 128 } : wire.Player(0xb0));
        if (!oversized)
        {
            wire.RosterEcho(guest);
            wire.Write(Wire.Frame(0x94, [1]));
        }
        Until(() => failure != null, guest.Poll);
        Assert.Equal(expected, failure);
    }

    [SkippableFact]
    public void MednafenRestoreKeepsTheScoreClockAndConfirmedStep()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(humans0: 1, humans1: 1);
        var match = ClassicNetMatch.Create(rom, config, 17);
        var series = new Series(21);
        var start = new Start(config, series, 17, match.Hash(), 0);
        var lobby = new LobbyState(12, new LobbySlot[12], 1, new byte[32], config, series, LobbyPhase.Match, "room");
        for (int i = 0; i < 50; i++) match.Step(new byte[12]);
        byte[] snapshot = match.SaveState();
        // Non-zero BCD score fixture at the two HUD bytes used by ClassicNetMatch.Clock.
        snapshot[0x52E] = 3;
        snapshot[0x52F] = 2;
        match.LoadState(snapshot);
        var session = new Kunio.Game.Net.Client.Rollback.RollbackSession(match, 2);
        session.Resync(50, snapshot);
        ulong confirmed = match.Hash();
        var clock = match.Clock;
        Assert.True(session.TryAdvance()); // unconfirmed local prediction must not become the authority
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var relay = MednafenTransport.Host(Address, ((IPEndPoint)listener.LocalEndpoint).Port, "room");
        relay.Recovery = new MednafenRecovery(lobby, start, session.CaptureConfirmed());
        using var server = new ServerCore(relay, new ServerOptions(RoomKey.FromText("room"), Hello.CurrentGameVersion,
            new byte[32], () => 0, (cfg, seed) => ClassicNetMatch.Create(rom, cfg, seed)));
        Assert.Equal(50, server.NextStep);
        Assert.Equal(confirmed, server.Match!.Hash());
        Assert.Equal(clock, server.Match.Clock);
        Assert.Equal(5, server.Match.Clock!.Value.Score0 + server.Match.Clock.Value.Score1);
    }

    [SkippableTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void MednafenRestoreKeepsInvitedKeeperForSuccessionAndRematch(bool captainLeft)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        ClassicNetMatch Create(MatchConfig config, ushort seed) => ClassicNetMatch.Create(rom, config, seed);
        var room = new Server.ServerCoreTests.Room(factory: Create);
        using var prior = room.Core;
        const string key = "1234567890ABCDEF12345678-007";
        var (a, b) = room.Started((host, _) =>
            room.Edit(host, MenuEditKind.Music, [0, 4, .. Encoding.ASCII.GetBytes(key)]));
        var fan = room.Join("keeper", HelloRole.Watch);
        var match = prior.Match!;
        var pause = match.SaveState();
        pause[ClassicMatch.StateSize + 1] = 1;
        match.LoadState(pause);
        room.Edit(a, MenuEditKind.SeatInvite, (byte)SeatAction.Offer, fan.PlayerId, 5);
        room.Edit(fan, MenuEditKind.SeatInvite, (byte)SeatAction.Accept);
        room.Pump(400);
        Assert.Equal(3, match.HumanAt(10));
        // A later locker edit must survive recovery, but not a restart.
        prior.Lobby.BreakOpen = true;
        room.Edit(a, MenuEditKind.Music, 0, 3);
        Assert.Equal(3, prior.Lobby.TakeMusic(_ => 0));
        room.Edit(a, MenuEditKind.Lineup, 0, (byte)Formation.F122, 0, 1, 2, 3, 4, 5, 0, 1, 0, 0, 0, 3, 1);
        var snapshot = b.Got<LobbyState>().Last();
        Assert.Equal(Formation.F122, snapshot.Config.Lineup(0).Formation);
        Assert.Empty(snapshot.MatchTrack);
        var start = b.Got<Start>().Single();
        var hash = Server.ServerCoreTests.PackHash;
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var relay = MednafenTransport.Host(Address, ((IPEndPoint)listener.LocalEndpoint).Port, "room");
        relay.Recovery = new MednafenRecovery(snapshot, start, new State(prior.NextStep, match.SaveState()));
        using var server = new ServerCore(relay, new ServerOptions(RoomKey.FromText("room"), Hello.CurrentGameVersion,
            hash, () => 0, Create));
        Assert.Equal(match.Hash(), server.Match!.Hash());
        var lobby = server.Lobby;
        foreach (int number in captainLeft ? new[] { 2, 3 } : new[] { 1, 2, 3 })
        {
            lobby.Join(number, "new" + number);
            lobby.SetPeerInfo(number, hash);
            Assert.True(lobby.Reclaim(number, number, out string why), why);
        }
        lobby.ReplaceMissingCaptains();
        Assert.Equal(4, lobby.Opening!.Tune);
        Assert.Equal(Formation.F122, lobby.Config.Lineup(0).Formation);
        void Vote(int id, ReturnAction action)
        {
            var edit = new MenuEdit(MenuEditKind.ReturnToTeams, lobby.Revision, [(byte)action]);
            Assert.True(lobby.Edit(id, edit, out var reason), reason);
        }
        Vote(2, ReturnAction.Rematch);
        Vote(captainLeft ? 3 : 1, ReturnAction.Accept);
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        Assert.Equal(3, lobby.HolderOf(3));
        Assert.Equal(key, lobby.State.MatchTrack);
        var restarted = lobby.Config.Lineup(0);
        Assert.Equal(3, restarted.Controllers[5]);
        Assert.Equal(1, restarted.Controllers[0]);
        Assert.Equal(Formation.F212, restarted.Formation);
        Assert.Equal(captainLeft ? 3 : 1, restarted.Captain);
        Assert.Equal(0, start.Config.Lineup(0).Controllers[5]);
    }

    [Fact]
    public void AutomaticMednafenDoesNotCreateOnRefusal()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var room = new MednafenRoom(Address, ((IPEndPoint)listener.LocalEndpoint).Port, "room", "", true,
            _ => throw new InvalidOperationException("unexpected creation"));
        using var wire = new Wire(listener, room);
        string? failure = null;
        room.Disconnected += (_, why) => failure = why;
        wire.Write(Wire.Frame(0x93, Encoding.ASCII.GetBytes("refused")));
        Until(() => failure != null, room.Poll);
        Assert.Equal("net.med.refused", failure);
        Assert.Null(room.Host);
        Assert.False(listener.Pending());
    }

    [SkippableFact]
    public void AutomaticMednafenLobbyTransfersBeforeKickoff()
    {
        Skip.IfNot(int.TryParse(Environment.GetEnvironmentVariable("KUNIO_MEDNAFEN_TEST_PORT"), out int port),
            "Set KUNIO_MEDNAFEN_TEST_PORT for a local Mednafen-Server.");
        var watch = Stopwatch.StartNew();
        string secret = Guid.NewGuid().ToString("N");
        var key = RoomKey.FromText(secret);
        byte[] hash = new byte[32];
        MednafenRoom Room() => new(Address, port, secret, "", true,
            now => new ServerOptions(key, Hello.CurrentGameVersion, hash, now, (_, _) => throw new InvalidOperationException()));
        var rooms = new Dictionary<NetClient, MednafenRoom>();
        NetClient Client(MednafenRoom room, string name)
        {
            var client = new NetClient(room, key, Hello.CurrentGameVersion, name, hash,
                "classic", () => watch.ElapsedMilliseconds, _ => throw new InvalidOperationException());
            rooms.Add(client, room);
            return client;
        }
        void WaitFor(string stage, Func<bool> ready, params NetClient[] clients) =>
            WaitForRelay(stage, ready, () => { foreach (var client in clients) client.Tick(0); },
                () => string.Join(", ", clients.OrderBy(c => c.SameGameplay).Select(c =>
                    $"{c.Name}/{c.Stage}/{c.IsHost}/{c.PlayerId}/{c.Players?.Entries.Count}/" +
                    $"{c.Lobby?.Draft.Captain(1)}/{c.CloseText} {rooms[c].Relay.LoginProgress}")),
                closed: () => clients.Any(c => c.Stage == NetClientStage.Closed));
        using var first = Client(Room(), "first");
        WaitFor("create", () => first.IsHost, first);
        using var room = Room();
        using var second = Client(room, "second");
        WaitFor("join", () => second.Lobby?.Draft.Captain(1) == second.PlayerId && second.SameGameplay, first, second);
        var token = second.ReconnectToken;
        first.Dispose();
        WaitFor("takeover", () => room.Host != null && second.IsHost && second.SameGameplay, second);
        Assert.False(token.SequenceEqual(second.ReconnectToken));
        using var third = Client(Room(), "third");
        WaitFor("after", () => third.SameGameplay && second.Players?.Entries.Count == 2, second, third);
        Assert.False(third.IsHost);
    }

    [SkippableFact]
    public void AutomaticMednafenRoomSurvivesTwoHostChanges() => RunHandover(promote: false);

    [SkippableFact]
    public void AutomaticMednafenKeepsInvitedKeeperAcrossHostLossAndRematch() => RunHandover(promote: true);

    private void RunHandover(bool promote)
    {
        Skip.IfNot(int.TryParse(Environment.GetEnvironmentVariable("KUNIO_MEDNAFEN_TEST_PORT"), out int port),
            "Set KUNIO_MEDNAFEN_TEST_PORT for a local Mednafen-Server 0.5.2.");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        string secret = Guid.NewGuid().ToString("N");
        var key = RoomKey.FromText(secret);
        var clock = Stopwatch.StartNew();
        byte[] hash = new byte[32];
        var clients = new List<NetClient>();
        var rooms = new Dictionary<NetClient, MednafenRoom>();
        var hashes = new Dictionary<NetClient, Dictionary<int, ulong>>();
        var restored = new Dictionary<NetClient, (int Step, ulong Hash)>();
        NetClient? pauseBy = null;
        NetClient Join(string name, bool watch = false)
        {
            var room = new MednafenRoom(Address, port, secret, "", !watch,
                now => new ServerOptions(key, Hello.CurrentGameVersion, hash, now,
                    (config, seed) => ClassicNetMatch.Create(rom, config, seed))
                {
                    StartDelayMs = 250,
                    Config = promote ? new MatchConfig(simulationFps: 60) : null,
                });
            var c = new NetClient(room, key, Hello.CurrentGameVersion, name, hash, "classic", () => clock.ElapsedMilliseconds,
                start => ClassicNetMatch.Create(rom, start.Config, start.Seed), role: watch ? HelloRole.Watch : HelloRole.Play);
            rooms.Add(c, room);
            hashes[c] = new();
            c.MatchStarted += m =>
            {
                if (m.Session.ConfirmedSteps > 0) restored[c] = (m.Session.ConfirmedSteps, m.Session.Match.Hash());
                m.Session.StepConfirmed += (k, h) => hashes[c][k] = h;
            };
            clients.Add(c);
            return c;
        }
        void Wait(Func<bool> done, Action? step = null, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) =>
            WaitForRelay($"handover-{line}", done, () =>
            {
                foreach (var c in clients)
                {
                    // A advances kickoff. Start must have a fresh edge during play (PauseFlowTests).
                    byte pad = (byte)(1 + (clock.ElapsedMilliseconds / 160 + c.PlayerId) % 4);
                    if (pauseBy != null && clock.ElapsedMilliseconds % 500 < 200)
                        pad = c == pauseBy ? (byte)0x10 : (byte)0x80;
                    c.Tick(pad);
                    Assert.True(c.Stage != NetClientStage.Closed, c.Name + " " + c.CloseText);
                }
                step?.Invoke();
            }, () => string.Join(", ", clients.OrderBy(c => c.SameGameplay).Select(c =>
                $"{c.Name}/{c.Stage}/{c.IsHost}/{c.Lobby?.Phase}/{c.HumanNumber}/{c.Match?.Session.ConfirmedSteps}/" +
                $"{rooms[c].Migrating}/offer={c.Lobby?.Invitation?.Accepted}/changeable={c.Match?.Session.Match.Changeable} " +
                rooms[c].Relay.LoginProgress)), timeout: 10000, sleep: 2);

        try
        {
            using (var alone = Join("watch", true))
            {
                WaitForRelay("watch-empty", () => alone.Stage == NetClientStage.Closed, () => alone.Tick(0),
                    () => $"{alone.Stage} {rooms[alone].Relay.LoginProgress}");
                Assert.Contains("net.med.absent", alone.CloseText);
                Assert.Null(rooms[alone].Host);
                clients.Remove(alone);
            }
            Join("one");
            Join("two");
            Join("three");
            Wait(() => clients.All(c => c.SameGameplay && c.Players?.Entries.Count == 3 && c.Players.Entries.All(p => p.Matches)));
            var host = Assert.Single(clients.Where(c => rooms[c].Host != null));
            Assert.True(host.IsHost);
            var players = clients.OrderBy(c => c.PlayerId).ToArray();
            Assert.Same(host, players[0]);
            Assert.Equal(host.PlayerId, host.Lobby!.Draft.Captain(0));
            var next = players[1];
            var last = players[2];
            host.Request(LobbyAction.Select, last.PlayerId);
            Wait(() => clients.All(c => c.Lobby!.Draft.Selected(0) == last.PlayerId));
            host.Request(LobbyAction.Place, 0, 1);
            Wait(() => clients.All(c => c.Lobby!.Draft.Place(last.PlayerId) == (0, 1)));
            var pilots = players.Select((c, i) => new LobbyPilot(c, i + 1, i == 1 ? 5 : 3)).ToArray();
            Wait(() => clients.All(c => c.Match != null), () => { foreach (var p in pilots) p.Step(); });
            var spectator = Join("viewer", true);
            Wait(() => clients.All(c => c.Match?.Session.ConfirmedSteps >= 35));
            if (promote)
            {
                Wait(() => host.Lobby!.CanInvite(spectator.PlayerId));
                host.Edit(MenuEditKind.SeatInvite, (byte)SeatAction.Offer, spectator.PlayerId, 5);
                Wait(() => spectator.Lobby?.Invitation is { Position: 5, Accepted: false });
                spectator.Edit(MenuEditKind.SeatInvite, (byte)SeatAction.Accept);
                Wait(() => host.Lobby?.Invitation is { Accepted: true });
                pauseBy = next;
                Wait(() => clients.All(c => c.Lobby!.Config.Lineup(0).Controllers[5] == 5) &&
                    spectator.Match?.Session.Human == 5);
                pauseBy = null;
                Assert.False(spectator.IsSpectator);
            }
            var seed = host.LastStart!.Seed;
            var old = next.Match!;
            var token = last.ReconnectToken;
            int before = old.Session.ConfirmedSteps;
            clients.Remove(host);
            host.Dispose(); // socket loss without Leave
            Wait(() => next.IsHost && clients.All(c => c.Match?.Session.ConfirmedSteps >= before + 30));
            Assert.NotSame(old, next.Match);
            Assert.True(restored[next].Step >= before);
            Assert.Equal(hashes[next][restored[next].Step - 1], restored[next].Hash);
            Assert.Equal(restored[next], restored[last]);
            Assert.Equal(2, next.HumanNumber);
            Assert.Equal(3, last.HumanNumber);
            Assert.False(token.SequenceEqual(last.ReconnectToken));
            Assert.Equal(!promote, spectator.IsSpectator);
            foreach (var c in clients)
            {
                Assert.Equal(seed, c.LastStart!.Seed);
                Assert.Equal(hashes[next][before + 25], hashes[c][before + 25]);
                Assert.Equal(0, c.Match!.ResyncRequests);
            }
            if (promote)
            {
                Assert.Equal(5, spectator.HumanNumber);
                Assert.Equal(3, last.Lobby!.Config.Lineup(0).Captain);
                var previous = clients.ToDictionary(c => c, c => c.Match);
                foreach (var c in clients) hashes[c].Clear();
                next.Edit(MenuEditKind.ReturnToTeams, (byte)ReturnAction.Rematch);
                Wait(() => last.Lobby?.ReturnAskedBy == next.PlayerId);
                last.Edit(MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept);
                Wait(() => clients.All(c => c.Match != previous[c] && c.Match?.Session.ConfirmedSteps >= 35));
                Assert.Equal(5, spectator.Match!.Session.Human);
                foreach (var c in clients)
                {
                    var config = c.LastStart!.Config;
                    Assert.Equal(3, config.Lineup(0).Captain);
                    Assert.Equal(5, config.Lineup(0).Controllers[5]);
                    Assert.Equal(5, c.Match!.Session.Match.HumanAt(10 + config.HostTeam));
                    Assert.Equal(hashes[next][34], hashes[c][34]);
                    Assert.Equal(0, c.Match.ResyncRequests);
                }
                return;
            }
            clients.Remove(next);
            next.Quit();
            next.Dispose();
            Wait(() => last.IsHost && clients.All(c => c.Match?.Session.ConfirmedSteps >= before + 65));
            Assert.Equal(3, last.HumanNumber);
            Assert.True(restored[last].Step >= before + 30);
            Assert.Equal(hashes[last][restored[last].Step - 1], restored[last].Hash);
            Assert.Equal(hashes[last][before + 60], hashes[spectator][before + 60]);
            Assert.True(spectator.IsSpectator);
        }
        finally { foreach (var c in clients) c.Dispose(); }
    }

    [SkippableFact]
    public void RealServerDraftSixPerSideAndSpectator()
    {
        Skip.IfNot(int.TryParse(Environment.GetEnvironmentVariable("KUNIO_MEDNAFEN_TEST_PORT"), out int port),
            "Set KUNIO_MEDNAFEN_TEST_PORT for a local Mednafen-Server 0.5.2.");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        string secret = Guid.NewGuid().ToString("N");
        var key = RoomKey.FromText(secret);
        var clock = Stopwatch.StartNew();
        byte[] hash = new byte[32];
        var relay = MednafenTransport.Host(Address, port, secret);
        using var host = ServerThread.Start(port, now => new ServerOptions(key, Hello.CurrentGameVersion, hash, now,
            (config, seed) => ClassicNetMatch.Create(rom, config, seed)) { StartDelayMs = 600 }, relay);
        var truth = new System.Collections.Concurrent.ConcurrentDictionary<int, ulong>();
        host.Hashed += (k, h) => truth[k] = h;
        var players = new List<NetClient>();
        var histories = new List<Dictionary<int, ulong>>();
        void Tick()
        {
            for (int i = 0; i < players.Count; i++)
            {
                var c = players[i];
                c.Tick((byte)((i % 2 + 1) | ((clock.ElapsedMilliseconds / 175 + i) % 4 == 0 ? 128 : 0)));
                Assert.True(c.Stage != NetClientStage.Closed, c.CloseText);
            }
        }

        void Join(int index, HelloRole role, byte[]? token = null)
        {
            var connection = index == 0 ? relay : MednafenTransport.Connect(Address, port, secret);
            var client = new NetClient(index == 0 ? relay.LocalClient : connection,
                key, Hello.CurrentGameVersion, "p" + index, hash, "classic", () => clock.ElapsedMilliseconds,
                start => ClassicNetMatch.Create(rom, start.Config, start.Seed), token, role);
            var history = new Dictionary<int, ulong>();
            client.MatchStarted += match => match.Session.StepConfirmed += (k, h) => history[k] = h;
            if (token != null) { players[index] = client; histories[index] = history; }
            else { players.Add(client); histories.Add(history); }
            WaitForRelay($"join-{index}", () => players.All(c => c.SameGameplay && c.Players?.Entries.Count == players.Count), Tick,
                () => $"{client.Stage} {connection.LoginProgress} players={client.Players?.Entries.Count}/{players.Count}");
        }

        try
        {
            Join(0, HelloRole.Play);
            using (var duplicate = MednafenTransport.Host(Address, port, secret))
            {
                string? reason = null;
                duplicate.LocalClient.Disconnected += (_, why) => reason = why;
                WaitForRelay("duplicate", () => reason != null, () => { duplicate.Poll(); duplicate.LocalClient.Poll(); Tick(); },
                    () => duplicate.LoginProgress);
                Assert.Equal("net.med.taken", reason);
            }
            for (int i = 1; i < 12; i++) Join(i, HelloRole.Play);
            for (int i = 2; i < 12; i++)
            {
                int side = i % 2;
                var captain = players[side];
                captain.Request(LobbyAction.Select, players[i].PlayerId);
                Until(() => players.All(p => p.Lobby!.Draft.Selected(side) == players[i].PlayerId), Tick);
                captain.Request(LobbyAction.Place, side, i / 2);
                Until(() => players.All(p => p.Lobby!.Draft.Place(players[i].PlayerId) == (side, i / 2)), Tick);
            }
            var pilots = players.Select((c, i) => new LobbyPilot(c, i + 1, i % 2 == 0 ? 3 : 5)).ToArray();
            Until(() => players.All(p => p.Match != null), () => { Tick(); foreach (var p in pilots) p.Step(); });
            Assert.Equal(Enumerable.Range(1, 12), players.Select(p => p.HumanNumber));
            Until(() => players.All(c => c.Match!.Session.ConfirmedSteps >= 25), Tick);
            Join(12, HelloRole.Watch);
            Until(() => players.All(c => c.Match?.Session.ConfirmedSteps >= 105), Tick, 12000);
            Assert.True(players[12].IsSpectator);
            Assert.True(relay.RelayRtt >= 0);
            Assert.Equal(0, players[12].HumanNumber);
            for (int i = 0; i < players.Count; i++)
            {
                Assert.Equal(0, players[i].Match!.ResyncRequests);
                for (int k = i == 12 ? 59 : 19; k < 100; k += 20) Assert.Equal(truth[k], histories[i][k]);
            }
            byte[] token = players[4].ReconnectToken;
            players[4].Dispose(); // drop without sending Leave
            Join(4, HelloRole.Play, token);
            Until(() => players[4].HumanNumber == 5 && players[4].Match?.Session.ConfirmedSteps >= 145, Tick);
            Assert.Equal(truth[139], histories[4][139]);
            Assert.False(token.SequenceEqual(players[4].ReconnectToken));
            Assert.Equal(0, players[4].Match!.ResyncRequests);
        }
        finally { foreach (var p in players) p.Dispose(); }
    }
}
