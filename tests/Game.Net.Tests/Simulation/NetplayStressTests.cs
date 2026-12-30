using Kunio.Game.Presentation.Modern;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Client.Rollback;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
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

        public readonly Dictionary<int, (ulong Hash, byte[] Ram)> Latest = new();
        public readonly List<int> Depths = new();

        public int Frames => _inner.Frames;
        public bool Over => _inner.Over;
        public int Winner => _inner.Winner;
        public bool HeldBreak => _inner.HeldBreak;
        public bool Changeable => _inner.Changeable;
        public string Check(Command command) => _inner.Check(command);
        public void Apply(Command command) => _inner.Apply(command);
        public ulong Hash() => _inner.Hash();
        public int LocalObject(byte[] ram, int human) => FieldCorrection.LocalObject(ram, _inner.Match.Humans, _inner.PadHumans, human);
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
            Latest[_next] = (_inner.Hash(), ram.ToArray());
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
        private readonly Dictionary<int, (ulong Hash, byte[] Ram)> _shown = new();

        public int Repeats, Dropped, Skipped, Mispredicted, ShownSteps, Jumps8, MaxJump, MaxGapMs, Gaps100;
        public long JumpSum;
        public int Drawn8, MovingPans, EligibleCorrections;
        private readonly FieldCorrection _correction = new();
        private readonly byte[] _image = new byte[ClassicMatch.StateSize], _prior = new byte[ClassicMatch.StateSize];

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
                int frames = Recorder.Frames;
                if (Recorder.Latest.TryGetValue(step, out var run))
                {
                    _shown[step] = run;
                    var current = new ClassicMatchState(run.Ram);
                    frames = Math.Max(1, (int)current.FramesPerStep);
                    if (current.OnField && Recorder.Latest.TryGetValue(step - 1, out var prior)
                        && MovingWithCamera(new ClassicMatchState(prior.Ram), current)) MovingPans++;
                }
                _queued += frames;
                ShownSteps++;
            }

            _drawn = s.Present;
        }

        // Use the latest consecutive predictions, so a change to an older
        // prediction by itself does not count as ordinary player movement.
        private static bool MovingWithCamera(ClassicMatchState before, ClassicMatchState after)
        {
            int pan = after.CameraX - before.CameraX;
            if (!before.OnField || pan == 0 || Math.Abs(pan) > 16) return false;
            for (int i = 0; i < ClassicFieldState.PlayerCount; i++)
            {
                var a = before.Fields.Player(i);
                var b = after.Fields.Player(i);
                int dx = b.X - a.X;
                if (a.Active && b.Active && dx * pan > 0 && Math.Abs(dx) <= 32) return true;
            }
            return false;
        }

        private static int Distance(ClassicFieldObject a, ClassicFieldObject b) =>
            Math.Max(Math.Abs((int)(short)(a.X - b.X)), Math.Abs((int)(short)(a.Y - b.Y)));

        private static int Jump(byte[] a, byte[] b)
        {
            var before = new ClassicFieldState(a);
            var after = new ClassicFieldState(b);
            int jump = 0;
            for (int i = 0; i < Recorder.Objects; i++)
            {
                var p = before.Object(i);
                var q = after.Object(i);
                jump = Math.Max(jump, Math.Max(Math.Abs(p.X - q.X), Math.Abs(p.Y - q.Y)));
            }
            return jump;
        }

        // A whole-frame peak can belong to the local player, a cut, a restart
        // or a correction above the 24 px limit. Check every eligible object too.
        private static int RemoteCorrections(byte[] shown, byte[] final, int local)
        {
            var a = new ClassicFieldState(shown);
            var b = new ClassicFieldState(final);
            if (!a.OnField || !b.OnField || a.PauseFlag || b.PauseFlag || a.Shootout || b.Shootout) return 0;
            int mask = 0;
            for (int i = 0; i < Recorder.Objects; i++)
            {
                if (i == local || i == ClassicFieldState.BallIndex && (a.Carrier >= 0 || b.Carrier >= 0)) continue;
                var p = a.Object(i);
                var q = b.Object(i);
                if (p.Active && q.Active && Distance(p, q) is > 8 and <= 24) mask |= 1 << i;
            }
            return mask;
        }

        // Isolate each measured correction. Hold normal movement fixed and
        // include all four frames so a deferred snap cannot pass this metric.
        private int DrawnJump(int step, byte[] shown, byte[] final)
        {
            int local = Recorder.LocalObject(final, Peer.Match!.Session.Human);
            int mask = RemoteCorrections(shown, final, local);
            _correction.Reset();
            _correction.Remember(step, shown);
            _correction.Begin(step + 1, final, local);
            shown.CopyTo(_prior, 0);
            int peak = 0;
            for (int frame = 0; frame < 4; frame++)
            {
                final.CopyTo(_image, 0);
                _correction.Apply(_image);
                if (local >= 0)
                {
                    var expected = new ClassicFieldState(final).Player(local);
                    var actual = new ClassicFieldState(_image).Player(local);
                    Assert.Equal((expected.X, expected.Y), (actual.X, actual.Y));
                }
                for (int i = 0; i < Recorder.Objects; i++)
                {
                    if ((mask & (1 << i)) == 0) continue;
                    if (frame == 0) EligibleCorrections++;
                    var a = new ClassicFieldState(_prior).Object(i);
                    var b = new ClassicFieldState(_image).Object(i);
                    Assert.InRange(Distance(a, b), 0, 6); // at most 24 pixels in four frames
                }
                peak = Math.Max(peak, Jump(_prior, _image));
                _image.CopyTo(_prior, 0);
            }
            Assert.True(_image.AsSpan().SequenceEqual(final));
            return peak;
        }

        private void OnConfirmed(int step, ulong hash)
        {
            if (!_shown.Remove(step, out var shown)) return;
            if (shown.Hash == hash || !Recorder.Latest.TryGetValue(step, out var final)) return;
            int jump = Jump(shown.Ram, final.Ram);
            if (DrawnJump(step, shown.Ram, final.Ram) > 8) Drawn8++;
            if (jump == 0) return;                                                              // corrected, but nothing moved
            Mispredicted++;
            JumpSum += jump;
            if (jump > MaxJump) MaxJump = jump;
            if (jump > 8) Jumps8++;
        }
    }

    private void Stress(string title, int humans, Func<int, LinkConditions> link, int fps = 20, int steps = Steps)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var run = new Run(new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr),
            new MatchConfig(0, 0, simulationFps: fps));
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
        long deadline = run.Network.Now + steps * 100L + 5000;
        while (run.Core.NextStep < steps && run.Core.Match != null && run.Network.Now < deadline)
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

        Assert.True(run.Core.NextStep >= steps, $"the match stopped at {run.Core.NextStep}");
        Dictionary<int, ulong> truth = run.ServerHashes.ToDictionary(x => x.Step, x => x.Hash);
        Assert.True(truth.Count >= steps / ServerCore.HashInterval);
        _output.WriteLine($"{title} at {fps} Hz: server {run.Core.NextStep} steps, late inputs {run.Core.LateInputs}, " +
            $"server hashes {truth.Count}, predicted steps with player and camera moving together {hosts.Sum(h => h.MovingPans)}");
        _output.WriteLine("  peer  RTT jit d lead | held maxgap >100 rebase | rb  depth max | shown moved%  jump>8 maxjump avgjump | " +
            "repeat drop skip");
        long mis = 0, shownAll = 0;
        foreach (Host h in hosts)
        {
            Peer p = h.Peer;
            MatchClient m = p.Match!;
            Assert.Equal(fps, p.Start!.Config.SimulationFps);
            Assert.True(h.MovingPans > 0, $"{p.Name}: no player moved with the camera");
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

        int raw = hosts.Sum(h => h.Jumps8), drawn = hosts.Sum(h => h.Drawn8);
        _output.WriteLine($"  correction >8 raw={raw} drawn={drawn} per-client={hosts.Min(h => h.Drawn8)}..{hosts.Max(h => h.Drawn8)}");
        int eligible = hosts.Sum(h => h.EligibleCorrections);
        _output.WriteLine($"  eligible remote corrections checked={eligible}");
        Assert.True(eligible > 0);
        Assert.True(drawn < raw, $"Expected fewer large corrections, raw={raw} drawn={drawn}");
        // Keep the original aggregate target on the full 2,000-step workload.
        // Short runs can spend much of their time in set pieces and kickoff.
        if (steps == Steps && humans == 12 && hosts.Any(h => h.Peer.Timing.Rtt >= 100))
            Assert.True(drawn * 2 < raw, $"Expected fewer large corrections, raw={raw} drawn={drawn}");
        _output.WriteLine($"  all: shown steps corrected later {100.0 * mis / Math.Max(1, shownAll):0.0} %");
    }

    // Same lobby, pad seeds and host phases for each pair. The short runs
    // cover twelve hash intervals before draining the last confirmations.
    [SkippableTheory]
    [InlineData(2, 20)]
    [InlineData(2, 30)]
    [InlineData(2, 60)]
    [InlineData(12, 20)]
    [InlineData(12, 30)]
    [InlineData(12, 60)]
    public void MovingFieldAtBothLinkQualities(int humans, int fps)
    {
        const int steps = 12 * ServerCore.HashInterval;
        Stress($"{humans} humans, RTT 36-40", humans, _ => new LinkConditions(18, 2), fps, steps);
        Stress($"{humans} humans, RTT 100-120, loss 0-10 %", humans,
            i => new LinkConditions(50, 10, 0.10 * i / (humans - 1)), fps, steps);
    }

    /// <summary>The developer's case: two humans at RTT 36-40 ms.</summary>
    [SkippableFact]
    public void TwoHumansAtPing36To40() => Stress("2 humans, RTT 36-40", 2, i => new LinkConditions(18, 2, 0.01));

    [SkippableFact]
    public void TwoHumansAtPing120() => Stress("2 humans, RTT 120", 2, _ => new LinkConditions(60, 0, 0));

    /// <summary>Twelve humans at RTT 36-40 ms, loss 0-2 %.</summary>
    [SkippableFact]
    public void TwelveHumansAtPing36To40() => Stress("12 humans, RTT 36-40", 12, i => new LinkConditions(18, 2, i % 3 * 0.01));

    /// <summary>The developer's test: twelve humans at RTT 100-120 ms, loss 0-10 %.</summary>
    [SkippableFact]
    public void TwelveHumansAtPing100To120WithLoss() =>
        Stress("12 humans, RTT 100-120, loss 0-10 %", 12, i => new LinkConditions(50 + i % 3 * 2, 6, i * 0.01 - (i > 10 ? 0.01 : 0)));
}
