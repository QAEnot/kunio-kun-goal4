using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server.Sessions;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;

namespace Kunio.Game.Net.Tests.Server;

public sealed class ResourceLimitTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FullRoomRejectsThenReusesReleasedSlot(int spectators)
    {
        var room = new Room(setup: o => { o.MaxPlayers = 2; o.MaxSpectators = spectators; });
        var first = room.Join("first");
        var second = room.Join("second");
        if (spectators > 0)
        {
            var extra = room.Join("overflow");
            Assert.True(room.Core.Lobby.IsSpectator(extra.PlayerId));
        }
        var refused = new ServerCoreTests.Client(room.Network, room.ServerEnd, "full");
        room.Clients.Add(refused);
        room.Pump(50);
        Assert.Equal(CloseReason.Full, refused.Handshake.RejectReason);
        second.Send(new Leave(CloseReason.Quit));
        room.Pump(50);
        var replacement = room.Join("replacement");
        Assert.Equal(second.PlayerId, replacement.PlayerId);
        Assert.False(room.Core.Lobby.IsSpectator(replacement.PlayerId));
        Assert.Equal(first.PlayerId, room.Core.Lobby.Host);
        Assert.Equal(2, room.Core.Lobby.PlayerCount);
        Assert.Equal(spectators, room.Core.Lobby.SpectatorCount);
    }

    [Fact]
    public void PendingPeersExpireWhileTheMatchAdvances()
    {
        var room = new Room();
        var (a, b) = room.Started();
        int before = room.Core.NextStep;
        var silent = room.Network.CreateEndpoint();
        int disconnected = 0;
        silent.Disconnected += (_, _) => disconnected++;
        room.Network.Connect(silent, room.ServerEnd);
        Play(room, ServerHandshake.TimeoutMs - 10, null, (a, 1), (b, 2));
        silent.Poll();
        Assert.Equal(0, disconnected);
        Play(room, 50, null, (a, 1), (b, 2));
        silent.Poll();
        Assert.Equal(1, disconnected);
        Assert.True(room.Core.NextStep > before);
        Assert.Equal(2, room.Core.Lobby.PlayerCount);
    }

    [Fact]
    public void KeptNumberExpiresAtTheDocumentedBoundary()
    {
        var sessions = new PlayerSessions();
        var token = new byte[16];
        sessions.Add(new AuthenticatedPeer(5, 1, "one", token));
        sessions.Drop(1, 1, 500);
        Assert.Empty(sessions.Expire(500 + PlayerSessions.KeptMs - 1, false));
        Assert.True(sessions.Reserved(1));
        Assert.Single(sessions.Expire(500 + PlayerSessions.KeptMs, false));
        Assert.False(sessions.Reserved(1));
        Assert.Null(sessions.ByToken(token));
        Assert.Empty(sessions.All);
    }
}
