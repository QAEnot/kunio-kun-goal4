using System;
using System.Linq;
using Godot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private enum PixelSource { Animation, Fans, Tile, Commentator }
    private Action<StadiumAnimation>? _applyPortrait;
    private int _previewRate = 60;
    private Control _frameControls = null!;
    private PixelSource _pixelSource;
    private Control[] _animationControls = [];
    private StadiumAnimation? _originalPixels;

    internal void EditPortrait(StadiumAnimation clip, int rate, Action<StadiumAnimation> apply)
    {
        _clip = clip.Copy();
        _previewRate = rate;
        _applyPortrait = apply;
        BeginPixels(PixelSource.Commentator, 0);
    }
    private void BeginPixels(PixelSource source, int index)
    {
        _pixelSource = source;
        _originalPixels = source == PixelSource.Animation ? null : _clip;
        foreach (var control in _animationControls) control.Visible = source == PixelSource.Animation;
        bool portrait = source == PixelSource.Commentator;
        if (!portrait) { _previewRate = 60; _applyPortrait = null; }
        _frameControls.Visible = _loopMode.Visible = source == PixelSource.Animation || portrait;
        _activation.Visible = source == PixelSource.Animation;
        _duration.TooltipText = L($"{_previewRate} тактов в секунду", $"{_previewRate} ticks per second");
        _clipWindow!.Title = source switch
        {
            PixelSource.Fans => L("Болельщики • 12 × 14", "Supporters • 12 × 14"),
            PixelSource.Tile => L("Тайл • 8 × 8", "Tile • 8 × 8"),
            PixelSource.Commentator => L("Комментатор • 20 × 22", "Commentator • 20 × 22"),
            _ => L("Редактор анимации", "Animation editor")
        };
        _past.Clear();
        _future.Clear();
        _markedCels.Clear();
        _scaleClip.Selected = 0;
        _drawing.Tool = _paintTool.Selected = 0;
        _celIndex = _rangeStart = index;
        _drawing.Mark(null);
        SyncTimeline();
        _playClip.ButtonPressed = source != PixelSource.Tile;
        _clipWindow.PopupCenteredClamped(new Vector2I(964, 686), 0.96f);
    }

    private void OpenFanPixels()
    {
        if (SelectedObject is not { Locked: false, Crowd.Enabled: true } item) return;
        StopCrowd();
        StopScene();
        StopSound();
        _play.ButtonPressed = false;
        _clip = new StadiumAnimation(12, 14, Frames.Select(f =>
            new StadiumCel(f.Ticks, item.FanPixels(f).AsMemory(0, 168))).ToArray());
        BeginPixels(PixelSource.Fans, _frameIndex);
    }

    private void OpenTilePixels()
    {
        if (!_maps.TryGetValue((FieldSurface)_surface.Selected, out var map)) return;
        StopScene();
        StopSound();
        _play.ButtonPressed = false;
        var pixels = new byte[64];
        for (int i = 0; i < pixels.Length; i++)
        {
            int k = TileStart + i / 8 * 512 + i % 8;
            pixels[i] = _draft.Tiles[k] == 0 ? (byte)(map.Atlas[k] + 1) : _draft.Tiles[k];
        }
        _clip = new StadiumAnimation(8, 8, [new StadiumCel(6, pixels)]);
        BeginPixels(PixelSource.Tile, 0);
    }

    // Zero restores the underlying tile or pose. Leave untouched defaults linked to their source.
    private void ApplyFixedPixels()
    {
        var original = _originalPixels!;
        if (_pixelSource == PixelSource.Tile)
        {
            var pixels = CurrentCel.Pixels.Span;
            bool changed = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i] == original.Frames[0].Pixels.Span[i]) continue;
                int k = TileStart + i / 8 * 512 + i % 8;
                if (_draft.Tiles[k] == pixels[i]) continue;
                if (!changed) Snapshot();
                changed = true;
                _draft.Tiles[k] = pixels[i];
            }
            if (changed) { Edit(); _grid.QueueRedraw(); }
        }
        else
        {
            var frames = Frames.ToArray();
            bool changed = false;
            for (int i = 0; i < frames.Length; i++)
            {
                var old = original.Frames[i].Pixels.Span;
                var pixels = _clip.Frames[i].Pixels.Span;
                if (old.SequenceEqual(pixels)) continue;
                var paint = frames[i].Paint?.Pixels.ToArray() ?? new byte[168];
                for (int j = 0; j < paint.Length; j++)
                    if (old[j] != pixels[j]) paint[j] = pixels[j];
                if (frames[i].Paint != null && frames[i].Paint!.Pixels.Span.SequenceEqual(paint)) continue;
                var overlay = paint.Any(p => p != 0) ? new StadiumPicture(12, 14, paint) : null;
                if (overlay == null && frames[i].Paint == null) continue;
                frames[i] = frames[i] with { Paint = overlay };
                changed = true;
            }
            if (changed)
            {
                _frameIndex = _celIndex;
                SetFrames(frames);
                _fanGrid.QueueRedraw();
            }
        }
        _clipWindow!.Hide();
    }
}
