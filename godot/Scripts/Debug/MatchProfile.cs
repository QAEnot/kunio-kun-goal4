using System;
using System.Globalization;
using Godot;
using Kunio.Client.Video;

namespace Kunio.Client.Debug;

/// <summary>Allocated only for --smoke-perf. Each phase has one writer. Worker timings
/// overlap the host callback and are read only after the final step has finished.</summary>
internal sealed class MatchProfile
{
    private readonly PhaseTiming _host = new();
    internal readonly PhaseTiming Wait = new(), Audio = new(), Rgb = new(), Art = new();
    internal readonly PhaseTiming ImageData = new(), Texture = new(), Step = new();
    private readonly PhaseTiming _field = new(), _stadium = new(), _other = new();
    private int _gc0, _gc1, _gc2;
    private TimeSpan _gcPause0;
    private ulong _max, _total;
    private long _frames, _over, _maxAt, _maxSteps;
    private byte _screen, _subscreen;
    private int _queued;
    private int _gcFrames, _gcSlow;
    private double _gcMs;
    private ulong _upload, _uploadMax, _wait, _waitMax;      // E19.i: frame upload (RGB, frame, texture) and worker wait
    private readonly long[] _weather = new long[7];
    private readonly ulong[] _weatherMax = new ulong[7];
    private readonly int[] _histogram = new int[6];                       // < 2, 4, 8, 16, 32, more ms

    internal PhaseTiming Picture(bool stadium, bool field) => stadium ? _stadium : field ? _field : _other;

    internal void BeginFrame()
    {
        _gc0 = GC.CollectionCount(0);
        _gc1 = GC.CollectionCount(1);
        _gc2 = GC.CollectionCount(2);
        _gcPause0 = GC.GetTotalPauseDuration();
        _host.Start();
    }

    internal void EndFrame(PpuFrameSource match, long elapsedUsec, int frames, long stepsBefore,
        ulong work, ulong wait, ulong upload)
    {
        _host.Stop();
        _frames++;
        var sample = match.ReadState();
        int weather = sample.WeatherEffect & 0x7F;
        int gc0 = GC.CollectionCount(0) - _gc0;
        int gc1 = GC.CollectionCount(1) - _gc1;
        int gc2 = GC.CollectionCount(2) - _gc2;
        double gcMs = (GC.GetTotalPauseDuration() - _gcPause0).TotalMilliseconds;
        if (gc0 + gc1 + gc2 > 0)
        {
            _gcFrames++;
            _gcMs += gcMs;
            if (work > 8000) _gcSlow++;
        }
        _total += work;
        _upload += upload;
        _uploadMax = Math.Max(_uploadMax, upload);
        _wait += wait;
        _waitMax = Math.Max(_waitMax, wait);
        if (weather < _weather.Length)
        {
            _weather[weather]++;
            _weatherMax[weather] = Math.Max(_weatherMax[weather], work);
        }
        int bucket = work switch { < 2000 => 0, < 4000 => 1, < 8000 => 2, < 16000 => 3, < 32000 => 4, _ => 5 };
        _histogram[bucket]++;
        if (work > _max)
        {
            _max = work;
            _maxAt = elapsedUsec / 1000;
            _maxSteps = match.Steps - stepsBefore;
            _screen = sample.Screen;
            _subscreen = sample.Subscreen;
            _queued = match.Queued;
        }
        if (work <= 8000) return;
        _over++;
        GD.Print($"KUNIO PERF SLOW t={elapsedUsec / 1000} work={work / 1000.0:F1} " +
            $"steps={match.Steps - stepsBefore} frames={frames} screen={sample.Screen:X2}/{sample.Subscreen:X2} " +
            $"queued={match.Queued} gc={gc0}/{gc1}/{gc2} gcpause={gcMs:F1} " +
            $"wait={wait / 1000.0:F1} upload={upload / 1000.0:F1}");
    }

    private string Mean(ulong total) =>
        (total / (double)Math.Max(1, _frames) / 1000).ToString("F2", CultureInfo.InvariantCulture);

    internal void Report(int width, int height)
    {
        var maxima = Array.ConvertAll(_weatherMax, m => (m / 1000.0).ToString("F1", CultureInfo.InvariantCulture));
        GD.Print($"KUNIO SMOKE PERF frames={_frames} mean={Mean(_total)}ms " +
            $"max={_max / 1000.0:F1}ms at={_maxAt}ms steps={_maxSteps} " +
            $"screen={_screen:X2}/{_subscreen:X2} queued {_queued} over8ms={_over} " +
            $"histogram(<2,<4,<8,<16,<32,more)={string.Join(",", _histogram)} size={width}x{height} " +
            $"weather(0-6)={string.Join(",", _weather)} maxms={string.Join(",", maxima)} " +
            $"gcrun={GC.CollectionCount(0)} gcframes={_gcFrames} gcslow={_gcSlow} " +
            $"gcpause={_gcMs:F1}ms allocated={GC.GetTotalAllocatedBytes() / 1048576}MB " +
            $"upload={Mean(_upload)}/{_uploadMax / 1000.0:F1}ms wait={Mean(_wait)}/{_waitMax / 1000.0:F1}ms");
        GD.Print(_host.Summary("host"));
        GD.Print(Wait.Summary("wait"));
        GD.Print(Audio.Summary("audio"));
        GD.Print(Rgb.Summary("rgb"));
        GD.Print(Art.Summary("art"));
        GD.Print(ImageData.Summary("image"));
        GD.Print(Texture.Summary("texture"));
        GD.Print(Step.Summary("worker-step"));
        GD.Print(_field.Summary("worker-field"));
        GD.Print(_stadium.Summary("worker-stadium"));
        GD.Print(_other.Summary("worker-other"));
    }
}
