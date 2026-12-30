using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Transport;
using Xunit;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;

namespace Kunio.Game.Net.Tests.Client;

/// <summary>E5.m: <see cref="NetClient"/> and <see cref="LobbyPilot"/> against a <see cref="Kunio.Game.Net.Server.ServerCore"/> (ROM free:
/// the server's and the clients' matches are <see cref="FakeMatch"/>).</summary>
public sealed class NetClientTests
{
    private const string TestKey = "room-key", TestVersion = "0.9.0";

    private static byte[] Hash() => Enumerable.Range(0, 32).Select(i => (byte)(i * 5 + 1)).ToArray();   // ServerCoreTests' pack hash

    private static NetClient Connect(Room room, string name, string key = TestKey, byte[]? hash = null)
    {
        MemoryTransport end = room.Network.CreateEndpoint();
        var client = new NetClient(end, RoomKey.FromText(key), TestVersion, name, hash ?? Hash(), "classic", () => room.Network.Now, _ => new FakeMatch());
        room.Network.Connect(end, room.ServerEnd);
        return client;
    }

    [Fact]
    public void TwoPilotsReachAMatchAndConfirmTheSameSteps()
    {
        var room = new Room(latencyMs: 10);
        NetClient a = Connect(room, "a"), b = Connect(room, "b");
        var pilots = new[] { new LobbyPilot(a, 1, 3), new LobbyPilot(b, 2, 5) };
        var hashes = new Dictionary<NetClient, List<(int, ulong)>> { [a] = new(), [b] = new() };
        foreach (NetClient c in new[] { a, b })
            c.MatchStarted += m => m.Session.StepConfirmed += (s, h) => hashes[c].Add((s, h));

        room.Pump(6000, () =>
        {
            foreach (NetClient c in new[] { a, b }) c.Tick(0);                // FakeMatch cannot roll back: constant pads
            foreach (LobbyPilot p in pilots) p.Step();
        });

        Assert.Equal(NetClientStage.Match, a.Stage);
        Assert.Equal(NetClientStage.Match, b.Stage);
        Assert.Equal(1, a.HumanNumber);
        Assert.Equal(2, b.HumanNumber);
        Assert.True(a.IsHost);
        Assert.True(room.Core.NextStep > 40, $"server at step {room.Core.NextStep}");
        Assert.True(hashes[a].Count > 40);
        Assert.Equal(hashes[a].Take(40), hashes[b].Take(40));
    }

    [Fact]
    public void BothClientsReturnToTheSameSeatsAndCanPlayAgain()
    {
        var room = new Room(latencyMs: 10);
        using var a = Connect(room, "a");
        using var b = Connect(room, "b");
        var pilots = new[] { new LobbyPilot(a, 1, 3), new LobbyPilot(b, 2, 5) };
        int ended = 0;
        a.MatchEnded += () => ended++;
        b.MatchEnded += () => ended++;
        void Tick() { a.Tick(0); b.Tick(0); }
        void Play() { Tick(); foreach (var pilot in pilots) pilot.Step(); }
        room.Pump(1500, Play);
        Assert.Equal(NetClientStage.Match, a.Stage);
        b.Edit(MenuEditKind.ReturnToTeams, 0);
        room.Pump(200, Tick);
        Assert.Equal(b.PlayerId, a.Lobby!.ReturnAskedBy);
        Assert.NotNull(a.Match);
        a.Edit(MenuEditKind.ReturnToTeams, 1);
        room.Pump(200, Tick);
        Assert.Equal(2, ended);
        foreach (var client in new[] { a, b })
        {
            Assert.Null(client.Match);
            Assert.Equal(NetClientStage.Lobby, client.Stage);
            Assert.Equal(LobbyPhase.TeamSelect, client.Lobby!.Phase);
            Assert.True(client.Lobby.Reselecting);
            Assert.Equal(0, client.Lobby.Series.Games);
        }
        Assert.True(a.IsHost);
        Assert.Equal(1, a.HumanNumber);
        Assert.Equal(2, b.HumanNumber);
        room.Pump(1500, Play);
        Assert.Equal(NetClientStage.Match, a.Stage);
        Assert.Equal(NetClientStage.Match, b.Stage);
        Assert.Equal(2, room.Matches.Count);
    }

    [Fact]
    public void RoomChatHistoryIsBoundedAndPrivateToThisVisit()
    {
        var room = new Room();
        using var a = Connect(room, "a");
        room.Pump(50, () => a.Tick(0));
        for (int i = 0; i < 101; i++)
        {
            a.Send(new RoomChat($"message {i}"));
            room.Pump(610, () => a.Tick(0));
        }
        Assert.Equal(100, a.Chat.Count);
        Assert.Equal("message 1", a.Chat.First().Text);
        Assert.Equal("message 100", a.Chat.Last().Text);
        a.Quit();
        using var next = Connect(room, "a");
        room.Pump(50, () => next.Tick(0));
        Assert.Equal(NetClientStage.Lobby, next.Stage);
        Assert.Empty(next.Chat);
    }

    [Fact]
    public void WrongKeyClosesWithBadKey()
    {
        var room = new Room();
        NetClient c = Connect(room, "c", key: "other");
        room.Pump(100, () => c.Tick(0));
        Assert.Equal(NetClientStage.Closed, c.Stage);
        Assert.Equal(CloseReason.BadKey, c.CloseReason);
    }

    [Fact]
    public void AnotherGameplayHashIsShownAndThePilotWaits()
    {
        var room = new Room();
        NetClient c = Connect(room, "c", hash: new byte[32]);
        var pilot = new LobbyPilot(c, 1, 3);
        room.Pump(300, () => { c.Tick(0); pilot.Step(); });
        Assert.Equal(NetClientStage.Lobby, c.Stage);
        Assert.False(c.SameGameplay);
        Assert.Equal(0, c.HumanNumber);
    }

    [Fact]
    public void QuitFreesTheSlot()
    {
        var room = new Room();
        NetClient a = Connect(room, "a");
        var pilot = new LobbyPilot(a, 1, 3);
        room.Pump(300, () => { a.Tick(0); pilot.Step(); });
        Assert.Equal(1, a.HumanNumber);
        a.Quit();
        room.Pump(50);
        Assert.Equal(NetClientStage.Closed, a.Stage);
        Assert.Equal(0, room.Core.Lobby.HolderOf(1));
    }
}
