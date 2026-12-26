using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Kunio.Game.Content.Statistics;

/// <summary>Single local writer. Only detached snapshots cross threads. A slow or broken disk
/// stops the optional observer instead of stalling steps or silently losing events.</summary>
internal sealed class MatchArchive : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    // At most one pending snapshot, even during accelerated replay. Never drop journal entries.
    private readonly Channel<bool> _ready = Channel.CreateBounded<bool>(1);
    private readonly object _gate = new();
    private MatchReport? _latest;
    private List<JournalEntry> _pending = new();
    private bool _checkpoint;
    private readonly Task _writer;
    private readonly DateTime _started = DateTime.UtcNow;
    private MatchReview? _finished;

    public MatchArchive(string root, string series, string id)
    {
        _writer = Task.Run(() => Write(root, series, id));
    }

    public void Enqueue(MatchReport report, JournalEntry[] events, MatchReview? finished)
    {
        if (_writer.IsFaulted) _writer.GetAwaiter().GetResult();
        lock (_gate)
        {
            if (_pending.Count + events.Length > 16384) throw new IOException("Match journal queue full");
            _pending.AddRange(events);
            _latest = report;
            _finished = finished;
            _checkpoint |= report.Status != "live" || report.Step % 100 == 0;
        }
        _ready.Writer.TryWrite(true);
    }

    private async Task Write(string root, string series, string id)
    {
        string folder = Path.Combine(root, series, _started.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + "-" + id);
        Directory.CreateDirectory(folder);
        using var log = new StreamWriter(Path.Combine(folder, "events.jsonl"), false, new UTF8Encoding(false));
        await foreach (var _ in _ready.Reader.ReadAllAsync())
        {
            MatchReport latest;
            List<JournalEntry> events;
            bool checkpoint;
            lock (_gate)
            {
                if (_latest == null) continue;
                latest = _latest;
                _latest = null;
                events = _pending;
                _pending = new();
                checkpoint = _checkpoint;
                _checkpoint = false;
            }
            foreach (var item in events) log.WriteLine(JsonSerializer.Serialize(item, Json));
            log.Flush();
            byte[] data = JsonSerializer.SerializeToUtf8Bytes(latest, Json);
            if (checkpoint) Commit(Path.Combine(folder, "summary.json"), data, latest.Status == "live");
            Commit(Path.Combine(root, "current.json"), data, latest.Status == "live");
        }
        // A failed HTML export must not prevent delivery of the result to the room.
        if (_finished == null) return;
        Export(() => MatchHtml.Save(root, _finished, _started.ToLocalTime()));
        if (_finished.Report.Mode == "minibattle")
            Export(() => MatchHtml.SaveSeries(root, series));

        static void Export(Action save)
        {
            try { save(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                or InvalidOperationException or OverflowException)
            {
                Console.Error.WriteLine($"Match HTML export failed: {e.Message}");
            }
        }
    }

    private static void Commit(string path, byte[] data, bool live)
    {
        string temp = path + ".tmp";
        File.WriteAllBytes(temp, data);
        for (int attempt = 0; ; attempt++)
        {
            try { File.Move(temp, path, overwrite: true); return; }
            // MoveFileEx may return ACCESS_DENIED or SHARING_VIOLATION when a reader
            // opened the destination without FILE_SHARE_DELETE. The journal is independent.
            catch (Exception e) when (OperatingSystem.IsWindows() && e is IOException or UnauthorizedAccessException
                && (e.HResult & 0xFFFF) is 5 or 32 && File.Exists(path))
            {
                if (live && attempt >= 3) return; // the next snapshot will replace this one
                if (attempt >= 6) throw;
                System.Threading.Thread.Sleep(10 << attempt);
            }
        }
    }

    public void Dispose()
    {
        _ready.Writer.TryComplete();
        _writer.GetAwaiter().GetResult();
    }
}
