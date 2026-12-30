using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Tests.Server;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Net.Tests.Simulation;

public sealed class BotPadsTests(ITestOutputHelper output)
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
    }

    [SkippableTheory]
    [InlineData(BotSpeed.Prime, BotSpeed.R5, 0)]
    [InlineData(BotSpeed.R5, BotSpeed.Prime, 0)]
    [InlineData(BotSpeed.Prime, BotSpeed.Hard, 1)]
    [InlineData(BotSpeed.Medium, BotSpeed.Prime, 1)]
    public void LocalDuelDrivesBothTeamsAndOnlyRearrangesThePrimeTeam(BotSpeed first, BotSpeed second, int host)
    {
        var rom = Rom();
        var config = new MatchConfig(0, 0, botSpeed: first, botSpeed1: second, hostTeam: host,
            team0: 4, team1: 8, halfSeconds: 60, penalties: false, overtime: false, goalReplays: false);
        int team = first == BotSpeed.Prime ? 0 : 1, side = team ^ host;
        var stock = config.Lineup(team ^ 1);
        var teams = MatchStarter.Records(config, rom);
        config = BotPads.Opening(config, teams);
        Assert.Same(stock, config.Lineup(team ^ 1));
        Assert.Equal(first, config.BotSpeed);
        Assert.Equal(second, config.BotSpeed1);
        var rules = MatchRules.ForPlay(config, holdsBreaks: true);
        var match = MatchStarter.StartPlayable(config, rom, 42, teams).Match(rom, rules);
        Assert.Equal(0, match.Ram[0x52C + side] & 0x80);
        Assert.Equal(0, match.Ram[0x52C + (side ^ 1)] & 0x80);
        for (int x = 0; x < 12; x++)
            Assert.True(match.Ram[0x650 + x] < 0x80);
        var pads = new byte[12];
        var bots = new BotPads(config, teams, match.Ram);
        int breaks = 0;
        int[] moves = new int[4];
        for (int i = 0; i < 16000 && !match.Over; i++)
        {
            if (match.HalfBreak)
            {
                breaks++;
                config = bots.Break(config, match.Ram);
                Assert.Same(stock, config.Lineup(team ^ 1));
                Assert.Equal(first, config.BotSpeed);
                Assert.Equal(second, config.BotSpeed1);
                match.EndBreak(ram => MatchRules.WriteLineup(ram, side, config.Lineup(team), Teams.FirstCharacter(config.Team(team))));
                bots = new BotPads(config, teams, match.Ram);
            }
            bots.Play(rules, match.Ram, match.Humans!, pads, false);
            for (int p = 0; p < pads.Length; p++)
            {
                if (pads[p] != 0) moves[2 * breaks + (p & 1)]++;
            }
            match.Step(pads);
        }
        Assert.True(match.Over);
        Assert.Equal(1, breaks);
        Assert.All(moves, count => Assert.True(count > 100));
    }

    [SkippableFact]
    public void LocalDuelDrivesBothTeamsThroughTheDecidingShootout()
    {
        var rom = Rom();
        var config = new MatchConfig(0, 0, botSpeed: BotSpeed.R5, botSpeed1: BotSpeed.Prime, hostTeam: 1, goalReplays: false);
        var teams = MatchStarter.Records(config, rom);
        config = BotPads.Opening(config, teams);
        var rules = MatchRules.ForPlay(config);
        var match = MatchStarter.StartPlayable(config, rom, 77, teams).Match(rom, rules);
        var state = match.SaveState();
        state[0x57] |= 0x20; // Transition into a shootout at a level score.
        match.LoadState(state);
        var bots = new BotPads(config, teams, match.Ram);
        var pads = new byte[12];
        int kicked = 0, guarded = 0;
        for (int i = 0; i < 12000 && !match.Over; i++)
        {
            bots.Play(rules, match.Ram, match.Humans!, pads, false);
            if (match.Ram[0x59] == 2)
            {
                int kicker = match.Ram[0x5CC] & 15;
                int team = (kicker & 1) ^ config.HostTeam;
                if (pads[2 * (kicker / 2) + team] != 0) kicked |= 1 << team;
                if (pads[10 + (team ^ 1)] != 0) guarded |= 1 << (team ^ 1);
            }
            match.Step(pads);
        }
        Assert.True(match.Over);
        Assert.Equal(3, kicked);
        Assert.Equal(3, guarded);
    }

    [SkippableTheory]
    [InlineData(BotSpeed.Normal)]
    [InlineData(BotSpeed.Medium)]
    [InlineData(BotSpeed.Hard)]
    [InlineData(BotSpeed.R5)]
    [InlineData(BotSpeed.Prime)]
    public void EachLevelReproducesBothIndependentSixPadTeams(BotSpeed level)
    {
        var rom = Rom();
        var plan = level switch
        {
            BotSpeed.Normal => CoachPlan.Initial,
            BotSpeed.Medium => CoachPlan.Pressing,
            BotSpeed.Hard => CoachPlan.Teamwork,
            BotSpeed.R5 => CoachPlan.Defence,
            BotSpeed.Prime => CoachPlan.Trained,
            _ => throw new ArgumentOutOfRangeException(nameof(level))
        };
        var config = new MatchConfig(0, 0, botSpeed: level, team0: 1, team1: 8, goalReplays: false);
        var teams = MatchStarter.Records(config, rom);
        var first = BotPads.Opening(config, teams);
        var actual = MatchStarter.StartPlayable(first, rom, 42, teams).Match(rom, MatchRules.ForNetplay(config));
        var target = new TeamLineup[2];
        var coaches = new CoachTeam[2];
        for (int side = 0; side < 2; side++)
        {
            target[side] = level == BotSpeed.Prime
                ? CoachLineup.Pick(teams[side], config.Team(side), side, 0, true)
                : TeamLineup.Default(side, 6);
            coaches[side] = new CoachTeam(side, teams[side], config.Team(side), target[side], plan);
        }
        for (int s = 0; s < 2; s++) coaches[s].Scout(teams[1 - s], config.Team(1 - s), target[1 - s]);
        var full = new MatchConfig(6, 6, team0: 1, team1: 8, lineup0: target[0], lineup1: target[1], goalReplays: false);
        var expected = MatchStarter.Start(full, rom, 42, teams).Match(rom, MatchRules.ForNetplay(full));
        var bots = new BotPads(config, teams, actual.Ram);
        // A foul can trigger the separate penalty controller in this match.
        // Compare all twelve inputs even during the restart and follow-through.
        var penalties = new PrimePenalties(full.ViewRule);
        var pads = new byte[12];
        var direct = new byte[12];
        for (int step = 0; step < 1400; step++)
        {
            bots.Play(actual.Rules!, actual.Ram, actual.Humans!, pads, false);
            foreach (var coach in coaches) coach.Play(expected.Ram, expected.Humans!, direct);
            penalties.Play(expected.Ram, expected.Humans!, expected.Humans!, direct, false);
            Assert.Equal(direct, pads);
            actual.Step(pads);
            expected.Step(direct);
            if (!actual.Ram.SequenceEqual(expected.Ram))
                Assert.Fail($"Different field at step {step} " + string.Join(" ", Enumerable.Range(0, ClassicMatch.StateSize)
                    .Where(i => actual.Ram[i] != expected.Ram[i]).Take(22).Select(i => $"{i:X3}={actual.Ram[i]:X2}/{expected.Ram[i]:X2}")));
        }
        Assert.Equal(0, actual.Humans!.HumanOf(0));
    }

    [SkippableTheory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 1)]
    [InlineData(2, 1, 0)]
    [InlineData(6, 6, 1)]
    public void PlaysBothHalvesPreservingControllersAndReplaysConfirmedInputs(int home, int away, int host)
    {
        var rom = Rom();
        var config = new MatchConfig(home, away, botSpeed: BotSpeed.Prime, hostTeam: host, team0: 4, team1: 8,
            halfSeconds: 60, penalties: false, overtime: false, goalReplays: false);
        var server = ClassicNetMatch.Create(rom, config, 321);
        var client = ClassicNetMatch.Create(rom, config, 321);
        int breaks = 0, played = 0;
        var pads = new byte[12];
        for (int i = 0; i < 16000 && !server.Over; i++)
        {
            if (server.HeldBreak)
            {
                breaks++;
                var lineup = server.BreakChoices(config);
                for (int t = 0; t < 2; t++)
                    if (config.Humans(t) > 0) Assert.Same(config.Lineup(t), lineup.Lineup(t));
                var end = MatchCommands.EndBreak(lineup);
                server.Apply(end);
                client.Apply(end);
            }
            if (server.Match.Ram[0x59] == 2) played++;
            byte press = i % 8 == 3 ? (byte)0x80 : (byte)0;
            Array.Fill(pads, press);
            server.FillBotInputs(pads);
            for (int h = 1; h <= 12; h++)
            {
                int team = (h - 1) & 1;
                int position = config.Lineup(team).Controllers.IndexOf((byte)h);
                Assert.Equal(position < 0 ? -1 : 2 * position + (team ^ host), server.PositionOf(h));
                if (position >= 0) Assert.Equal(press, pads[h - 1]);
                else Assert.Equal(0, pads[h - 1] & 0x30);
            }
            server.Step(pads);
            client.Step(pads);
            if (i % 201 == 0)
            {
                Assert.Equal(server.Hash(), client.Hash());
                client.LoadState(server.SaveState());
            }
        }
        Assert.True(server.Over);
        Assert.True(played > 1000);
        Assert.Equal(1, breaks);
        Assert.Equal(server.Hash(), client.Hash());
    }

    [SkippableTheory]
    [InlineData(BotSpeed.Normal)]
    [InlineData(BotSpeed.Medium)]
    [InlineData(BotSpeed.Hard)]
    [InlineData(BotSpeed.R5)]
    [InlineData(BotSpeed.Prime)]
    public void ServerTransmitsBotPadsAndPeersReproduceEveryLevel(BotSpeed level)
    {
        var rom = Rom();
        var room = new ServerCoreTests.Room(factory: (c, seed) => ClassicNetMatch.Create(rom, c, seed),
            setup: o => o.Config = new MatchConfig(1, 1, botSpeed: level));
        var (a, b) = room.Started();
        var start = a.Got<Start>().Single();
        Assert.Equal(level, start.Config.BotSpeed);
        Assert.True(Assert.IsType<ClassicNetMatch>(room.Core.Match).Match.Rules!.UsesBotPads);
        int next = 0;
        room.Pump(12500, () =>
        {
            while (next < room.Core.NextStep + 3)
            {
                byte press = next % 8 == 0 ? (byte)0x80 : (byte)0;
                ServerCoreTests.SendInput(a, 1, next, press);
                ServerCoreTests.SendInput(b, 2, next, press);
                next++;
            }
        });
        var replay = ClassicNetMatch.Create(rom, start.Config, start.Seed);
        bool hasMovement = false;
        foreach (var step in room.Core.History)
        {
            foreach (var command in step.Commands) replay.Apply(command);
            for (int p = 2; p < 12; p++) hasMovement |= (step.Inputs[p] & 15) != 0;
            replay.Step(step.Inputs);
        }
        Assert.True(hasMovement);
        Assert.Equal(room.Core.Match!.Hash(), replay.Hash());
    }

    [SkippableTheory]
    [InlineData(BotSpeed.Normal, MatchMode.PenaltyTraining)]
    [InlineData(BotSpeed.Medium, MatchMode.PenaltyTournament)]
    [InlineData(BotSpeed.Hard, MatchMode.PenaltyTraining)]
    [InlineData(BotSpeed.R5, MatchMode.PenaltyTournament)]
    [InlineData(BotSpeed.Prime, MatchMode.PenaltyTraining)]
    public void StandalonePenaltiesUseTheSameShooterAndKeeperInputs(BotSpeed level, MatchMode mode)
    {
        var rom = Rom();
        var config = new MatchConfig(0, 0, mode, botSpeed: level, hostTeam: 1, goalReplays: false);
        var server = ClassicNetMatch.Create(rom, config, 77);
        var peer = ClassicNetMatch.Create(rom, config, 77);
        var inputs = new byte[12];
        int shots = 0, saves = 0;
        for (int step = 0; step < 12000 && !server.Over; step++)
        {
            server.FillBotInputs(inputs);
            if (server.Match.Ram[0x59] == 2)
            {
                int kicker = server.Match.Ram[0x5CC] & 15;
                int team = (kicker & 1) ^ config.HostTeam;
                if (inputs[2 * (kicker / 2) + team] != 0) shots |= 1 << team;
                if (inputs[10 + (team ^ 1)] != 0) saves |= 1 << (team ^ 1);
            }
            server.Step(inputs);
            peer.Step(inputs);
            if (mode == MatchMode.PenaltyTraining && shots == 3 && saves == 3) break;
        }
        Assert.Equal(3, shots);
        Assert.Equal(3, saves);
        Assert.Equal(mode == MatchMode.PenaltyTournament, server.Over);
        Assert.Equal(server.Hash(), peer.Hash());
    }

    [SkippableTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void MixedTeamsUseEachPositionsPlanAndRestoreWithoutCoaches(int host)
    {
        var rom = Rom();
        var levels = new BotLevels().WithTeam(0, [0, 1, 2, 3, 4, 5]).WithTeam(1, [0, 5, 4, 3, 2, 1]);
        var config = new MatchConfig(1, 1, hostTeam: host, botLevels: levels, goalReplays: false);
        var server = ClassicNetMatch.Create(rom, config, 55);
        var peer = ClassicNetMatch.Create(rom, MatchConfig.Read(config.ToBytes()), 55);
        var inputs = new byte[12];
        int moved = 0;
        for (int i = 0; i < 850; i++)
        {
            inputs[0] = (byte)(i % 8 == 0 ? 0x80 : 1);
            inputs[1] = (byte)(i % 8 == 0 ? 0x80 : 2);
            ulong hash = server.Hash();
            server.FillBotInputs(inputs);
            Assert.Equal(hash, server.Hash());
            Assert.Equal(i % 8 == 0 ? 0x80 : 1, inputs[0]);
            Assert.Equal(i % 8 == 0 ? 0x80 : 2, inputs[1]);
            for (int p = 2; p < inputs.Length; p++)
            {
                Assert.Equal(0, inputs[p] & 0x30);
                if (inputs[p] != 0) moved |= 1 << p;
            }
            if (i == 410)
            {
                var before = peer.SaveState();
                peer.Step(new byte[12]);
                peer.LoadState(before);
            }
            server.Step(inputs);
            peer.Step(inputs);
            Assert.Equal(server.Hash(), peer.Hash());
        }
        Assert.Equal(0xFFC, moved);
    }

    [SkippableFact]
    public void ReleasedControllerIsBorrowedAndShootoutsKeepHumanAssignments()
    {
        var rom = Rom();
        var config = new MatchConfig(1, 0, botSpeed: BotSpeed.Prime);
        var net = ClassicNetMatch.Create(rom, config, 77);
        net.Apply(MatchCommands.SetController(0, 0, 0));
        Assert.Equal(0, net.HumanAt(0));
        var pads = Enumerable.Repeat((byte)0xff, 12).ToArray();
        net.FillBotInputs(pads);
        Assert.All(pads, value => Assert.Equal(0, value & 0x30));
        var ram = net.Match.Ram.ToArray();
        ram[0x57] |= 0x20;
        using (BotControls.ForStep(net.Match.Rules, ram, net.Match.Humans))
            Assert.True(net.Match.Humans!.IsBotPad(1));
        Assert.Equal(0, net.HumanAt(0));
        var human = new HumanControl();
        human.SetObject(1, 4);
        using var slots = BotControls.ForStep(net.Match.Rules, ram, human);
        Assert.False(human.IsBotPad(1));
        Assert.Equal(0, human.HumanOf(0));
        Assert.Equal(1, Penalties.KeeperHuman(human, 0));
        Assert.True(human.IsBotPad(2));
    }

    [SkippableTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void PrimeShootsSinglePenaltyAtEitherEnd(int kicker)
    {
        var config = new MatchConfig(0, 0, botSpeed: BotSpeed.Prime, goalReplays: false);
        var net = ClassicNetMatch.Create(Rom(), config, 77);
        var state = net.Match.SaveState();
        state[0x52A] = (byte)kicker;
        state[0x52B] = (byte)(kicker ^ 1);
        state[0x55B] = ClassicKickoffSetup.PenaltyRestart;
        net.Match.LoadState(state);
        net.Match.Facts = [];
        var pads = new byte[12];
        for (int step = 0; step < 100; step++)
        {
            net.FillBotInputs(pads);
            net.Step(pads);
            if (net.Match.Facts.Any(f => f.Action == MatchAction.Shot && f.Player == kicker)) return;
        }
        Assert.Fail($"No penalty shot at end {kicker ^ 1}");
    }

    [SkippableTheory]
    [InlineData(BotSpeed.Normal)]
    [InlineData(BotSpeed.Medium)]
    [InlineData(BotSpeed.Hard)]
    [InlineData(BotSpeed.R5)]
    [InlineData(BotSpeed.Prime)]
    public void AllLevelsStartFreeKicksFromAllThreeLanes(BotSpeed level)
    {
        var rom = Rom();
        var cfg = new MatchConfig(0, 0, botSpeed: level, goalReplays: false);
        for (byte lane = 1; lane <= 3; lane++)
        for (byte side = 0; side < 2; side++)
        {
            var net = ClassicNetMatch.Create(rom, cfg, 77);
            var state = net.Match.SaveState();
            state[0x52A] = side;
            state[0x52B] = (byte)(side ^ 1);
            state[0x55B] = lane;
            net.Match.LoadState(state);
            var pads = new byte[12];
            net.Step(pads);
            for (int step = 0; step < 40 && net.Match.Ram[0x59] == 1; step++)
            {
                net.FillBotInputs(pads);
                net.Step(pads);
            }
            Assert.Equal(2, net.Match.Ram[0x59]);
            Assert.Equal(side, net.Match.Ram[0x4D6]);
            Assert.Equal(0x40, net.Match.Ram[0x492] & 0x40);
        }
    }

    [SkippableFact]
    public void PrimeFreeKickRespectsAManualRunUpAndThePartnersCall()
    {
        var rom = Rom();
        foreach (bool manual in new[] { true, false })
        {
            byte receiver = manual ? (byte)3 : (byte)1;
            var lineup = new TeamLineup(Formation.F212, [0, 1, 2, 3, 4, 5],
                [(byte)(manual ? 1 : 0), receiver, 0, 0, 0, 0], receiver);
            var config = new MatchConfig(manual ? 2 : 1, 0, botSpeed: BotSpeed.Prime, lineup0: lineup);
            var net = ClassicNetMatch.Create(rom, config, 110);
            var state = net.Match.SaveState();
            state[0x52A] = 0;
            state[0x52B] = 1;
            state[0x55B] = 3;
            net.Match.LoadState(state);
            var pads = new byte[12];
            for (int step = 0; step < 100; step++)
            {
                byte run = step < 24 ? (byte)0 : (byte)1;
                byte call = step == 11 ? (byte)0x20 : (byte)0;
                pads[0] = run;
                pads[receiver - 1] = call;
                net.FillBotInputs(pads);
                if (manual) Assert.Equal(run, pads[0]);
                Assert.Equal(call, pads[receiver - 1]);
                net.Step(pads);
                if (net.Match.Passes.Target == 2) break;
            }
            Assert.Equal(2, net.Match.Passes.Target);
        }
    }

    [SkippableFact]
    public void PrimeLeavesSinglePenaltyToFirstRealPlayerAndIgnoresTheirPendingInputs()
    {
        var human = new TeamLineup(Formation.F212, [0, 1, 2, 3, 4, 5], [0, 0, 1, 0, 0, 0], 1);
        var config = new MatchConfig(1, 0, botSpeed: BotSpeed.Prime, lineup0: human);
        var net = ClassicNetMatch.Create(Rom(), config, 77);
        var state = net.Match.SaveState();
        state[0x52A] = 0;
        state[0x52B] = 1;
        state[0x55B] = ClassicKickoffSetup.PenaltyRestart;
        net.Match.LoadState(state);
        net.Step(new byte[12]);
        var match = net.Match;
        Assert.Equal(0x2E8, match.Ram[0x314 + 4] | match.Ram[0x327 + 4] << 8);
        var other = new BotPads(config, match.Teams!, match.Ram);
        var actual = new byte[12];
        var alternate = new byte[12];
        for (int step = 0; step < 50; step++)
        {
            actual[0] = (byte)(1 | (step % 2 == 0 ? 0x40 : 0));
            alternate[0] = 0x88;
            net.FillBotInputs(actual);
            other.Play(match.Rules!, match.Ram, match.Humans!, alternate, false);
            Assert.Equal(1 | (step % 2 == 0 ? 0x40 : 0), actual[0]);
            Assert.Equal(0x88, alternate[0]);
            Assert.Equal(actual.Skip(1), alternate.Skip(1));
            net.Step(actual);
        }
    }

    [SkippableTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void MixedSideKeepsTheCaptainInGoalAndCyclesThroughItsTwoHumanShooters(int host)
    {
        var human = new TeamLineup(Formation.F212, [0, 1, 2, 3, 4, 5], [0, 0, 1, 0, 3, 0], 3);
        var config = new MatchConfig(2, 0, botSpeed: BotSpeed.Prime, lineup0: human, hostTeam: host, goalReplays: false);
        var net = ClassicNetMatch.Create(Rom(), config, 77);
        var state = net.Match.SaveState();
        state[0x57] |= 0x20;
        net.Match.LoadState(state);
        net.Match.Facts = [];
        var pads = new byte[12];
        int humanShots = 0, primeShots = 0, primeSaves = 0, primeGoals = 0;
        var humanKickers = new List<int>();
        for (int step = 0; step < 6000 && !net.Over && humanKickers.Count <= 6; step++)
        {
            var r = net.Match.Ram;
            bool active = r[0x59] == 2;
            bool attacking = (r[0x5CC] & 1) == host;
            // Scripted human inputs. The captain moves away from centre as a
            // keeper. Both shooters run up and kick straight down the middle.
            byte first = active && attacking ? (byte)(1 | (step % 4 == 0 ? 0x40 : 0)) : (byte)0;
            byte third = active && !attacking ? (byte)8 : first;
            pads[0] = first;
            pads[2] = third;
            net.FillBotInputs(pads);
            Assert.Equal(first, pads[0]);
            Assert.Equal(third, pads[2]);
            if (active && !attacking)
                Assert.Equal(3, HumanWindow.Resident(r, net.Match.Humans!, host));
            net.Step(pads);
            foreach (var fact in net.Match.Facts)
            {
                if (fact.Action == MatchAction.ShootoutKick && (fact.Player & 1) == host) humanKickers.Add(fact.Player);
                if (fact.Action == MatchAction.Shot)
                {
                    if ((fact.Player & 1) == host) humanShots++;
                    else primeShots++;
                }
                if (fact.Action == MatchAction.Goal && fact.Detail != host) primeGoals++;
                if (fact.Action == MatchAction.Contact && fact.Player == 10 + (1 - host) && fact.Detail == 0x0F)
                    primeSaves++;
            }
        }
        output.WriteLine($"Human shots {humanShots}, Prime shots {primeShots}, goals {primeGoals}, catches {primeSaves}");
        Assert.Equal(Enumerable.Range(0, 6).Select(i => host + (i % 2 == 0 ? 4 : 8)), humanKickers.Take(6));
        Assert.True(humanShots >= 6 && primeShots >= 6 && primeGoals > 0 && primeSaves > 0);
    }

    [SkippableTheory]
    [InlineData(0, 1, 1, 77)]
    [InlineData(0, 1, 0, 78)]
    [InlineData(1, 8, 1, 99)]
    [InlineData(4, 9, 0, 100)]
    [InlineData(12, 13, 1, 999)]
    [InlineData(2, 2, 0, 182)]
    public void PrimeTakesBothShootoutRolesAndReplayUsesJustPads(int team0, int team1, int host, int seed)
    {
        var rom = Rom();
        var config = new MatchConfig(0, 0, botSpeed: BotSpeed.Prime, goalReplays: false, hostTeam: host,
            team0: team0, team1: team1, allowSameTeam: true);
        var server = ClassicNetMatch.Create(rom, config, (ushort)seed);
        var client = ClassicNetMatch.Create(rom, config, (ushort)seed);
        var state = server.Match.SaveState();
        state[0x57] |= 0x20; // same transition as 07:C91A leaving a level scoreboard
        server.Match.LoadState(state);
        client.Match.LoadState(state);
        server.Match.Facts = [];
        var pads = new byte[12];
        var kicks = new List<int>();
        int shots = 0, guards = 0;
        var goals = new int[2];
        var saves = new int[2];
        var directions = new int[2];
        int firstMoves = 0;
        bool live = false;
        for (int i = 0; i < 12000 && !server.Over; i++)
        {
            server.FillBotInputs(pads);
            bool first = server.Match.Ram[0x59] == 2 && !live;
            live = server.Match.Ram[0x59] == 2;
            int defending = (server.Match.Ram[0x5CC] & 1) ^ 1;
            int before = server.Match.Ram[0x314 + 10 + defending];
            if (live)
            {
                if (pads[10 + (defending ^ config.HostTeam)] != 0) guards |= 1 << defending;
            }
            server.Step(pads);
            client.Step(pads);
            if (first)
            {
                int dx = server.Match.Ram[0x314 + 10 + defending] - before;
                Assert.NotEqual(0, dx); // actual displacement on the first controllable step
                firstMoves++;
                directions[defending] |= dx < 0 ? 1 : 2;
            }
            foreach (var fact in server.Match.Facts)
            {
                if (fact.Action == MatchAction.ShootoutKick) kicks.Add(fact.Player);
                if (fact.Action == MatchAction.Shot) shots |= 1 << (fact.Player & 1);
                if (fact.Action == MatchAction.Goal) goals[fact.Detail]++;
                if (fact.Action == MatchAction.Contact && fact.Player >= 10 && fact.Detail == 0x0F) saves[fact.Player & 1]++;
            }
        }
        output.WriteLine($"Kicks {kicks.Count}, goals {goals[0]}-{goals[1]}, catches {saves[0]}-{saves[1]}");
        Assert.True(server.Over);
        Assert.Equal(Enumerable.Range(0, 12), kicks.Take(12));
        Assert.Equal(3, shots);
        Assert.Equal(3, guards);
        Assert.Equal(kicks.Count, firstMoves);
        Assert.All(directions, mask => Assert.Equal(3, mask));
        // A keeper can now stop an entire series. Count both sides against
        // the final score, including a clean sheet.
        Assert.NotEqual(goals[0], goals[1]);
        for (int s = 0; s < 2; s++)
            Assert.Equal((goals[s] / 10) * 16 + goals[s] % 10, server.Match.Ram[0x52E + s]);
        Assert.All(saves, count => Assert.True(count > 0));
        Assert.Equal(server.Hash(), client.Hash());
    }

    [SkippableFact]
    public void KeeperChangesHisOpeningFromTheScoreButCannotSeeTheShootersButtonsOrAim()
    {
        var config = new MatchConfig(6, 6, mode: MatchMode.PenaltyTournament);
        var rom = Rom();
        var match = MatchStarter.Start(config, rom, 107).Match(rom, MatchRules.ForNetplay(config));
        match.ViewRule = config.ViewRule;
        var pads = new byte[12];
        for (int i = 0; i < 80 && match.Ram[0x59] != 2; i++) match.Step(pads);
        Assert.Equal(2, match.Ram[0x59]);
        var goalie = new HumanControl();
        goalie.SetObject(4, 11);

        int Opening(bool goal, byte hidden)
        {
            var agent = new PrimePenalties(config.ViewRule);
            var ram = match.Ram.ToArray();
            agent.Play(ram, match.Humans!, goalie, pads, true);
            ram[0x59] = 3; // same opening frame next time, previous result differs
            ram[0x52E] = goal ? (byte)1 : (byte)0;
            agent.Play(ram, match.Humans!, goalie, pads, true);
            ram[0x59] = 2;
            pads[0] = hidden;
            ram.AsSpan(0x51B, 4).Fill(hidden); // target of 04:BB1E
            agent.Play(ram, match.Humans!, goalie, pads, true);
            Assert.Equal(hidden, pads[0]);
            return pads[3] & 3;
        }

        Assert.Equal(2, Opening(false, 0x48)); // close down
        Assert.Equal(1, Opening(true, 0x48));  // drop towards the goal line
        Assert.Equal(Opening(true, 0x48), Opening(true, 0x84));
    }
}
