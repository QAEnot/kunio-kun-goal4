using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Content.Statistics;

/// <summary>Client-only pictures of one series. One writer during play, one reader on the results screen.</summary>
public sealed class SeriesHighlights : IDisposable
{
    public readonly record struct Goal(int Game, long Step, bool Shootout, int Frames);
    public readonly record struct Picture(int Width, int Height, byte[] Rgb);
    private readonly record struct Location(long Offset, int Width, int Height);
    private readonly List<(Goal Goal, Location[] Frames)> _clips = new();
    private FileStream? _file;
    private Task _writer = Task.CompletedTask;
    private bool _disposed;
    public string? Error { get; private set; }

    public int Count { get { _writer.GetAwaiter().GetResult(); return _clips.Count; } }
    public Goal this[int index] { get { _writer.GetAwaiter().GetResult(); return _clips[index].Goal; } }

    // Avoid retaining hundreds of uncompressed frames per goal. Never queue a second
    // batch behind a slow disk. Finish the previous write before handing off another.
    public void Add(Goal goal, Func<int, Picture> picture)
    {
        if (goal.Frames is < 1 or > GoalReplay.Capacity) throw new ArgumentOutOfRangeException(nameof(goal));
        _writer.GetAwaiter().GetResult();
        if (_disposed || Error != null) return;
        _writer = Task.Run(() =>
        {
            try
            {
                _file ??= new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()),
                    FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);
                _file.Position = _file.Length;
                var frames = new Location[goal.Frames];
                for (int i = 0; i < frames.Length; i++)
                {
                    Picture p = picture(i);
                    frames[i] = new Location(_file.Position, p.Width, p.Height);
                    using var output = new DeflateStream(_file, CompressionLevel.Fastest, true);
                    output.Write(p.Rgb, 0, checked(p.Width * p.Height * 3));
                }
                _file.Flush();
                _clips.Add((goal, frames));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Error = e.Message;
            }
        });
    }

    /// <summary>After the recorder has stopped, remove the unfinished game's goals, including shootouts.</summary>
    public void DiscardGame(int game)
    {
        _writer.GetAwaiter().GetResult();
        int at = _clips.FindIndex(clip => clip.Goal.Game == game);
        if (at < 0) return;
        long offset = _clips[at].Frames[0].Offset;
        bool tail = _clips.FindLastIndex(clip => clip.Goal.Game != game) < at;
        _clips.RemoveAll(clip => clip.Goal.Game == game);
        if (!tail || _file == null) return;
        try { _file.SetLength(offset); }
        catch (IOException e) { Error = e.Message; }
    }

    public Picture Read(int clip, int frame, byte[] buffer)
    {
        _writer.GetAwaiter().GetResult();
        var location = _clips[clip].Frames[frame];
        int length = location.Width * location.Height * 3;
        if (buffer.Length != length) buffer = new byte[length];
        _file!.Position = location.Offset;
        using var input = new DeflateStream(_file, CompressionMode.Decompress, true);
        input.ReadExactly(buffer);
        return new Picture(location.Width, location.Height, buffer);
    }

    public void Dispose()
    {
        _disposed = true;
        _writer.GetAwaiter().GetResult();
        _file?.Dispose();
        _clips.Clear();
    }
}

/// <summary>One source frame every two console frames. The last picture stays addressable when playback finishes.</summary>
public sealed class HighlightPlayer
{
    public const int FramesPerSecond = 60 / 2;
    private double _elapsed;
    private readonly SeriesHighlights _series;
    public int Count { get; }
    public int Clip { get; private set; }
    public int Frame => Math.Min((int)_elapsed, Goal.Frames - 1);
    public SeriesHighlights.Goal Goal => _series[Clip];
    public bool Paused { get; set; }
    public bool Finished { get; private set; }

    public HighlightPlayer(SeriesHighlights series)
    {
        _series = series;
        Count = series.Count;
        if (Count == 0) throw new ArgumentException("Empty series.", nameof(series));
    }

    public void Move(int direction)
    {
        Clip = Math.Clamp(Clip + direction, 0, Count - 1);
        _elapsed = 0;
        Finished = false;
    }

    public void Advance(double seconds)
    {
        if (Paused || Finished) return;
        _elapsed += seconds * FramesPerSecond;
        while (_elapsed >= Goal.Frames)
        {
            if (Clip + 1 == Count) { Finished = true; break; }
            _elapsed -= Goal.Frames;
            Clip++;
        }
    }
}
