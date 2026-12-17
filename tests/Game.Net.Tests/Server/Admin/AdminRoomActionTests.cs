using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Server.Admin;
using Kunio.Game.Net.Simulation;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;
using TestClient = Kunio.Game.Net.Tests.Server.ServerCoreTests.Client;
using Room = Kunio.Game.Net.Tests.Server.ServerCoreTests.Room;

namespace Kunio.Game.Net.Tests.Server.Admin;

/// <summary>E29.d, docs/ADMIN.md §5-6: the operator's room and match actions, the lock, max players and the admission hook.</summary>
public sealed class AdminRoomActionTests
{
    private static TestClient TryJoin(Room room, string name, byte[]? token = null)
    {
        var c = new TestClient(room.Network, room.ServerEnd, name);
        room.Clients.Add(c);
        room.Pump(50);
        if (token != null && c.Handshake.State == Kunio.Game.Net.Authentication.HandshakeState.Welcomed)
        {
            c.Send(new Reconnect(token, -1));
            room.Pump(20);
        }

        return c;
    }

    private static (TestClient A, TestClient B) ToTactics(Room room)
    {
        TestClient a = room.Join("a"), b = room.Join("b");
        room.Request(a, LobbyAction.Ready);
        room.Request(b, LobbyAction.Ready);
        room.Edit(a, MenuEditKind.TeamPick, 0, 3);
        room.Request(a, LobbyAction.Ready);
        room.Edit(b, MenuEditKind.TeamPick, 1, 5);
        room.Request(b, LobbyAction.Ready);
        Assert.Equal(LobbyPhase.Tactics, room.Core.Lobby.Phase);
        return (a, b);
    }

    [Fact]
    public void AdminRoomSettingsRenameAndResetInTheRoom()
    {
        var room = new Room();
        TestClient a = room.Join("a"), b = room.Join("b"), c = room.Join("c");
        ServerCore core = room.Core;

        Assert.Equal("", core.Admin(AdminAction.ChangeSettings(new MatchConfig(halfSeconds: 120, rain: 2))));
        Assert.Equal(120, core.Lobby.Config.HalfSeconds);
        Assert.Equal(2, core.Lobby.Config.Rain);
        Assert.Contains("admin: settings", room.Log);

        Assert.Equal("", core.Admin(AdminAction.Rename("Новая комната")));
        room.Pump(5);
        Assert.Equal("Новая комната", a.Got<LobbyState>().Last().RoomName);
        Assert.Equal("Новая комната", core.AdminSnapshot().RoomName);
        Assert.Equal("at most 32 UTF-8 bytes", core.Admin(AdminAction.Rename(new string('я', 17))));
        Assert.Equal("a name is needed", core.Admin(AdminAction.Rename("  ")));

        int side = core.Lobby.State.Draft.Captain(0) == a.PlayerId ? 0 : 1;
        room.Request(a, LobbyAction.Select, c.PlayerId);
        room.Request(a, LobbyAction.Place, side, 1);
        Assert.Equal((side, 1), core.Lobby.State.Draft.Place(c.PlayerId));
        Assert.Equal("", core.Admin(AdminAction.ResetDraft()));
        Assert.Contains(c.PlayerId, core.Lobby.State.Draft.List);
        Assert.Equal(a.PlayerId, core.Lobby.State.Draft.Captain(side));                // the captains stay

        Assert.Equal("not in tactics", core.Admin(AdminAction.ForceStart()));
        Assert.Equal("no match", core.Admin(AdminAction.AbortMatch()));
        Assert.Equal("not at the result", core.Admin(AdminAction.NextGame(false)));
        Assert.Equal("no match", core.Admin(AdminAction.ReleasePause()));
        Assert.Equal("no match", core.Admin(AdminAction.EndBreak()));
        Assert.Equal("1-32", core.Admin(AdminAction.MaxPlayers(0)));
        Assert.Null(b.Handshake.RejectReason);
    }

    [Fact]
    public void AdminRoomForceStartAbortAndSettingsOutsideTheRoom()
    {
        var room = new Room();
        (TestClient a, _) = ToTactics(room);
        ServerCore core = room.Core;
        Assert.False(core.Lobby.CanStart(out _));                                       // nobody is ready in Tactics
        Assert.Equal("settings are edited in the room", core.Admin(AdminAction.ChangeSettings(new MatchConfig())));
        Assert.Equal("the draft is in the room", core.Admin(AdminAction.ResetDraft()));

        Assert.Equal("", core.Admin(AdminAction.ForceStart()));
        Assert.Equal(LobbyPhase.Match, core.Lobby.Phase);
        Assert.NotNull(core.Match);
        room.Pump(300);
        Assert.Single(a.Got<Start>());
        Assert.Equal("not in tactics", core.Admin(AdminAction.ForceStart()));
        Assert.Equal("", core.Admin(AdminAction.ReleasePause()));
        room.Pump(200);
        Assert.Contains(room.Fake.Commands, c => c.Command.Id == CommandId.ReleasePause);

        Assert.Equal("", core.Admin(AdminAction.AbortMatch()));
        Assert.Null(core.Match);
        Assert.Equal(LobbyPhase.Room, core.Lobby.Phase);
        Assert.Equal(0, core.Lobby.Series.Games);                                       // no result
        room.Pump(5);
        Assert.Equal(LobbyPhase.Room, a.Got<LobbyState>().Last().Phase);
        Assert.Contains("admin: abort the match", room.Log);
    }

    [Fact]
    public void AdminRoomNextGameFromTheResult()
    {
        var room = new Room();
        room.Started();
        room.Fake.OverAfter = 10;
        room.Pump(1000);
        Assert.Equal(LobbyPhase.Result, room.Core.Lobby.Phase);
        Assert.Equal(1, room.Core.Lobby.Series.Games);

        Assert.Equal("", room.Core.Admin(AdminAction.NextGame(newSeries: false)));
        Assert.Equal(LobbyPhase.TeamSelect, room.Core.Lobby.Phase);
        Assert.Equal(1, room.Core.Lobby.Series.Games);
        Assert.Contains("admin: next game", room.Log);
    }

    [Fact]
    public void AdminRoomEndsAHeldBreakWhileATeamWaits()
    {
        var room = new Room();
        (TestClient a, TestClient b) = room.Started();
        room.Fake.BreakAfter = 5;
        Play(room, 1500, null, (a, 1), (b, 2));
        Assert.True(room.Fake.HeldBreak);
        Assert.Contains(room.Log, l => l.StartsWith("half break held"));
        room.Pump(1000);
        Assert.True(room.Fake.HeldBreak);                                               // nobody ended it

        Assert.Equal("", room.Core.Admin(AdminAction.EndBreak()));
        Play(room, 200, null, (a, 1), (b, 2));
        Assert.False(room.Fake.HeldBreak);
        Assert.Contains(room.Log, l => l.StartsWith("half break over") && l.EndsWith("(operator)"));
        Assert.Equal("no held break", room.Core.Admin(AdminAction.EndBreak()));
    }

    [Fact]
    public void AdminRoomLockMaxPlayersAndAdmission()
    {
        var room = new Room();
        room.Join("a");
        room.Join("b");
        ServerCore core = room.Core;

        Assert.Equal("", core.Admin(AdminAction.Lock(true)));
        Assert.True(core.AdminSnapshot().Locked);
        Assert.Equal(CloseReason.Locked, TryJoin(room, "c").Handshake.RejectReason);
        Assert.Equal("", core.Admin(AdminAction.Lock(false)));
        Assert.Null(TryJoin(room, "c").Handshake.RejectReason);

        Assert.Equal("", core.Admin(AdminAction.MaxPlayers(3)));
        Assert.Equal(3, core.AdminSnapshot().MaxPlayers);
        var d = TryJoin(room, "d");                                                          // E30.c: players full, d watches
        Assert.Null(d.Handshake.RejectReason);
        Assert.True(core.Lobby.IsSpectator(d.Handshake.PlayerId));
        Assert.Equal("", core.Admin(AdminAction.MaxPlayers(32)));

        core.Admission = (name, address) => name == "bad" || address == "10.0.0.99" ? CloseReason.NotAllowed : null;
        Assert.Equal(CloseReason.NotAllowed, TryJoin(room, "bad").Handshake.RejectReason);
        Assert.Null(TryJoin(room, "good").Handshake.RejectReason);
    }

    [Fact]
    public void AdminRoomLockedStillTakesAReconnect()
    {
        var room = new Room();
        (TestClient a, TestClient b) = room.Started();
        byte[] token = b.Handshake.ReconnectToken.ToArray();
        int oldId = b.PlayerId;
        b.Transport.Disconnect(b.Server);
        Play(room, 6000, null, (a, 1));
        Assert.Contains(room.Core.Sessions.All, s => s.Dropped && s.PlayerId == oldId);
        Assert.Equal("", room.Core.Admin(AdminAction.Lock(true)));

        Assert.Equal(CloseReason.Locked, TryJoin(room, "stranger").Handshake.RejectReason);
        TestClient back = TryJoin(room, "b", token);
        Assert.Null(back.Handshake.RejectReason);
        Assert.Equal(2, room.Core.Lobby.HumanNumberOf(back.PlayerId));
    }
}
