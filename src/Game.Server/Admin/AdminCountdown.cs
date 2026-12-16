using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;

namespace Kunio.Game.Server.Admin;

/// <summary>What <see cref="AdminCountdown.Tick"/> asks the loop to do.</summary>
public enum CountdownEnd
{
    None,

    /// <summary>Stop the server as SIGTERM does (exit 0).</summary>
    Stop,

    /// <summary>Close the room (<see cref="ServerCore.Shutdown"/>); the loop opens a fresh one.</summary>
    Restart,
}

/// <summary>
/// E29.i (docs/ADMIN.md §5, §9): the shutdown or room restart countdown. Started and cancelled by the admin actions and ticked by the
/// host loop, all on the loop thread; <see cref="Running"/> is read by the HTTP threads for the status. A notice goes out at the start
/// and at 60, 30, 10 and 5 seconds left; the client counts down on its own between them.
/// </summary>
public sealed class AdminCountdown
{
    private static readonly int[] Marks = { 60, 30, 10, 5 };
    private readonly Func<long> _clock;
    private NoticeKind _kind;
    private long _endMs = -1;
    private int _nextMark;
    private Ends? _ends;

    public AdminCountdown(Func<long> clock) => _clock = clock;

    /// <summary>The running countdown ("shutdown" or "restart") and its UTC end, null without one.</summary>
    public sealed record Ends(string Kind, DateTime At);

    /// <summary>The running countdown for the status (any thread), null without one.</summary>
    public Ends? Running => Volatile.Read(ref _ends);

    /// <summary>Restart or Shutdown while a countdown runs, else Info.</summary>
    public NoticeKind Kind => _endMs < 0 ? NoticeKind.Info : _kind;

    /// <summary>Starts (or replaces) a countdown of 0-600 s and tells everybody.</summary>
    public string Start(ServerCore core, NoticeKind kind, int seconds)
    {
        if (kind is not (NoticeKind.Shutdown or NoticeKind.Restart)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (seconds is < 0 or > 600) return "invalid: 'seconds' is 0-600";
        _kind = kind;
        _endMs = _clock() + seconds * 1000L;
        _nextMark = Array.FindIndex(Marks, m => m < seconds);
        if (_nextMark < 0) _nextMark = Marks.Length;
        Volatile.Write(ref _ends, new Ends(kind == NoticeKind.Shutdown ? "shutdown" : "restart", DateTime.UtcNow.AddSeconds(seconds)));
        core.Notice(kind, seconds, "");
        return "";
    }

    /// <summary>Cancels the running countdown and tells everybody; "no countdown" without one.</summary>
    public string Cancel(ServerCore core)
    {
        if (_endMs < 0) return "no countdown";
        _endMs = -1;
        Volatile.Write(ref _ends, null);
        core.Notice(NoticeKind.Cancelled, 0, "");
        return "";
    }

    /// <summary>Sends the due notices; at the end says what the loop must do and forgets the countdown.</summary>
    public CountdownEnd Tick(ServerCore core)
    {
        if (_endMs < 0) return CountdownEnd.None;
        long left = _endMs - _clock();
        if (left <= 0)
        {
            _endMs = -1;
            Volatile.Write(ref _ends, null);
            return _kind == NoticeKind.Shutdown ? CountdownEnd.Stop : CountdownEnd.Restart;
        }

        if (_nextMark < Marks.Length && left <= Marks[_nextMark] * 1000L)
        {
            core.Notice(_kind, Marks[_nextMark], "");
            _nextMark++;
        }
        return CountdownEnd.None;
    }
}
