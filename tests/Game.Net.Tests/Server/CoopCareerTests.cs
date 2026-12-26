using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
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
    public void PositionIsPersonalAndCaptainFollowsTheFirstPosition()
    {
        var rom = Rom();
        var room = new Room(setup: o => o.CareerRom = rom);
        var one = room.Join("host");
        var two = room.Join("second");
        var three = room.Join("third");
        var fan = room.Join("fan", HelloRole.Watch);
        var lobby = room.Core.Lobby;
        room.Edit(one, MenuEditKind.Career, (byte)CareerAction.Enter);
        room.Request(one, LobbyAction.Ready);
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.True(lobby.State.Slots[0].Ready);
        room.Edit(fan, MenuEditKind.Career, (byte)CareerAction.Position, 5);
        Assert.Equal(0, lobby.State.Draft.At(0, 5));
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Position, 5);
        Assert.Equal(two.PlayerId, lobby.State.Draft.At(0, 5));
        Assert.False(lobby.State.Slots[0].Ready);
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Position, 0);
        Assert.Equal(one.PlayerId, lobby.State.Career!.OfferedTo);
        room.Edit(three, MenuEditKind.Career, (byte)CareerAction.Accept);
        Assert.Equal(one.PlayerId, lobby.State.Draft.Captain(0));
        room.Edit(one, MenuEditKind.Career, (byte)CareerAction.Decline);
        Assert.Equal(0, lobby.State.Career!.OfferedBy);
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Position, 0);
        room.Edit(one, MenuEditKind.Career, (byte)CareerAction.Accept);
        Assert.Equal(two.PlayerId, lobby.State.Draft.Captain(0));
        Assert.Equal(one.PlayerId, lobby.State.Draft.At(0, 5));
        Assert.Equal(1, lobby.HumanNumberOf(two.PlayerId));
        room.Edit(one, MenuEditKind.Career, (byte)CareerAction.Call, 0);
        Assert.Empty(lobby.State.Career!.Events);
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Call, 0);
        Assert.Single(lobby.State.Career!.Events);
        room.Edit(three, MenuEditKind.Career, (byte)CareerAction.Position, 0);
        lobby.ExpireOffer(long.MaxValue);
        Assert.Equal(0, lobby.State.Career!.OfferedBy);
        room.Edit(three, MenuEditKind.Career, (byte)CareerAction.Position, 0);
        lobby.Leave(two.PlayerId);
        Assert.Equal(0, lobby.State.Career!.OfferedBy);
        Assert.Equal(lobby.State.Draft.Captain(0), lobby.State.Draft.At(0, 0));
        Assert.NotEqual(0, lobby.State.Draft.Captain(0));
    }

    [SkippableFact]
    public void StandInReturnsCaptaincyWhenFirstPositionReconnects()
    {
        var rom = Rom();
        var room = new Room(setup: o => o.CareerRom = rom);
        var host = room.Join("host");
        var second = room.Join("second");
        var reserve = room.Join("watch", HelloRole.Watch);
        var lobby = room.Core.Lobby;
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Enter);
        room.Request(host, LobbyAction.Ready);
        room.Request(second, LobbyAction.Ready);
        Assert.True(lobby.ForceStart(out _));
        lobby.Leave(host.PlayerId);
        Assert.Equal(3, lobby.Config.Lineup(0).Captain);
        Assert.True(lobby.Reclaim(reserve.PlayerId, 1, out _));
        Assert.Equal(1, lobby.Config.Lineup(0).Captain);
        Assert.Equal(reserve.PlayerId, lobby.State.Draft.Captain(0));
    }

    [SkippableFact]
    public void LockerAndPortableCheckpointsRoundTripAcrossHosts()
    {
        var rom = Rom();
        var room = new Room(setup: o => o.CareerRom = rom);
        var host = room.Join("one");
        var two = room.Join("two");
        var lobby = room.Core.Lobby;
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Enter);
        var before = lobby.State.Career!.Checkpoint.ToArray();
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Give, 0, (byte)CareerItem.Shoes);
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Talk, 12);
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Swap, 1, 7);
        Assert.Equal(before, lobby.State.Career!.Checkpoint.ToArray());
        var expected = new ClassicCareer(rom);
        var talk = expected.Talk(7, (byte)lobby.Revision);
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Talk, 7);
        Assert.Equal(talk.Reply, lobby.State.Career!.Events.Single().Reply);
        expected.Give(7, CareerItem.Towel);
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Give, 7, (byte)CareerItem.Towel);
        expected.Call(CareerContact.Hotline);
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Call, 3);
        room.Edit(two, MenuEditKind.Career, (byte)CareerAction.Favorite, 7);
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Tactics, (byte)Formation.F122, 0x11);
        var after = two.Got<LobbyState>().Last().Career!.Checkpoint.ToArray();
        var book = CareerBook.Decode(rom, after);
        Assert.Equal(expected.Save().Mood, book.Season.Save().Mood);
        Assert.Equal(expected.Save().Seed, book.Season.Save().Seed);
        Assert.Equal(7, book.Season.Player(1));
        Assert.Equal(Formation.F122, book.Season.Shape);
        Assert.Equal(0x11, book.Season.Plan);

        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var archive = new CareerArchive(rom, path);
            archive.Store(before);
            archive.Store(after);
            archive.Store(after);
            Assert.False(archive.Failed);
            Assert.Equal(2, archive.List().Count);
            Assert.Equal(before, archive.List().Single(x => x.Backup).Bytes);
            var file = archive.List().Single(x => !x.Backup);
            var other = new Room(setup: o => o.CareerRom = rom);
            var next = other.Join("two");
            var guest = other.Join("guest");
            other.Edit(next, MenuEditKind.Career, (byte)CareerAction.Enter);
            CareerBook Shared() => CareerBook.Decode(rom, guest.Got<LobbyState>().Last().Career!.Checkpoint.Span);
            byte[] upload = [(byte)CareerAction.Load, .. file.Bytes];
            other.Edit(guest, MenuEditKind.Career, upload);
            Assert.NotEqual(book.Id, Shared().Id);
            other.Edit(next, MenuEditKind.Career, upload);
            Assert.Equal(book.Id, Shared().Id);
            Assert.Equal(expected.Save().Mood, Shared().Season.Save().Mood);
            other.Edit(next, MenuEditKind.Career, upload[..^1]);
            Assert.Equal(book.Revision + 1, Shared().Revision);
            other.Edit(next, MenuEditKind.Career, (byte)CareerAction.New);
            Assert.NotEqual(book.Id, Shared().Id);
        }
        finally
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }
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
        foreach (var member in players) room.Request(member, LobbyAction.Ready);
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
        foreach (var member in players) room.Request(member, LobbyAction.Ready);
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
        room.Edit(clients[1], MenuEditKind.Career, (byte)CareerAction.Favorite, 7);
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Give, 7, (byte)CareerItem.Towel);
        foreach (var member in clients) room.Request(member, LobbyAction.Ready);
        room.Edit(host, MenuEditKind.Music, 0, 0x56);
        foreach (var client in clients) room.Request(client, LobbyAction.Ready);
        room.Request(host, LobbyAction.StartMatch);
        Assert.NotNull(game);
        Start start = host.Got<Start>().Single();
        Assert.NotNull(start.Squad);
        Assert.Equal(7, game.Match.Ram[0x534]);
        Assert.Equal(3, (game.Match.Ram[0x5D5 + 7] >> 4) & 3);
        Assert.Equal(game.Match.Ram[0x5D5 + 7] & 15, game.Match.Ram[0x652] & 15);
        Assert.Equal(3, game.HumanAt(2));
        bool resumed = false;
        for (int tick = 0; tick < 16000 && room.Core.Match != null; tick++)
        {
            if (room.Core.Lobby.BreakOpen && !resumed)
            {
                room.Edit(clients[1], MenuEditKind.Career, (byte)CareerAction.Position, 0);
                room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Accept);
                Assert.Equal(3, room.Core.Lobby.Config.Lineup(0).Captain);
                clients[1].Send(new CommandRequest(MatchCommands.EndBreak(room.Core.Lobby.Config)));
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
        Assert.Equal(3, game.HumanAt(0));
        Assert.Equal(1, game.HumanAt(2));
        Assert.Equal(7, game.Match.Ram[0x534]);
        Assert.Equal(LobbyPhase.Result, room.Core.Lobby.Phase);
        Assert.True(game.Over);
        Assert.NotEqual(-1, game.Winner);
        foreach (var client in clients)
        {
            CareerState result = client.Got<LobbyState>().Last().Career!;
            Assert.Equal(1, result.Games);
            Assert.Equal("pad2", CareerBook.Decode(rom, result.Checkpoint.Span).Game(0)[1].Name);
            Assert.Equal(game.Clock!.Value.Score0, result.LastGoals);
            Assert.Equal(game.Clock.Value.Score1, result.LastAgainst);
        }
        var replay = ClassicNetMatch.Create(rom, start.Config, start.Seed);
        replay.ConfigureCareer(rom, start.Seed, start.Squad);
        foreach (var step in room.Core.History)
        {
            foreach (var command in step.Commands) replay.Apply(command);
            replay.Step(step.Inputs);
        }
        Assert.Equal(game.Hash(), replay.Hash());
        // E42.b: the 22 December crash happened during the first confirmed field request.
        Assert.Equal(0x56, game.Match.Ram[0x55A]);
        room.Edit(clients[1], MenuEditKind.NextGame, 0);
        Assert.Equal(LobbyPhase.Room, room.Core.Lobby.Phase);
        var previous = game;
        foreach (var client in clients) room.Request(client, LobbyAction.Ready);
        room.Edit(clients[1], MenuEditKind.Music, 0, 0x56);
        foreach (var client in clients) room.Request(client, LobbyAction.Ready);
        room.Request(host, LobbyAction.StartMatch);
        Assert.NotSame(previous, game);
        room.Pump(1500);
        Assert.True(room.Core.NextStep > 0);
        Assert.Equal(0x56, game.Match.Ram[0x55A]);
    }

    [SkippableTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(11)]
    public void FreshAndRestoredCareerReachConfirmedPlayWithAiAndExtraConnections(int guests)
    {
        var rom = Rom();
        byte[]? checkpoint = null;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            ClassicNetMatch? game = null;
            var room = new Room(factory: (config, seed) => game = ClassicNetMatch.Create(rom, config, seed),
                setup: o => o.CareerRom = rom);
            var host = room.Join("host");
            for (int i = 0; i < guests; i++) room.Join("bot" + i);
            var lobby = room.Core.Lobby;
            room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Enter);
            if (checkpoint != null)
            {
                room.Edit(host, MenuEditKind.Career, [(byte)CareerAction.Load, .. checkpoint]);
                Assert.Equal(CareerBook.Decode(rom, checkpoint).Id, CareerBook.Decode(rom, lobby.State.Career!.Checkpoint.Span).Id);
            }
            checkpoint = lobby.State.Career!.Checkpoint.ToArray();
            var team = room.Clients.Where(c => lobby.HumanNumberOf(c.PlayerId) != 0).ToArray();
            Assert.Equal(Math.Min(guests + 1, 6), team.Length);
            foreach (var member in team) room.Request(member, LobbyAction.Ready);
            Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
            room.Edit(host, MenuEditKind.Music, 0, 0x56);
            foreach (var member in team) room.Request(member, LobbyAction.Ready);
            room.Request(host, LobbyAction.StartMatch);
            var start = host.Got<Start>().Single();
            Assert.Equal(team.Length, start.Config.Humans(0));
            Assert.Equal(0, start.Config.Humans(1));
            Assert.NotNull(game);
            var bots = team.Select((_, i) => new PadBot(i + 1)).ToArray();
            for (int tick = 0; tick < 160; tick++)
            {
                for (int i = 0; i < team.Length; i++)
                {
                    int human = lobby.HumanNumberOf(team[i].PlayerId);
                    SendInput(team[i], human, room.Core.NextStep + 1, bots[i].Pad(game, human));
                }
                room.Pump(50);
            }
            Assert.True(room.Core.NextStep > 100);
            Assert.Equal(0x56, game.Match.Ram[0x55A]);
            var replay = ClassicNetMatch.Create(rom, start.Config, start.Seed);
            replay.ConfigureCareer(rom, start.Seed, start.Squad!);
            foreach (var step in room.Core.History)
            {
                foreach (var command in step.Commands) replay.Apply(command);
                replay.Step(step.Inputs);
            }
            Assert.Equal(game.Hash(), replay.Hash());
        }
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
    public void LargeCheckpointAndJournalFitTheReliableChannel()
    {
        var rom = Rom();
        var room = new Room(setup: o => o.CareerRom = rom);
        var host = room.Join("host");
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Enter);
        var campaign = room.Core.Lobby.Career!;
        string name = new string('я', 16);
        var players = Enumerable.Range(1, 6).Select(i => new Appearance(name, i, 9, 1)).ToArray();
        for (int i = 0; i < 35; i++) campaign.Finish(0, 1, (byte)i, players);
        for (int i = 0; i < 10; i++) campaign.Log(new CareerEvent(1, name, CareerAction.Talk, 1, 0, 13, 16));
        // The fixture builder above bypasses normal lobby actions. Publish its snapshot.
        room.Core.Lobby.SetHost(host.PlayerId);
        var state = room.Core.Lobby.State;
        var bytes = MessageCodec.ToBytes(state);
        var read = Assert.IsType<LobbyState>(MessageCodec.Read(bytes)).Career!;
        Assert.Equal(8, read.Events.Length);
        Assert.True(read.Checkpoint.Length > 4096);
        Assert.True(bytes.Length <= MessageCodec.MaxSize);
        var receiver = new Room(setup: o => o.CareerRom = rom);
        var captain = receiver.Join("captain");
        receiver.Edit(captain, MenuEditKind.Career, (byte)CareerAction.Enter);
        receiver.Edit(captain, MenuEditKind.Career, [(byte)CareerAction.Load, .. read.Checkpoint.ToArray()]);
        var book = CareerBook.Decode(rom, captain.Got<LobbyState>().Last().Career!.Checkpoint.Span);
        Assert.Equal(35, book.Season.Count);
        Assert.Equal(6, book.Game(34)[5].Goals);
        Assert.Equal(new string('я', 10), book.Game(34)[5].Name);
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
