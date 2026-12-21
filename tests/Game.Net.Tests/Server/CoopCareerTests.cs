using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Lobbies;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Nes.Oracle;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;

namespace Kunio.Game.Net.Tests.Server;

public sealed class CoopCareerTests
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    [SkippableFact]
    public void SixPeersPlayJapanAndOnlyServerScoresCount()
    {
        var rom = Rom();
        var room = new Room(setup: o =>
        {
            o.CareerRom = rom;
            o.Config = new MatchConfig(mode: MatchMode.PenaltyTraining, hostTeam: 1, penalties: false, botSpeed: BotSpeed.Hard);
        });
        var host = room.Join("host");
        var two = room.Join("two");
        var watch = room.Join("fan", HelloRole.Watch);
        var lobby = room.Core.Lobby;
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Enter);
        Assert.Null(lobby.State.Career);
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Enter);
        var players = new[] { host, two, room.Join("three"), room.Join("four"), room.Join("five"), room.Join("six") };
        var extra = room.Join("reserve");
        Assert.Equal(0, lobby.HumanNumberOf(extra.PlayerId));
        Assert.Equal(0, lobby.HumanNumberOf(watch.PlayerId));
        Assert.Equal(0, lobby.State.Draft.Captain(1));
        int rival = lobby.State.Career!.Rival;
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Next);
        Assert.Equal(rival, lobby.State.Career!.Rival);
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Next);
        Assert.NotEqual(rival, lobby.State.Career!.Rival);
        room.Request(host, LobbyAction.Ready);
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        Assert.Equal(Teams.Japan1, lobby.Config.Team(0));
        Assert.Equal(lobby.State.Career!.Rival, lobby.Config.Team(1));
        Assert.Equal(MatchMode.Minibattle, lobby.Config.Mode);
        Assert.True(lobby.Config.Penalties);
        Assert.False(lobby.Config.Overtime);
        Assert.Equal(BotSpeed.Hard, lobby.Config.BotSpeed);
        Assert.Equal(0, lobby.Config.HostTeam);
        Assert.Equal(6, lobby.Config.Humans(0));
        Assert.Equal(0, lobby.Config.Humans(1));
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Leave);
        foreach (var c in players) room.Request(c, LobbyAction.Ready);
        room.Request(host, LobbyAction.StartMatch);
        Assert.Equal(LobbyPhase.Match, lobby.Phase);
        var start = host.Got<Start>().Single();
        var match = ClassicNetMatch.Create(rom, start.Config, start.Seed);
        for (int i = 0; i < players.Length; i++)
        {
            Assert.Equal(2 * i + 1, lobby.HumanNumberOf(players[i].PlayerId));
            Assert.Equal(2 * i, match.PositionOf(2 * i + 1));
            Assert.Equal(0, match.HumanAt(2 * i + 1));
        }
        room.Fake.Clock = new MatchClock(2, 0, 1, 2);
        room.Fake.OverAfter = 2;
        room.Pump(400);
        foreach (var c in room.Clients)
        {
            var result = c.Got<LobbyState>().Last();
            Assert.Equal(LobbyPhase.Result, result.Phase);
            Assert.Equal(1, result.Career!.Games);
            Assert.Equal(1, result.Career.LastGoals);
            Assert.Equal(2, result.Career.LastAgainst);
            Assert.Equal(0, result.Career.Wins);
        }
        room.Edit(host, MenuEditKind.NextGame, 0);
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.Equal(6, lobby.Config.Humans(0));
        Assert.False(lobby.State.Draft.Ready(0));
        room.Request(host, LobbyAction.Ready);
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        room.Request(two, LobbyAction.ToSpectators);
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Leave);
        Assert.Null(lobby.State.Career);
        Assert.Equal(MatchMode.PenaltyTraining, lobby.Config.Mode);
        Assert.NotEqual(0, lobby.State.Draft.Captain(1));
    }

    [SkippableFact]
    public void SixPadsFinishARealFixtureAndReplayTheServerHash()
    {
        var rom = Rom();
        ClassicNetMatch? game = null;
        var room = new Room(factory: (config, seed) => game = ClassicNetMatch.Create(rom, config, seed),
            setup: o => o.CareerRom = rom);
        var clients = Enumerable.Range(1, 6).Select(i => room.Join("pad" + i)).ToArray();
        var pads = Enumerable.Range(1, 6).Select(i => new Kunio.Game.Net.Client.PadBot(i)).ToArray();
        var host = clients[0];
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Enter);
        room.Request(host, LobbyAction.Ready);
        foreach (var client in clients) room.Request(client, LobbyAction.Ready);
        room.Request(host, LobbyAction.StartMatch);
        Assert.NotNull(game);
        Start start = host.Got<Start>().Single();
        bool resumed = false;
        for (int tick = 0; tick < 16000 && room.Core.Match != null; tick++)
        {
            if (room.Core.Lobby.BreakOpen && !resumed)
            {
                host.Send(new CommandRequest(MatchCommands.EndBreak(start.Config)));
                resumed = true;
            }
            for (int i = 0; i < clients.Length; i++)
            {
                int human = 2 * i + 1;
                SendInput(clients[i], human, room.Core.NextStep + 1, pads[i].Pad(game, human));
            }
            room.Pump(50);
        }
        Assert.True(resumed);
        Assert.Equal(LobbyPhase.Result, room.Core.Lobby.Phase);
        Assert.True(game.Over);
        Assert.NotEqual(-1, game.Winner);
        foreach (var client in clients)
        {
            CareerState result = client.Got<LobbyState>().Last().Career!;
            Assert.Equal(1, result.Games);
            Assert.Equal(game.Clock!.Value.Score0, result.LastGoals);
            Assert.Equal(game.Clock.Value.Score1, result.LastAgainst);
        }
        var replay = ClassicNetMatch.Create(rom, start.Config, start.Seed);
        foreach (var step in room.Core.History)
        {
            foreach (var command in step.Commands) replay.Apply(command);
            replay.Step(step.Inputs);
        }
        Assert.Equal(game.Hash(), replay.Hash());
    }

    [SkippableFact]
    public void AbortRetryHostHandoffAndCupExit()
    {
        var rom = Rom();
        var room = new Room(setup: o => o.CareerRom = rom);
        var host = room.Join("host");
        var lobby = room.Core.Lobby;
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Enter);
        void StartGame()
        {
            Assert.True(lobby.Apply(host.PlayerId, new LobbyRequest(LobbyAction.Ready), out _));
            Assert.True(lobby.ForceStart(out _));
        }
        int first = lobby.State.Career!.Rival;
        StartGame();
        lobby.AbandonMatch();
        Assert.Equal(0, lobby.State.Career!.Games);
        StartGame();
        lobby.FinishMatch(-1, new MatchClock(2, 0, 0, 0));
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.Equal(first, lobby.State.Career!.Rival);
        Assert.Equal(0, lobby.State.Career.Games);
        while (lobby.State.Career!.Round < 0)
        {
            StartGame();
            lobby.FinishMatch(0, new MatchClock(2, 0, 2, 0), (byte)lobby.Series.Games);
            Assert.True(lobby.NextGame(false, out _));
        }
        var state = (LobbyState)MessageCodec.Read(MessageCodec.ToBytes(lobby.State));
        var successor = new CoopCareer(rom, null);
        successor.Restore(state.Career!);
        Assert.Equal(state.Career!.Rival, successor.Rival);
        Assert.Equal(state.Career.Points, successor.Snapshot()!.Points);
        Assert.False(lobby.Edit(host.PlayerId, new MenuEdit(MenuEditKind.Career, lobby.Revision,
            new[] { (byte)CareerAction.Next }), out _));
        StartGame();
        lobby.FinishMatch(1, new MatchClock(2, 0, 1, 2));
        Assert.Equal(CareerEnd.Eliminated, lobby.State.Career!.End);
        Assert.False(lobby.Edit(host.PlayerId, new MenuEdit(MenuEditKind.NextGame, lobby.Revision, new byte[] { 0 }), out _));
        Assert.True(lobby.NextGame(true, out _));
        Assert.Null(lobby.State.Career);
    }

    [SkippableFact]
    public void QualificationCupAndCheckpointSurviveRestart()
    {
        var rom = Rom();
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".bin");
        try
        {
            var career = new CoopCareer(rom, path);
            career.Enter();
            var expected = new ClassicCareer(rom);
            while (!career.Finished)
            {
                var before = career.Snapshot()!;
                int opponent = Enumerable.Range(0, ClassicCareer.TeamsCount).Single(i => expected.Team(i) == before.Rival);
                Assert.True(expected.Available(opponent));
                if (expected.Cup) Assert.Equal(expected.NextOpponent, opponent);
                byte frame = (byte)before.Games;
                expected.RecordResult(opponent, 2, 1, frame);
                if (expected.Qualified && !expected.Cup) expected.JoinCup();
                career.Finish(2, 1, frame);
                var after = career.Snapshot()!;
                Assert.False(after.SaveFailed);
                Assert.Equal(expected.Points, after.Points);
                Assert.Equal(expected.Wins, after.Wins);
                Assert.Equal(expected.End, after.End);
                Assert.Equal(expected.CupRound, after.Round);
                if (career.Finished) break;
                career = new CoopCareer(rom, path);
                career.Enter();
                Assert.Equal(after.Games, career.Snapshot()!.Games);
                Assert.Equal(after.Rival, career.Rival);
            }
            Assert.Equal(CareerEnd.Champion, career.Snapshot()!.End);
            var fresh = new CoopCareer(rom, path);
            fresh.Enter();
            Assert.Equal(0, fresh.Snapshot()!.Games);
        }
        finally { File.Delete(path); }
    }

    [SkippableFact]
    public void DamagedSaveSurvivesAndLossesEndTheSeason()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".bin");
        try
        {
            byte[] damaged = { 1, 99, 0, 2, 0 };
            File.WriteAllBytes(path, damaged);
            var career = new CoopCareer(Rom(), path);
            career.Enter();
            for (int i = 0; i < ClassicCareer.TeamsCount * ClassicCareer.MaxMeetings; i++)
                career.Finish(0, 1, (byte)i);
            Assert.Equal(CareerEnd.MissedQualification, career.Snapshot()!.End);
            Assert.True(career.Snapshot()!.SaveFailed);
            Assert.Equal(damaged, File.ReadAllBytes(path));
        }
        finally { File.Delete(path); }
    }
}
