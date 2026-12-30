using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server.Health;
using Kunio.Game.Net.Server.Sessions;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;
using static Kunio.Game.Net.Tests.Simulation.NetplaySimulationTests;

namespace Kunio.Game.Net.Tests.Reconnects;

/// <summary>E5.k, NETPLAY.md §10 (developer 2026-12-09): a dropped human's slot is kept 5 minutes and listed disabled; a reconnect with
/// the token takes it back (the position in the next pause, or as a reserve when the captain put somebody else there); quitting frees
/// the slot at once.</summary>
public sealed class ReconnectTests
{
    private static readonly LinkConditions Link = new(30);
    private readonly ITestOutputHelper _output;

    public ReconnectTests(ITestOutputHelper output) => _output = output;

    private static (Run Run, List<Peer> Players) Setup(int humans)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        // E5.r: a Classic room, the pace these timings (the half break within the 5 kept minutes) were written for; under Wide
        // (the default room) the first half runs past them.
        var run = new Run(new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr), new MatchConfig(humans0: 0, humans1: 0, viewRule: ClassicViewRule.Classic));
        return (run, StartMatch(run, humans, 0, _ => Link));
    }

    private static void PumpTo(Run run, int step)
    {
        while (run.Core.NextStep < step && run.Core.Match != null) run.Pump(50);
    }

    private static PlayerEntry? Listed(Peer viewer, int id)
    {
        foreach (PlayerEntry e in viewer.LastPlayers!.Entries)
            if (e.PlayerId == id) return e;
        return null;
    }

    /// <summary>Every hash the peer confirmed from its State on equals the server's; returns how many.</summary>
    private static int AgreesFromState(Run run, Peer p)
    {
        Dictionary<int, ulong> truth = run.ServerHashes.ToDictionary(x => x.Step, x => x.Hash);
        Assert.True(p.LastStateStep >= 0, $"{p.Name}: no State");
        int compared = 0;
        foreach ((int step, ulong hash) in p.Hashes.Where(h => h.Step >= p.LastStateStep))
        {
            Assert.True(truth[step] == hash, $"{p.Name}: step {step} hash {hash:X16}, server {truth[step]:X16}");
            compared++;
        }

        Assert.Equal(0, p.Desyncs);
        return compared;
    }

    /// <summary>The pause owner presses Start until the match is (not) paused, then lets go.</summary>
    private static void Pause(Run run, Peer owner, bool paused)
    {
        for (int i = 0; i < 100 && run.Core.Match!.Changeable != paused; i++)
        {
            // A replay can last 20 seconds. Start belongs to the scorer during
            // playback, so leave it released and keep the original pause budget.
            if (run.Core.Match is ClassicNetMatch net && net.Match.Replay.Playing)
            {
                owner.Hold = 0;
                long deadline = run.Network.Now + GoalReplay.Capacity * GoalReplay.MaxSlowdown * 1000 / 60 + 1000;
                while (net.Match.Replay.Playing && run.Network.Now < deadline) run.Pump(50);
                Assert.False(net.Match.Replay.Playing, "Replay never returned to the kickoff");
            }
            owner.Hold = (byte)(i % 6 < 2 ? 0x10 : 0);                                     // press, release, press ...
            run.Pump(50);
        }

        owner.Hold = 0;
        Assert.Equal(paused, run.Core.Match!.Changeable);
    }

    [SkippableFact]
    public void AReconnectAfterTenSecondsGetsTheSameNumberAndAgrees()
    {
        (Run run, List<Peer> ps) = Setup(2);
        PumpTo(run, 300);
        Peer h2 = ps[1];
        int oldId = run.Core.Lobby.HolderOf(2);
        byte[] token = h2.Handshake.ReconnectToken;
        h2.Drop();
        run.Pump(10_000);

        Assert.Equal(0, run.Core.Lobby.HolderOf(2));                                         // reserved, empty
        Assert.Equal(HealthState.Disconnected, run.Core.HealthOf(2));
        Assert.Equal((int)HealthState.Disconnected, Listed(ps[0], oldId)!.Value.Health);   // listed, disabled

        Peer back = run.Join("h2", Link, token, 2);
        int newId = run.Core.Lobby.HolderOf(2);
        Assert.Null(back.Rejected);
        Assert.NotEqual(0, newId);
        Assert.NotEqual(oldId, newId);                                                       // the kept id was not handed out
        Assert.Null(Listed(ps[0], oldId));
        Assert.NotNull(Listed(ps[0], newId));
        Assert.NotNull(back.Match);

        int from = run.Core.NextStep;
        PumpTo(run, from + 600);
        run.Pump(1000);
        int compared = AgreesFromState(run, back);
        Assert.True(compared >= 28, $"only {compared} hashes compared");
        Assert.Equal(HealthState.Active, run.Core.HealthOf(2));
        Assert.Equal(0, ps[0].Desyncs);
        _output.WriteLine($"back at step {from}, state before step {back.LastStateStep}; {compared} hashes equal; late inputs " +
            $"{run.Core.LateInputs}; held {back.Match!.HeldSteps}; lead {back.Timing.TargetLead}");
        foreach (string line in run.Log.Where(l => l.Contains("human 2") || l.Contains("reconnect"))) _output.WriteLine("server: " + line);
    }

    [SkippableTheory]
    [InlineData(2, false, 20)]
    [InlineData(2, true, 20)]
    [InlineData(12, false, 20)]
    [InlineData(12, true, 20)]
    [InlineData(2, true, 30)]
    [InlineData(2, true, 60)]
    [InlineData(12, true, 30)]
    [InlineData(12, true, 60)]
    public void FreshInputReachesTheConfirmedMatchAfterAReceiveGap(int humans, bool stressed, int fps)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var link = stressed ? new LinkConditions(50, 10, 0.05) : LinkConditions.Perfect;
        var run = new Run(new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr), new MatchConfig(0, 0, simulationFps: fps));
        var players = StartMatch(run, humans, 0, _ => link);
        var peer = players[humans == 2 ? 1 : 2];
        peer.Hold = 0;
        PumpTo(run, 240);
        var client = peer.Match!;
        int held = client.HeldSteps, rollbacks = client.Session.Rollbacks;
        int confirmed = client.Session.ConfirmedSteps;
        long start = run.Network.Now;
        long firstHold = -1;
        // Keep pings flowing to the server but delay the downlink. The ordered
        // backlog must drain before the returning pad can control a player.
        run.Network.SetLink(peer.Transport, run.ServerEnd, link, new LinkConditions(1800));
        for (int i = 0; i < 180; i++)
        {
            run.Pump(10);
            if (firstHold < 0 && client.HeldSteps > held) firstHold = run.Network.Now - start;
        }
        run.Network.SetLink(peer.Transport, run.ServerEnd, link);
        Assert.True(firstHold > 0);
        run.Pump(3000);
        Assert.Equal(HealthState.Active, run.Core.HealthOf(peer.Number));
        var match = run.Core.Match!;
        if (match.PositionOf(peer.Number) < 0)
        {
            Assert.True(Listed(players[0], peer.Handshake.PlayerId)!.Value.Waiting);
            Pause(run, players[0], true);
            run.Pump(500);
            Assert.True(match.PositionOf(peer.Number) >= 0);
            Pause(run, players[0], false);
        }
        int after = run.Core.NextStep;
        long pressed = run.Network.Now;
        peer.Hold = 0x02;
        for (int i = 0; i < 200 && (run.Core.NextStep == after || run.Core.History[^1].Inputs[peer.Number - 1] != peer.Hold); i++)
            run.Pump(10);
        long elapsed = run.Network.Now - start;
        long inputMs = run.Network.Now - pressed;
        int control = run.Core.History.ToList().FindIndex(after, step => step.Inputs[peer.Number - 1] == peer.Hold);
        Assert.True(control >= after, $"after {after} to {run.Core.NextStep}, client {client.Session.ConfirmedSteps}/{client.Session.Present}, " +
            $"health {run.Core.HealthOf(peer.Number)} held {client.HeldSteps} resync {client.ResyncRequests}");
        run.Pump(2000);
        Assert.True(client.Session.ConfirmedSteps > control);
        Assert.Equal(peer.Handshake.PlayerId, run.Core.Lobby.HolderOf(peer.Number));
        var truth = run.ServerHashes.ToDictionary(h => h.Step, h => h.Hash);
        foreach (var player in players)
        {
            Assert.Null(player.Left);
            Assert.Equal(0, player.Desyncs);
            var hashes = player.Hashes.Where(h => h.Step >= control).ToArray();
            Assert.NotEmpty(hashes);
            Assert.All(hashes, h => Assert.Equal(truth[h.Step], h.Hash));
        }
        _output.WriteLine($"peers={humans} fps={fps} stress={stressed} before={confirmed - 1} firstHoldMs={firstHold} " +
            $"rollbacks={rollbacks}->{client.Session.Rollbacks} resync={client.ResyncRequests} pad={after} control={control} atMs={elapsed} " +
            $"inputMs={inputMs} confirmed={client.Session.ConfirmedSteps - 1}");
    }

    [SkippableFact]
    public void AWrongTokenIsRejected()
    {
        (Run run, List<Peer> ps) = Setup(2);
        PumpTo(run, 100);
        ps[1].Drop();
        run.Pump(1000);
        Peer stranger = run.Join("x", Link, Enumerable.Range(0, 16).Select(i => (byte)(i + 1)).ToArray(), 2);
        Assert.Equal(CloseReason.NotAllowed, stranger.Rejected);
        Assert.Equal(0, run.Core.Lobby.HolderOf(2));                                         // still kept
        Assert.Contains(run.Core.Sessions.All, s => s.Dropped && s.KeptNumber == 2);
    }

    [SkippableFact]
    public void AfterFiveMinutesTheSlotIsFreed()
    {
        (Run run, List<Peer> ps) = Setup(2);
        PumpTo(run, 100);
        int oldId = run.Core.Lobby.HolderOf(2);
        byte[] token = ps[1].Handshake.ReconnectToken;
        ps[1].Drop();
        run.Pump((int)PlayerSessions.KeptMs - 1000);
        Assert.NotNull(Listed(ps[0], oldId));
        run.Pump(2000);
        Assert.Null(Listed(ps[0], oldId));
        Assert.DoesNotContain(run.Core.Sessions.All, s => s.Dropped);
        Assert.Contains(run.Log, l => l.Contains("slot of human 2 freed"));
        // A released number carries bot commands. It cannot pause, switch or acquire a human seat.
        var holds = run.Core.History.Skip(200).Select(s => s.Inputs[1]).ToArray();
        Assert.Contains(holds, pad => (pad & 15) != 0);
        Assert.Contains(holds, pad => (pad & 0xC0) != 0);
        Assert.All(holds, pad => Assert.Equal(0, pad & 0x30));
        Assert.Equal(-1, run.Core.Match!.PositionOf(2));
        Assert.Equal(0, ps[0].Desyncs);
        Assert.Contains(run.Log, l => l.Contains("half break held"));                        // h1's client waited in it (no prediction past it)
        Assert.Null(ps[0].Left);

        Peer late = run.Join("h2", Link, token, 2);
        Assert.Equal(CloseReason.NotAllowed, late.Rejected);
        Assert.Equal(0, run.Core.Lobby.HolderOf(2));
    }

    [SkippableFact]
    public void QuittingFreesTheSlotAtOnce()
    {
        (Run run, List<Peer> ps) = Setup(2);
        PumpTo(run, 100);
        int oldId = run.Core.Lobby.HolderOf(2);
        byte[] token = ps[1].Handshake.ReconnectToken;
        ps[1].Send(new Leave(CloseReason.Quit));
        run.Pump(500);
        ps[1].Gone = true;
        Assert.Null(Listed(ps[0], oldId));
        Assert.Empty(run.Core.Sessions.All.Where(s => s.Dropped));

        Peer late = run.Join("h2", Link, token, 2);
        Assert.Equal(CloseReason.NotAllowed, late.Rejected);
        Assert.Equal(0, run.Core.Lobby.HolderOf(2));
    }

    [SkippableFact]
    public void PauseHoldNeedsAPositionInTheLiveLineup()
    {
        (Run run, List<Peer> ps) = Setup(2);
        PumpTo(run, 200);
        var match = Assert.IsType<ClassicNetMatch>(run.Core.Match);
        Assert.NotNull(match.Match.Humans);
        Pause(run, ps[0], true);
        var hold = new Kunio.Game.Net.Client.PauseHold();
        Assert.Null(hold.Update(0, 1, match.PositionOf(1), true, false, 32));
        Assert.True(hold.Available);
        var release = hold.Update(10000, 1, match.PositionOf(1), true, false, 32);
        Assert.NotNull(release);
        ps[0].Send(new CommandRequest(release));
        run.Pump(500);
        Assert.Equal(-1, match.PositionOf(1));
        Assert.Null(hold.Update(11000, 1, match.PositionOf(1), true, false, 0));
        Assert.Null(hold.Update(21000, 1, match.PositionOf(1), true, false, 32));
        Assert.False(hold.Available);
        Assert.Equal(32, hold.Filter(32));
    }

    [SkippableFact]
    public void PauseHoldByTheLastHumanOnAPadDoesNotStrandTheRoom()
    {
        (Run run, List<Peer> ps) = Setup(5);
        PumpTo(run, 200);
        var match = Assert.IsType<ClassicNetMatch>(run.Core.Match);
        int obj = match.PositionOf(4);
        Pause(run, ps[3], true);
        int owner = PauseFlow.Owner(match.Match.Pause);
        Assert.Equal(4, HumanWindow.Resident(match.Match.Ram, match.Match.Humans!, owner));
        run.Pump(10000);
        ps[3].Send(new CommandRequest(MatchCommands.SetController(obj & 1, obj >> 1, 0)));
        run.Pump(500);
        Assert.Equal(0, match.HumanAt(obj));
        Assert.Equal(0, HumanWindow.Resident(match.Match.Ram, match.Match.Humans!, owner));
        Assert.Equal(-1, PauseFlow.Owner(match.Match.Pause));
        Pause(run, ps[0], false);
        Assert.Equal(0, match.HumanAt(obj));
    }

    [SkippableFact]
    public void PauseHoldTransfersOnlyTheOwnersPositionAndReturnsOnNewInput()
    {
        (Run run, List<Peer> ps) = Setup(12);
        PumpTo(run, 200);
        var match = run.Core.Match!;
        int obj = match.PositionOf(3);
        Assert.InRange(obj, 0, 11);
        Pause(run, ps[0], true);
        var hold = new Kunio.Game.Net.Client.PauseHold();
        long start = run.Network.Now;
        Assert.Null(hold.Update(start, 3, obj, true, false, 32));
        ps[2].Hold = hold.Filter(32);
        ps[1].Send(new CommandRequest(MatchCommands.SetController(obj & 1, obj >> 1, 0)));
        run.Pump(9999);
        Assert.Equal(3, match.HumanAt(obj));
        Assert.Equal(HealthState.Active, run.Core.HealthOf(2));
        Assert.Null(hold.Update(run.Network.Now, 3, obj, match.Changeable, false, 32));
        run.Pump(1);
        var request = hold.Update(run.Network.Now, 3, obj, match.Changeable, false, 32);
        Assert.NotNull(request);
        ps[2].Send(new CommandRequest(request));
        run.Pump(500);
        Assert.Equal(HealthState.Away, run.Core.HealthOf(3));
        Assert.Equal(0, match.HumanAt(obj));
        Assert.Equal(0, PauseFlow.Owner(((ClassicNetMatch)match).Match.Pause));
        Assert.Null(hold.Update(run.Network.Now, 3, -1, true, false, 0));
        ps[2].Hold = hold.Filter(0);
        Pause(run, ps[0], false);
        run.Pump(500);
        Assert.Equal(HealthState.Away, run.Core.HealthOf(3));
        ps[2].Hold = hold.Filter(1);
        run.Pump(500);
        Assert.Equal(HealthState.Active, run.Core.HealthOf(3));
        Assert.Equal(0, match.HumanAt(obj));
        Assert.True(Listed(ps[0], run.Core.Lobby.HolderOf(3))!.Value.Waiting);
        Pause(run, ps[0], true);
        run.Pump(500);
        Assert.Equal(3, match.HumanAt(obj));
        Pause(run, ps[0], false);
        ps[2].Hold = hold.Filter(2);
        run.Pump(500);
        Assert.Equal(3, match.HumanAt(obj));
        Assert.Equal(0, ps[2].Desyncs);
    }

    [SkippableFact]
    public void AReturningPlayerWaitsAndTakesItsPositionInThePause()
    {
        (Run run, List<Peer> ps) = Setup(12);
        PumpTo(run, 200);
        INetMatch match = run.Core.Match!;
        int obj3 = match.PositionOf(3);
        Assert.True(obj3 >= 0);
        byte[] token = ps[2].Handshake.ReconnectToken;
        ps[2].Drop();
        run.Pump(3000);
        Assert.Equal(0, match.HumanAt(obj3));                                                // the AI plays it

        Peer back = run.Join("h3", Link, token, 3);
        int newId = run.Core.Lobby.HolderOf(3);
        run.Pump(2000);
        Assert.Equal(-1, match.PositionOf(3));
        Assert.True(Listed(ps[0], newId)!.Value.Waiting, "ready to join");

        Pause(run, ps[0], true);
        run.Pump(500);
        Assert.Equal(obj3, match.PositionOf(3));
        Assert.False(Listed(ps[0], newId)!.Value.Waiting);
        Pause(run, ps[0], false);

        int from = run.Core.NextStep;
        PumpTo(run, from + 400);
        run.Pump(1000);
        int compared = AgreesFromState(run, back);
        Assert.True(compared >= 20, $"only {compared} hashes compared");
        _output.WriteLine($"state before step {back.LastStateStep}; position {obj3} back in the pause; {compared} hashes equal");
    }

    [SkippableFact]
    public void ReplacedMeanwhileItReturnsAsAReserve()
    {
        (Run run, List<Peer> ps) = Setup(12);
        PumpTo(run, 200);
        INetMatch match = run.Core.Match!;
        int obj3 = match.PositionOf(3), obj5 = match.PositionOf(5);
        byte[] token = ps[2].Handshake.ReconnectToken;
        ps[2].Drop();
        run.Pump(3000);
        Assert.Equal(0, match.HumanAt(obj3));

        // The captain (human 1) puts human 5 on the dropped player's position in a pause: 5's own position goes to the AI.
        Pause(run, ps[0], true);
        ps[0].Send(new CommandRequest(MatchCommands.SetController(obj3 & 1, obj3 >> 1, 5)));
        ps[2 + 2].Send(new CommandRequest(MatchCommands.SetController(obj5 & 1, obj5 >> 1, 5)));   // not the captain: refused
        run.Pump(500);
        Assert.Equal(5, match.HumanAt(obj3));
        Assert.Equal(0, match.HumanAt(obj5));
        Assert.Contains(run.Log, l => l.Contains("refused: only the captain"));
        Pause(run, ps[0], false);

        Peer back = run.Join("h3", Link, token, 3);
        int newId = run.Core.Lobby.HolderOf(3);
        Assert.NotEqual(0, newId);
        run.Pump(2000);
        Pause(run, ps[0], true);
        run.Pump(500);
        Assert.Equal(-1, match.PositionOf(3));                                               // a reserve
        Assert.False(Listed(ps[0], newId)!.Value.Waiting);

        ps[0].Send(new CommandRequest(MatchCommands.SetController(obj5 & 1, obj5 >> 1, 3)));
        run.Pump(500);
        Assert.Equal(obj5, match.PositionOf(3));
        Pause(run, ps[0], false);

        int from = run.Core.NextStep;
        PumpTo(run, from + 400);
        run.Pump(1000);
        Assert.True(AgreesFromState(run, back) >= 20);
    }
}
