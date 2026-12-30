namespace Kunio.Client.Loop;

/// <summary>
/// The NES frame clock (60.0988 Hz, NTSC), independent of the monitor: <see cref="Advance"/> turns elapsed real time
/// into the number of console frames that are due. Pure C# (no Godot types), integer only and exact: the period is
/// 1 000 000 / 60.0988 µs = 10¹⁰ / 600 988 µs, so time is counted in units of 1/600 988 µs and a frame is exactly
/// 10¹⁰ units (no rounding, no drift).
/// </summary>
public sealed class NesClock
{
    private const long UnitsPerMicrosecond = 600_988;
    private const long UnitsPerFrame = 10_000_000_000;

    /// <summary>At most this many frames per call; the rest is dropped (the game slows down instead of spiralling).</summary>
    public const int MaxFramesPerAdvance = 4;

    /// <summary>Longer gaps (a stalled or paused window) count as one second, so the arithmetic cannot overflow.</summary>
    public const long MaxElapsedMicroseconds = 1_000_000;

    private long _pending;

    // The first engine delta can include loading the previous scene and preparing the match.
    // Let one frame be due immediately if the engine already supplied a whole period.
    // Time actually elapsed since preparation, including any later stall, still counts.
    internal static long FirstLocalInterval(long delta, long sinceReady, bool fixedRate)
    {
        if (fixedRate || delta <= sinceReady) return delta;
        const long first = (UnitsPerFrame + UnitsPerMicrosecond - 1) / UnitsPerMicrosecond;
        if (delta < 2 * first) return delta;
        return sinceReady > first ? sinceReady : first;
    }

    /// <summary>Frames dropped by the catch-up limit since construction.</summary>
    public int Dropped { get; private set; }

    // Predict a spare host callback at the observed interval without consuming time.
    internal bool FitsBeforeNextFrame(long interval) =>
        interval > 0 && interval <= (UnitsPerFrame - _pending - 1) / UnitsPerMicrosecond;

    /// <summary>Adds <paramref name="elapsedMicroseconds"/> of real time and returns the frames due (0..4).</summary>
    public int Advance(long elapsedMicroseconds)
    {
        if (elapsedMicroseconds < 0) elapsedMicroseconds = 0;
        if (elapsedMicroseconds > MaxElapsedMicroseconds) elapsedMicroseconds = MaxElapsedMicroseconds;
        _pending += elapsedMicroseconds * UnitsPerMicrosecond;
        long due = _pending / UnitsPerFrame;
        _pending -= due * UnitsPerFrame;
        if (due > MaxFramesPerAdvance)
        {
            Dropped += (int)(due - MaxFramesPerAdvance);
            due = MaxFramesPerAdvance;
        }
        return (int)due;
    }
}
