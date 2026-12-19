using System.Collections.Generic;
using Godot;
using Tool = Kunio.Client.TeamEditor.ArtEditorView.Tool;
using Kunio.Game.Content.TeamFiles;

namespace Kunio.Client.TeamEditor;

/// <summary>One indexed-pixel canvas for heads, emblems and individual skill frames.</summary>
public partial class ArtCanvas : Control
{
    private readonly ArtEditorView _view;
    private bool _down, _panning, _moving, _square;
    private int _anchor = -1;
    private Rect2I _outline;
    private Dictionary<int, int>? _preview;
    private bool _invalid;
    private Vector2? _zoomAt;
    internal bool Dragging => _down;
    private int _last = -1, _hot = -1;
    private Vector2 _origin;
    private float _size = 6;
    private static readonly Color Even = new("374257"), Odd = new("2c3548"), GridLine = new("10172746");

    public ArtCanvas(ArtEditorView view)
    {
        _view = view;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.Click;
        MouseExited += () => { if (_anchor < 0) _last = -1; Hover(-1); };
        FocusExited += EndStroke;
    }

    // Fit the unoccluded head region including blank tile pixels. Keep the transform steady during a stroke.
    internal void Fit()
    {
        if (!_view.CloseUp || _view.Art == null || _view.Image == null || _view.FrameId < 0)
        {
            var pivot = _zoomAt ?? CustomMinimumSize / 2;
            _origin = pivot - (pivot - _origin) * (_view.Zoom / _size);
            _size = _view.Zoom;
            ClampPan();
            QueueRedraw();
            return;
        }
        _origin = Vector2.Zero;
        _size = _view.Zoom;
        var head = TeamArtSheet.Layout(_view.Image, _view.Art, _view.Body, _view.Character, _view.FrameId, bodies: false);
        int w = _view.PictureWidth, h = _view.PictureHeight;
        int left = w, top = h, right = -1, bottom = -1;
        for (int k = 0; k < head.Head.Length; k++)
        {
            if (head.Head[k] < 0) continue;
            left = Mathf.Min(k % w, left);
            right = Mathf.Max(k % w, right);
            top = Mathf.Min(k / w, top);
            bottom = Mathf.Max(k / w, bottom);
        }
        if (right < 0) return;
        var space = CustomMinimumSize;
        _size = Mathf.Floor(Mathf.Min(space.X / (right - left + 3), space.Y / (bottom - top + 3)));
        _origin = (space / 2 - new Vector2(left + right + 1, top + bottom + 1) * (_size / 2)).Floor();
    }

    private void ClampPan()
    {
        float ClampAxis(float offset, float available, int pixels)
        {
            float rest = available - pixels * _size;
            return rest >= 0 ? rest / 2 : Mathf.Clamp(offset, rest, 0);
        }
        _origin = new Vector2(ClampAxis(_origin.X, CustomMinimumSize.X, _view.PictureWidth),
            ClampAxis(_origin.Y, CustomMinimumSize.Y, _view.PictureHeight)).Floor();
    }

    public override void _Draw()
    {
        float z = _size;
        DrawRect(new Rect2(Vector2.Zero, Size), EditorTheme.Background);
        if (_view.Art == null) return;
        DrawSetTransform(_origin);
        int w = _view.PictureWidth, h = _view.PictureHeight, focus = _view.Highlight;
        bool paste = _view.Pasting && _hot >= 0;
        var overlay = paste ? _view.Placement(_view.Point(_hot)) : _preview;
        for (int k = 0; k < w * h; k++)
        {
            int x = k % w, y = k / w, v = _view.IndexAt(k);
            bool locked = !_view.LayerHidden && !_view.OpenPixel(k);
            if (locked && v == 0) continue;
            if (!locked && overlay != null && overlay.TryGetValue(k, out int ink)) v = _view.InkIndex(ink);
            Color c = v == 0 ? ((x + y) % 2 == 0 ? Even : Odd) : _view.Colour(v);
            if (locked) c = c.Darkened(0.45f);
            c = _view.Ghost(c, k, v);
            if (focus > 0 && (v & 15) != focus) c = c.Lerp(EditorTheme.Background, 0.8f);
            DrawRect(new Rect2(x * z, y * z, z, z), c);
        }
        if (_view.ShowGrid && z >= 5)
        {
            for (int x = 1; x < w; x++) DrawLine(new Vector2(x * z, 0), new Vector2(x * z, h * z), GridLine);
            for (int y = 1; y < h; y++) DrawLine(new Vector2(0, y * z), new Vector2(w * z, y * z), GridLine);
        }
        if (!_view.Emblem)
        {
            Vector2 anchor = new Vector2(TeamArtSheet.AnchorX, TeamArtSheet.AnchorY) * z;
            DrawLine(anchor - new Vector2(4, 0), anchor + new Vector2(4, 0), Colors.Yellow);
            DrawLine(anchor - new Vector2(0, 4), anchor + new Vector2(0, 4), Colors.Yellow);
        }
        var area = paste ? new Rect2I(_view.Point(_hot), _view.PasteSize)
            : _outline.HasArea() ? _outline : _view.Selection;
        if (area.HasArea())
        {
            var r = new Rect2((Vector2)area.Position * z, (Vector2)area.Size * z);
            var border = _invalid || paste && overlay == null ? Colors.Salmon : new Color("72eaff");
            DrawRect(r, new Color(border, 0.1f));
            DrawRect(r.Grow(-1), Colors.Black, false, 2);
            DrawRect(r.Grow(-1), border, false);
        }
        if (_hot >= 0 && _hot < w * h && _view.CanPaint)
        {
            int d = _view.BrushWidth;
            var r = new Rect2((_hot % w - d / 2) * z, (_hot / w - d / 2) * z, d * z, d * z);
            DrawRect(r, Colors.Black, false, 2);
            DrawRect(r, _view.OpenPixel(_hot) ? Colors.White : Colors.Coral, false);
        }
    }

    private int Pixel(Vector2 pos)
    {
        if (!new Rect2(Vector2.Zero, Size).HasPoint(pos)) return -1;
        pos -= _origin;
        int x = Mathf.FloorToInt(pos.X / _size), y = Mathf.FloorToInt(pos.Y / _size);
        return x < 0 || y < 0 || x >= _view.PictureWidth || y >= _view.PictureHeight ? -1 : y * _view.PictureWidth + x;
    }

    private void Hover(int k)
    {
        if (_hot == k) return;
        _hot = k;
        _view.DescribePixel(k);
        QueueRedraw();
    }

    internal void EndStroke()
    {
        _down = _panning = _invalid = _moving = false;
        _last = _anchor = -1;
        _preview = null;
        _outline = default;
        _view.FinishStroke();
        QueueRedraw();
    }

    private void DragTo(int k, bool square, bool commit)
    {
        var a = _view.Point(_anchor);
        var b = _view.Point(k);
        if (_view.IsShape)
        {
            if (commit) _view.DrawShape(a, b, square);
            else _preview = _view.Shape(a, b, square);
        }
        else if (_moving)
        {
            var target = _view.Selection.Position + b - a;
            _outline = new Rect2I(target, _view.Selection.Size);
            if (commit) _view.Place(target);
            else { _preview = _view.Placement(target); _invalid = _preview == null; }
        }
        else
        {
            _outline = ArtEditorView.Box(a, b);
            if (commit) _view.SelectArea(_outline);
        }
        QueueRedraw();
    }

    private void Start(int k, bool shift)
    {
        if (!_view.CanPaint || k < 0) return;
        if (_view.Pasting) { _view.Place(_view.Point(k)); return; }
        _last = k;
        _down = true;
        if (_view.IsShape || _view.Current == Tool.Select)
        {
            _anchor = k;
            _moving = _view.Current == Tool.Select && _view.Selection.HasPoint(_view.Point(k)) && !shift;
            DragTo(k, shift, false);
        }
        else
        {
            _view.Paint(k);
            if (_view.Current is Tool.Fill or Tool.Replace) EndStroke();
        }
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton b)
        {
            if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                AcceptEvent();
                if (b.Pressed && !_down)
                {
                    _zoomAt = b.Position;
                    _view.ChangeZoom((int)_size + (b.ButtonIndex == MouseButton.WheelUp ? 1 : -1));
                    _zoomAt = null;
                    Hover(Pixel(b.Position));
                }
                return;
            }
            if (b.ButtonIndex == MouseButton.Middle)
            {
                AcceptEvent();
                EndStroke();
                _panning = b.Pressed && !_view.CloseUp;
                return;
            }
            if (b.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
            AcceptEvent();
            int k = Pixel(b.Position);
            if (b.Pressed)
            {
                GrabFocus();
                EndStroke();
                if (b.ButtonIndex == MouseButton.Right || b.AltPressed || _view.Current == Tool.Picker)
                    _view.Pick(k);
                else Start(k, b.ShiftPressed);
            }
            else
            {
                if (_anchor >= 0 && k >= 0) DragTo(k, b.ShiftPressed, true);
                EndStroke();
            }
            _view.DescribePixel(k);
        }
        else if (e is InputEventMouseMotion m)
        {
            if (_panning)
            {
                if ((m.ButtonMask & MouseButtonMask.Middle) == 0) { EndStroke(); return; }
                _origin += m.Relative;
                ClampPan();
                QueueRedraw();
            }
            int k = Pixel(m.Position);
            Hover(k);
            if (!_down || k == _last && _square == m.ShiftPressed) return;
            if ((m.ButtonMask & MouseButtonMask.Left) == 0) { EndStroke(); return; }
            _square = m.ShiftPressed;
            if (k >= 0)
            {
                if (_anchor >= 0) DragTo(k, _square, false);
                else if (_last < 0) _view.Paint(k);
                else _view.PaintSegment(_last, k);
            }
            _last = k;
            _view.DescribePixel(k);
        }
    }
}
