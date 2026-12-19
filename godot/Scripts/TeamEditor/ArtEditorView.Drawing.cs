using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kunio.Client.TeamEditor;

public partial class ArtEditorView
{
    private SpinBox _brush = null!;
    private HBoxContainer _brushRow = null!, _selectionRow = null!;
    private Button _copyPixels = null!, _pastePixels = null!, _flipH = null!, _flipV = null!, _erasePixels = null!;
    private sealed record Fragment(Vector2I Size, byte[] Pixels);
    private sealed class PixelClipboard { public Fragment? Content; }
    private PixelClipboard _clipboard = new();
    internal Rect2I Selection { get; private set; }
    internal bool Pasting { get; private set; }
    internal bool HasSelection => Selection.HasArea();
    internal bool IsShape => Current is Tool.Line or Tool.Rectangle or Tool.Ellipse;
    internal bool Inside(int k) => (uint)k < PictureWidth * PictureHeight;
    internal Vector2I Point(int k) => new(k % PictureWidth, k / PictureWidth);
    private bool InBounds(Vector2I p) => (uint)p.X < PictureWidth && (uint)p.Y < PictureHeight;
    private int Index(Vector2I p) => p.Y * PictureWidth + p.X;

    internal int InkIndex(int ink) => ink == 0 ? 0 : Offset + ink;
    internal int BrushWidth => Current is Tool.Pencil or Tool.Eraser || IsShape ? (int)_brush.Value : 1;
    internal void ChangeZoom(int size)
    {
        _closeUp.SetPressedNoSignal(false);
        _zoom.SetValueNoSignal(Math.Clamp(size, 2, 32));
        Redraw();
    }

    private Button _clearFrame = null!;
    private CheckBox _previousGhost = null!, _nextGhost = null!;
    private HSlider _alpha = null!;
    private byte[]? _before, _after;

    private void BuildFrameTools(Container row)
    {
        _clearFrame = Button(row, "editor.art.reset_frame", ClearFrame);
    }

    private void BuildOnion(Container box)
    {
        var row = Put(box, new HBoxContainer());
        _previousGhost = Put(row, new CheckBox { Text = T("before"), TooltipText = T("onion") });
        _previousGhost.Modulate = new Color("81deff");
        _nextGhost = Put(row, new CheckBox { Text = T("after"), TooltipText = T("onion") });
        _nextGhost.Modulate = new Color("ffaf88");
        _alpha = Put(row, new HSlider { MinValue = 5, MaxValue = 90, Value = 45,
            CustomMinimumSize = new Vector2(90, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TooltipText = T("opacity") });
        _previousGhost.Toggled += _ => _canvas.QueueRedraw();
        _nextGhost.Toggled += _ => _canvas.QueueRedraw();
        _alpha.ValueChanged += _ => _canvas.QueueRedraw();
    }

    internal void SetNeighbours(byte[]? previous, byte[]? next)
    {
        _before = previous;
        _after = next;
        _previousGhost.Disabled = previous == null;
        _nextGhost.Disabled = next == null;
        _canvas.QueueRedraw();
    }

    internal Color Ghost(Color color, int k, int v)
    {
        if (!_frameMode) return color;
        bool before = _before != null && _previousGhost.ButtonPressed && _before[k] != 0 && _before[k] != (v & 15);
        bool after = _after != null && _nextGhost.ButtonPressed && _after[k] != 0 && _after[k] != (v & 15);
        if (!before && !after) return color;
        float alpha = (float)_alpha.Value * (v == 0 ? 0.01f : 0.004f);
        if (before) color = color.Lerp(Colour(InkIndex(_before![k])).Lerp(_previousGhost.Modulate, 0.68f), alpha);
        if (after) color = color.Lerp(Colour(InkIndex(_after![k])).Lerp(_nextGhost.Modulate, 0.68f), alpha);
        return color;
    }

    private void BuildOptions(Container row)
    {
        _brushRow = Put(row, new HBoxContainer());
        Put(_brushRow, new Label { Text = T("size") });
        _brush = Put(_brushRow, new SpinBox { MinValue = 1, MaxValue = 9, Value = 1, Step = 1, Suffix = "px" });
        _selectionRow = Put(row, new HBoxContainer());
        _copyPixels = Button(_selectionRow, "editor.art.copy_area", CopyArea);
        _pastePixels = Button(_selectionRow, "editor.art.paste_area", BeginPaste);
        _flipH = Button(_selectionRow, "editor.art.flip_x", () => Flip(true));
        _flipV = Button(_selectionRow, "editor.art.flip_y", () => Flip(false));
        _erasePixels = Button(_selectionRow, "editor.art.erase_area", EraseArea);
        _copyPixels.TooltipText = "Ctrl+C";
        _pastePixels.TooltipText = "Ctrl+V";
        _flipH.TooltipText = T("mirror_x");
        _flipV.TooltipText = T("mirror_y");
        _erasePixels.TooltipText = "Delete";
    }

    private void UpdateOptions()
    {
        _brushRow.Visible = Current is Tool.Pencil or Tool.Eraser || IsShape;
        _brush.Editable = CanPaint;
        _selectionRow.Visible = Current == Tool.Select;
        _copyPixels.Disabled = _erasePixels.Disabled = _flipH.Disabled = _flipV.Disabled = !CanPaint || !HasSelection || Pasting;
        _pastePixels.Disabled = !CanPaint || _clipboard.Content == null || Pasting;
        _hint.Text = !CanPaint ? BaseHint() : Pasting ? T("drop") : Current switch
        {
            Tool.Replace => T("replace_hint"),
            Tool.Select => T(HasSelection ? "move_hint" : "select_hint"),
            Tool.Ellipse or Tool.Rectangle => T("square_hint"),
            _ => BaseHint()
        };
        if (_frameMode) _clearFrame.Disabled = !CanPaint;
    }

    // One history entry per gesture. Resolve repeated head tiles before writing any pixels.
    private void CommitPixels(Dictionary<int, int> changes, bool stroke = false)
    {
        if (!CanPaint) return;
        var writes = new Dictionary<int, int>();
        foreach (var (k, slot) in changes)
        {
            if (!Inside(k) || !OpenPixel(k)) continue;
            int pixel = _frameMode || Emblem ? k : _cell!.Head[k];
            // A linked tile may be both the cleared source and the visible destination of a move.
            if (slot == 0 && writes.ContainsKey(pixel)) continue;
            writes[pixel] = slot;
        }
        bool opened = false;
        foreach (var (i, slot) in writes)
        {
            int old = _frameMode ? FramePixels![i] : Emblem ? Art!.Emblem[i]
                : Art!.HeadPixel(Character, i >> 6, i >> 3 & 7, i & 7);
            if (old == slot) continue;
            if (!opened && !_inStroke) Push();
            opened = true;
            if (_frameMode) FramePixels![i] = (byte)slot;
            else if (Emblem) Art!.Emblem[i] = (byte)slot;
            else Art!.SetHeadPixel(Character, i >> 6, i >> 3 & 7, i & 7, slot);
        }
        if (!opened) return;
        bool first = !_inStroke;
        _inStroke = stroke;
        ArtDirty = true;
        RedrawPicture();
        if (!first) return;
        UpdateTools();
        Changed?.Invoke();
    }

    internal static Rect2I Box(Vector2I a, Vector2I b) =>
        new(a.Min(b), (a - b).Abs() + Vector2I.One);

    // Rasterise into an overlay used by both the drag preview and the final commit.
    internal Dictionary<int, int> Shape(Vector2I a, Vector2I b, bool square)
    {
        int size = (int)_brush.Value, colour = Current == Tool.Eraser ? 0 : Slot;
        var result = new Dictionary<int, int>();
        void Stamp(int x, int y)
        {
            for (int dy = 0; dy < size; dy++)
                for (int dx = 0; dx < size; dx++)
                {
                    var p = new Vector2I(x + dx - size / 2, y + dy - size / 2);
                    if (InBounds(p) && OpenPixel(Index(p))) result[Index(p)] = colour;
                }
        }
        if (square && Current is Tool.Rectangle or Tool.Ellipse)
        {
            var delta = b - a;
            int side = Math.Min(Math.Abs(delta.X), Math.Abs(delta.Y));
            b = a + delta.Sign() * side;
        }
        var rect = Box(a, b);
        int x0 = rect.Position.X, y0 = rect.Position.Y, x1 = rect.End.X - 1, y1 = rect.End.Y - 1;
        if (Current == Tool.Rectangle)
        {
            for (int x = x0; x <= x1; x++) { Stamp(x, y0); Stamp(x, y1); }
            for (int y = y0; y <= y1; y++) { Stamp(x0, y); Stamp(x1, y); }
        }
        else if (Current == Tool.Ellipse && x0 != x1 && y0 != y1)
        {
            // Trace both axes so steep or flat segments stay connected.
            static int Inset(int offset, int span, int across)
            {
                double d = 2.0 * offset / span - 1;
                return (int)Math.Round(across * (1 - Math.Sqrt(Math.Max(0, 1 - d * d))) / 2);
            }
            for (int x = x0; x <= x1; x++)
            {
                int i = Inset(x - x0, x1 - x0, y1 - y0);
                Stamp(x, y0 + i); Stamp(x, y1 - i);
            }
            for (int y = y0; y <= y1; y++)
            {
                int i = Inset(y - y0, y1 - y0, x1 - x0);
                Stamp(x0 + i, y); Stamp(x1 - i, y);
            }
        }
        else
        {
            int n = Math.Max(1, Math.Max(x1 - x0, y1 - y0));
            for (int j = 0; j <= n; j++)
                Stamp(a.X + Mathf.RoundToInt((float)(b.X - a.X) * j / n), a.Y + Mathf.RoundToInt((float)(b.Y - a.Y) * j / n));
        }
        return result;
    }

    internal void PaintSegment(int from, int to) => CommitPixels(Shape(Point(from), Point(to), false), stroke: true);
    internal void DrawShape(Vector2I a, Vector2I b, bool square) => CommitPixels(Shape(a, b, square));

    internal void ResetSelection()
    {
        _canvas.EndStroke();
        Selection = default;
        CancelPaste();
    }

    internal void CancelPaste()
    {
        Pasting = false;
        _canvas.QueueRedraw();
        UpdateOptions();
    }

    internal void SelectArea(Rect2I rect)
    {
        Selection = rect.Intersection(new Rect2I(0, 0, PictureWidth, PictureHeight));
        CancelPaste();
    }

    private Fragment ReadArea()
    {
        var size = Selection.Size;
        byte[] pixels = new byte[size.X * size.Y];
        for (int i = 0; i < pixels.Length; i++)
        {
            int k = Index(Selection.Position + new Vector2I(i % size.X, i / size.X));
            if (OpenPixel(k)) pixels[i] = (byte)(IndexAt(k) & 15);
        }
        return new Fragment(size, pixels);
    }

    internal void CopyArea()
    {
        if (!CanPaint || !HasSelection || Pasting) return;
        _clipboard.Content = ReadArea();
        UpdateOptions();
    }

    internal void BeginPaste()
    {
        if (!CanPaint || _clipboard.Content == null) return;
        SelectTool(Tool.Select);
        Pasting = true;
        UpdateOptions();
    }

    internal Vector2I PasteSize => _clipboard.Content?.Size ?? default;

    private Dictionary<int, int> ClearArea()
    {
        var changes = new Dictionary<int, int>();
        for (int y = Selection.Position.Y; y < Selection.End.Y; y++)
            for (int x = Selection.Position.X; x < Selection.End.X; x++)
                changes[y * PictureWidth + x] = 0;
        return changes;
    }

    internal void EraseArea()
    {
        if (CanPaint && HasSelection && !Pasting) CommitPixels(ClearArea());
    }

    // An opaque pixel may never disappear into the protected body or fall off the canvas.
    internal Dictionary<int, int>? Placement(Vector2I position, bool flipX = false, bool flipY = false)
    {
        var piece = Pasting ? _clipboard.Content : HasSelection ? ReadArea() : null;
        if (piece == null) return null;
        var changes = Pasting ? new Dictionary<int, int>() : ClearArea();
        var size = piece.Size;
        for (int i = 0; i < piece.Pixels.Length; i++)
        {
            if (piece.Pixels[i] == 0) continue;
            int x = i % size.X, y = i / size.X;
            var target = position + new Vector2I(flipX ? size.X - 1 - x : x, flipY ? size.Y - 1 - y : y);
            if (!InBounds(target) || !OpenPixel(Index(target))) return null;
            changes[Index(target)] = piece.Pixels[i];
        }
        return changes;
    }

    internal bool Place(Vector2I position, bool flipX = false, bool flipY = false)
    {
        if (!CanPaint) return false;
        var changes = Placement(position, flipX, flipY);
        if (changes == null) { _info.Text = T("outside"); return false; }
        var size = Pasting ? PasteSize : Selection.Size;
        CommitPixels(changes);
        SelectArea(new Rect2I(position, size));
        return true;
    }

    internal void Flip(bool horizontal)
    {
        if (HasSelection && !Pasting) Place(Selection.Position, horizontal, !horizontal);
    }
}
