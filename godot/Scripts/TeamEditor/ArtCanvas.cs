using Godot;
using Kunio.Game.Content.TeamFiles;

namespace Kunio.Client.TeamEditor;

/// <summary>One indexed-pixel canvas for heads, emblems and individual skill frames.</summary>
public partial class ArtCanvas : Control
{
    private readonly ArtEditorView _view;
    private bool _down;
    private int _last = -1, _hot = -1;
    private Vector2 _origin;
    private float _size = 6;
    private static readonly Color Even = new("374257"), Odd = new("2c3548"), GridLine = new("10172746");

    public ArtCanvas(ArtEditorView view)
    {
        _view = view;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.Click;
        MouseExited += () => { _last = -1; Hover(-1); };
        FocusExited += EndStroke;
    }

    // Fit the unoccluded head region including blank tile pixels. Keep the transform steady during a stroke.
    internal void Fit()
    {
        _origin = Vector2.Zero;
        _size = _view.Zoom;
        if (!_view.CloseUp || _view.Art == null || _view.Image == null || _view.FrameId < 0) return;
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

    public override void _Draw()
    {
        float z = _size;
        DrawRect(new Rect2(Vector2.Zero, Size), EditorTheme.Background);
        if (_view.Art == null) return;
        DrawSetTransform(_origin);
        int w = _view.PictureWidth, h = _view.PictureHeight, focus = _view.Highlight;
        for (int k = 0; k < w * h; k++)
        {
            int x = k % w, y = k / w, v = _view.IndexAt(k);
            bool locked = !_view.OpenPixel(k);
            if (v == 0 && locked) continue;
            Color c = v == 0 ? ((x + y) % 2 == 0 ? Even : Odd) : _view.Colour(v);
            if (locked) c = c.Darkened(0.45f);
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
        if (_hot >= 0 && _hot < w * h && _view.CanPaint)
        {
            var r = new Rect2(_hot % w * z, _hot / w * z, z, z);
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
        _down = false;
        _last = -1;
        _view.FinishStroke();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton b && b.ButtonIndex is MouseButton.Left or MouseButton.Right)
        {
            AcceptEvent();
            if (b.Pressed) GrabFocus();
            EndStroke();
            if (!b.Pressed) return;
            int k = Pixel(b.Position);
            if (b.ButtonIndex == MouseButton.Right || b.AltPressed || _view.Current == ArtEditorView.Tool.Picker)
                _view.Pick(k);
            else if (_view.CanPaint)
            {
                _last = k;
                _down = _view.Current != ArtEditorView.Tool.Fill;
                _view.Paint(k);
                if (!_down) EndStroke();
            }
            _view.DescribePixel(k);
        }
        else if (e is InputEventMouseMotion m)
        {
            int k = Pixel(m.Position);
            Hover(k);
            if (!_down || k == _last) return;
            if ((m.ButtonMask & MouseButtonMask.Left) == 0) { EndStroke(); return; }
            if (_last < 0 || k < 0) { _last = k; _view.Paint(k); return; }
            // Interpolate fast drags without skipping pixels or wrapping into another row.
            int w = _view.PictureWidth, x = _last % w, y = _last / w, dx = k % w - x, dy = k / w - y;
            int count = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
            for (int i = 1; i <= count; i++)
                _view.Paint((y + Mathf.RoundToInt((float)dy * i / count)) * w + x + Mathf.RoundToInt((float)dx * i / count));
            _last = k;
            _view.DescribePixel(k);
        }
    }
}
