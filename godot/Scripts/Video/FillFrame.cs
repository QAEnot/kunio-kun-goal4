using System;
using Godot;

namespace Kunio.Client.Video;

/// <summary>
/// The decorative frame of the fill view (E19.h): a node behind the match picture that tiles one image over the whole fill
/// canvas, at the canvas's scale, so its pixels line up with the game's. The picture itself is only the drawn rectangle; the
/// frame is drawn by Godot from one small texture, not converted and uploaded every frame.
/// <para>E19.j: the tile is the characters' sprites (<see cref="SpriteFrameArt"/>, built from the pack once the field shows the match's
/// kits). Without T358's image it is <see cref="TilePath"/> (our own placeholder, no ROM graphics), or the same placeholder made in
/// code.</para>
/// </summary>
public partial class FillFrame : TextureRect
{
    // Only the content rectangle is uploaded. All margins use the separate frame texture.
    internal void ConvertPixels((int X, int Y, int Width, int Height) content, int canvasWidth, bool extra,
        byte[] indices, byte[] colours, byte[] output)
    {
        byte[] system = Boot.KunioSession.Palette!;
        for (int i = 0; i < 256; i++)
        {
            if (extra && i >= 64) Buffer.BlockCopy(colours, (i - 64) * 3, _lut, i * 3, 3);
            else Buffer.BlockCopy(system, (i & 0x3F) * 3, _lut, i * 3, 3);
        }
        ReadOnlySpan<byte> lut = _lut;
        for (int y = 0; y < content.Height; y++)
        {
            ReadOnlySpan<byte> row = indices.AsSpan((content.Y + y) * canvasWidth + content.X, content.Width);
            Span<byte> rgb = output.AsSpan(y * content.Width * 3, content.Width * 3);
            for (int x = 0, o = 0; x < row.Length; x++, o += 3)
            {
                int c = row[x] * 3;
                rgb[o] = lut[c]; rgb[o + 1] = lut[c + 1]; rgb[o + 2] = lut[c + 2];
            }
        }
    }

    private readonly byte[] _lut = new byte[256 * 3];

    private byte[] _frameKits = Array.Empty<byte>();                           // E19.j: teams and kit colours the frame's tile shows
    private readonly byte[] _frameSeen = new byte[2 + 2 * 12];
    private int _frameStable;

    /// <summary>E19.j: the fill frame's tile of the characters' sprites, as the field draws them: the two sides' teams (RAM $052C) in the
    /// kit colours of player objects 0 and 1 (T358's slots 3-6 of this frame's colour rows: the match kits, E20.d). Built again when those
    /// stay changed for 30 field frames (the kickoff fade passes first). False while the frame should stay hidden (no tile yet).</summary>
    internal bool UpdateArt(PpuFrameSource match, byte[] colours)
    {
        // Without T358's players (the original's menus draw the original's players) the placeholder stays.
        if (Boot.KunioSession.SpriteImage is not { } sprites || !match.HasExtraColours) return true;
        int[] teams = { Kunio.Game.Presentation.Modern.SpritePalettes.TeamOf(match.Ram, 0), Kunio.Game.Presentation.Modern.SpritePalettes.TeamOf(match.Ram, 1) };
        Span<byte> seen = stackalloc byte[_frameSeen.Length];
        var kits = new byte[2][];
        for (int side = 0; side < 2; side++)
        {
            seen[side] = (byte)teams[side];
            kits[side] = colours.AsSpan(side * Kunio.Game.Presentation.Modern.SpritePalettes.RowColours * 3 + 9, 12).ToArray();   // T358's kit slots
            kits[side].CopyTo(seen.Slice(2 + side * 12));
        }
        if (seen.SequenceEqual(_frameKits)) { _frameStable = 0; return true; }
        _frameStable = seen.SequenceEqual(_frameSeen) ? _frameStable + 1 : 0;
        seen.CopyTo(_frameSeen);
        if (_frameStable < 30) return _frameKits.Length > 0;
        _frameKits = seen.ToArray();
        _frameStable = 0;
        if (Kunio.Client.Video.SpriteFrameArt.Build(sprites, teams, kits) is not { } tile) return true;
        SetTile(tile);
        string what = $"sprites {tile.GetWidth()}x{tile.GetHeight()}, teams {teams[0]} #{kits[0][0]:X2}{kits[0][1]:X2}{kits[0][2]:X2}, {teams[1]} #{kits[1][0]:X2}{kits[1][1]:X2}{kits[1][2]:X2}";
        GD.Print(Boot.KunioSession.SmokeMatchSeconds > 0 ? $"KUNIO SMOKE FRAME {what}" : $"Fill frame: {what}");
        return true;
    }

    public const string TilePath = "res://Assets/Frame/frame.png";
    public const string NodeName = "FillFrame";

    /// <summary>The tiled image: <see cref="LoadTile"/>, then the art given to <see cref="SetTile"/> (E19.j: <see cref="SpriteFrameArt"/>).</summary>
    public Image Tile { get; private set; }

    public FillFrame()
    {
        Name = NodeName;
        Tile = LoadTile();
        Texture = ImageTexture.CreateFromImage(Tile);
        StretchMode = StretchModeEnum.Tile;
        ExpandMode = ExpandModeEnum.IgnoreSize;
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>E19.j: tiles <paramref name="tile"/> from now on.</summary>
    public void SetTile(Image tile)
    {
        Tile = tile ?? throw new ArgumentNullException(nameof(tile));
        Texture = ImageTexture.CreateFromImage(tile);
    }

    /// <summary>Covers the canvas (<paramref name="canvasWidth"/> × <paramref name="canvasHeight"/> canvas pixels) drawn at
    /// (<paramref name="x"/>, <paramref name="y"/>), <paramref name="width"/> × <paramref name="height"/> window pixels.</summary>
    public void Place(int x, int y, int width, int height, int canvasWidth, int canvasHeight)
    {
        Position = new Vector2(x, y);
        Scale = new Vector2(width / (float)canvasWidth, height / (float)canvasHeight);
        Size = new Vector2(canvasWidth, canvasHeight);
    }

    /// <summary>The tile image: <see cref="TilePath"/>, or the placeholder when the file is missing or not a PNG.</summary>
    public static Image LoadTile()
    {
        byte[] bytes = FileAccess.GetFileAsBytes(TilePath);
        var image = new Image();
        if (bytes.Length > 0 && image.LoadPngFromBuffer(bytes) == Error.Ok)
        {
            if (image.GetFormat() != Image.Format.Rgb8) image.Convert(Image.Format.Rgb8);
            return image;
        }
        return Placeholder();
    }

    /// <summary>16 × 16 dark bricks, 8 lines high, rows offset by half a brick (the same as <see cref="TilePath"/>).</summary>
    public static Image Placeholder()
    {
        var image = Image.CreateEmpty(16, 16, false, Image.Format.Rgb8);
        Color base_ = Color.Color8(36, 48, 63), light = Color.Color8(46, 61, 80), mortar = Color.Color8(22, 29, 39);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int bx = (x + (y >= 8 ? 8 : 0)) % 16;
                image.SetPixel(x, y, y % 8 == 7 || bx == 15 ? mortar : y % 8 == 0 || bx == 0 ? light : base_);
            }
        return image;
    }

    /// <summary>A screenshot of the canvas as the window shows it (canvas pixels): the tile everywhere, the picture
    /// (<paramref name="picture"/>, the drawn rectangle) at its place.</summary>
    public static Image Preview(Image picture, Rect2I content, int canvasWidth, int canvasHeight, Image tile)
    {
        ArgumentNullException.ThrowIfNull(picture);
        ArgumentNullException.ThrowIfNull(tile);
        var canvas = Image.CreateEmpty(canvasWidth, canvasHeight, false, Image.Format.Rgb8);
        int tw = tile.GetWidth(), th = tile.GetHeight();
        for (int y = 0; y < canvasHeight; y += th)
            for (int x = 0; x < canvasWidth; x += tw)
                canvas.BlitRect(tile, new Rect2I(0, 0, tw, th), new Vector2I(x, y));
        canvas.BlitRect(picture, new Rect2I(0, 0, content.Size.X, content.Size.Y), content.Position);
        return canvas;
    }
}
