using System.Linq;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Xunit;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;

namespace Kunio.Game.Net.Tests.Client;

/// <summary>E31.f: <see cref="DebugFollower"/> against a real ServerCore (ROM free): a bot without the captaincy readies itself, a
/// captain is left to the player in the lobby, and a bot captain lets a held half break end.</summary>
public sealed class DebugFollowerTests
{
    private const int BreakStep = 60;

    private static NetClient Connect(Room room, string name)
    {
        MemoryTransport end = room.Network.CreateEndpoint();
        byte[] hash = Enumerable.Range(0, 32).Select(i => (byte)(i * 5 + 1)).ToArray();      // ServerCoreTests' pack hash
        var client = new NetClient(end, RoomKey.FromText("room-key"), "0.9.0", name, hash, "classic", () => room.Network.Now,
            _ => new FakeMatch { BreakAfter = BreakStep });
        room.Network.Connect(end, room.ServerEnd);
        return client;
    }

    [Fact]
    public void FollowersReadyThemselvesAndABotCaptainEndsTheBreak()
    {
        var room = new Room(latencyMs: 30);
        NetClient own = Connect(room, "own"), captain = null!, bot = null!;
        void Tick()
        {
            foreach (NetClient c in new[] { own, captain, bot }) c?.Tick(0);
        }
        room.Pump(300, Tick);
        captain = Connect(room, "captain_b");
        room.Pump(300, Tick);
        bot = Connect(room, "bot_b");
        room.Pump(300, Tick);
        var followers = new[]
        {
            new DebugFollower(own, () => room.Network.Now, endsBreaks: false), new DebugFollower(captain, () => room.Network.Now, endsBreaks: true),
            new DebugFollower(bot, () => room.Network.Now, endsBreaks: true),
        };
        void All()
        {
            Tick();
            foreach (DebugFollower f in followers) f.Step();
        }

        own.Request(LobbyAction.Select, bot.PlayerId);
        own.Request(LobbyAction.Place, 0, 1);
        own.Request(LobbyAction.Ready);
        room.Pump(1000, All);
        Assert.Equal(LobbyPhase.Room, own.Lobby!.Phase);                          // the bot captain waits for the player's decision
        captain.Request(LobbyAction.Ready);
        room.Pump(1000, All);
        Assert.Equal(LobbyPhase.TeamSelect, own.Lobby!.Phase);
        Assert.True(own.Lobby.Slots[bot.HumanNumber - 1].Ready);                  // by itself
        Assert.False(own.Lobby.Slots[captain.HumanNumber - 1].Ready);
        own.Edit(MenuEditKind.TeamPick, 0, 3);
        own.Request(LobbyAction.Ready);
        room.Pump(200, All);
        captain.Edit(MenuEditKind.TeamPick, 1, 5);
        captain.Request(LobbyAction.Ready);
        room.Pump(1000, All);
        Assert.Equal(LobbyPhase.Tactics, own.Lobby!.Phase);
        Assert.True(own.Lobby.Slots[bot.HumanNumber - 1].Ready);
        own.Request(LobbyAction.Ready);
        captain.Request(LobbyAction.Ready);
        room.Pump(200, All);
        own.Request(LobbyAction.StartMatch);
        room.Pump(200, All);
        Assert.Equal(LobbyPhase.Match, room.Core.Lobby.Phase);
        room.Fake.BreakAfter = BreakStep;

        room.Pump(8000, All);
        Assert.True(room.Core.Lobby.BreakOpen, $"step {room.Core.NextStep}");
        Assert.Equal(BreakStep, room.Core.NextStep);                              // held: the player has not chosen yet
        own.Command(MatchCommands.EndBreak(own.Lobby!.Config));
        room.Pump(1000, All);
        Assert.True(room.Core.NextStep > BreakStep, "the bot captain held the break");
    }
}
