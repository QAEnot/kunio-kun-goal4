using System;
using Godot;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.TeamEditor;

/// <summary>Only the active stroke is mutable. Commit one immutable cel on release.</summary>
public partial class StadiumAnimationCanvas : Control
{
    internal Action<bool[], byte> Commit = null!;
    internal Action<Vector2I, byte> Flood = null!;
    internal Action<Vector2I> Place = null!;
    internal Action Refresh = null!;
    internal Func<InputEventKey, bool> Shortcut = null!;
    internal Rect2I? Selection { get; private set; }
    internal Rect2I Region => Selection ?? new Rect2I(0, 0, _w, _h);
    internal bool Pasting => _paste != null;
    private ImageTexture? _paste;
    internal bool SkipTransparent;
    private Vector2I _at, _pasteSize;
    private Vector2I? _anchor;
    private bool[]? _mask;
    internal Action<byte> Pick = null!;
    internal byte Ink = 0x31;
    internal int Tool;
    internal bool Grid = true;
    internal int Zoom;
    private StadiumCel? _cel;
    private int _w, _h;
    private ImageTexture? _texture, _ghost;
    private byte[]? _stroke;
    private Vector2I _last;
    private byte _colour;
    private float ScalePixels => Zoom == 0 ? Math.Max(1, MathF.Floor(Math.Min(Size.X / _w, Size.Y / _h))) : Zoom;
    private Vector2 Origin => ((Size - new Vector2(_w, _h) * ScalePixels) / 2).Floor();

    internal static ImageTexture Texture(StadiumCel cel, int w, int h)
    {
        using var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, Rgba(cel.Pixels.Span));
        return ImageTexture.CreateFromImage(img);
    }

    private static byte[] Rgba(ReadOnlySpan<byte> pixels)
    {
        var data = new byte[pixels.Length * 4];
        var palette = Boot.KunioSession.Palette!;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i] == 0) continue;
            Array.Copy(palette, (pixels[i] - 1) * 3, data, i * 4, 3);
            data[i * 4 + 3] = 255;
        }
        return data;
    }

    internal void SetFrame(StadiumAnimation clip, int index, ImageTexture? previous)
    {
        _stroke = null;
        _mask = null;
        _anchor = null;
        _paste = null;
        if (_w != clip.Width || _h != clip.Height) Selection = null;
        _w = clip.Width;
        _h = clip.Height;
        _cel = clip.Frames[index];
        _texture = Texture(_cel, _w, _h);
        _ghost = previous;
        CustomMinimumSize = new Vector2(_w, _h) * Math.Max(1, Zoom);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_texture == null) return;
        float scale = ScalePixels;
        Vector2 start = Origin;
        var bounds = new Rect2(start, new Vector2(_w, _h) * scale);
        DrawRect(new Rect2(Vector2.Zero, Size), EditorTheme.Background);
        Checker(bounds, scale);
        if (_ghost != null) DrawTextureRect(_ghost, bounds, false, new Color(1, 1, 1, 0.32f));
        DrawTextureRect(_texture, bounds, false);
        if (_paste != null)
        {
            var target = new Rect2(start + (Vector2)_at * scale, (Vector2)_pasteSize * scale);
            if (!SkipTransparent) Checker(target, scale);
            DrawTextureRect(_paste, target, false);
        }
        if (Grid && scale >= 6) DrawGrid(start, bounds, scale);
        var rect = Pasting ? new Rect2I(_at, _pasteSize) : Selection;
        if (rect is not { } r) return;
        var box = new Rect2(start + (Vector2)r.Position * scale, (Vector2)r.Size * scale);
        DrawRect(box, Colors.Black, false, 3);
        DrawRect(box, Pasting ? Colors.Gold : Colors.Cyan, false);
    }

    private void Checker(Rect2 bounds, float scale)
    {
        DrawRect(bounds, new Color("4a5368"));
        int tile = (int)Math.Max(8, scale);
        for (int y = 0; y < bounds.Size.Y; y += tile)
        for (int x = y / tile % 2 * tile; x < bounds.Size.X; x += tile * 2)
            DrawRect(new Rect2(bounds.Position + new Vector2(x, y), new Vector2(Math.Min(tile, bounds.Size.X - x),
                Math.Min(tile, bounds.Size.Y - y))), new Color("343c50"));
    }

    private void DrawGrid(Vector2 start, Rect2 bounds, float scale)
    {
        var line = new Color(0, 0, 0, 0.25f);
        for (int x = 1; x < _w; x++)
            DrawLine(start + new Vector2(x * scale, 0), start + new Vector2(x * scale, bounds.Size.Y), line);
        for (int y = 1; y < _h; y++)
            DrawLine(start + new Vector2(0, y * scale), start + new Vector2(bounds.Size.X, y * scale), line);
    }

    internal void Mark(Rect2I? area)
    {
        _anchor = null;
        _paste = null;
        Selection = area;
        Refresh();
        QueueRedraw();
    }

    internal void PreviewPaste(StadiumPatch block)
    {
        _pasteSize = new(block.Width, block.Height);
        _at = Region.Position.Min(new Vector2I(_w, _h) - _pasteSize);
        _paste = Texture(new StadiumCel(1, block.Pixels), block.Width, block.Height);
        _anchor = null;
        Refresh();
        QueueRedraw();
    }

    public override void _Input(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false } key && IsVisibleInTree() &&
            GetWindow().Visible && _stroke == null && _anchor == null && Shortcut(key))
            GetViewport().SetInputAsHandled();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_cel == null || e is not InputEventMouse mouse) return;
        var p = (Vector2I)((mouse.Position - Origin) / ScalePixels).Floor();
        var size = new Vector2I(_w, _h);
        bool inside = (uint)p.X < _w && (uint)p.Y < _h;
        if (Pasting)
        {
            _at = p.Clamp(Vector2I.Zero, size - _pasteSize);
            QueueRedraw();
            if (e is InputEventMouseButton { Pressed: true } b)
            {
                if (b.ButtonIndex == MouseButton.Right) Mark(Selection);
                else if (inside && b.ButtonIndex == MouseButton.Left) Place(_at);
                else return;
                AcceptEvent();
            }
            return;
        }
        if (_anchor is { } anchor)
        {
            p = p.Clamp(Vector2I.Zero, size - Vector2I.One);
            Selection = new Rect2I(anchor.Min(p), (anchor - p).Abs() + Vector2I.One);
            if (e is InputEventMouseButton { Pressed: false }) _anchor = null;
            Refresh();
            QueueRedraw();
            return;
        }
        if (e is InputEventMouseButton click)
        {
            if (click.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
            AcceptEvent();
            if (!click.Pressed) { Finish(); return; }
            if (!inside) return;
            if (click.CtrlPressed) { Pick(_cel.Pixels.Span[p.Y * _w + p.X]); return; }
            if (Tool == 3)
            {
                if (click.ButtonIndex == MouseButton.Right) Mark(null);
                else { Mark(new Rect2I(p, Vector2I.One)); _anchor = p; }
                return;
            }
            if (!Region.HasPoint(p)) return;
            _colour = Tool == 1 || click.ButtonIndex == MouseButton.Right ? (byte)0 : Ink;
            if (Tool == 2 && click.ButtonIndex == MouseButton.Left) { Flood(p, _colour); return; }
            _stroke = _cel.Pixels.ToArray();
            _mask = new bool[_stroke.Length];
            _last = p;
        }
        if (_stroke == null || !inside) return;
        int dx = p.X - _last.X, dy = p.Y - _last.Y, n = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
        for (int j = 0; j <= n; j++)
        {
            var point = _last + new Vector2I(dx * j / n, dy * j / n);
            if (!Region.HasPoint(point)) continue;
            int k = point.Y * _w + point.X;
            _stroke[k] = _colour;
            _mask![k] = true;
        }
        _last = p;
        using var image = Image.CreateFromData(_w, _h, false, Image.Format.Rgba8, Rgba(_stroke));
        _texture!.Update(image);
        QueueRedraw();
    }

    internal void Finish()
    {
        var mask = _mask;
        _stroke = null;
        _mask = null;
        if (mask != null) Commit(mask, _colour);
    }
}
