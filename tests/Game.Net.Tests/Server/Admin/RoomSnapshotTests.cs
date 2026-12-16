using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server.Admin;
using Kunio.Game.Net.Server.Health;
using Kunio.Game.Net.Server.Sessions;
using Kunio.Game.Net.Transport;
using Kunio.Nes.Oracle;
using static Kunio.Game.Net.Tests.Simulation.NetplaySimulationTests;

namespace Kunio.Game.Net.Tests.Server.Admin;

/// <summary>E29.b, docs/ADMIN.md §4: <c>ServerCore.AdminSnapshot</c> shows the room, its players and the match.</summary>
public sealed class RoomSnapshotTests
{
    private static readonly LinkConditions Link = new(30);

    private static Run NewRun()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new Run(new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr),
            new MatchConfig(humans0: 0, humans1: 0, viewRule: ClassicViewRule.Classic));
    }

    [SkippableFact]
    public void RoomSnapshotOfTheRoomShowsNamesHostAndCaptains()
    {
        Run run = NewRun();
        Peer a = run.Join("Вася", Link), b = run.Join("Петя", Link);
        RoomSnapshot s = run.Core.AdminSnapshot();

        Assert.Equal(LobbyPhase.Room, s.Phase);
        Assert.Equal("sim", s.RoomName);
        Assert.Equal(1u, s.RoomId);
        Assert.Null(s.Match);
        Assert.Equal(new[] { "Вася", "Петя" }, s.Players.Select(p => p.Name));
        PlayerSnapshot pa = s.Players[0], pb = s.Players[1];
        Assert.Equal(a.Handshake.PlayerId, pa.Id);
        Assert.Equal(a.Handshake.PlayerId, s.HostPlayerId);
        Assert.True(pa.Host);
        Assert.False(pb.Host);
        Assert.True(pa.Captain && pb.Captain);
        Assert.Equal(new[] { pa.Id, pb.Id }, new[] { s.Team(0).Captain, s.Team(1).Captain }.OrderBy(x => x));
        Assert.Equal(a.Transport.LocalAddress, pa.Address);
        Assert.Equal(60, pa.RttMs);
        Assert.True(pa.PackMatches);
        Assert.Equal(HealthState.Active, pa.Health);
        Assert.Equal(-1, pa.KeptUntilMs);
        Assert.InRange(pa.JoinedAtMs, 0, pb.JoinedAtMs);
        Assert.Equal(run.Core.Lobby.Revision, s.Revision);
    }

    [SkippableFact]
    public void RoomSnapshotOfAMatchShowsNumbersStepClockAndAKeptSlot()
    {
        Run run = NewRun();
        List<Peer> ps = StartMatch(run, 2, 1, _ => Link);
        while (run.Core.NextStep < 100) run.Pump(50);
        RoomSnapshot s = run.Core.AdminSnapshot();

        Assert.Equal(LobbyPhase.Match, s.Phase);
        Assert.Equal(new[] { 1, 2, 0 }, s.Players.Select(p => p.Number));
        Assert.Equal(new[] { PlayerRole.Player, PlayerRole.Player, PlayerRole.Spectator }, s.Players.Select(p => p.Role));
        Assert.Equal(new[] { 3, 5 }, new[] { s.Team(0).Team, s.Team(1).Team });
        MatchSnapshot m = Assert.IsType<MatchSnapshot>(s.Match);
        Assert.InRange(m.Step, 100, 110);
        Assert.False(m.BreakHeld);
        Assert.NotNull(m.Clock);
        Assert.Equal(1, m.Clock!.Value.Half);
        Assert.InRange(m.Clock.Value.Seconds, 1, s.Config.HalfSeconds);
        Assert.Equal(0, m.Clock.Value.Score0 + m.Clock.Value.Score1);

        run.Pump(1000);
        MatchSnapshot later = run.Core.AdminSnapshot().Match!;
        Assert.True(later.Step > m.Step);
        Assert.True(later.Clock!.Value.Seconds < m.Clock.Value.Seconds);

        int dropped = ps[1].Handshake.PlayerId;
        ps[1].Drop();
        run.Pump(6000);
        s = run.Core.AdminSnapshot();
        PlayerSnapshot kept = s.Players.Single(p => p.Id == dropped);
        Assert.Equal(HealthState.Disconnected, kept.Health);
        Assert.Equal(2, kept.Number);
        Assert.Null(kept.Address);
        Assert.Equal(-1, kept.RttMs);
        PlayerSession session = run.Core.Sessions.Of(dropped)!;
        Assert.Equal(session.DroppedAt + PlayerSessions.KeptMs, kept.KeptUntilMs);
        Assert.Equal(3, s.Players.Count);
    }
}
