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
        // This two-pad match reaches a kickoff owned by the absent second human.
        // Confirm the server actually transmitted a pass and went back to neutral.
        var holds = run.Core.History.Skip(200).Select(s => s.Inputs[1]).ToArray();
        Assert.Contains((byte)0x80, holds);
        Assert.All(holds, pad => Assert.True(pad == 0 || pad == 0x80));
        Assert.DoesNotContain(Enumerable.Range(1, holds.Length - 1), i => holds[i] != 0 && holds[i - 1] != 0);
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
