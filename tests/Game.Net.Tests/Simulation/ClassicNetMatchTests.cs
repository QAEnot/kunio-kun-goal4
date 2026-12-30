using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Tests.Server;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Net.Tests.Simulation;

public sealed class ClassicNetMatchTests
{
    [SkippableTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void ClockAndWinnerUseLogicalTeamOrder(int host)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var net = ClassicNetMatch.Create(rom, new MatchConfig(hostTeam: host), 75);
        var state = net.SaveState();
        state[0x52E] = 0x12;
        state[0x52F] = 0x09;
        state[0x559] = 1;
        state[0x5C1] = 1;
        state[0x5C0] = 4;
        state[0x5BF] = 2;
        net.LoadState(state);
        var clock = net.Clock!.Value;
        Assert.Equal(2, clock.Half);
        Assert.Equal(102, clock.Seconds);
        Assert.Equal(host == 0 ? 12 : 9, clock.Score0);
        Assert.Equal(host == 0 ? 9 : 12, clock.Score1);
        Assert.Equal(host, net.Winner);
        Assert.Equal(state, net.SaveState());
    }

    [SkippableTheory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    public void FirstSpectatorCanJoinFourPadMatchAndRollBackOverAdmission(int host, int count)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(count, count, hostTeam: host);
        // Retain the four-pad migration fixture independently of the live twelve-pad start.
        var start = MatchStarter.Start(config, rom, 75);
        var net = new ClassicNetMatch(start.Match(rom, MatchRules.ForCpuReplay(config)), config, start.PadHumans);
        Assert.Null(net.Match.Humans);
        var before = net.SaveState();
        before[ClassicMatch.StateSize + 1] = 1;
        net.LoadState(before);
        int position = count == 1 ? 5 : 2;
        int number = TeamLineup.HumanNumber(0, count);
        var command = MatchCommands.SetController(host, position, number);
        net.Apply(command);
        Assert.Equal(1, net.HumanAt(host));
        Assert.Equal(2, net.HumanAt(host ^ 1));
        Assert.Equal(number, net.HumanAt(2 * position + host));
        if (count == 2) Assert.Equal(3, net.HumanAt(10 + host));
        net.Step(new byte[12]);
        var hash = net.Hash();
        net.LoadState(before);
        Assert.Null(net.Match.Humans);
        net.Apply(command);
        net.Step(new byte[12]);
        Assert.Equal(hash, net.Hash());
    }

    [SkippableTheory]
    [InlineData(2, 0x80)]
    [InlineData(6, 0x10)]
    [InlineData(2, 0x10, 2, 1)]
    [InlineData(6, 0x80, 3, 2)]
    [InlineData(2, 0x80, GoalReplay.LastShot, 3)]
    [InlineData(6, 0x10, GoalReplay.LastShot, 4)]
    public void GoalReplayFollowsTheScorerAfterRollbackAndHostSwap(int humans, byte skip, int seconds = 5, int slowdown = 4)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(humans, humans, halfSeconds: 600, hostTeam: 1, mode: MatchMode.PenaltyTournament,
            replaySeconds: seconds, replaySlowdown: slowdown);
        var server = ClassicNetMatch.Create(rom, config, 7);
        Assert.NotNull(server.Match.Humans);
        var pads = new byte[12];
        // Drive the actual kicker and keeper across both human line-ups. Scoring must give
        // the scoring human the right to skip a replay after a host swap.
        var penalties = new PrimePenalties(config.ViewRule);
        for (int step = 0; step < 5000 && !(server.Match.Replay.Playing && server.Match.Replay.Owner > 0); step++)
        {
            Array.Clear(pads);
            penalties.Play(server.Match.Ram, server.Match.Humans!, server.Match.Humans!, pads, true);
            server.Step(pads);
        }
        Assert.True(server.Match.Replay.Playing);
        if (seconds == GoalReplay.LastShot) Assert.True(server.Match.Replay.Length > 0);
        else Assert.InRange(server.Match.Replay.Length, 1, seconds * 60);
        Assert.Equal(slowdown, server.Match.Replay.Slowdown);
        int scorer = server.Match.Replay.Owner;
        Assert.InRange(scorer, 1, humans * 2);
        Array.Clear(pads);
        server.Step(pads);
        byte[] before = server.SaveState();
        var client = ClassicNetMatch.Create(rom, MatchConfig.Read(config.ToBytes()), 7);
        client.LoadState(before);
        Assert.Equal(server.Match.Replay.Index, client.Match.Replay.Index);
        Array.Fill(pads, (byte)0x90);
        pads[scorer - 1] = 0;
        server.Step(pads);
        Assert.True(server.Match.Replay.Playing);
        pads[scorer - 1] = skip;
        client.Step(pads);
        Assert.False(client.Match.Replay.Playing);
        client.LoadState(before);
        pads[scorer - 1] = 0;
        client.Step(pads);
        Assert.Equal(server.Hash(), client.Hash());
        pads[scorer - 1] = skip;
        server.Step(pads);
        client.Step(pads);
        Assert.False(server.Match.Replay.Playing);
        Assert.Equal(1, server.Match.Ram[0x59]);
        Assert.Equal(server.Hash(), client.Hash());
    }

    [SkippableTheory]
    [InlineData(false, 0, 0)]
    [InlineData(false, 6, 6)]
    [InlineData(true, 6, 0)]
    public void CentrePassSurvivesPredictionAndSnapshotRestore(bool career, int left, int right)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(left, right, team0: Teams.Japan1, team1: 3);
        const ushort seed = 0x2468;
        var server = ClassicNetMatch.Create(rom, config, seed);
        var client = ClassicNetMatch.Create(rom, config, seed);
        if (career)
        {
            var squad = JapanSquad.From(new ClassicCareer(rom).Save(), -1);
            server.ConfigureCareer(rom, seed, squad);
            client.ConfigureCareer(rom, seed, squad);
        }
        server.Match.Facts = new();
        var pads = new byte[12];
        for (int step = 0; step < 220; step++)
        {
            if (step == 120) pads[0] = 0x84;
            server.Step(pads);
            if (server.Match.Facts.Any(f => f.Action == MatchAction.Pass))
            {
                Assert.Equal(7, server.Match.Ram[0x465]);
                Assert.Equal(0, server.Match.Ram[0x392] | server.Match.Ram[0x3A5]);
                byte[] before = client.SaveState();
                client.Step(new byte[12]);
                client.LoadState(before);
                for (int i = 0; i < 32; i++)
                {
                    if (i > 0) server.Step(pads);
                    client.Step(pads);
                    Assert.Equal(server.Hash(), client.Hash());
                }
                return;
            }
            client.Step(pads);
        }
        Assert.Fail("No network kickoff pass.");
    }

    [SkippableTheory]
    [InlineData(20, 3, 1)]
    [InlineData(30, 2, 2)]
    [InlineData(60, 1, 3)]
    public void SimulationRateSurvivesStartAndRestore(int fps, int frames, int lead)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(6, 6, simulationFps: fps);
        var server = ClassicNetMatch.Create(rom, config, 0x2468);
        var packet = new Start(config, new Series(1), 0x2468, server.Hash(), 1000);
        var start = Assert.IsType<Start>(MessageCodec.Read(MessageCodec.ToBytes(packet)));
        var client = ClassicNetMatch.Create(rom, start.Config, start.Seed);
        var timing = new Kunio.Game.Net.Client.Timing.ClientTiming();
        timing.OnPong(0, 40, 80, -1, -1);
        _ = new Kunio.Game.Net.Client.MatchClient(client, start, 1, timing, 80, _ => { });
        Assert.Equal(lead, timing.TargetLead);
        var pads = new byte[12];
        for (int i = 0; i < 200; i++)
        {
            server.Step(pads);
            if (i == 149) client.LoadState(server.SaveState());
            else client.Step(pads);
            Assert.Equal(frames, server.Frames);
            Assert.Equal(server.Hash(), client.Hash());
        }
    }

    // A real pass and recovery. The opening possession no longer returns on a fixed CPU frame.
    private static void ReachPossession(ClassicNetMatch host, byte[] pads)
    {
        var driver = new Kunio.Game.Net.Client.PadBot(17);
        for (int step = 0; step < 2200 && !host.HeldBreak; step++)
        {
            var ram = host.Match.Ram;
            var field = new ClassicFieldState(ram);
            if (field.OnField && field.Carrier == 0 && ram[0x5C] == 0 && ram[0x486] < 128 &&
                (ram[0x459] & 127) is 1 or 0x20 or 0x21 && (pads[0] & 0xC0) == 0)
                return;
            pads[0] = field.Carrier == 0 && field.OnField ? (byte)0 : driver.Pad(host, 1);
            host.FillBotInputs(pads);
            host.Step(pads);
        }
        Assert.Fail("Controller 1 never received the ball in open play.");
    }

    [SkippableFact]
    public void ReconnectedCarrierShootsWithAStaleTeamTarget()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 0, team0: 0, team1: 3);
        var host = ClassicNetMatch.Create(rom, config, 0x2468);
        var pads = new byte[12];
        ReachPossession(host, pads);
        pads[0] = 0x40;
        host.Step(pads);
        var state = host.SaveState();
        Assert.Equal((0, 64), ((int)state[0x4D6], state[0x492] & 64));
        state[0x67A] = 2;
        host.LoadState(state);
        var guest = ClassicNetMatch.Create(rom, config, 0x2468);
        guest.LoadState(host.SaveState());
        pads[0] = 0;
        for (int i = 0; i < 12; i++)
        {
            host.Step(pads);
            guest.Step(pads);
            if (i == 0) Assert.Equal(9, host.Match.Ram[0x459] & 127);
            Assert.Equal(host.Hash(), guest.Hash());
        }
    }

    [SkippableTheory]
    [InlineData(SkillJump.None, false)]
    [InlineData(SkillJump.Normal, false)]
    [InlineData(SkillJump.High, true)]
    [InlineData(SkillJump.None, false, true)]
    public void CustomSkillStateReachesAReconnectingPeerMidMove(SkillJump jump, bool midair, bool strike = false)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 0, team0: 0, team1: 3);
        ClassicNetMatch Create()
        {
            var teams = MatchStarter.Records(config, rom);
            teams[0].SetCustomSkills([
                new CustomSkill("Dash", 1, 192, 1, true, true, [new(4, 1, 6, jump: jump,
                    attack: strike ? SkillAttack.Power : SkillAttack.None), new(3, 8, 4), new(2, 1, 3)]),
                new CustomSkill("Air", 1, 64, 0, true, false, [new(5, 8, 3)], inAir: true)
            ]);
            return ClassicNetMatch.Create(rom, config, 0x2468, teams);
        }
        var host = Create();
        var pads = new byte[12];
        ReachPossession(host, pads);
        int size = host.SaveState().Length;
        if (strike)
        {
            var ready = host.SaveState();
            foreach (int a in new[] { 0x301, 0x314, 0x327, 0x33A, 0x34D, 0x360 }) ready[a + 1] = ready[a];
            ready[0x45A] = 0x81;
            ready[0x487] = 0;
            ready[0x47A] = 0xFF;
            ready[0xD9] = ready[0xDA] = 1;
            ready[0x4E4] = 200;
            ready[0x4E5] = 50;
            host.LoadState(ready);
        }
        pads[0] = (byte)(host.Match.Ram[0x4A3] >= 128 ? 0xC2 : 0xC1);
        host.Step(pads);
        Assert.Equal(size + CustomSkillState.Size, host.SaveState().Length);
        if (strike)
        {
            Assert.Equal(48, host.Match.Ram[0x4E5]);
            Assert.Equal(64, host.SaveState()[size + 12] & 64);
        }
        if (midair)
        {
            pads[0] = 0;
            host.Step(pads);
            pads[0] = 64;
            host.Step(pads);
            Assert.Equal(2, host.SaveState()[size]);
        }
        var packet = MessageCodec.ToBytes(new State(midair ? 193 : 191, host.SaveState()));
        var guest = Create();
        guest.LoadState(Assert.IsType<State>(MessageCodec.Read(packet)).Snapshot);
        Assert.Equal(host.Hash(), guest.Hash());
        pads[0] &= 3;
        for (int i = 0; i < 30; i++)
        {
            host.Step(pads);
            guest.Step(pads);
            Assert.Equal(host.Hash(), guest.Hash());
        }
        Assert.Equal(size, guest.SaveState().Length);
    }

    /// <summary>E5.r: the network match runs under the room's view rule (Wide by default), so the clients' pictures are wide and the
    /// shared state says so; a Classic room stays the ROM's.</summary>
    [SkippableTheory]
    [InlineData(ClassicViewRule.Wide)]
    [InlineData(ClassicViewRule.Fill)]
    [InlineData(ClassicViewRule.Classic)]
    public void TheMatchTakesTheRoomsViewRule(ClassicViewRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(humans0: 1, humans1: 1, team0: 3, team1: 5, viewRule: rule);
        ClassicNetMatch net = ClassicNetMatch.Create(rom, config, 0x1234);
        Assert.Equal(rule, net.Match.ViewRule);
        Assert.Equal(ClassicViewRule.Wide, new MatchConfig(humans0: 1, humans1: 1).ViewRule);   // the default room
    }

    /// <summary>E32.f: a guest plays the room's skill rule: the config of the Start message it receives makes the match's rules.</summary>
    [SkippableTheory]
    [InlineData(SkillRule.Original)]
    [InlineData(SkillRule.Hack)]
    public void TheGuestsMatchTakesTheRoomsSkillRule(SkillRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var room = new MatchConfig(humans0: 1, humans1: 1, team0: 3, team1: 5, skillRule: rule);
        var start = (Kunio.Game.Net.Messages.Start)Kunio.Game.Net.Messages.MessageCodec.Read(
            Kunio.Game.Net.Messages.MessageCodec.ToBytes(new Kunio.Game.Net.Messages.Start(room, new Series(1), 0x1234, 0, 0)));
        ClassicNetMatch net = ClassicNetMatch.Create(rom, start.Config, 0x1234);
        Assert.Equal((rule, ShotRule.Hack), (net.Match.Rules!.SkillRule, net.Match.Rules.ShotRule));
    }

    [SkippableFact]
    public void AllFieldMusicSurvivesKickoffAndReplayWithoutLocalSoundData()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        const ushort seed = 25376;
        var config = new MatchConfig(6, 6, team0: 0, team1: 10);
        var game = ClassicNetMatch.Create(rom, config, seed);
        byte[] start = game.SaveState();
        byte[] pads = new byte[LobbyState.Humans];
        foreach (byte tune in Kunio.Game.Content.Packs.T358Music.List.Skip(1).Append(MatchCommands.MaxTune))
        {
            game.LoadState(start);
            game.Apply(MatchCommands.Music(tune));
            byte[] kickoff = game.SaveState();
            game.Step(pads);
            Assert.Equal(tune, game.Match.Ram[0x55A]);
            Assert.Equal(tune > 0x50 ? 4 : tune, game.Match.Ram[0x700]);
            for (int step = 1; step < 60; step++) game.Step(pads);
            ulong hash = game.Hash();
            game.LoadState(kickoff);
            for (int step = 0; step < 60; step++) game.Step(pads);
            Assert.Equal(hash, game.Hash());
        }
    }

    [SkippableFact]
    public void TheMusicCommandSetsTheTune()
    {
        // E25.s: Music writes $055A (the kickoff's tune request), nothing else of the snapshot.
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        ClassicNetMatch net = ClassicNetMatch.Create(rom, new MatchConfig(humans0: 1, humans1: 1), 0x1234);
        byte[] before = net.Match.SaveState();
        net.Apply(Kunio.Game.Net.Simulation.MatchCommands.Music(0x52));
        byte[] after = net.Match.SaveState();
        Assert.Equal(0x52, after[0x55A]);
        after[0x55A] = before[0x55A];
        Assert.Equal(before, after);
    }

    [SkippableTheory]
    [InlineData(0, 0x56)]
    [InlineData(1, 0x56)]
    [InlineData(5, 0x56)]
    [InlineData(11, 0x56)]
    [InlineData(11, 4)]
    public void CareerCaptainMusicSurvivesServerConfirmationAndReplay(int others, byte tune)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        ClassicNetMatch? game = null;
        var room = new ServerCoreTests.Room(factory: (config, seed) => game = ClassicNetMatch.Create(rom, config, seed),
            setup: o => o.CareerRom = rom);
        var host = room.Join("host");
        for (int i = 0; i < others; i++) room.Join("pad" + i);
        room.Edit(host, MenuEditKind.Career, (byte)CareerAction.Enter);
        var players = room.Clients.Where(c => room.Core.Lobby.HumanNumberOf(c.PlayerId) != 0).ToArray();
        Assert.Equal(Math.Min(6, others + 1), players.Length);
        foreach (var player in players) room.Request(player, LobbyAction.Ready);
        room.Edit(host, MenuEditKind.Music, 0, tune);
        foreach (var player in players) room.Request(player, LobbyAction.Ready);
        room.Request(host, LobbyAction.StartMatch);
        Start start = host.Got<Start>().Single();
        Assert.NotNull(start.Squad);
        Assert.NotNull(game);
        var bots = players.Select((_, i) => new Kunio.Game.Net.Client.PadBot(i + 1)).ToArray();
        for (int i = 0; i < 100; i++)
        {
            for (int j = 0; j < players.Length; j++)
            {
                int human = room.Core.Lobby.HumanNumberOf(players[j].PlayerId);
                ServerCoreTests.SendInput(players[j], human, room.Core.NextStep + 1, bots[j].Pad(game, human));
            }
            room.Pump(50);
        }
        Assert.True(room.Core.NextStep > 60);
        Assert.Equal(tune, game.Match.Ram[0x55A]);
        var replay = ClassicNetMatch.Create(rom, start.Config, start.Seed);
        replay.ConfigureCareer(rom, start.Seed, start.Squad);
        foreach (var step in room.Core.History)
        {
            foreach (var command in step.Commands) replay.Apply(command);
            replay.Step(step.Inputs);
        }
        Assert.Equal(game.Hash(), replay.Hash());
    }
}
