using System.Linq;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Lobbies;
using Kunio.Game.Net.Messages;
using Xunit;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;
using Peer = Kunio.Game.Net.Tests.Server.ServerCoreTests.Client;

namespace Kunio.Game.Net.Tests.Server;

/// <summary>E5.l: the dedicated server's options in <see cref="Kunio.Game.Net.Server.ServerCore"/>: --admin, --max-players and the stop.</summary>
public sealed class DedicatedOptionsTests
{
    [Fact]
    public void AdminBecomesTheHostWhenJoiningLater()
    {
        var room = new Room(setup: o => o.AdminName = "boss");
        Peer a = room.Join("a");
        Assert.Equal(a.PlayerId, room.Core.Lobby.Host);
        Peer boss = room.Join("boss");
        Assert.Equal(boss.PlayerId, room.Core.Lobby.Host);
        Assert.Equal(boss.PlayerId, a.Got<LobbyState>().Last().HostPlayerId);
    }

    [Fact]
    public void WithoutAdminTheFirstPlayerStaysTheHost()
    {
        var room = new Room();
        Peer a = room.Join("a");
        room.Join("boss");
        Assert.Equal(a.PlayerId, room.Core.Lobby.Host);
    }

    [Fact]
    public void MaxPlayersRejectsTheNextAuthAsFull()
    {
        var room = new Room(setup: o => o.MaxPlayers = 2);
        room.Join("a");
        room.Join("b");
        var c = new Peer(room.Network, room.ServerEnd, "c");
        room.Clients.Add(c);
        room.Pump(50);
        Assert.Equal(HandshakeState.Failed, c.Handshake.State);
        Assert.Equal(CloseReason.Full, c.Handshake.RejectReason);
    }

    [Fact]
    public void ShutdownEndsTheMatchAndTellsEveryPlayer()
    {
        var room = new Room();
        (Peer a, Peer b) = room.Started();
        Play(room, 400, null, (a, 1), (b, 2));
        Assert.NotNull(room.Core.Match);
        bool closed = false;
        room.Core.RoomClosed += () => closed = true;

        room.Core.Shutdown();
        room.Pump(20);

        Assert.True(closed);
        Assert.True(room.Core.Closed);
        Assert.Null(room.Core.Match);
        Assert.Equal(LobbyPhase.Room, room.Core.Lobby.Phase);
        Assert.Contains(a.Got<Leave>(), l => l.Reason == CloseReason.ServerShutdown);
        Assert.Contains(b.Got<Leave>(), l => l.Reason == CloseReason.ServerShutdown);
        room.Core.Shutdown();                                                       // a second call does nothing
    }
}
