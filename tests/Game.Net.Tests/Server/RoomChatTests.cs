using Kunio.Game.Net.Messages;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;

namespace Kunio.Game.Net.Tests.Server;

public sealed class RoomChatTests
{
    [Fact]
    public void EveryoneInTheRoomHearsTheAuthenticatedSenderAcrossPhases()
    {
        var room = new Room();
        var captain = room.Join("капитан");
        var other = room.Join("opponent");
        var player = room.Join("player");
        var watcher = room.Join("watch", HelloRole.Watch);
        var list = room.Join("list");
        watcher.Send(new RoomChat("Привет!", "fake"));
        list.Send(new RoomChat("hello"));
        room.Pump(5);
        foreach (var c in room.Clients)
        {
            var lines = c.Got<RoomChat>().ToArray();
            Assert.Contains(lines, line => line.Sender == "watch" && line.Text == "Привет!");
            Assert.Contains(lines, line => line.Sender == "list" && line.Text == "hello");
        }

        room.Request(list, LobbyAction.ToSpectators);
        room.Request(captain, LobbyAction.Select, player.PlayerId);
        room.Request(captain, LobbyAction.Place, 0, 1);
        var team = new[] { captain, other, player };
        foreach (var c in team) room.Request(c, LobbyAction.Ready);
        room.Edit(captain, MenuEditKind.TeamPick, 0, 3);
        room.Request(captain, LobbyAction.Ready);
        room.Edit(other, MenuEditKind.TeamPick, 1, 5);
        room.Request(other, LobbyAction.Ready);
        room.Request(player, LobbyAction.Ready);
        Assert.Equal(LobbyPhase.Tactics, room.Core.Lobby.Phase);

        var preview = new LockerPreview(LockerPage.Menu, new byte[] { 6, 0 });
        foreach (var c in room.Clients) c.Send(preview);
        room.Pump(5);
        Assert.Single(player.Got<LockerPreview>());
        foreach (var c in room.Clients.Where(c => c != player)) Assert.Empty(c.Got<LockerPreview>());
        foreach (var c in team) room.Request(c, LobbyAction.Ready);
        room.Request(captain, LobbyAction.StartMatch);
        Assert.Equal(LobbyPhase.Match, room.Core.Lobby.Phase);
        captain.Send(preview);
        player.Send(new RoomChat("Играем"));
        room.Pump(5);
        Assert.Single(player.Got<LockerPreview>());
        room.Fake.BreakAfter = 5;
        room.Pump(450);
        Assert.True(room.Core.Lobby.BreakOpen);
        captain.Send(preview);
        watcher.Send(new RoomChat("Перерыв"));
        room.Pump(5);
        Assert.Equal(2, player.Got<LockerPreview>().Count());
        foreach (var c in room.Clients)
            Assert.Equal(new[] { "Играем", "Перерыв" }, c.Got<RoomChat>().Skip(2).Select(line => line.Text));
    }

    [Fact]
    public void LinesAreBoundedAndRateLimitedPerPeer()
    {
        foreach (string value in new[] { "", " ", "line\nline", "a\0b", "\u202Efake", new string('я', RoomChat.MaxCharacters + 1) })
            Assert.Throws<ArgumentException>(() => new RoomChat(value));
        var room = new Room();
        var a = room.Join("a");
        var b = room.Join("b");
        for (int i = 0; i < 10; i++) a.Send(new RoomChat(new string('я', RoomChat.MaxCharacters)));
        b.Send(new RoomChat("other"));
        room.Pump(5);
        Assert.Equal(6, a.Got<RoomChat>().Count());
        room.Pump(3000);
        a.Send(new RoomChat("next"));
        room.Pump(5);
        Assert.Equal("next", b.Got<RoomChat>().Last().Text);
    }
}
