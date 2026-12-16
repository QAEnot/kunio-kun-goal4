using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Lobbies;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server.Admin;
using Kunio.Game.Net.Transport;
using Kunio.Nes.Oracle;
using static Kunio.Game.Net.Tests.Simulation.NetplaySimulationTests;

namespace Kunio.Game.Net.Tests.Server.Admin;

/// <summary>E29.c, docs/ADMIN.md §5: the operator's player actions with host authority, from outside the room.</summary>
public sealed class AdminPlayerActionTests
{
    private static readonly LinkConditions Link = new(30);

    private static Run NewRun()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new Run(new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr),
            new MatchConfig(humans0: 0, humans1: 0, viewRule: ClassicViewRule.Classic));
    }

    private static List<Peer> StartedMatch(Run run)
    {
        List<Peer> ps = StartMatch(run, 2, 1, _ => Link);
        while (run.Core.NextStep < 100) run.Pump(50);
        return ps;
    }

    [SkippableFact]
    public void AdminPlayerActionsInTheRoom()
    {
        Run run = NewRun();
        Peer a = run.Join("a", Link), b = run.Join("b", Link), c = run.Join("c", Link);
        int ia = a.Handshake.PlayerId, ib = b.Handshake.PlayerId, ic = c.Handshake.PlayerId;
        Lobby lobby = run.Core.Lobby;
        Assert.Equal(ia, lobby.Host);

        Assert.Equal("", run.Core.Admin(AdminAction.SetHost(ib)));
        Assert.Equal(ib, lobby.Host);
        Assert.Contains($"admin: host {ib}", run.Log);

        int side = lobby.State.Draft.Captain(0) == ia ? 0 : 1;
        Assert.Equal("a list player needs a side", run.Core.Admin(AdminAction.SetCaptain(ic)));
        Assert.Equal("already the captain", run.Core.Admin(AdminAction.SetCaptain(ia)));
        Assert.Equal("", run.Core.Admin(AdminAction.SetCaptain(ic, side)));
        Assert.Equal(ic, lobby.State.Draft.Captain(side));
        Assert.Contains((byte)ia, lobby.State.Draft.List);                                  // the old captain swapped into the list

        Assert.Equal("not placed", run.Core.Admin(AdminAction.ToList(ia)));
        Assert.Equal("no match or result", run.Core.Admin(AdminAction.FreeSlot(1)));
        Assert.Equal("no such player", run.Core.Admin(AdminAction.Kick(99)));

        int logged = run.Log.Count;
        Assert.Equal("", run.Core.Admin(AdminAction.Kick(ia, "flood")));
        run.Pump(400);
        Assert.Equal(CloseReason.Kicked, a.Left);
        Assert.False(lobby.HasPlayer(ia));
        Assert.Contains($"admin: kick {ia} (flood)", run.Log.Skip(logged));
        Assert.Null(b.Left);
    }

    [SkippableFact]
    public void AdminPlayerActionsInAMatch()
    {
        Run run = NewRun();
        List<Peer> ps = StartedMatch(run);
        int h1 = ps[0].Handshake.PlayerId, h2 = ps[1].Handshake.PlayerId, spectator = ps[2].Handshake.PlayerId;
        Lobby lobby = run.Core.Lobby;

        Assert.Equal("not in a match", run.Core.Admin(AdminAction.SetCaptain(h2)));
        Assert.Equal("not placed", run.Core.Admin(AdminAction.ToList(spectator)));

        Assert.Equal("", run.Core.Admin(AdminAction.Kick(h1)));
        run.Pump(500);
        Assert.Equal(CloseReason.Kicked, ps[0].Left);
        Assert.Contains("human 1: Disconnected", run.Log);
        Assert.Null(run.Core.Sessions.Of(h1));                                          // kicked: no slot kept
        Assert.Equal(0, lobby.HolderOf(1));
        int step = run.Core.NextStep;
        run.Pump(500);
        Assert.True(run.Core.NextStep > step);                                          // the AI plays on

        Assert.Equal("", run.Core.Admin(AdminAction.ToList(h2)));                      // gives up the number, watches
        run.Pump(500);
        Assert.Equal(0, lobby.HumanNumberOf(h2));
        Assert.Equal(0, lobby.HolderOf(2));
        Assert.Null(ps[1].Left);
        Assert.Equal(PlayerRole.Spectator, run.Core.AdminSnapshot().Players.Single(p => p.Id == h2).Role);
        Assert.Contains(run.Log, l => l.StartsWith("no human connected"));            // §10: nobody holds a number, the match waits
        Assert.Equal(LobbyPhase.Match, lobby.Phase);
    }

    [SkippableFact]
    public void AdminPlayerFreesAKeptSlot()
    {
        Run run = NewRun();
        List<Peer> ps = StartedMatch(run);
        byte[] token = ps[1].Handshake.ReconnectToken;
        ps[1].Drop();
        run.Pump(6000);
        Assert.Contains(run.Core.Sessions.All, s => s.Dropped && s.KeptNumber == 2);
        Assert.Equal("no kept slot", run.Core.Admin(AdminAction.FreeSlot(1)));

        Assert.Equal("", run.Core.Admin(AdminAction.FreeSlot(2)));
        Assert.DoesNotContain(run.Core.Sessions.All, s => s.Dropped);
        Assert.Contains("admin: free slot of human 2", run.Log);
        Assert.Equal("no kept slot", run.Core.Admin(AdminAction.FreeSlot(2)));

        Peer late = run.Join("h2", Link, token, 2);
        Assert.Equal(CloseReason.NotAllowed, late.Rejected);
        Assert.Equal(0, run.Core.Lobby.HolderOf(2));
    }
}
