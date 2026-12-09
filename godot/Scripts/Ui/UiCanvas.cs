using System;
using System.Collections.Generic;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui;

/// <summary>Colours of the new screens (E14.a), NES colour indices after the T358 screenshots (0EiToiAia7, mUqfcNAjMt, NamXgpiFwh):
/// navy background, white for the chosen value and headers, teal for the other values.</summary>
public static class UiColors
{
    public const byte Text = 0x30, Other = 0x1C, Dim = 0x2D;

    /// <summary>E18.f: T358's menu background, RGB (24, 60, 92) of the hack's extended palette, not a NES colour: the first index past the
    /// NES colours, which <see cref="UiScreenView"/> maps to <see cref="BackgroundRgb"/>.</summary>
    public const byte Background = 0x40;

    public static readonly byte[] BackgroundRgb = { 24, 60, 92 };

    /// <summary>E18.j: the green of T358's tactics board, RGB (76, 220, 72) of the hack's extended palette (02/84 background row 1).</summary>
    public const byte Board = 0x41;

    public static readonly byte[] BoardRgb = { 76, 220, 72 };

    /// <summary>E18.h: the light blue of T358's tabs Команды / Статистика on 02/85, RGB (85, 168, 209) of the hack's extended palette.</summary>
    public const byte Tab = 0x42;

    public static readonly byte[] TabRgb = { 85, 168, 209 };

    /// <summary>E18.l: the colours of T358's tactics cards on 02/87 (background row 0, slots 3-7 of the hack's extended palette): the
    /// strength (blue) and the behaviour icons ★ (yellow), ☹ (red), ? (violet), ♥ (green).</summary>
    public const byte Stat = 0x43, Star = 0x44, Cross = 0x45, Question = 0x46, Heart = 0x47;

    /// <summary>E18.l: RGB of <see cref="Stat"/> … <see cref="Heart"/>, in that order.</summary>
    public static readonly byte[] CardRgb = { 32, 144, 208, 252, 216, 48, 252, 48, 48, 160, 112, 224, 48, 252, 48 };

    /// <summary>E18.p: the title screen's blue and red (T358 01/0A, its colours of NES $12 and $15 as defined through $401B).</summary>
    public const byte TitleBlue = 0x48, TitleRed = 0x49;

    /// <summary>RGB of <see cref="TitleBlue"/> and <see cref="TitleRed"/>.</summary>
    public static readonly byte[] TitleRgb = { 0, 112, 236, 228, 0, 88 };

    /// <summary>Teams already played in the series (developer: red text).</summary>
    public const byte Used = 0x16;

    /// <summary>E22.o: a value the player picked on the screen (developer 2026-12-09: a slightly different tone of the default white,
    /// with <see cref="UiCanvas.PickedMark"/>): NES $38, pale cream.</summary>
    public const byte Picked = 0x38;

    /// <summary>The colour of a value in a row of choices (as before E22.i, E22.o): the chosen one white, or <see cref="Picked"/> when the
    /// player picked it; the others white on a <paramref name="bright"/> row (T358's main menu), else teal.</summary>
    public static byte Choice(bool chosen, bool picked, bool bright) =>
        chosen ? (picked ? Picked : Text) : bright ? Text : Other;
}

/// <summary>
/// E18.f: a hack object (<see cref="Kunio.Game.Core.Sprites.T358SpriteImage.ObjectFrame"/>) on a UI canvas. <see cref="X"/>, <see cref="Y"/>:
/// the object's position as the hack's OAM builder uses it, in canvas pixels (a piece goes to X - dx - 8, Y + dy: every menu object is
/// mirrored); Y includes the line the NES draws sprites lower. <see cref="Team"/>, <see cref="Character"/>: the hack's numbering
/// ($052C, $0532), for heads and colours. E18.e: <see cref="Kit"/> the kit byte of slots 3-6 (the menus':
/// <see cref="Kunio.Game.Core.Sprites.T358SpriteImage.MenuKits"/>); <see cref="Block"/> a colour block for slots 7-15 instead of the
/// character's (0: none), also for slots 3-6 with <see cref="BlockKit"/> (<see cref="Kunio.Game.Core.Sprites.T358SpriteImage.ColourBlock"/>).
/// E18.h: <see cref="Facing"/> the object is not mirrored (pieces at X + dx, attributes as recorded): side 1's players on 02/85.
/// </summary>
public readonly record struct UiObject(int Type, int Frame, int X, int Y, int Team = 0, int Character = 0, bool Keeper = false, int Kit = 0,
    int Block = 0, bool BlockKit = false, bool Facing = false);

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

    /// <summary>E18.f: the hack objects drawn over the pixels, in order (the first on top).</summary>
    public List<UiObject> Objects { get; } = new();

    /// <summary>E18.f: the view draws <see cref="Objects"/> (a pack with the hack's menu objects); else markers fall back to text.</summary>
    public bool Sprites { get; set; }

    /// <summary>E18.f: the side (0, 1) whose marker shows the focus: the pad that steers the screen.</summary>
    public int Side { get; set; }

    public void Clear(byte colour = UiColors.Background)
    {
        Array.Fill(Pixels, colour);
        Objects.Clear();
    }

    /// <summary>E18.f: T358's cursor, the marker "1" (side 0) or "2" (side 1) (type 5 frames 0 and 1, one piece at dx = dy = -8) in the
    /// font cell at (<paramref name="x"/>, <paramref name="y"/>), left of the chosen value; without the hack's objects the old ▶.</summary>
    public void Marker(int x, int y, int side)
    {
        if (Sprites) Objects.Add(new UiObject(Kunio.Game.Core.Sprites.T358SpriteImage.MenuType, side & 1, x, y + 8));
        else Text(x, y, "▶", UiColors.Text);
    }

    /// <summary>The marker of <see cref="Side"/>.</summary>
    public void Marker(int x, int y) => Marker(x, y, Side);

    /// <summary>E22.o: the mark of a value the player picked: a dotted underline in <see cref="UiColors.Picked"/> one line under the
    /// glyphs of <paramref name="text"/> drawn at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public void PickedMark(int x, int y, string text) => Dots(x + 1, x + Measure(text), y + 8, UiColors.Picked);

    /// <summary>Text in the colour of a chosen value (<see cref="UiColors.Choice"/>), with the mark when <paramref name="picked"/>.</summary>
    public void Choice(int x, int y, string text, bool chosen, bool picked, bool bright = false)
    {
        Text(x, y, text, UiColors.Choice(chosen, picked, bright));
        if (chosen && picked) PickedMark(x, y, text);
    }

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
