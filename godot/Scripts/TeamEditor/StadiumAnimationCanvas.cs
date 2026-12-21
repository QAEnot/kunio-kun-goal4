using System;
using System.Collections.Generic;
using Godot;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.TeamEditor;

/// <summary>Only the active stroke is mutable. Commit one immutable cel on release.</summary>
public partial class StadiumAnimationCanvas : Control
{
    internal Action<StadiumCel> Commit = null!;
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
        DrawRect(bounds, new Color("4a5368"));
        int tile = (int)Math.Max(8, scale);
        for (int y = 0; y < bounds.Size.Y; y += tile)
        for (int x = y / tile % 2 * tile; x < bounds.Size.X; x += tile * 2)
            DrawRect(new Rect2(start + new Vector2(x, y), new Vector2(Math.Min(tile, bounds.Size.X - x),
                Math.Min(tile, bounds.Size.Y - y))), new Color("343c50"));
        if (_ghost != null) DrawTextureRect(_ghost, bounds, false, new Color(1, 1, 1, 0.32f));
        DrawTextureRect(_texture, bounds, false);
        if (!Grid || scale < 6) return;
        var line = new Color(0, 0, 0, 0.25f);
        for (int x = 1; x < _w; x++)
            DrawLine(start + new Vector2(x * scale, 0), start + new Vector2(x * scale, bounds.Size.Y), line);
        for (int y = 1; y < _h; y++)
            DrawLine(start + new Vector2(0, y * scale), start + new Vector2(bounds.Size.X, y * scale), line);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_cel == null || e is not InputEventMouse mouse) return;
        var p = (Vector2I)((mouse.Position - Origin) / ScalePixels).Floor();
        if (e is InputEventMouseButton click)
        {
            if (click.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
            AcceptEvent();
            if (!click.Pressed) { Finish(); return; }
            if ((uint)p.X >= _w || (uint)p.Y >= _h) return;
            if (click.CtrlPressed) { Pick(_cel.Pixels.Span[p.Y * _w + p.X]); return; }
            _stroke = _cel.Pixels.ToArray();
            _last = p;
            _colour = Tool == 1 || click.ButtonIndex == MouseButton.Right ? (byte)0 : Ink;
            if (Tool == 2 && click.ButtonIndex == MouseButton.Left) { Fill(p); Finish(); return; }
        }
        if (_stroke == null || (uint)p.X >= _w || (uint)p.Y >= _h) return;
        int dx = p.X - _last.X, dy = p.Y - _last.Y, n = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
        for (int j = 0; j <= n; j++)
            _stroke[(_last.Y + dy * j / n) * _w + _last.X + dx * j / n] = _colour;
        _last = p;
        using var image = Image.CreateFromData(_w, _h, false, Image.Format.Rgba8, Rgba(_stroke));
        _texture!.Update(image);
        QueueRedraw();
    }

    private void Fill(Vector2I p)
    {
        var pixels = _stroke!;
        byte old = pixels[p.Y * _w + p.X];
        if (old == _colour) return;
        var queue = new Queue<Vector2I>();
        queue.Enqueue(p);
        while (queue.TryDequeue(out var point))
        {
            if ((uint)point.X >= _w || (uint)point.Y >= _h || pixels[point.Y * _w + point.X] != old) continue;
            pixels[point.Y * _w + point.X] = _colour;
            queue.Enqueue(point + Vector2I.Left);
            queue.Enqueue(point + Vector2I.Right);
            queue.Enqueue(point + Vector2I.Up);
            queue.Enqueue(point + Vector2I.Down);
        }
    }

    internal void Finish()
    {
        var pixels = _stroke;
        _stroke = null;
        if (pixels != null && !_cel!.Pixels.Span.SequenceEqual(pixels))
            Commit(new StadiumCel(_cel.Ticks, pixels));
    }
}
