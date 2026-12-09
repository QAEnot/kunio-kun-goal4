using Kunio.Game.Core;
using Kunio.Game.Net.Client.Rollback;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Resync;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Tests.Simulation;
using Kunio.Game.Net.Transport;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;
using static Kunio.Game.Net.Tests.Simulation.NetplaySimulationTests;

namespace Kunio.Game.Net.Tests.Resync;

/// <summary>E5.j, NETPLAY.md §9: a client whose confirmed hash differs from the server's asks for the server's state, loads it and goes
/// on; more than 3 resyncs in 60 s disconnect it.</summary>
public sealed class ResyncTests
{
    private readonly ITestOutputHelper _output;

    public ResyncTests(ITestOutputHelper output) => _output = output;

    /// <summary>
    /// A real match whose state is corrupted after given steps: the low bit of the left score (<c>$052E</c>, BCD, MATCH_EVENTS.md) is
    /// flipped every time one of those steps is simulated (also when a rollback runs it again), so the divergence stays until a resync
    /// replaces the state. The step of every snapshot is remembered, so a rollback knows where it is; a State load takes the step of the
    /// State message.
    /// </summary>
    private sealed class CorruptingMatch : INetMatch
    {
        public const int ScoreLeft = 0x052E;
        private readonly INetMatch _inner;
        private readonly HashSet<int> _at;
        private readonly Func<int> _stateStep;
        private readonly List<(byte[] Snapshot, int Step)> _saved = new();
        private int _step;

        public CorruptingMatch(INetMatch inner, Func<int> stateStep, params int[] at)
        {
            _inner = inner;
            _stateStep = stateStep;
            _at = new HashSet<int>(at);
        }

        public readonly HashSet<int> Corrupted = new();
        public int Frames => _inner.Frames;
        public bool Over => _inner.Over;
        public int Winner => _inner.Winner;
        public bool HeldBreak => _inner.HeldBreak;
        public bool Changeable => _inner.Changeable;
        public string Check(Command command) => _inner.Check(command);
        public void Apply(Command command) => _inner.Apply(command);
        public ulong Hash() => _inner.Hash();
        public int PositionOf(int human) => _inner.PositionOf(human);
        public int HumanAt(int obj) => _inner.HumanAt(obj);

        public void Step(ReadOnlySpan<byte> inputs)
        {
            _inner.Step(inputs);
            if (_at.Contains(_step))
            {
                byte[] state = _inner.SaveState();
                state[ScoreLeft] ^= 1;
                _inner.LoadState(state);
                Corrupted.Add(_step);
            }

            _step++;
        }

        public byte[] SaveState()
        {
            byte[] state = _inner.SaveState();
            _saved.Add((state, _step));
            if (_saved.Count > 256) _saved.RemoveAt(0);
            return state;
        }

        public void LoadState(ReadOnlySpan<byte> state)
        {
            int step = _stateStep();
            foreach ((byte[] snapshot, int at) in _saved)
                if (state == snapshot) step = at;                                            // the same array: a rollback
            _inner.LoadState(state);
            _step = step;
        }
    }

    /// <summary>Plays a 2-human match at 30 ms where human 2's state is corrupted after <paramref name="corrupt"/>.</summary>
    private (Run Run, Peer Victim, Peer Other, CorruptingMatch Match) Corrupt(int steps, params int[] corrupt)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var run = new Run(new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr));
        CorruptingMatch? corrupting = null;
        run.Wrap = (p, m) => p.Number == 2 ? corrupting = new CorruptingMatch(m, () => p.LastStateStep, corrupt) : m;
        List<Peer> players = StartMatch(run, 2, 0, _ => new LinkConditions(30));
        while (run.Core.NextStep < steps && run.Core.Match != null) run.Pump(50);
        run.Pump(1000);
        foreach (string line in run.Log.Where(l => l.Contains("resync"))) _output.WriteLine("server: " + line);
        foreach (string line in players[1].Log) _output.WriteLine("h2: " + line);
        return (run, players[1], players[0], corrupting!);
    }

    private static Dictionary<int, ulong> Truth(Run run) => run.ServerHashes.ToDictionary(x => x.Step, x => x.Hash);

    [SkippableFact]
    public void ACorruptedClientIsResyncedWithinTwentyStepsAndAgreesAfterwards()
    {
        const int at = 399;                                                                  // a hashed step: (k + 1) % 20 == 0
        (Run run, Peer victim, Peer other, CorruptingMatch match) = Corrupt(1000, at);

        Assert.Equal(new[] { at }, match.Corrupted);
        Assert.Equal(1, victim.Desyncs);
        Assert.Equal(1, victim.Match!.ResyncRequests);
        Assert.Equal(1, victim.Match.Session.Resyncs);
        Assert.Equal(1, run.Core.Resyncs);
        Assert.Null(victim.Left);
        Assert.True(victim.LastStateStep > at && victim.LastStateStep - at <= 20,
            $"the state before step {victim.LastStateStep} loaded, {victim.LastStateStep - at} steps after the corruption");

        // The newest hash of every step (a resync announces the re-simulated steps again) equals the server's after the resync.
        Dictionary<int, ulong> truth = Truth(run), ours = new();
        foreach ((int step, ulong hash) in victim.Hashes) ours[step] = hash;
        Assert.NotEqual(truth[at], ours[at]);
        int after = 0;
        foreach ((int step, ulong hash) in ours.Where(x => x.Key != at))
        {
            Assert.True(truth[step] == hash, $"step {step}: {hash:X16}, server {truth[step]:X16}");
            if (step > at) after++;
        }

        Assert.True(after >= (1000 - at) / 20 - 2, $"only {after} hashes compared after the resync");
        Assert.Equal(0, other.Desyncs);
        _output.WriteLine($"state before step {victim.LastStateStep} loaded ({victim.LastStateStep - at} steps after the corruption); " +
            $"{after} hashes equal afterwards; client re-simulated {victim.Match.Session.ResimulatedSteps} steps");
    }

    [SkippableFact]
    public void TheFourthResyncInAMinuteDisconnects()
    {
        (Run run, Peer victim, Peer other, CorruptingMatch match) = Corrupt(600, 199, 259, 319, 379);

        Assert.Equal(4, victim.Match!.ResyncRequests);
        Assert.Equal(3, victim.Match.Session.Resyncs);
        Assert.Equal(3, run.Core.Resyncs);
        Assert.Equal(CloseReason.Desync, victim.Left);
        Assert.Contains(run.Log, l => l.Contains("more than 3 in 60 s, disconnected"));
        Assert.True(run.Core.NextStep >= 600, "the match goes on without the client");
        Assert.Equal(0, other.Desyncs);
        Assert.Null(other.Left);
        Dictionary<int, ulong> truth = Truth(run);
        foreach ((int step, ulong hash) in other.Hashes) Assert.Equal(truth[step], hash);
    }

    /// <summary>Developer 2026-12-09: a request because confirmations were lost is answered and not counted.</summary>
    [SkippableFact]
    public void StuckRequestsAreNotCounted()
    {
        (Run run, Peer victim, _, _) = Corrupt(200);
        for (int i = 0; i < 6; i++)
        {
            victim.Send(new ResyncRequest(run.Core.NextStep, ResyncReason.Stuck));
            run.Pump(300);
        }

        Assert.Equal(6, run.Core.Resyncs);
        Assert.Null(victim.Left);
        Assert.Contains(run.Log, l => l.Contains("stuck at step"));
    }

    [Fact]
    public void TheLimiterGrantsThreeInAnySixtySeconds()
    {
        var limiter = new ResyncLimiter();
        Assert.True(limiter.TryGrant(0));
        Assert.True(limiter.TryGrant(10_000));
        Assert.True(limiter.TryGrant(59_000));
        Assert.False(limiter.TryGrant(59_999));
        Assert.True(limiter.TryGrant(60_000));                                               // the first one left the window
        Assert.False(limiter.TryGrant(69_999));
        Assert.True(limiter.TryGrant(70_000));
    }

    /// <summary>A ROM-free match: the state is a running hash of the inputs, and the step count.</summary>
    private sealed class CountingMatch : INetMatch
    {
        public ulong State = 0xCBF29CE484222325UL;
        public int Steps;
        public int Frames => 3;
        public bool Over => false;
        public int Winner => -1;
        public bool HeldBreak => false;
        public bool Changeable => true;
        public string Check(Command command) => "";
        public void Apply(Command command) { }

        public void Step(ReadOnlySpan<byte> inputs)
        {
            foreach (byte b in inputs) State = (State ^ b) * 0x100000001B3UL;
            Steps++;
        }

        public ulong Hash() => State;
        public byte[] SaveState() => BitConverter.GetBytes(State).Concat(BitConverter.GetBytes(Steps)).ToArray();

        public void LoadState(ReadOnlySpan<byte> state)
        {
            State = BitConverter.ToUInt64(state[..8]);
            Steps = BitConverter.ToInt32(state[8..]);
        }
    }

    private static ConfirmedStep Step(int k) => new(Enumerable.Range(0, 12).Select(h => (byte)(k * 3 + h)).ToArray());

    /// <summary>The truth's snapshot before step <paramref name="k"/> and its hash after every step.</summary>
    private static (byte[] Before, List<ulong> Hashes) Truth(int k, int steps)
    {
        var m = new CountingMatch();
        var hashes = new List<ulong>();
        byte[] before = m.SaveState();
        for (int s = 0; s < steps; s++)
        {
            if (s == k) before = m.SaveState();
            m.Step(Step(s).Inputs);
            hashes.Add(m.Hash());
        }

        return (before, hashes);
    }

    [Theory]
    [InlineData(10)]                                                                       // behind the edge: kept steps replayed
    [InlineData(18)]                                                                       // between the edge and the present
    [InlineData(40)]                                                                       // ahead of the present: a jump
    public void AResyncLoadsTheStateAndReplaysToThePresent(int k)
    {
        var session = new RollbackSession(new CountingMatch { State = 1 }, 0, 0, 16);               // a wrong start: every hash differs
        var announced = new Dictionary<int, ulong>();
        session.StepConfirmed += (s, h) => announced[s] = h;
        for (int s = 0; s < 15; s++) session.OnConfirmed(s, Step(s));
        for (int s = 0; s < 20; s++) Assert.True(session.TryAdvance());
        Assert.Equal(15, session.ConfirmedSteps);

        (byte[] before, List<ulong> truth) = Truth(k, 60);
        Assert.True(session.Resync(k, before));
        Assert.Equal(1, session.Resyncs);
        Assert.Equal(Math.Max(k, 15), session.ConfirmedSteps);
        Assert.Equal(Math.Max(k, 20), session.Present);
        for (int s = Math.Max(k, 15); s < 60; s++) session.OnConfirmed(s, Step(s));
        while (session.Present < 60) Assert.True(session.TryAdvance());
        Assert.Equal(60, session.ConfirmedSteps);
        for (int s = k; s < 60; s++) Assert.Equal(truth[s], announced[s]);
        Assert.Equal(truth[59], session.Match.Hash());
    }

    [Fact]
    public void AStepBehindTheKeptHistoryIsRefused()
    {
        var session = new RollbackSession(new CountingMatch(), 0);
        for (int s = 0; s < 100; s++)
        {
            session.OnConfirmed(s, Step(s));
            Assert.True(session.TryAdvance());
        }

        Assert.False(session.Resync(10, new CountingMatch().SaveState()));
        Assert.Equal(100, session.ConfirmedSteps);
        Assert.True(session.Resync(60, Truth(60, 61).Before));
    }

    [Fact]
    public void ALostConfirmedStepLeavesTheSessionStuckUntilAResync()
    {
        var session = new RollbackSession(new CountingMatch(), 0, 0, 16);
        for (int s = 0; s < 40; s++)
        {
            if (s != 5) session.OnConfirmed(s, Step(s));                                     // step 5 never arrives
            if (session.Present < 16 + 5) session.TryAdvance();
            if (s < 5 + RollbackSession.GapSteps) Assert.False(session.Stuck);
        }

        Assert.Equal(5, session.ConfirmedSteps);
        Assert.True(session.Stuck);
        Assert.True(session.Resync(6, Truth(6, 7).Before));                                 // the server's state is past the lost step
        Assert.False(session.Stuck);
        Assert.Equal(21, session.ConfirmedSteps);                                            // up to the present, from the kept confirmations
    }
}
