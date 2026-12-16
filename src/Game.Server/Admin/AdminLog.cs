namespace Kunio.Game.Server.Admin;

/// <summary>One line of <see cref="AdminLog"/>: <see cref="Seq"/> from 1, increasing for the life of the process.</summary>
public readonly record struct AdminLogLine(long Seq, DateTime Time, string Text);

/// <summary>
/// E29.e (docs/ADMIN.md §3): the last <see cref="Capacity"/> lines of the server log for <c>GET /api/log</c> and the events stream.
/// Thread safe (a lock; lines are short).
/// </summary>
public sealed class AdminLog
{
    public const int Capacity = 2000;

    private readonly AdminLogLine[] _lines = new AdminLogLine[Capacity];
    private readonly object _gate = new();
    private long _last;                                                                // the newest seq, 0 before the first line

    public long Last
    {
        get { lock (_gate) return _last; }
    }

    public void Add(DateTime time, string text)
    {
        lock (_gate)
        {
            _last++;
            _lines[_last % Capacity] = new AdminLogLine(_last, time, text);
        }
    }

    /// <summary>Up to <paramref name="limit"/> lines with a seq above <paramref name="after"/>, oldest first (older ones are gone).</summary>
    public IReadOnlyList<AdminLogLine> After(long after, int limit)
    {
        lock (_gate)
        {
            long first = Math.Max(Math.Max(after, 0) + 1, _last - Capacity + 1);
            var lines = new List<AdminLogLine>();
            for (long seq = first; seq <= _last && lines.Count < limit; seq++) lines.Add(_lines[seq % Capacity]);
            return lines;
        }
    }
}
