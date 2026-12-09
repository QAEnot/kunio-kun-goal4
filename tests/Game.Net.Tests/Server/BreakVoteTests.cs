using Kunio.Game.Core;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server.Sessions;
using Kunio.Game.Net.Simulation;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;
using Peer = Kunio.Game.Net.Tests.Server.ServerCoreTests.Client;

namespace Kunio.Game.Net.Tests.Server;

/// <summary>E5.q, NETPLAY.md §10 (developer 2026-12-09): in a held break a team with absent humans waits unless a majority of its
/// present humans votes "go on"; the wait outlasts the break limit and ends with the kept slot. With no human connected the match
/// is held 5 minutes, then ends without a result and the room closes.</summary>
public sealed class BreakVoteTests
{
    private const int BreakStep = 5;

    /// <summary>Humans 1..<paramref name="humans"/> (odd: team 0, captain 1; even: team 1, captain 2) started; the break is held
    /// before step 5.</summary>
    private static (Room Room, List<Peer> Clients) Started(int humans, Action<Kunio.Game.Net.Server.ServerOptions>? setup = null)
    {
        var room = new Room(setup: setup);
        var clients = new List<Peer>();
        for (int n = 1; n <= humans; n++) clients.Add(room.Join($"h{n}"));
        for (int n = 3; n <= humans; n++)                                                   // E24: the captains draft in turns
        {
            Peer captain = clients[(n - 1) % 2];
            room.Request(captain, LobbyAction.Select, clients[n - 1].PlayerId);
            room.Request(captain, LobbyAction.Place, (n - 1) % 2, (n - 1) / 2);
        }
        foreach (Peer c in clients) room.Request(c, LobbyAction.Ready);
        room.Edit(clients[0], MenuEditKind.TeamPick, 0, 3);
        room.Request(clients[0], LobbyAction.Ready);
        room.Edit(clients[1], MenuEditKind.TeamPick, 1, 5);
        foreach (Peer c in clients.Skip(1)) room.Request(c, LobbyAction.Ready);
        foreach (Peer c in clients) room.Request(c, LobbyAction.Ready);
        room.Request(clients[0], LobbyAction.StartMatch);
        Assert.Equal(LobbyPhase.Match, room.Core.Lobby.Phase);
        room.Fake.BreakAfter = BreakStep;
        room.Pump(100 + 50 * (BreakStep + 2));
        Assert.Equal(BreakStep, room.Core.NextStep);
        Assert.True(room.Core.Lobby.BreakOpen);
        return (room, clients);
    }

    private static void Drop(Room room, Peer c)
    {
        c.Transport.Disconnect(c.Server);
        room.Pump(20);
    }

    private static void Vote(Room room, Peer c, bool wait)
    {
        c.Send(new CommandRequest(MatchCommands.BreakVote(wait)));
        room.Pump(5);
    }

    private static void CaptainsReady(Room room, params Peer[] captains)
    {
        foreach (Peer c in captains) c.Send(new CommandRequest(MatchCommands.EndBreak(room.Core.Lobby.Config)));
        room.Pump(5);
    }

    [Fact]
    public void BreakVoteMajorityGoOnEndsTheWait()
    {
        (Room room, List<Peer> c) = Started(6);
        Drop(room, c[2]);                                                                    // human 3, team 0 (1, 3, 5)
        CaptainsReady(room, c[0], c[1]);
        room.Pump(1000);
        Assert.Equal(BreakStep, room.Core.NextStep);
        Assert.True(room.Core.TeamWaits(0));
        Assert.False(room.Core.TeamWaits(1));

        Vote(room, c[0], false);                                                             // 1 of 2 present: no majority
        room.Pump(500);
        Assert.Equal(BreakStep, room.Core.NextStep);
        Vote(room, c[4], false);                                                             // 2 of 2: go on
        room.Pump(200);
        Assert.True(room.Core.NextStep > BreakStep);
        Assert.Contains(room.Log, l => l.Contains("human 5: votes go on"));
    }

    [Fact]
    public void BreakVoteTieWaits()
    {
        (Room room, List<Peer> c) = Started(6);
        Drop(room, c[2]);
        CaptainsReady(room, c[0], c[1]);
        Vote(room, c[0], false);
        Vote(room, c[4], true);
        room.Pump(2000);
        Assert.Equal(BreakStep, room.Core.NextStep);
        Assert.True(room.Core.TeamWaits(0));

        Vote(room, c[4], false);                                                             // a vote can change
        room.Pump(200);
        Assert.True(room.Core.NextStep > BreakStep);
    }

    [Fact]
    public void BreakVoteByAnAbsentOrForeignHumanIsRefusedOrIgnored()
    {
        (Room room, List<Peer> c) = Started(6);
        Drop(room, c[2]);
        CaptainsReady(room, c[0], c[1]);
        Vote(room, c[1], false);                                                             // team 1 votes: not team 0's majority
        Vote(room, c[3], false);
        Vote(room, c[5], false);
        room.Pump(500);
        Assert.Equal(BreakStep, room.Core.NextStep);
        c[0].Send(new CommandRequest(new Command(CommandId.BreakVote, new byte[] { 2 })));
        room.Pump(5);
        Assert.Contains(room.Log, l => l.Contains("refused: 1 wait / 0 go on"));
    }

    [Fact]
    public void BreakVoteWaitOutlastsTheBreakLimit()
    {
        (Room room, List<Peer> c) = Started(6, o => o.BreakLimitMs = 500);
        Drop(room, c[2]);
        room.Pump(3000);
        Assert.Equal(BreakStep, room.Core.NextStep);                                         // the limit alone would have ended it
        Assert.DoesNotContain(room.Log, l => l.Contains("time limit"));
        Vote(room, c[0], false);
        Vote(room, c[4], false);
        room.Pump(200);
        Assert.True(room.Core.NextStep > BreakStep);                                         // go on: the limit applies again
        Assert.Contains(room.Log, l => l.Contains("time limit"));
    }

    [Fact]
    public void BreakVoteWaitEndsWhenTheSlotIsFreed()
    {
        (Room room, List<Peer> c) = Started(2);
        Drop(room, c[1]);                                                                    // team 1 has nobody present: it waits
        CaptainsReady(room, c[0]);
        Play(room, (int)PlayerSessions.KeptMs - 1000, null, (c[0], 1));                    // human 1 stays connected (Ping)
        Assert.Equal(BreakStep, room.Core.NextStep);
        Assert.True(room.Core.TeamWaits(1));
        Assert.False(room.Core.TeamWaits(0));
        Play(room, 2000, null, (c[0], 1));
        Assert.Contains(room.Log, l => l.Contains("slot of human 2 freed"));
        Assert.True(room.Core.NextStep > BreakStep);
    }

    [Fact]
    public void EverybodyGoneEndsTheMatchAfterFiveMinutes()
    {
        var room = new Room();
        (Peer a, Peer b) = room.Started();
        Peer watcher = room.Join("watcher");
        int closed = 0;
        room.Core.RoomClosed += () => closed++;
        Play(room, 100 + 50 * 10, null, (a, 1), (b, 2));
        Drop(room, a);
        Drop(room, b);
        room.Pump(1000);
        int held = room.Core.NextStep;
        Assert.Contains(room.Log, l => l.Contains("no human connected"));
        room.Pump((int)PlayerSessions.KeptMs - 3000);
        Assert.Equal(held, room.Core.NextStep);                                              // held, not played by the AI
        Assert.NotNull(room.Core.Match);
        room.Pump(3000);

        Assert.Null(room.Core.Match);
        Assert.True(room.Core.Closed);
        Assert.Equal(1, closed);
        Assert.Equal(LobbyPhase.Room, room.Core.Lobby.Phase);
        Assert.Equal(0, room.Core.Lobby.Series.Games);                                       // no result
        Assert.Equal(CloseReason.ServerShutdown, watcher.Got<Leave>().Last().Reason);
        Assert.Contains(room.Log, l => l.Contains("ends without a result"));
    }

    [Fact]
    public void EverybodyGoneReturnBeforeFiveMinutesContinues()
    {
        var room = new Room();
        (Peer a, Peer b) = room.Started();
        Play(room, 100 + 50 * 10, null, (a, 1), (b, 2));
        byte[] token = a.Handshake.ReconnectToken;
        Drop(room, a);
        Drop(room, b);
        room.Pump(60_000);
        int held = room.Core.NextStep;

        Peer back = room.Join("a");
        back.Send(new Reconnect(token, -1));
        room.Pump(50);
        Assert.Equal(1, room.Core.Lobby.HumanNumberOf(back.PlayerId));
        Assert.NotEmpty(back.Got<State>());
        room.Pump(500);
        Assert.True(room.Core.NextStep > held);
        Assert.False(room.Core.Closed);
        Assert.Contains(room.Log, l => l.Contains("human 1 is back"));
        room.Pump((int)PlayerSessions.KeptMs);
        Assert.NotNull(room.Core.Match);                                                     // human 2's slot ended; the match goes on
        Assert.False(room.Core.Closed);
    }
}
