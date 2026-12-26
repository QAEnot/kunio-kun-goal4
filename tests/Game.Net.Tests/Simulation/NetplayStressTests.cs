using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Client.Rollback;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;
using static Kunio.Game.Net.Tests.Simulation.NetplaySimulationTests;

namespace Kunio.Game.Net.Tests.Simulation;

/// <summary>
/// E25.l, the smoothness stand (developer 2026-12-15: "every player presses unexpected combinations, ping 100-120, different loss"):
/// the E5.i stand (server, clients after a real lobby, in-memory network) with wild pads, every client ticked once per 60 Hz host
/// frame as the Godot client is, and per client the numbers that a player sees as jerks: holds, rollback depth, shown steps that the
/// confirmation corrected (and how far an object jumped), late inputs, and the display queue of <c>NetMatchRunner</c> modelled.
/// Correctness stays asserted (no desync, every hash compared); the smoothness numbers are printed for the optimisation leaves.
/// </summary>
public sealed class NetplayStressTests
{
    private const int Steps = 2000;
    private readonly ITestOutputHelper _output;

    public NetplayStressTests(ITestOutputHelper output) => _output = output;

    // E42.h. The byte API describes a constant pad until the next host callback. A buffered
    // one-shot cannot be expressed by this API alone when several new steps are due at once.
    [Theory]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    public void OneHostByteCoversEveryStepInACatchUpBurst(int fps)
    {
        var game = new Server.ServerCoreTests.FakeMatch { Frames = MatchRate.FramesPerStep(fps) };
        var start = new Start(new MatchConfig(1, 1, simulationFps: fps), new Series(1), 1, game.Hash(), 0);
        var client = new MatchClient(game, start, 1, new Game.Net.Client.Timing.ClientTiming(), 0, _ => { });
        client.Tick(0, 0x01);
        client.Tick(1, 0x02); // no new step
        client.Tick(3000 / fps, 0x80);
        Assert.Equal(new byte[] { 1, 0x80, 0x80, 0x80 }, game.Inputs.Select(p => p[0]));
        int window = client.Session.Window;
        client.Tick(window * 1000 / fps + 1, 0x02);
        Assert.Equal(1, client.HeldSteps);
        Assert.Equal(window, game.Inputs.Count);
    }

    /// <summary>Wild pads: any combination (no Start, Select), often A+B, held 1..6 steps.</summary>
    private sealed class WildPads
    {
        private readonly Random _random;
        private byte _pad;
        private int _until = -1;

        public WildPads(int seed) => _random = new Random(seed);

        public byte At(int step)
        {
            if (step < _until) return _pad;
            _pad = (byte)(_random.Next(256) & ~0x30);
            if (_random.Next(4) == 0) _pad |= 0xC0;
            _until = step + 1 + _random.Next(6);
            return _pad;
        }
    }

    /// <summary>The client's match with a record of every simulated step: the state after its newest run (objects' positions and
    /// hash) and the depth of each rollback.</summary>
    private sealed class Recorder : INetMatch
    {
        public const int Objects = 13;
        private readonly ClassicNetMatch _inner;
        private readonly (byte[] State, int Step)[] _saved = new (byte[], int)[256];
        private int _savedNext;
        private int _next;

        public Recorder(ClassicNetMatch inner) => _inner = inner;

        public readonly Dictionary<int, (ulong Hash, int[] Pos)> Latest = new();
        public readonly List<int> Depths = new();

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

        public byte[] SaveState()
        {
            byte[] state = _inner.SaveState();
            _saved[_savedNext] = (state, _next);
            _savedNext = (_savedNext + 1) % _saved.Length;
            return state;
        }

        public void LoadState(ReadOnlySpan<byte> state)
        {
            ref byte at = ref MemoryMarshal.GetReference(state);
            foreach ((byte[] saved, int step) in _saved)
                if (saved != null && saved.Length == state.Length && Unsafe.AreSame(ref at, ref MemoryMarshal.GetArrayDataReference(saved)))
                {
                    Depths.Add(_next - step);
                    _next = step;
                    break;
                }

            _inner.LoadState(state);
        }

        public void Step(ReadOnlySpan<byte> inputs)
        {
            _inner.Step(inputs);
            ReadOnlySpan<byte> ram = _inner.Match.Ram;
            var pos = new int[Objects * 2];
            for (int o = 0; o < Objects; o++)
            {
                pos[o * 2] = ram[0x314 + o] | ram[0x327 + o] << 8;
                pos[o * 2 + 1] = ram[0x34D + o] | ram[0x360 + o] << 8;
            }

            Latest[_next] = (_inner.Hash(), pos);
            Latest.Remove(_next - 300);
            _next++;
        }
    }

    /// <summary>One client's host frames (60 Hz: 16, 17, 17 ms) and NetMatchRunner's display queue: the new steps (at most 4, the
    /// newest) queue their console frames. Use the same burst budget as the network picture.</summary>
    private sealed class Host
    {
        private const int MaxStepsPerFrame = 4;
        private static readonly int[] FrameMs = { 16, 17, 17 };
        public readonly Peer Peer;
        public readonly Recorder Recorder;
        public long NextFrame;
        private int _frame;
        private long _last;
        private long _elapsedUs;
        private long _consoleFrames;
        private int _drawn;
        private int _queued;
        private int _lastPresent;
        private long _lastAdvance;
        private bool _hooked;
        private bool _counted;                                                              // the first step after Start is not a gap
        private readonly Dictionary<int, (ulong Hash, int[] Pos)> _shown = new();

        public int Repeats, Dropped, Skipped, Mispredicted, ShownSteps, Jumps8, MaxJump, MaxGapMs, Gaps100;
        public long JumpSum;

        public Host(Peer peer, Recorder recorder, long now, int phase)
        {
            Peer = peer;
            Recorder = recorder;
            NextFrame = now + phase;
            _last = now;
            _lastAdvance = now;
        }

        public void Frame(long now, Action<Peer> begin)
        {
            Peer.Transport.Poll();
            if (Peer.Match == null && Peer.Start != null) begin(Peer);
            Peer.Tick();
            MatchClient? m = Peer.Match;
            if (m != null && !_hooked)
            {
                _hooked = true;
                _drawn = m.Session.Present;
                _lastPresent = m.Session.Present;
                m.Session.StepConfirmed += OnConfirmed;
            }

            if (m != null) Draw(m.Session, now);
            long us = (now - _last) * 1000;
            _last = now;
            _elapsedUs += us;
            long target = _elapsedUs * 600_988 / 10_000_000_000;                                   // NES frames (60.0988 Hz) due
            int frames = (int)(target - _consoleFrames);
            _consoleFrames = target;
            int drops = Kunio.Client.Video.NetFrameQueue.Drops(_queued, frames);
            Dropped += drops;
            _queued -= drops;
            for (int i = 0; i < frames; i++)
            {
                if (_queued == 0)
                {
                    if (ShownSteps > 0) Repeats += frames - i;                                  // not before the first drawn step
                    break;
                }

                _queued--;
            }

            NextFrame += FrameMs[_frame++ % 3];
        }

        private void Draw(RollbackSession s, long now)
        {
            if (s.Present != _lastPresent)
            {
                int gap = (int)(now - _lastAdvance);
                if (gap > MaxGapMs && _counted) MaxGapMs = gap;
                if (gap > 100 && _counted) Gaps100++;
                _counted = true;
                _lastAdvance = now;
                _lastPresent = s.Present;
            }

            int due = s.Present - _drawn;
            if (due <= 0) return;
            int n = Math.Min(due, MaxStepsPerFrame);
            Skipped += due - n;
            for (int step = s.Present - n; step < s.Present; step++)
            {
                if (Recorder.Latest.TryGetValue(step, out var run)) _shown[step] = run;
                _queued += 3;
                ShownSteps++;
            }

            _drawn = s.Present;
        }

        private void OnConfirmed(int step, ulong hash)
        {
            if (!_shown.Remove(step, out var shown)) return;
            if (shown.Hash == hash || !Recorder.Latest.TryGetValue(step, out var final)) return;
            int jump = 0;
            for (int i = 0; i < shown.Pos.Length; i++) jump = Math.Max(jump, Math.Abs(shown.Pos[i] - final.Pos[i]));
            if (jump == 0) return;                                                              // corrected, but nothing moved
            Mispredicted++;
            JumpSum += jump;
            if (jump > MaxJump) MaxJump = jump;
            if (jump > 8) Jumps8++;
        }
    }

    private void Stress(string title, int humans, Func<int, LinkConditions> link)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var run = new Run(new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr));
        var recorders = new Dictionary<Peer, Recorder>();
        run.Wrap = (p, m) => recorders[p] = new Recorder((ClassicNetMatch)m);
        List<Peer> players = StartMatch(run, humans, 0, link);
        for (int i = 0; i < players.Count; i++)
        {
            var pads = new WildPads(i * 31 + 5);
            players[i].PadSource = pads.At;
        }

        run.Pump(1);
        var hosts = players.Select((p, i) => new Host(p, recorders[p], run.Network.Now, i * 5 % 16)).ToList();
        while (run.Core.NextStep < Steps && run.Core.Match != null)
        {
            run.Network.Advance(1);
            run.Core.Tick();
            long now = run.Network.Now;
            foreach (Host h in hosts)
                if (now >= h.NextFrame) h.Frame(now, run.Begin);
        }

        for (int i = 0; i < 1000; i++)
        {
            run.Network.Advance(1);
            run.Core.Tick();
            foreach (Host h in hosts)
                if (run.Network.Now >= h.NextFrame) h.Frame(run.Network.Now, run.Begin);
        }

        Assert.True(run.Core.NextStep >= Steps, $"the match stopped at {run.Core.NextStep}");
        Dictionary<int, ulong> truth = run.ServerHashes.ToDictionary(x => x.Step, x => x.Hash);
        _output.WriteLine($"{title}: server {run.Core.NextStep} steps, late inputs {run.Core.LateInputs}");
        _output.WriteLine("  peer  RTT jit d lead | held maxgap >100 rebase | rb  depth max | shown moved%  jump>8 maxjump avgjump | " +
            "repeat drop skip");
        long mis = 0, shownAll = 0;
        foreach (Host h in hosts)
        {
            Peer p = h.Peer;
            MatchClient m = p.Match!;
            int compared = 0;
            foreach ((int step, ulong hash) in p.Hashes)
            {
                Assert.True(truth.TryGetValue(step, out ulong server), $"{p.Name}: no server hash for step {step}");
                Assert.True(server == hash, $"{p.Name}: step {step} hash {hash:X16}, server {server:X16}");
                compared++;
            }

            Assert.Equal(0, p.Desyncs);
            Assert.True(compared >= truth.Count - 3, $"{p.Name}: only {compared} of {truth.Count} hashes compared");
            List<int> d = h.Recorder.Depths;
            mis += h.Mispredicted;
            shownAll += h.ShownSteps;
            _output.WriteLine($"  {p.Name,-4} {p.Timing.Rtt,4} {p.Timing.Jitter,3} {m.Session.Delay} {p.Timing.TargetLead,4} | " +
                $"{m.HeldSteps,4} {h.MaxGapMs,6} {h.Gaps100,4} {m.Clock.Rebases,6} | {d.Count,4} {(d.Count == 0 ? 0 : d.Average()),5:0.0} {(d.Count == 0 ? 0 : d.Max()),3} | " +
                $"{h.ShownSteps,5} {100.0 * h.Mispredicted / Math.Max(1, h.ShownSteps),8:0.0} {h.Jumps8,6} {h.MaxJump,7} " +
                $"{(h.Mispredicted == 0 ? 0 : (double)h.JumpSum / h.Mispredicted),7:0.0} | {h.Repeats,6} {h.Dropped,4} {h.Skipped,4}");
        }

        _output.WriteLine($"  all: shown steps corrected later {100.0 * mis / Math.Max(1, shownAll):0.0} %");
    }

    /// <summary>The developer's case: two humans at RTT 36-40 ms.</summary>
    [SkippableFact]
    public void TwoHumansAtPing36To40() => Stress("2 humans, RTT 36-40", 2, i => new LinkConditions(18, 2, 0.01));

    /// <summary>Twelve humans at RTT 36-40 ms, loss 0-2 %.</summary>
    [SkippableFact]
    public void TwelveHumansAtPing36To40() => Stress("12 humans, RTT 36-40", 12, i => new LinkConditions(18, 2, i % 3 * 0.01));

    /// <summary>The developer's test: twelve humans at RTT 100-120 ms, loss 0-10 %.</summary>
    [SkippableFact]
    public void TwelveHumansAtPing100To120WithLoss() =>
        Stress("12 humans, RTT 100-120, loss 0-10 %", 12, i => new LinkConditions(50 + i % 3 * 2, 6, i * 0.01 - (i > 10 ? 0.01 : 0)));
}
