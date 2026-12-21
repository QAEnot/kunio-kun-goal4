using System;
using Godot;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

/// <summary>World coordinates stay fixed as the user pans and zooms. A drag is one undo step.</summary>
public partial class StadiumCanvas : Control
{
    internal Action BeginStroke = null!, Changed = null!;
    internal Action<byte> Pick = null!;
    internal bool ObjectMode, TileMode;
    internal Action<Vector2I> SelectTile = null!;
    internal Vector2I? TileOrigin;
    internal Rect2I[] GroupMembers = [];
    internal Rect2I? Selection;
    internal Action<Vector2I, bool> SelectObject = null!;
    internal Action<Vector2I> TransformObject = null!;
    private bool _moving;
    internal byte Ink = 0x31;
    internal int Brush = 4, Tool;
    private ImageTexture? _texture;
    private Vector2 _pan;
    private float _zoom = 1;
    private bool _painting, _panning;
    private Vector2I _anchor, _previous;
    private byte[] _pixels = Array.Empty<byte>(), _paint = Array.Empty<byte>(), _before = Array.Empty<byte>();
    private int Width => _texture!.GetWidth();
    private int Height => _texture!.GetHeight();
    private float ScaleFactor => Math.Min(Size.X / Width, Size.Y / Height) * _zoom;
    private Vector2 Origin => ((Size - _texture!.GetSize() * ScaleFactor) / 2 + _pan).Round();

    internal void UpdateImage(Image image, byte[] pixels, byte[] paint)
    {
        if (_texture == null || Width != image.GetWidth())
        {
            _texture = ImageTexture.CreateFromImage(image);
            Fit();
        }
        else _texture.Update(image);
        if (_paint != paint) _painting = false;
        _pixels = pixels;
        _paint = paint;
        QueueRedraw();
    }

    internal void Fit()
    {
        _zoom = 1;
        _pan = Vector2.Zero;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("101420"));
        if (_texture == null || ScaleFactor <= 0) return;
        var rect = new Rect2(Origin, _texture.GetSize() * ScaleFactor);
        DrawTextureRect(_texture, rect, false);
        if (TileMode)
        {
            if (TileOrigin is { } pos)
            {
                var outline = new Rect2(Origin + (Vector2)pos * ScaleFactor, Vector2.One * 8 * ScaleFactor);
                DrawRect(outline.Grow(1), Colors.Black, false, 2);
                DrawRect(outline, Colors.Yellow, false);
            }
            return;
        }
        if (ObjectMode)
        {
            foreach (var member in GroupMembers)
                DrawRect(new Rect2(Origin + (Vector2)member.Position * ScaleFactor, (Vector2)member.Size * ScaleFactor),
                    EditorTheme.Accent, false);
            if (Selection is { } box)
            {
                var outline = new Rect2(Origin + (Vector2)box.Position * ScaleFactor, (Vector2)box.Size * ScaleFactor);
                DrawRect(outline.Grow(1), Colors.Black, false, 2);
                DrawRect(outline, Colors.White, false);
                var handle = new Rect2(HandleCentre(box) - Vector2.One * 5, Vector2.One * 10);
                DrawRect(handle.Grow(1), Colors.Black);
                DrawRect(handle, EditorTheme.Accent);
            }
            return;
        }
        var point = Pixel(GetLocalMousePosition());
        if (!Inside(point) || !GetRect().HasPoint(GetParent<Control>().GetLocalMousePosition())) return;
        var cursor = new Rect2(rect.Position + (Vector2)(point - Vector2I.One * (Brush / 2)) * ScaleFactor,
            Vector2.One * Math.Max(Brush * ScaleFactor, 2));
        DrawRect(cursor.Grow(1), Colors.Black, false);
        DrawRect(cursor, Protected(point) ? Colors.Coral : Colors.White, false);
    }

    private Vector2 HandleCentre(Rect2I box)
    {
        // Leave the interior of a tiny logo available for dragging even when zoomed out.
        var corner = Origin + (Vector2)box.End * ScaleFactor;
        return Math.Max(box.Size.X, box.Size.Y) * ScaleFactor < 14 ? corner + Vector2.One * 7 : corner;
    }

    private Vector2I Pixel(Vector2 p) => (Vector2I)((p - Origin) / ScaleFactor).Floor();
    private bool Inside(Vector2I p) => (uint)p.X < Width && (uint)p.Y < Height;
    private bool Protected(Vector2I p) => Width == StadiumSkin.StandWidth && StadiumSkin.Scoreboard(p.X, p.Y);

    public override void _GuiInput(InputEvent e)
    {
        if (_texture == null || ScaleFactor <= 0) return;
        if (e is InputEventMouseButton b)
        {
            Vector2I p = Pixel(b.Position);
            if (b.ButtonIndex == MouseButton.Middle) _panning = b.Pressed;
            if (b.ButtonIndex == MouseButton.Left)
            {
                _moving = false;
                _painting = false;
                if (TileMode)
                {
                    if (b.Pressed && Inside(p) && Width == StadiumSkin.StandWidth && !Protected(p)) SelectTile(p);
                    QueueRedraw();
                    return;
                }
                if (ObjectMode)
                {
                    if (b.Pressed)
                    {
                        bool resize = Selection is { } box &&
                            b.Position.DistanceTo(HandleCentre(box)) <= 9;
                        SelectObject(p, resize);
                        _moving = Selection != null;
                    }
                    QueueRedraw();
                    return;
                }
                _painting = b.Pressed && Inside(p);
                if (!_painting) return;
                BeginStroke();
                _anchor = _previous = p;
                if (Tool is 2 or 3) _before = (byte[])_paint.Clone();
                Stroke(p);
            }
            if (b.Pressed && b.ButtonIndex == MouseButton.Right && Inside(p))
                Pick((byte)(_pixels[p.Y * Width + p.X] + 1));
            if (b.Pressed && b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                float old = _zoom;
                _zoom = Math.Clamp(_zoom * (b.ButtonIndex == MouseButton.WheelUp ? 1.5f : 1 / 1.5f), 1, 48);
                _pan += (b.Position - Size / 2 - _pan) * (1 - _zoom / old);
                if (_zoom == 1) Fit();
                AcceptEvent();
            }
        }
        if (e is InputEventMouseMotion m)
        {
            if (_panning) _pan += m.Relative;
            else if (_moving && ObjectMode && Selection != null) TransformObject(Pixel(m.Position));
            else if (_painting)
            {
                Vector2I p = Pixel(m.Position).Clamp(Vector2I.Zero, new Vector2I(Width - 1, Height - 1));
                if (p != _previous) Stroke(p);
            }
        }
        QueueRedraw();
    }

    internal void SmokeDrag(Vector2I from, Vector2I delta)
    {
        Size = new Vector2(Width, Height);
        var start = Origin + (Vector2)from * ScaleFactor;
        var end = start + (Vector2)delta * ScaleFactor;
        using var press = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = start };
        using var motion = new InputEventMouseMotion { Position = (start + end) / 2 };
        using var release = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = end };
        _GuiInput(press);
        _GuiInput(motion);
        motion.Position = end;
        _GuiInput(motion);
        _GuiInput(release);
    }

    private void Stroke(Vector2I end)
    {
        if (Tool is 2 or 3) _before.CopyTo(_paint, 0);
        if (Tool == 3) PaintRect(_anchor.Min(end), _anchor.Max(end));
        else
        {
            Vector2I start = Tool == 2 ? _anchor : _previous;
            Vector2I d = (end - start).Abs();
            int steps = Math.Max(1, Math.Max(d.X, d.Y));
            for (int i = 0; i <= steps; i++)
            {
                var point = (Vector2I)((Vector2)start).Lerp(end, (float)i / steps).Round() - Vector2I.One * (Brush / 2);
                PaintRect(point, point + Vector2I.One * (Brush - 1));
            }
        }
        _previous = end;
        Changed();
    }

    internal void PaintRect(Vector2I from, Vector2I to)
    {
        for (int y = Math.Max(0, from.Y); y <= Math.Min(Height - 1, to.Y); y++)
        for (int x = Math.Max(0, from.X); x <= Math.Min(Width - 1, to.X); x++)
            if (!Protected(new Vector2I(x, y))) _paint[y * Width + x] = Tool == 1 ? (byte)0 : Ink;
    }
}
