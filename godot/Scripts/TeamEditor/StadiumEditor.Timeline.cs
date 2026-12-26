using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private StadiumCel CurrentCel => _clip.Frames[_celIndex];
    private enum ClipFile { Sequence, Append, Replace, Sheet, Export }

    private void BuildClipFiles(Node row)
    {
        ClipFile op = ClipFile.Sequence;
        var dialog = new FileDialog { Access = FileDialog.AccessEnum.Filesystem, Filters = ["*.png ; PNG"] };
        _clipWindow!.AddChild(dialog);
        void Open(ClipFile action, string title)
        {
            op = action;
            dialog.Title = title;
            dialog.FileMode = action switch
            {
                ClipFile.Export => FileDialog.FileModeEnum.SaveFile,
                ClipFile.Sequence or ClipFile.Append => FileDialog.FileModeEnum.OpenFiles,
                _ => FileDialog.FileModeEnum.OpenFile
            };
            if (action == ClipFile.Export) dialog.CurrentFile = $"animation-{_clip.Frames.Length}.png";
            dialog.PopupCenteredRatio(0.85f);
        }
        void FileButton(string ru, string en, ClipFile action)
        {
            string label = L(ru, en);
            AddButton(row, label, () => Open(action, label));
        }
        void ProcessFiles(string[] paths)
        {
            try
            {
                if (op == ClipFile.Export)
                {
                    if (!paths[0].EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("PNG");
                    var (png, cols) = ExportClip();
                    File.WriteAllBytes(paths[0], png);
                    _clipStatus.Text = L("Сохранён лист PNG", "Saved PNG sheet") + $"   {cols} × {_clip.Frames.Length / cols}";
                    return;
                }
                var ordered = paths.OrderBy(path => Regex.Replace(Path.GetFileName(path), "[0-9]+", m => m.Value.PadLeft(10, '0')),
                    StringComparer.OrdinalIgnoreCase).ToArray();
                ImportClip(op, ordered.Length, i =>
                {
                    if (new FileInfo(ordered[i]).Length > MaxPng) throw new InvalidDataException("PNG > 4 MiB");
                    return File.ReadAllBytes(ordered[i]);
                });
            }
            catch (Exception e) when (StadiumLibrary.FileError(e)) { _clipStatus.Text = e.Message; }
        }
        dialog.FilesSelected += paths => { if (op is ClipFile.Sequence or ClipFile.Append) ProcessFiles(paths); };
        dialog.FileSelected += path => { if (op is not (ClipFile.Sequence or ClipFile.Append)) ProcessFiles([path]); };
        FileButton("Серия PNG…", "Sequence…", ClipFile.Sequence);
        FileButton("+ PNG…", "+ PNG…", ClipFile.Append);
        FileButton("Заменить кадр", "Replace frame", ClipFile.Replace);
        row.AddChild(_columns);
        row.AddChild(new Label { Text = "×" });
        row.AddChild(_rows);
        _columns.TooltipText = L("Столбцы на листе PNG", "PNG sheet columns");
        _rows.TooltipText = L("Строки на листе PNG", "PNG sheet rows");
        FileButton("Лист PNG…", "Sheet…", ClipFile.Sheet);
        FileButton("Экспорт PNG", "Export PNG", ClipFile.Export);
    }

    private (byte[] Png, int Columns) ExportClip()
    {
        int n = _clip.Frames.Length;
        int columns = (int)_columns.Value;
        if (n % columns != 0 || columns * _clip.Width > 4096 || n / columns * _clip.Height > 4096 ||
            columns * (int)_rows.Value != n) columns = _clip.Width * n <= 4096 ? n : 1;
        _columns.Value = columns;
        _rows.Value = n / columns;
        return (EncodePng(_clip.Sheet(columns), _clip.Width * columns, _clip.Height * (n / columns)), columns);
    }

    private void ImportClip(ClipFile op, int count, Func<int, byte[]> read)
    {
        bool append = op == ClipFile.Append, replace = op == ClipFile.Replace;
        int total = count + (append ? _clip.Frames.Length : 0);
        if (count < 1 || total > StadiumAnimation.Limit) throw new InvalidDataException(L("Максимум 32 кадра", "Up to 32 frames"));
        var frames = append ? _clip.Frames.ToList() : new List<StadiumCel>();
        int w = _clip.Width, h = _clip.Height;
        for (int i = 0; i < count; i++)
        {
            var (size, pixels) = DecodePng(read(i), false, animation: true);
            if (op == ClipFile.Sheet)
            {
                var clip = StadiumAnimation.FromSheet(size.X, size.Y, pixels, (int)_columns.Value, (int)_rows.Value, CurrentCel.Ticks);
                ChangeClip(clip with { Mode = _clip.Mode, Trigger = _clip.Trigger }, 0);
                return;
            }
            if (!append && !replace && i == 0) { w = size.X; h = size.Y; }
            if (size.X != w || size.Y != h)
                throw new InvalidDataException(L($"Кадр {i + 1} должен быть {w} × {h}", $"Frame {i + 1} must be {w} × {h}"));
            if (!StadiumAnimation.Fits(w, h, total)) throw new InvalidDataException(L(
                "До 256 × 192 на кадр и 376832 пикселей на серию.", "Up to 256 × 192 per frame and 376832 pixels total."));
            frames.Add(new StadiumCel(CurrentCel.Ticks, pixels));
        }
        if (replace) ChangeCel(frames[0]);
        else ChangeClip(_clip with { Frames = frames.ToArray(), Width = w, Height = h }, append ? _clip.Frames.Length : 0);
    }

    private ClipState SaveClipState() => new(_clip, _celIndex, Targets, _drawing.Selection);

    private void ClipHistory(List<ClipState> from, List<ClipState> to)
    {
        if (from.Count == 0) return;
        to.Add(SaveClipState());
        var state = from[^1];
        from.RemoveAt(from.Count - 1);
        _clip = state.Clip;
        _rangeStart = _celIndex = state.Index;
        _markedCels.Clear();
        _markedCels.UnionWith(state.Targets);
        SyncTimeline();
        _drawing.Mark(state.Selection);
    }

    private void ChangeClip(StadiumAnimation clip, int index)
    {
        if (_syncClip || clip == _clip) return;
        if (!StadiumAnimation.Fits(clip.Width, clip.Height, clip.Frames.Length))
        {
            _clipStatus.Text = L("Превышен лимит пикселей или кадров.", "Frame or pixel limit exceeded.");
            return;
        }
        if (_past.Count >= 32) _past.RemoveAt(0);
        _past.Add(SaveClipState());
        if (index != _celIndex || _clip.Frames.Length != clip.Frames.Length)
        {
            _rangeStart = index;
            _markedCels.Clear();
        }
        _future.Clear();
        _clip = clip;
        _celIndex = index;
        SyncTimeline();
    }

    private void ChangeCel(StadiumCel cel)
    {
        var clip = _clip.Copy();
        clip.Frames[_celIndex] = cel;
        ChangeClip(clip, _celIndex);
    }

    private void InsertCel(bool duplicate)
    {
        var frames = _clip.Frames.ToList();
        frames.Insert(_celIndex + 1, duplicate ? CurrentCel : new StadiumCel(CurrentCel.Ticks, new byte[_clip.Width * _clip.Height]));
        ChangeClip(_clip with { Frames = frames.ToArray() }, _celIndex + 1);
    }

    private void MoveCel(int delta)
    {
        int target = _celIndex + delta;
        if ((uint)target >= _clip.Frames.Length) return;
        var clip = _clip.Copy();
        (clip.Frames[target], clip.Frames[_celIndex]) = (clip.Frames[_celIndex], clip.Frames[target]);
        ChangeClip(clip, target);
    }

    private void RemoveCel()
    {
        if (_clip.Frames.Length == 1) return;
        var frames = _clip.Frames.Where((_, i) => i != _celIndex).ToArray();
        ChangeClip(_clip with { Frames = frames }, Math.Min(_celIndex, frames.Length - 1));
    }

    private void ResizeClip()
    {
        int w = (int)_cellW.Value, h = (int)_cellH.Value;
        if (w == _clip.Width && h == _clip.Height) return;
        if (!StadiumAnimation.Fits(w, h, _clip.Frames.Length))
        {
            _clipStatus.Text = L("Слишком большой холст для этого числа кадров.", "Canvas too large for this frame count.");
            return;
        }
        var frames = _clip.Frames.Select(c =>
        {
            var pixels = new byte[w * h];
            for (int y = 0; y < _clip.Height; y++)
            for (int x = 0; x < _clip.Width; x++)
            {
                int u = x + (w - _clip.Width) / 2, v = y + (h - _clip.Height) / 2;
                if ((uint)u < w && (uint)v < h) pixels[v * w + u] = c.Pixels.Span[y * _clip.Width + x];
            }
            return new StadiumCel(c.Ticks, pixels);
        }).ToArray();
        ChangeClip(_clip with { Width = w, Height = h, Frames = frames }, _celIndex);
    }

    private void SyncTimeline()
    {
        _syncClip = true;
        _loopMode.Selected = (int)_clip.Mode;
        _activation.Selected = (int)_clip.Trigger;
        _cellW.Value = _clip.Width;
        _cellH.Value = _clip.Height;
        _undoClip.Disabled = _past.Count == 0;
        _redoClip.Disabled = _future.Count == 0;
        _cloneCel.Disabled = _newCel.Disabled = !StadiumAnimation.Fits(_clip.Width, _clip.Height, _clip.Frames.Length + 1);
        _dropCel.Disabled = _clip.Frames.Length == 1;
        _timings = _clip.Frames.Select(c => c.Ticks).ToArray();
        _thumbnailsClip.Clear();
        foreach (var old in _strip.GetChildren()) { _strip.RemoveChild(old); old.QueueFree(); }
        for (int i = 0; i < _clip.Frames.Length; i++)
        {
            int index = i;
            var icon = StadiumAnimationCanvas.Texture(_clip.Frames[i], _clip.Width, _clip.Height);
            _thumbnailsClip.Add(icon);
            var button = new Button
            {
                Text = $"{i + 1} · {_timings[i]}", ToggleMode = true, Icon = icon, ExpandIcon = true,
                TextureFilter = TextureFilterEnum.Nearest, VerticalIconAlignment = VerticalAlignment.Top,
                IconAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(82, 72)
            };
            button.TooltipText = L("Ctrl — выбор кадров, Shift — диапазон", "Ctrl to toggle, Shift for range");
            button.Pressed += () => PickCel(index, Godot.Input.IsKeyPressed(Key.Ctrl), Godot.Input.IsKeyPressed(Key.Shift));
            _strip.AddChild(button);
        }
        _syncClip = false;
        SelectCel(_celIndex);
    }

    private void SelectCel(int index)
    {
        _celIndex = index;
        _syncClip = true;
        _duration.Value = CurrentCel.Ticks;
        _beforeCel.Disabled = index == 0;
        _afterCel.Disabled = index + 1 == _clip.Frames.Length;
        for (int i = 0; i < _strip.GetChildCount(); i++)
        {
            var button = _strip.GetChild<Button>(i);
            button.SetPressedNoSignal(i == index || _markedCels.Contains(i));
            button.Text = (i == index ? "› " : "") + $"{i + 1} · {_timings[i]}";
        }
        _syncClip = false;
        Callable.From(() =>
        {
            if (_timeline.IsInsideTree() && _celIndex < _strip.GetChildCount())
                _timeline.EnsureControlVisible(_strip.GetChild<Control>(_celIndex));
        }).CallDeferred();
        _clipTime = 0;
        _previewIndex = -1;
        ShowCel();
        TickAnimation(0);
    }

    private void ShowCel()
    {
        _drawing.Zoom = _scaleClip.Selected <= 0 ? 0 : 1 << _scaleClip.Selected;
        _drawing.SetFrame(_clip, _celIndex, _onion.ButtonPressed && _celIndex > 0 ? _thumbnailsClip[_celIndex - 1] : null);
        PixelStatus();
    }

    private void TickAnimation(double delta)
    {
        if (_timings.Length == 0) return;
        if (_playClip.ButtonPressed) _clipTime += delta;
        int shown = _playClip.ButtonPressed
            ? StadiumSkin.FrameIndex((long)(_clipTime * _previewRate), _timings, (StadiumSkin.Playback)_clip.Mode) : _celIndex;
        if (shown == _previewIndex) return;
        _previewIndex = shown;
        _clipSample.Texture = _thumbnailsClip[shown];
        _timing.Text = $"  {shown + 1} / {_timings.Length}";
    }
}
