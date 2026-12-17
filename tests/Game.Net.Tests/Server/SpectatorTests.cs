using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;
using Peer = Kunio.Game.Net.Tests.Server.ServerCoreTests.Client;
using Room = Kunio.Game.Net.Tests.Server.ServerCoreTests.Room;

namespace Kunio.Game.Net.Tests.Server;

/// <summary>E30.c (docs/UPDATES.md §5, developer 2026-12-16): spectators are a role apart from the draft list: chosen by the Hello
/// wish, limited separately (16 by default), switched with LobbyRequest 11/12, sent the running match when they join it.</summary>
public sealed class SpectatorTests
{
    private static PlayerEntry Entry(Peer c, int id) => c.Got<Players>().Last().Entries.Single(e => e.PlayerId == id);

    [Fact]
    public void AWatcherIsNotInTheListAndIsFlaggedInPlayers()
    {
        var room = new Room();
        Peer a = room.Join("a"), w = room.Join("w", HelloRole.Watch);
        room.Pump(10);
        Assert.True(room.Core.Lobby.IsSpectator(w.PlayerId));
        Assert.DoesNotContain(w.PlayerId, room.Core.Lobby.State.Draft.List);
        Assert.True(Entry(a, w.PlayerId).Spectator);
        Assert.False(Entry(a, a.PlayerId).Spectator);
        Assert.Equal(a.PlayerId, room.Core.Lobby.Host);
    }

    [Fact]
    public void ASpectatorFirstInTheRoomGivesTheHostToTheFirstPlayer()
    {
        var room = new Room();
        Peer w = room.Join("w", HelloRole.Watch);
        Assert.Equal(w.PlayerId, room.Core.Lobby.Host);                                    // nobody else yet
        Peer a = room.Join("a");
        Assert.Equal(a.PlayerId, room.Core.Lobby.Host);
    }

    [Fact]
    public void ToSpectatorsAndBackToTheList()
    {
        var room = new Room();
        Peer a = room.Join("a"), b = room.Join("b"), c = room.Join("c");
        room.Request(c, LobbyAction.ToSpectators);
        Assert.True(room.Core.Lobby.IsSpectator(c.PlayerId));
        Assert.DoesNotContain(c.PlayerId, room.Core.Lobby.State.Draft.List);
        room.Request(c, LobbyAction.ToSpectators);                                          // already one: refused
        Assert.Contains(room.Log, l => l.Contains("already a spectator"));
        room.Request(c, LobbyAction.ToList);
        Assert.False(room.Core.Lobby.IsSpectator(c.PlayerId));
        Assert.Equal(c.PlayerId, room.Core.Lobby.State.Draft.List[^1]);                    // back at the end of the list
        room.Request(a, LobbyAction.ToList);
        Assert.Contains(room.Log, l => l.Contains("not a spectator"));
        _ = b;
    }

    [Fact]
    public void PlayersIsResentWithTheSpectatorFlagAfterToSpectatorsAndToList()
    {
        // E30.h (E30.d's finding): LobbyRequest 11 / 12 change the Players spectator bit, so Players goes out again at once.
        var room = new Room();
        Peer a = room.Join("a"), c = room.Join("c");
        room.Pump(10);
        Assert.False(Entry(a, c.PlayerId).Spectator);
        int before = a.Got<Players>().Count();
        room.Request(c, LobbyAction.ToSpectators);
        room.Pump(10);
        Assert.True(a.Got<Players>().Count() > before);
        Assert.True(Entry(a, c.PlayerId).Spectator);
        Assert.True(Entry(c, c.PlayerId).Spectator);
        before = a.Got<Players>().Count();
        room.Request(c, LobbyAction.ToList);
        room.Pump(10);
        Assert.True(a.Got<Players>().Count() > before);
        Assert.False(Entry(a, c.PlayerId).Spectator);
        Assert.False(Entry(c, c.PlayerId).Spectator);
    }

    [Fact]
    public void ToListNeedsTheRoomsGameDataAndRoomAmongThePlayers()
    {
        var room = new Room(setup: o => o.MaxPlayers = 2);
        Peer a = room.Join("a"), b = room.Join("b");
        Peer w = room.Join("w", HelloRole.Watch);
        room.Request(w, LobbyAction.ToList);
        Assert.Contains(room.Log, l => l.Contains("the players are full"));
        room.Request(b, LobbyAction.ToSpectators);
        w.Send(new PeerInfo(new byte[32], "other"));                                        // other game data: watch only
        room.Pump(5);
        room.Request(w, LobbyAction.ToList);
        Assert.Contains(room.Log, l => l.Contains("different game data"));
        Assert.True(room.Core.Lobby.IsSpectator(w.PlayerId));
        _ = a;
    }

    [Fact]
    public void TheWishedRoleFallsBackToTheOtherThenTheRoomIsFull()
    {
        var room = new Room(setup: o => { o.MaxPlayers = 1; o.MaxSpectators = 1; });
        Peer a = room.Join("a");
        Peer b = room.Join("b");                                                          // players full: watches
        Assert.True(room.Core.Lobby.IsSpectator(b.PlayerId));
        var c = new Peer(room.Network, room.ServerEnd, "c");
        room.Clients.Add(c);
        room.Pump(200);
        Assert.Equal(HandshakeState.Failed, c.Handshake.State);
        Assert.Equal(CloseReason.Full, c.Handshake.RejectReason);
        _ = a;
    }

    [Fact]
    public void SpectatorIdsGoAboveThePlayerLimit()
    {
        var room = new Room(setup: o => o.MaxPlayers = 2);
        room.Join("a");
        room.Join("b");
        Peer w = room.Join("w", HelloRole.Watch);
        Assert.Equal(3, w.PlayerId);
        Assert.Equal(2, room.Core.Lobby.PlayerCount);
        Assert.Equal(1, room.Core.Lobby.SpectatorCount);
    }

    [Fact]
    public void ASpectatorJoiningARunningMatchGetsStartAndStateAndCannotPlay()
    {
        var room = new Room();
        (Peer a, Peer b) = room.Started();
        Play(room, 600, null, (a, 1), (b, 2));
        Peer w = room.Join("w", HelloRole.Watch);
        room.Pump(20);
        Assert.Single(w.Got<Start>());
        State state = Assert.Single(w.Got<State>());
        Assert.True(state.Step > 0);
        Assert.Contains(room.Log, l => l.Contains("watches the match"));

        w.Send(new PeerInfo(new byte[32].Select((_, i) => (byte)(i * 5 + 1)).ToArray(), "classic"));   // again: not sent twice
        room.Pump(20);
        Assert.Single(w.Got<Start>());

        int before = room.Log.Count;
        SendInput(w, 1, room.Core.NextStep + 1, 0xFF);                                      // a spectator holds no number
        w.Send(new CommandRequest(new Command(CommandId.ReleasePause, Array.Empty<byte>())));
        room.Pump(20);
        Assert.Contains(room.Log.Skip(before), l => l.Contains($"player {w.PlayerId}") && l.Contains("refused"));
        room.Request(a, LobbyAction.ToSpectators);                                          // a player in the match: refused
        Assert.Contains(room.Log, l => l.Contains("plays in the match"));
        Assert.False(room.Core.Lobby.IsSpectator(a.PlayerId));
    }
}
