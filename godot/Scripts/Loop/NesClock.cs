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

    /// <summary>Frames dropped by the catch-up limit since construction.</summary>
    public int Dropped { get; private set; }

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
