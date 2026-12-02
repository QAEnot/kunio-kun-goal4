using System;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui;

/// <summary>Colours of the new screens (E14.a), NES colour indices after the T358 screenshots (0EiToiAia7, mUqfcNAjMt, NamXgpiFwh):
/// navy background, white for the chosen value and headers, teal for the other values.</summary>
public static class UiColors
{
    public const byte Background = 0x01, Text = 0x30, Other = 0x1C, Dim = 0x2D;

    /// <summary>Teams already played in the series (developer: red text).</summary>
    public const byte Used = 0x16;
}

/// <summary>
/// A screen at NES pixel scale (E14.a): colour indices drawn with the interface font (<see cref="PixelFont"/>, E15.b). Plain C#, no Godot
/// types: <see cref="UiScreenView"/> shows it.
/// </summary>
public sealed class UiCanvas
{
    public const int DefaultWidth = 256, DefaultHeight = 224;

    public UiCanvas(PixelFont font, int width = DefaultWidth, int height = DefaultHeight)
    {
        Font = font ?? throw new ArgumentNullException(nameof(font));
        if (width < 8 || height < 8) throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
        Height = height;
        Pixels = new byte[width * height];
    }

    public PixelFont Font { get; }
    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    public void Clear(byte colour = UiColors.Background) => Array.Fill(Pixels, colour);

    /// <summary>Width of <paramref name="text"/> in pixels.</summary>
    public static int Measure(string text) => text.Length == 0 ? 0 : PixelFont.Measure(text);

    public void Text(int x, int y, string text, byte colour) => Font.Draw(Pixels, Width, x, y, text, colour);

    /// <summary>Draws <paramref name="text"/> centred on the canvas at line <paramref name="y"/>; returns its left edge.</summary>
    public int Centred(int y, string text, byte colour)
    {
        int x = (Width - Measure(text)) / 2;
        Text(x, y, text, colour);
        return x;
    }

    /// <summary>A dotted line (every other pixel) from <paramref name="x0"/> to <paramref name="x1"/> (exclusive) at line <paramref name="y"/>.</summary>
    public void Dots(int x0, int x1, int y, byte colour)
    {
        if (y < 0 || y >= Height) return;
        for (int x = Math.Max(0, x0); x < Math.Min(Width, x1); x += 2) Pixels[y * Width + x] = colour;
    }

    /// <summary>A filled rectangle (clipped).</summary>
    public void Fill(int x, int y, int width, int height, byte colour)
    {
        for (int row = Math.Max(0, y); row < Math.Min(Height, y + height); row++)
            for (int col = Math.Max(0, x); col < Math.Min(Width, x + width); col++) Pixels[row * Width + col] = colour;
    }

    /// <summary>A one-pixel rectangle outline (clipped).</summary>
    public void Frame(int x, int y, int width, int height, byte colour)
    {
        Fill(x, y, width, 1, colour);
        Fill(x, y + height - 1, width, 1, colour);
        Fill(x, y, 1, height, colour);
        Fill(x + width - 1, y, 1, height, colour);
    }

    public byte this[int x, int y] => Pixels[y * Width + x];
}
