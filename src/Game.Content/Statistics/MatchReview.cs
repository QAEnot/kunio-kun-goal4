using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace Kunio.Game.Content.Statistics;

// The full local journal remains available to exporters, including changes in possession.
internal sealed class Timeline
{
    internal const int Limit = 3000;
    private readonly Queue<JournalEntry> _items = new();
    private bool _truncated;

    public void Add(JournalEntry e)
    {
        if (e.Event is "possession" or "lineup" || string.IsNullOrEmpty(e.Event)) return;
        if (_items.Count == Limit) { _items.Dequeue(); _truncated = true; }
        _items.Enqueue(e);
    }

    public MatchReview Review(MatchReport report) => new(report, _items.ToArray(), _truncated);
}

/// <summary>One final score and its timeline. Network data has no local filenames.</summary>
public sealed record MatchReview(MatchReport Report, JournalEntry[] Events, bool Truncated = false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MinibattleLeaders? Leaders { get; init; }

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    internal const int MaxBytes = 2 * 1024 * 1024;

    internal static bool Valid(MatchReport? report)
    {
        static bool Stats(Counters? s) => s is { Caught: not null, Deflected: not null, PenaltyMode: not null, PossessionFrames: >= 0 and <= int.MaxValue };
        return report is { Status: "finished", Teams.Length: 2, Rows.Length: <= 2048 }
            && Guid.TryParseExact(report.MatchId, "N", out _) && Guid.TryParseExact(report.SeriesId, "N", out _)
            && report.Teams.All(t => t is { Team: 0 or 1, Name: not null, TeamId: not null } && Stats(t.Stats))
            && report.Teams[0].Side == 0 && report.Teams[1].Side == 1 && report.Teams[0].Team != report.Teams[1].Team
            && report.Rows.All(r => r?.Participant is { Side: 0 or 1, Human: >= 0 and <= 12, Player: not null,
                CharacterName: not null, Role: not null } && Stats(r.Stats))
            && report.Rows.Select(r => r.Participant.Id).Distinct().Count() == report.Rows.Length;
    }

    public byte[] Encode()
    {
        var review = this;
        while (true)
        {
            using var output = new MemoryStream();
            byte[] raw = JsonSerializer.SerializeToUtf8Bytes(review, Json);
            if (raw.Length <= MaxBytes)
            {
                using (var gzip = new GZipStream(output, CompressionLevel.Fastest, true)) gzip.Write(raw);
                if (output.Length <= 128 * 1024) return output.ToArray();
            }
            if (review.Events.Length == 0) return Array.Empty<byte>();
            review = review with { Events = review.Events[((review.Events.Length + 1) / 2)..], Truncated = true };
        }
    }

    public static MatchReview? Decode(byte[] payload)
    {
        if (payload.Length is 0 or > 128 * 1024) return null;
        try
        {
            using var gzip = new GZipStream(new MemoryStream(payload), CompressionMode.Decompress);
            using var raw = new MemoryStream();
            var buffer = new byte[8192];
            int n;
            while ((n = gzip.Read(buffer)) > 0)
            {
                if (raw.Length + n > MaxBytes) return null;
                raw.Write(buffer, 0, n);
            }
            raw.Position = 0;
            var review = JsonSerializer.Deserialize<MatchReview>(raw, Json);
            return review is { Events.Length: <= Timeline.Limit } && Valid(review.Report)
                && (review.Leaders == null || review.Leaders.Valid(review.Report.Game))
                && review.Events.All(e => !string.IsNullOrEmpty(e?.Event)) ? review : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException) { return null; }
    }
}

/// <summary>List summaries first, read the selected journal on demand.</summary>
public sealed class ReviewEntry
{
    public MatchReport Report { get; }
    public DateTime? Started { get; }
    private readonly string? _journal;
    private MatchReview? _review;
    private readonly DateTime _received;
    internal DateTime LocalTime => Started ?? _received;

    public ReviewEntry(MatchReview review) { Report = review.Report; _review = review; _received = DateTime.Now; }
    private ReviewEntry(MatchReport report, DateTime started, string journal)
    {
        Report = report;
        Started = started;
        _journal = journal;
    }

    public string SaveHtml(string root)
    {
        // A listen host also receives the room's (possibly shorter) copy.
        var source = Started.HasValue ? this : Archive(root, Report.SeriesId)
            .FirstOrDefault(e => e.Report.MatchId == Report.MatchId) ?? this;
        return MatchHtml.Save(root, source.Read(), source.LocalTime);
    }

    public MatchReview Read()
    {
        if (_review != null) return _review;
        var timeline = new Timeline();
        try
        {
            foreach (var line in File.ReadLines(_journal!))
                if (JsonSerializer.Deserialize<JournalEntry>(line, MatchReview.Json) is { } e) timeline.Add(e);
            return _review = timeline.Review(Report);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return _review = timeline.Review(Report) with { Truncated = true };
        }
    }

    public static IEnumerable<(int Game, byte[] Bytes)> EarlierReports(string root, Guid series, int games)
    {
        string id = series.ToString("N");
        var entries = Archive(Path.Combine(root, id), id)
            .Where(e => e.Report.Mode == "minibattle" && e.Report.Game > 0 && e.Report.Game <= games)
            .GroupBy(e => e.Report.Game).OrderBy(g => g.Key);
        foreach (var game in entries)
        {
            // Do not guess which report is correct in a damaged archive.
            if (game.Count() != 1) continue;
            var bytes = game.Single().Read().Encode();
            if (bytes.Length != 0) yield return (game.Key, bytes);
        }
    }

    public static ReviewEntry[] Archive(string root, string? series = null)
    {
        if (!Directory.Exists(root)) return [];
        var entries = new List<ReviewEntry>();
        try
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2,
                AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var file in new DirectoryInfo(root).EnumerateFiles("summary.json", options))
            {
                var dir = file.Directory!;
                if (series != null && dir.Parent?.Name != series) continue;
                try
                {
                    if (dir.Name.Length < 16 || file.Length > MatchReview.MaxBytes ||
                        !DateTime.TryParseExact(dir.Name[..15], "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal, out var started)) continue;
                    using var input = file.OpenRead();
                    var report = JsonSerializer.Deserialize<MatchReport>(input, MatchReview.Json);
                    if (MatchReview.Valid(report) && dir.Parent?.Name == report!.SeriesId && dir.Name[16..] == report.MatchId)
                        entries.Add(new(report, started, Path.Combine(dir.FullName, "events.jsonl")));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return entries.OrderByDescending(g => g.Started).ThenByDescending(g => g.Report.Game).ToArray();
    }
}
