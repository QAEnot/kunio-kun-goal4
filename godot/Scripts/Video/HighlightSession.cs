using Kunio.Game.Content.Statistics;

namespace Kunio.Client.Video;

/// <summary>Separate lifetimes for a room and an offline series, including games ending in a draw.</summary>
internal sealed class HighlightSession
{
    internal static readonly HighlightSession Local = new(), Room = new();
    private SeriesHighlights? _series;
    private bool _reported;
    public SeriesHighlights? Available
    {
        get
        {
            bool recorded = _series is { Count: > 0 };
            if (!_reported && _series?.Error is { } error)
            {
                _reported = true;
                Godot.GD.PrintErr($"Cannot store goal highlights: {error}");
            }
            return recorded ? _series : null;
        }
    }

    internal SeriesHighlights? Start(PpuFrameSource source, NesPalette? palette, int game, bool enabled, int rollbackFrames = 0)
    {
        if (game == 1 || !enabled) Clear();
        if (enabled && palette != null)
            source.RecordGoals(_series ??= new(), palette, game, rollbackFrames);
        return _series;
    }

    internal void DiscardGame(int game) => _series?.DiscardGame(game);

    internal void Clear()
    {
        _series?.Dispose();
        _series = null;
        _reported = false;
    }
}
