using System;
using Godot;

namespace Kunio.Client.Video;

/// <summary>
/// E22.a (developer 2026-12-09): a full-screen picture that does not fill the window (menus, intro, title, the presentation, versus,
/// halftime, goal and victory screens) gets bars in its own background colour instead of black. The colour is the most frequent one of
/// the picture's two outer columns, taken every shown frame, so fades and screen changes follow. A field frame of the match keeps
/// black bars (and the fill view its frame).
/// </summary>
public static class Backdrop
{
    /// <summary>The most frequent RGB of columns 0 and width - 1 of <paramref name="rgb"/> (width × height × 3 bytes).</summary>
    public static Color EdgeColour(ReadOnlySpan<byte> rgb, int width, int height) => EdgeColour(rgb, width, height, 0, width - 1);

    /// <summary>The most frequent RGB of columns <paramref name="left"/> and <paramref name="right"/>.</summary>
    public static Color EdgeColour(ReadOnlySpan<byte> rgb, int width, int height, int left, int right)
    {
        if (width <= 0 || height <= 0 || rgb.Length < width * height * 3 || left < 0 || right >= width) return Colors.Black;
        Span<int> keys = stackalloc int[2 * 512];
        Span<int> counts = stackalloc int[2 * 512];
        int used = 0, lines = Math.Min(height, 512), best = 0;
        for (int y = 0; y < lines; y++)
            for (int side = 0; side < 2; side++)
            {
                int at = (y * width + (side == 0 ? left : right)) * 3;
                int key = rgb[at] << 16 | rgb[at + 1] << 8 | rgb[at + 2];
                int i = 0;
                while (i < used && keys[i] != key) i++;
                if (i == used) { keys[used] = key; counts[used++] = 0; }
                if (++counts[i] > counts[best]) best = i;
            }
        int k = keys[best];
        return Color.Color8((byte)(k >> 16), (byte)(k >> 8), (byte)k);
    }

    /// <summary>E22.a: a 16:9 picture of a screen other than the field is the console frame pillarboxed in the middle of the 416-wide
    /// canvas (ModernView): its bars take the colour of the middle part's edges (the client may have drawn over it, e.g. T358's navy of
    /// the presentation screen); returns that colour.</summary>
    public static Color FillPillarbox(Span<byte> rgb, int width, int height, int console = 256)
    {
        int side = (width - console) / 2;
        if (side <= 0) return EdgeColour(rgb, width, height);
        Color c = EdgeColour(rgb, width, height, side, side + console - 1);
        byte r = (byte)c.R8, g = (byte)c.G8, b = (byte)c.B8;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (x == side) x = side + console;
                if (x >= width) break;
                int at = (y * width + x) * 3;
                rgb[at] = r; rgb[at + 1] = g; rgb[at + 2] = b;
            }
        return c;
    }

    /// <summary>A full-window rectangle to put behind the picture (first child of <paramref name="parent"/>).</summary>
    public static ColorRect Create(Node parent)
    {
        var rect = new ColorRect { Name = "Backdrop", Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        parent.AddChild(rect);
        parent.MoveChild(rect, 0);
        return rect;
    }
}
