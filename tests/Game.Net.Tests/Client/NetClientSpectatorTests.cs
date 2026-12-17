using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Xunit;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;

namespace Kunio.Game.Net.Tests.Client;

/// <summary>E30.d (docs/UPDATES.md §5): the client side of the spectator role: the join screen's Смотреть is the Hello wish, Players'
/// bit 4 makes <see cref="NetClient.IsSpectator"/>, a spectator joining a running match builds it from Start + State and confirms the
/// players' steps, and it sends no Input and no commands; В зрители / В список (11 / 12) round trip.</summary>
public sealed class NetClientSpectatorTests
{
    private const string TestKey = "room-key", TestVersion = "0.9.0";

    private static byte[] Hash() => Enumerable.Range(0, 32).Select(i => (byte)(i * 5 + 1)).ToArray();   // ServerCoreTests' pack hash

    /// <summary>Counts what the client sends, by message type (the first byte).</summary>
    private sealed class Counting : ITransport
    {
        private readonly ITransport _inner;
        public readonly Dictionary<MessageType, int> Sent = new();
        public Counting(ITransport inner) => _inner = inner;

        public void Send(int peer, int channel, ReadOnlySpan<byte> data)
        {
            if (data.Length > 0) Sent[(MessageType)data[0]] = Sent.GetValueOrDefault((MessageType)data[0]) + 1;
            _inner.Send(peer, channel, data);
        }

        public int Count(MessageType type) => Sent.GetValueOrDefault(type);
        public void Poll() => _inner.Poll();
        public event Action<int>? Connected { add => _inner.Connected += value; remove => _inner.Connected -= value; }
        public event Action<int, string>? Disconnected { add => _inner.Disconnected += value; remove => _inner.Disconnected -= value; }
        public event Action<int, int, ReadOnlyMemory<byte>>? Received { add => _inner.Received += value; remove => _inner.Received -= value; }
        public void Disconnect(int peer) => _inner.Disconnect(peer);
        public string? Address(int peer) => _inner.Address(peer);
        public void Dispose() => _inner.Dispose();
    }

    /// <summary><see cref="FakeMatch"/>'s state and hash, but it loads a State (a spectator joining a running match is built from one).</summary>
    private sealed class LoadableMatch : INetMatch
    {
        private ulong _state = 0xCBF29CE484222325UL;
        public int Frames => 3;
        public bool Over => false;
        public int Winner => 1;
        public bool HeldBreak => false;
        public bool Changeable => false;
        public string Check(Command command) => "";
        public void Apply(Command command) => Mix((byte)command.Id);
        public void Step(ReadOnlySpan<byte> inputs) { foreach (byte b in inputs) Mix(b); }
        private void Mix(byte b) { _state ^= b; _state *= 0x100000001B3UL; }
        public ulong Hash() => _state;
        public byte[] SaveState()
        {
            var state = new byte[Kunio.Game.Core.ClassicMatch.SnapshotSize];
            BitConverter.GetBytes(_state).CopyTo(state, 0);
            return state;
        }
        public void LoadState(ReadOnlySpan<byte> state) => _state = BitConverter.ToUInt64(state);
    }

    private static NetClient Connect(Room room, string name, HelloRole role = HelloRole.Play) => Connect(room, name, role, out _);

    private static NetClient Connect(Room room, string name, HelloRole role, out Counting counting)
    {
        MemoryTransport end = room.Network.CreateEndpoint();
        ITransport transport = counting = new Counting(end);
        var client = new NetClient(transport, RoomKey.FromText(TestKey), TestVersion, name, Hash(), "classic", () => room.Network.Now,
            _ => role == HelloRole.Watch ? new LoadableMatch() : new FakeMatch(), role: role);
        room.Network.Connect(end, room.ServerEnd);
        return client;
    }

    [Fact]
    public void SpectatorWishIsFlaggedAndCounted()
    {
        var room = new Room();
        NetClient a = Connect(room, "a"), w = Connect(room, "w", HelloRole.Watch);
        room.Pump(300, () => { a.Tick(0); w.Tick(0); });
        Assert.Equal(HelloRole.Watch, w.WishedRole);
        Assert.True(w.IsSpectator);
        Assert.False(a.IsSpectator);
        Assert.Equal(1, a.SpectatorCount);
        Assert.Equal(1, w.SpectatorCount);
        Assert.DoesNotContain(w.PlayerId, w.Lobby!.Draft.List);
        Assert.Equal(0, w.HumanNumber);
    }

    [Fact]
    public void SpectatorToTheListAndBack()
    {
        var room = new Room();
        NetClient a = Connect(room, "a"), w = Connect(room, "w", HelloRole.Watch);
        room.Pump(300, () => { a.Tick(0); w.Tick(0); });
        w.Request(LobbyAction.ToList);
        room.Pump(100, () => { a.Tick(0); w.Tick(0); });
        Assert.False(w.IsSpectator);
        Assert.True(w.Lobby!.Draft.Place(w.PlayerId).Side >= 0);                         // the second player captains side 1 (E24)
        Assert.Equal(0, a.SpectatorCount);
        w.Request(LobbyAction.ToSpectators);
        room.Pump(100, () => { a.Tick(0); w.Tick(0); });
        Assert.True(w.IsSpectator);
        Assert.DoesNotContain(w.PlayerId, w.Lobby!.Draft.List);
        Assert.True(w.Lobby.Draft.Place(w.PlayerId).Side < 0);
        Assert.Equal(1, a.SpectatorCount);
    }

    [Fact]
    public void SpectatorJoiningARunningMatchWatchesItAndSendsNoInput()
    {
        var room = new Room(latencyMs: 10);
        NetClient a = Connect(room, "a"), b = Connect(room, "b");
        var pilots = new[] { new LobbyPilot(a, 1, 3), new LobbyPilot(b, 2, 5) };
        var hashes = new Dictionary<NetClient, Dictionary<int, ulong>> { [a] = new(), [b] = new() };
        void Track(NetClient c) => c.MatchStarted += m => m.Session.StepConfirmed += (s, h) => hashes[c][s] = h;
        Track(a);
        Track(b);
        room.Pump(4000, () =>
        {
            foreach (NetClient c in new[] { a, b }) c.Tick(0);
            foreach (LobbyPilot p in pilots) p.Step();
        });
        Assert.Equal(NetClientStage.Match, a.Stage);
        int joinedAt = room.Core.NextStep;
        Assert.True(joinedAt > 40, $"server at step {joinedAt}");

        NetClient w = Connect(room, "w", HelloRole.Watch, out Counting counting);
        hashes[w] = new();
        Track(w);
        room.Pump(3000, () =>
        {
            foreach (NetClient c in new[] { a, b }) c.Tick(0);
            w.Tick(0xFF);                                                                 // every button, Start too: nothing goes out
            foreach (LobbyPilot p in pilots) p.Step();
        });

        Assert.Equal(NetClientStage.Match, w.Stage);
        Assert.True(w.IsSpectator);
        Assert.Equal(0, w.HumanNumber);
        Assert.Equal(0, w.Match!.Session.Human);
        Assert.Equal(w.LastStart!.Seed, a.LastStart!.Seed);
        int[] common = hashes[w].Keys.Where(hashes[a].ContainsKey).ToArray();
        Assert.True(common.Length > 40, $"{common.Length} common steps");
        Assert.True(common.Min() >= joinedAt - 1, $"first confirmed step {common.Min()}, joined at {joinedAt}");   // built from the State
        Assert.All(common, s => Assert.Equal(hashes[a][s], hashes[w][s]));

        w.Command(MatchCommands.BreakVote(wait: true));                                     // a spectator sends no commands
        room.Pump(50, () => { foreach (NetClient c in new[] { a, b, w }) c.Tick(0); });
        Assert.Equal(0, counting.Count(MessageType.Input));
        Assert.Equal(0, counting.Count(MessageType.CommandRequest));
        Assert.True(counting.Count(MessageType.Ping) > 0);
    }
}
