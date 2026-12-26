using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private readonly HashSet<int> _markedCels = new();
    private StadiumPatch[] _clipboard = [];
    private readonly CheckBox _skipEmpty = new();
    private Button _pastePixels = null!, _unmark = null!;
    private int _rangeStart;
    private readonly OptionButton _paintTool = Choice();

    private int[] Targets => _markedCels.Append(_celIndex).Distinct().Order().ToArray();
    private static StadiumPatch Crop(StadiumPatch image, Rect2I r) =>
        image.Crop(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y);

    private StadiumPatch ImageOf(int i) => new(_clip.Width, _clip.Height, _clip.Frames[i].Pixels.Span);

    private void BuildPixelTools(Node body)
    {
        var row = Row(body);
        AddButton(row, L("Копировать", "Copy"), CopyPixels).TooltipText = "Ctrl+C";
        AddButton(row, L("Вырезать", "Cut"), CutPixels).TooltipText = "Ctrl+X";
        _pastePixels = AddButton(row, L("Вставить", "Paste"), StartPaste);
        _pastePixels.TooltipText = "Ctrl+V";
        _skipEmpty.Text = L("Без фона", "Skip clear");
        _skipEmpty.TooltipText = L("Пропускать прозрачные пиксели при вставке", "Ignore transparent pixels on paste");
        _skipEmpty.Toggled += on => { _drawing.SkipTransparent = on; _drawing.QueueRedraw(); };
        row.AddChild(_skipEmpty);
        _unmark = AddButton(row, L("Снять рамку", "Deselect"), () => _drawing.Mark(null));
        AddButton(row, L("Все кадры", "All frames"), MarkAll);
        AddButton(row, L("Один кадр", "Single frame"), () => PickCel(_celIndex, false, false));
        _drawing.Commit = PaintMask;
        _drawing.Flood = (p, ink) =>
        {
            var local = p - _drawing.Region.Position;
            EditRegion(patch => patch.Fill(local.X, local.Y, ink));
        };
        _drawing.Place = PastePixels;
        _drawing.Refresh = PixelStatus;
    }

    private void PixelStatus()
    {
        _pastePixels.Disabled = _clipboard.Length == 0;
        _unmark.Disabled = _drawing.Selection == null && !_drawing.Pasting;
        if (_drawing.Pasting)
        {
            _clipStatus.Text = L("ЛКМ — вставить, ПКМ или Esc — отменить", "Left to paste, right or Esc to cancel");
            return;
        }
        var r = _drawing.Selection;
        _clipStatus.Text = $"{_clip.Width} × {_clip.Height}   •   " +
            L($"Кадр {_celIndex + 1} из {_clip.Frames.Length}", $"Frame {_celIndex + 1} of {_clip.Frames.Length}") +
            (Targets.Length > 1 ? L($"   •   Выбрано {Targets.Length}", $"   •   Selected {Targets.Length}") : "") +
            (r == null ? $"   •   {CurrentCel.Ticks * 1000 / _previewRate} ms" : $"   •   {r.Value.Position}   {r.Value.Size.X} × {r.Value.Size.Y}");
    }

    private bool PixelKey(InputEventKey key)
    {
        if (key.Keycode == Key.Escape)
        {
            if (_drawing.Pasting) _drawing.Mark(_drawing.Selection);
            else if (_drawing.Selection != null) _drawing.Mark(null);
            else _clipWindow!.Hide();
            return true;
        }
        if (_clipWindow!.GuiGetFocusOwner() is LineEdit or TextEdit || key.AltPressed) return false;
        var code = key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode;
        if (!key.CtrlPressed && !key.MetaPressed)
        {
            if (code == Key.Delete) { ClearPixels(); return true; }
            int tool = code switch { Key.B => 0, Key.E => 1, Key.G => 2, Key.M => 3, _ => -1 };
            if (tool < 0) return false;
            _drawing.Tool = _paintTool.Selected = tool;
            _drawing.Mark(_drawing.Selection);
            return true;
        }
        switch (code)
        {
            case Key.Z when key.ShiftPressed: ClipHistory(_future, _past); break;
            case Key.Z: ClipHistory(_past, _future); break;
            case Key.Y: ClipHistory(_future, _past); break;
            case Key.C: CopyPixels(); break;
            case Key.X: CutPixels(); break;
            case Key.V: StartPaste(); break;
            case Key.A: _drawing.Mark(new Rect2I(0, 0, _clip.Width, _clip.Height)); break;
            case Key.D: _drawing.Mark(null); break;
            default: return false;
        }
        return true;
    }

    private void MarkAll()
    {
        _markedCels.UnionWith(Enumerable.Range(0, _clip.Frames.Length));
        SelectCel(_celIndex);
    }

    private void PickCel(int index, bool control, bool shift)
    {
        if (shift)
        {
            if (!control) _markedCels.Clear();
            _markedCels.UnionWith(Enumerable.Range(Math.Min(index, _rangeStart), Math.Abs(index - _rangeStart) + 1));
        }
        else
        {
            if (!control) _markedCels.Clear();
            else
            {
                _markedCels.Add(_celIndex);
                if (!_markedCels.Add(index) && _markedCels.Count > 1)
                {
                    _markedCels.Remove(index);
                    index = _markedCels.Contains(_celIndex) ? _celIndex : _markedCels.Min();
                }
            }
            _rangeStart = index;
        }
        SelectCel(index);
    }

    // The preview is independent of the frame selection. Commit all targets together.
    private void EditPixels(Func<StadiumPatch, int, StadiumPatch> edit)
    {
        var frames = _clip.Frames.ToArray();
        int w = _clip.Width, h = _clip.Height, ordinal = 0;
        bool changed = false;
        foreach (int i in Targets)
        {
            var next = edit(ImageOf(i), ordinal++);
            w = next.Width;
            h = next.Height;
            if (w == _clip.Width && h == _clip.Height && next.Pixels.Span.SequenceEqual(frames[i].Pixels.Span)) continue;
            frames[i] = new StadiumCel(frames[i].Ticks, next.Pixels);
            changed = true;
        }
        if (changed) ChangeClip(_clip with { Width = w, Height = h, Frames = frames }, _celIndex);
    }

    private void PaintMask(bool[] mask, byte ink) => EditPixels((image, _) =>
    {
        var data = image.Pixels.ToArray();
        for (int i = 0; i < mask.Length; i++) if (mask[i]) data[i] = ink;
        return new StadiumPatch(image.Width, image.Height, data);
    });

    private void EditRegion(Func<StadiumPatch, StadiumPatch> edit)
    {
        var r = _drawing.Region;
        EditPixels((image, _) => image.Paste(r.Position.X, r.Position.Y, edit(Crop(image, r))));
    }

    private static StadiumPatch Blank(StadiumPatch area) =>
        new(area.Width, area.Height, new byte[area.Width * area.Height]);

    private void ClearPixels() => EditRegion(Blank);
    private void CutPixels() { CopyPixels(); ClearPixels(); }

    private void CopyPixels()
    {
        _clipboard = Targets.Select(i => Crop(ImageOf(i), _drawing.Region)).ToArray();
        _drawing.Mark(_drawing.Selection);
        _clipStatus.Text = L("Скопировано кадров", "Frames copied") +
            $"   {_clipboard.Length}   •   {_clipboard[0].Width} × {_clipboard[0].Height}";
    }

    private void StartPaste()
    {
        if (_clipboard.Length == 0) return;
        var targets = Targets;
        var block = _clipboard[0];
        if (block.Width > _clip.Width || block.Height > _clip.Height)
        {
            _clipStatus.Text = L("Фрагмент больше холста", "Clipboard exceeds canvas size");
            return;
        }
        if (_clipboard.Length != 1 && targets.Length != _clipboard.Length)
        {
            _clipStatus.Text = L($"Для вставки выделите столько же кадров ({_clipboard.Length})", $"Select {_clipboard.Length} frames to paste");
            return;
        }
        _drawing.PreviewPaste(_clipboard[_clipboard.Length == 1 ? 0 : Array.IndexOf(targets, _celIndex)]);
    }

    private void PastePixels(Vector2I at)
    {
        EditPixels((image, n) => image.Paste(at.X, at.Y, _clipboard[_clipboard.Length == 1 ? 0 : n], _skipEmpty.ButtonPressed));
        _drawing.Mark(new Rect2I(at.X, at.Y, _clipboard[0].Width, _clipboard[0].Height));
    }

    private void RotatePixels(PixelTurn direction)
    {
        var r = _drawing.Region;
        int w = r.Size.Y, h = r.Size.X;
        bool full = r.Size == new Vector2I(_clip.Width, _clip.Height);
        if (full && _pixelSource == PixelSource.Animation && Targets.Length == _clip.Frames.Length &&
            StadiumAnimation.Fits(w, h, _clip.Frames.Length))
        {
            EditPixels((image, _) => image.Turn(direction));
            return;
        }
        if (w > _clip.Width || h > _clip.Height)
        {
            _clipStatus.Text = _pixelSource == PixelSource.Animation && Targets.Length < _clip.Frames.Length
                ? L("Выделите меньшую область или поверните все кадры", "Select a smaller area or rotate all frames")
                : L("После поворота фрагмент не поместится. Уменьшите выделение.", "Rotated area too large. Select a smaller area.");
            return;
        }
        var at = r.Position.Min(new Vector2I(_clip.Width - w, _clip.Height - h));
        EditPixels((image, _) =>
        {
            var patch = Crop(image, r);
            return image.Paste(r.Position.X, r.Position.Y, Blank(patch)).Paste(at.X, at.Y, patch.Turn(direction));
        });
        if (!full) _drawing.Mark(new Rect2I(at.X, at.Y, w, h));
    }
}
