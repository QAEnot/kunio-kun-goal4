using System;
using System.Linq;
using Godot;
using Kunio.Client.Debug;
using Kunio.Client.Video;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Environment = System.Environment;

namespace Kunio.Client.Loop;

// E42.h. Optional aggregate runner diagnostics. An upload is not a physical display refresh.
internal sealed class StepTrace
{
    private readonly string _mode;
    private readonly int[] _age = new int[1001];
    private long _last = -1;
    private int _steps, _samples, _edges, _queuedPeak, _uploads, _unique, _drops, _events, _bursts, _replays, _holds;
    private int _lastQueue, _oldQueue, _oldDrops;
    private int _arrivals, _gapSteps, _empty, _skipBeforeDraw, _lastDrops, _previews;
    private byte _previous;
    private (int Raw, int Shown)? _camera;
    private int _pans, _rawMoves, _shownMoves, _adjusted;
    private readonly bool _verbose = Environment.GetEnvironmentVariable("KUNIO_STEP_TRACE") == "verbose";

    private StepTrace(string mode, int fps) => _mode = $"{mode} fps={fps}";
    public static StepTrace? Open(string mode, int fps) =>
        Environment.GetEnvironmentVariable("KUNIO_STEP_TRACE") is "1" or "verbose" ? new StepTrace(mode, fps) : null;

    // Two newly computed steps in one callback, a spare callback, then overload.
    // Compare each NMI's sound writes and each uploaded picture with direct consumption.
    public static void CheckDisplay(ClassicPrgRom rom, byte[] chr)
    {
        foreach (int fps in new[] { 20, 30, 60 })
        {
            var config = new MatchConfig(1, 0, simulationFps: fps);
            var start = MatchStarter.Start(config, rom, 7);
            PpuFrameSource Source() => new(rom, chr, start.Ram, ClassicViewRule.Wide) { Rules = new MatchRules(config, false) };
            using var direct = Source();
            using var staged = Source();
            var pads = new byte[4];
            var a = new System.Collections.Generic.List<int>();
            var b = new System.Collections.Generic.List<int>();
            byte[] expected = [], actual = [], colours = new byte[PpuFrameSource.ExtraColours];
            byte[] Run(int step)
            {
                direct.Step(pads);
                staged.Begin(pads, step);
                while (direct.TryTake(ref expected, a, null))
                    if (!staged.WaitFrame() || !staged.ConsumeFrame(b) || !a.SequenceEqual(b))
                        throw new InvalidOperationException($"Step display audio mismatch at {fps}/{step}");
                if (staged.WaitFrame()) throw new InvalidOperationException("Extra console frame");
                return (byte[])expected.Clone();
            }
            void Show(int step, byte[] picture)
            {
                if (!staged.PresentFrame(ref actual, colours) || staged.PresentedStep != step || !actual.AsSpan().SequenceEqual(picture))
                    throw new InvalidOperationException($"Step display mismatch at {fps}/{step}");
            }
            int i = 0;
            do
            {
                Show(i, Run(i));
                if (++i > 120) throw new InvalidOperationException("No field frames");
            } while (!direct.TakenField);
            if (staged.PresentFrame(ref actual, colours)) throw new InvalidOperationException("Repeated display");
            var first = Run(i);
            var next = Run(i + 1);
            Show(i, first);
            Show(i + 1, next);
            Run(i + 2);
            Run(i + 3);
            Show(i + 4, Run(i + 4));
            Run(i + 5);
            Show(i + 6, Run(i + 6)); // sustained overload always picks the newest
            Show(i + 7, Run(i + 7));
            if (staged.PresentFrame(ref actual, colours)) throw new InvalidOperationException("Repeated display");

            // A network stall with no spare clock ticks. Check each surviving
            // picture and the entire stream of writes against direct consumption.
            int oldDrops = 0, newDrops = 0;
            int nextStep = i + 8;
            direct.SmoothMotion = staged.SmoothMotion = true;
            var expectedWrites = new System.Collections.Generic.List<int>();
            var actualWrites = new System.Collections.Generic.List<int>();
            for (int due = 1; due <= NesClock.MaxFramesPerAdvance; due++)
            {
                var pictures = new System.Collections.Generic.List<(long Step, byte[] Pixels)>();
                while (pictures.Count < 7)
                {
                    int step = nextStep++;
                    direct.Step(pads);
                    staged.Step(pads, step, 0);
                    while (direct.TryTake(ref expected, a, null))
                    {
                        expectedWrites.AddRange(a);
                        pictures.Add((step, (byte[])expected.Clone()));
                    }
                }
                if (staged.TrimNetworkBurst(0, b) != 0) throw new InvalidOperationException("Trimmed on idle tick");
                oldDrops += pictures.Count - 3;
                newDrops += staged.TrimNetworkBurst(due, b);
                if (staged.Queued != due + 2) throw new InvalidOperationException("Network frame budget");
                var mask = new bool[pictures.Count];
                NetFrameQueue.Select(pictures.Select(p => p.Step).ToArray(), staged.PresentedStep, staged.Queued, mask);
                for (int k = 0; k < mask.Length; k++)
                {
                    if (!mask[k]) continue;
                    if (!staged.ConsumeFrame(b)) throw new InvalidOperationException("Missing network frame");
                    actualWrites.AddRange(b);
                    Show((int)pictures[k].Step, pictures[k].Pixels);
                }
                if (!actualWrites.SequenceEqual(expectedWrites) || staged.Queued != 0)
                    throw new InvalidOperationException($"Network catch-up audio mismatch at {fps}/{due}");
            }
            GD.Print($"KUNIO NETWORK QUEUE fps={fps} dropped={oldDrops}->{newDrops} writes={actualWrites.Count}");

            // Match NetMatchRunner: the clock can consume several frames before
            // a single presentation. A one-second stall caps at four ticks.
            int burstSteps = fps == 20 ? 3 : fps == 30 ? 4 : 7;
            int firstStep = nextStep;
            for (int n = 0; n < burstSteps; n++)
            {
                direct.Step(pads);
                staged.Step(pads, nextStep++, 0);
                while (direct.TryTake(ref expected, a, null)) expectedWrites.AddRange(a);
            }
            var clock = new NesClock();
            var seen = new System.Collections.Generic.List<long>();
            foreach (long elapsed in new long[] { 1_000_000, 16_667, 16_667, 0 })
            {
                int due = clock.Advance(elapsed);
                int dropped = staged.TrimNetworkBurst(due, b);
                for (int n = 0; n < due && staged.ConsumeFrame(b); n++) actualWrites.AddRange(b);
                if (staged.PresentFrame(ref actual, colours, recovering: dropped != 0)) seen.Add(staged.PresentedStep - firstStep);
                if (staged.Queued > 2) throw new InvalidOperationException("Network stall backlog");
            }
            GD.Print($"KUNIO GROUPED BURST fps={fps} steps={string.Join(",", seen)}");
            if (clock.Dropped != 56 || !seen.SequenceEqual(new long[] { burstSteps - 3, burstSteps - 2, burstSteps - 1 }) ||
                staged.Queued + staged.WaitingForDisplay != 0 || !actualWrites.SequenceEqual(expectedWrites))
                throw new InvalidOperationException($"Grouped network recovery at {fps} Hz showed {string.Join(",", seen)}");

            QueueRecoverySmoke.CheckIdle(direct, staged, nextStep, fps, after: false);
            QueueRecoverySmoke.CheckIdle(direct, staged, (int)staged.Steps, fps, after: true);
        }
        QueueRecoverySmoke.Check(rom, chr);
        GD.Print("KUNIO STEP DISPLAY 20/30/60 OK");
    }

    public void Event(InputEvent e)
    {
        if (e is InputEventKey { Echo: false } or InputEventJoypadButton or InputEventJoypadMotion) _events++;
    }

    public void Sample(long step, byte pad)
    {
        _samples++;
        if ((pad & ~_previous) != 0) _edges++;
        _previous = pad;
        if (_verbose) GD.Print($"KUNIO SAMPLE step={step} pad={pad:X2} events={_events}");
    }

    public void BeginOfflineStep(long step, byte pad, long first)
    {
        Sample(step, pad);
        _steps++;
        if (step == first + 1) _bursts++;
    }

    public void Advance(int count, int replays, int holds)
    {
        _arrivals = count;
        _steps += count;
        if (count > 1) _bursts++;
        _replays = replays;
        _holds = holds;
    }

    public void Queue(int count) => _queuedPeak = Math.Max(_queuedPeak, count);
    // Trace only. Replay the old 6 -> 3 threshold with the same arrivals and
    // clock ticks. It needs a separate backlog after the first different trim.
    public void NetworkQueue(int retained, int due, int dropped, long elapsed, int skipped, int scale, int clockDrops)
    {
        int queued = retained + dropped;
        if (_verbose && (dropped > 0 || _arrivals > 1 || _lastDrops != clockDrops || skipped != _skipBeforeDraw))
            GD.Print($"KUNIO NET BURST step={_steps} advanced={_arrivals} deltaUs={elapsed} before={_lastQueue} arrived={queued - _lastQueue} due={due} dropped={dropped} clock={clockDrops - _lastDrops} skipped={skipped - _skipBeforeDraw} scale={scale}");
        _lastDrops = clockDrops;
        _skipBeforeDraw = skipped;
        _empty += Math.Max(0, due - retained);
        _drops += dropped;
        _oldQueue += retained + dropped - _lastQueue;
        if (due > 0 && _oldQueue > 6)
        {
            _oldDrops += _oldQueue - 3;
            _oldQueue = 3;
        }
        _oldQueue = Math.Max(0, _oldQueue - due);
        _lastQueue = Math.Max(0, retained - due);
    }

    public void Upload(PpuFrameSource source, long now)
    {
        long step = source.PresentedStep, at = source.StepStartedAt;
        if (source.CameraX is { } current)
        {
            _pans++;
            if (current.Raw != current.Shown) _adjusted++;
            if (_camera is { } previous)
            {
                if (previous.Raw != current.Raw) _rawMoves++;
                if (previous.Shown != current.Shown) _shownMoves++;
            }
        }
        _camera = source.CameraX;
        _uploads++;
        if (source.Previewing) _previews++;
        if (step <= _last) return;
        if (_last >= 0 && step != _last + 1)
        {
            _gapSteps += (int)(step - _last - 1);
            if (_verbose) GD.Print($"KUNIO STEP GAP after={_last} next={step} ageUs={now - at} field={source.TakenField}");
        }
        _last = step;
        _unique++;
        int age = (int)Math.Clamp((now - at) / 1000, 0, _age.Length - 1);
        _age[age]++;
        if (_verbose) GD.Print($"KUNIO UPLOAD step={step} queuedMs={age} field={source.TakenField} preview={source.Previewing}");
    }

    private int Percentile(int p)
    {
        int n = 0;
        for (int i = 0; i < _age.Length; i++)
            if ((n += _age[i]) * 100 >= p * _unique) return i;
        return 0;
    }

    public void Report(int clockDrops, int remaining) =>
        GD.Print($"KUNIO STEP TRACE {_mode} steps={_steps} samples={_samples} edges={_edges} events={_events} bursts={_bursts} " +
            $"replayed={_replays} held={_holds} uploads={_uploads} unique={_unique} unseen={_steps - _unique} " +
            $"queueMax={_queuedPeak} remaining={remaining} dropped={_drops} clockDrops={clockDrops} ageMs={Percentile(50)}/{Percentile(95)} " +
            $"field={_pans} cameraX={_rawMoves}/{_shownMoves} adjusted={_adjusted} legacyDrops={_oldDrops} " +
            $"gaps={_gapSteps} emptyTicks={_empty} skipped={_skipBeforeDraw} previews={_previews}");
}
