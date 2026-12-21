using System;
using Godot;
using Kunio.Client.Ui;

namespace Kunio.Client.Video;

/// <summary>
/// The Minibattle background fills unused window space. During fades the intro and presentation dim their margins too.
/// </summary>
public static class Backdrop
{
    public static readonly Color Colour = Color.Color8(UiColors.BackgroundRgb[0], UiColors.BackgroundRgb[1], UiColors.BackgroundRgb[2]);

    /// <summary>Fill the margins inside a wide canvas before drawing the vehicle across them.
    /// The presentation's top left pixel is its navy background at the current fade level.</summary>
    public static Color FillPillarbox(Span<byte> rgb, int width, int height, bool presentation = false)
    {
        const int console = UiCanvas.DefaultWidth;
        int side = Math.Max(0, (width - console) / 2);
        // A black frame must stay blank for SceneTransition.
        if (!rgb.ContainsAnyExcept((byte)0)) return Colors.Black;
        int at = side * 3;
        Color c = presentation ? Color.Color8(rgb[at], rgb[at + 1], rgb[at + 2]) : Colour;
        if (side == 0) return c;
        byte r = (byte)c.R8, g = (byte)c.G8, b = (byte)c.B8;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (x == side) x = side + console;
                if (x >= width) break;
                at = (y * width + x) * 3;
                rgb[at] = r; rgb[at + 1] = g; rgb[at + 2] = b;
            }
        return c;
    }

    /// <summary>A full-window rectangle to put behind the picture (first child of <paramref name="parent"/>).</summary>
    public static ColorRect Create(Node parent)
    {
        var rect = new ColorRect { Name = "Backdrop", Color = Colour, MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        parent.AddChild(rect);
        parent.MoveChild(rect, 0);
        return rect;
    }
}
