using System;
using System.Diagnostics;
using System.Text;

namespace Kunio.Client.Loop;

// Opt-in wall times for the main thread. A long start-to-start interval spans
// the PREVIOUS callback and the time outside both callbacks. Godot delta can
// differ from both. Neither the simulation nor its clock consumes these values.
internal sealed class CallbackProfile
{
    internal enum Phase { Input, Client, Extras, Bots, Draw, Audio, Present, Ui, Smoke }
    internal readonly record struct Stamp(long Us, long PauseUs, long Bytes);

    private readonly string _label;
    private readonly long _origin = Stopwatch.GetTimestamp();
    private readonly Distribution _interval = new(), _outside = new(), _work = new();
    private readonly long[] _parts = new long[(int)Phase.Smoke + 1], _peaks = new long[(int)Phase.Smoke + 1];
    private readonly int[] _slowCounts = new int[(int)Phase.Smoke + 1];
    private readonly long[] _slowParts = new long[(int)Phase.Smoke + 1];
    private Stamp _start, _end;
    private long _mark, _step, _lastWork, _delta, _pauseWork, _pauseOutside, _bytes;
    private bool _held;
    private Peak _slowWork, _slowGap;

    internal static CallbackProfile? Open(string mode, int fps) =>
        Environment.GetEnvironmentVariable("KUNIO_FRAME_PROFILE") == "1" ? new($"{mode} fps={fps}") : null;

    internal CallbackProfile(string label) => _label = label;

    private long Now => Stopwatch.GetElapsedTime(_origin).Ticks / 10;
    private Stamp Sample() => new(Now, GC.GetTotalPauseDuration().Ticks / 10, GC.GetAllocatedBytesForCurrentThread());

    internal void Begin(long delta, long step, bool held = false) => Begin(Sample(), delta, step, held);

    internal void Begin(Stamp start, long delta, long step, bool held)
    {
        if (_work.Count > 0)
        {
            long gap = start.Us - _end.Us, pause = start.PauseUs - _end.PauseUs;
            _interval.Add(_lastWork + gap);
            _outside.Add(gap);
            _pauseOutside += pause;
            if (gap > _slowGap.Us) _slowGap = new(gap, step, held, delta, pause, _lastWork);
        }
        _start = start;
        _mark = start.Us;
        _delta = delta;
        _step = step;
        _held = held;
        Array.Clear(_parts);
    }

    internal void Mark(Phase phase) => Mark(phase, Now);

    internal void Mark(Phase phase, long now)
    {
        _parts[(int)phase] += now - _mark;
        _mark = now;
    }

    internal void End(Phase phase) => End(phase, Sample());

    internal void End(Phase phase, Stamp end)
    {
        Mark(phase, end.Us);
        _end = end;
        long work = end.Us - _start.Us, pause = end.PauseUs - _start.PauseUs;
        _work.Add(work);
        _pauseWork += pause;
        _bytes += end.Bytes - _start.Bytes;
        for (int i = 0; i < _parts.Length; i++)
        {
            _peaks[i] = Math.Max(_peaks[i], _parts[i]);
            if (_parts[i] >= 16_640) _slowCounts[i]++;
        }
        if (work > _slowWork.Us)
        {
            _slowWork = new(work, _step, _held, _delta, pause, _lastWork);
            _parts.CopyTo(_slowParts, 0);
        }
        _lastWork = work;
    }

    // Only format text on scene exit. Phase maxima can come from different frames.
    internal string Report()
    {
        var line = new StringBuilder($"KUNIO FRAME {_label} calls={_work.Count} interval={_interval} outside={_outside} work={_work} " +
            $"gcWorkUs={_pauseWork} gcOutsideUs={_pauseOutside} threadBytes={_bytes} worstOutside={_slowGap} worstWork={_slowWork}");
        for (int i = 0; i < _peaks.Length; i++)
            if (_peaks[i] > 0) line.Append($" {(Phase)i}={_slowParts[i]}/{_peaks[i]}/{_slowCounts[i]}");
        return line.ToString();
    }

    private readonly record struct Peak(long Us, long Step, bool Held, long Delta, long Pause, long Previous)
    {
        public override string ToString() => $"{Us}@{Step}/{(Held ? 1 : 0)}/{Delta}/{Pause}/{Previous}";
    }

    // 0.1 ms bins with one overflow bucket. Maxima and threshold counts are exact.
    private sealed class Distribution
    {
        private readonly int[] _bins = new int[1001];
        private long _max;
        private int _over16, _over33;
        internal int Count { get; private set; }

        internal void Add(long us)
        {
            Count++;
            _bins[Math.Min(us / 100, _bins.Length - 1)]++;
            _max = Math.Max(_max, us);
            if (us >= 16_640) _over16++;
            if (us >= 33_280) _over33++;
        }

        private string P99()
        {
            int rank = Count - Count / 100;
            if (rank == 0) return "-";
            for (int i = 0; i < _bins.Length - 1; i++)
                if ((rank -= _bins[i]) <= 0) return $"<{(i + 1) * 100}";
            return ">=100000";
        }

        public override string ToString() => $"{P99()}/{_max}/{_over16}/{_over33}";
    }
}
