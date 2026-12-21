using System;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;

namespace Kunio.Game.Content.Packs;

public enum StadiumObjectKind { Emblem, Banner, Flag, Fans, Picture, Drum, Smoke, Confetti, Animation }

/// <summary>Side -1 reacts to either team. Speed and density range from 1 to 10.</summary>
public sealed record StadiumEffect(int Side = -1, int Speed = 5, int Density = 5, bool GoalOnly = false);

/// <summary>Embedded, palette-indexed pixels. Edits and undo snapshots share the immutable source.</summary>
public sealed class StadiumPicture
{
    public int Width { get; }
    public int Height { get; }
    public ReadOnlyMemory<byte> Pixels { get; }

    public StadiumPicture(int width, int height, ReadOnlyMemory<byte> pixels)
    {
        if (width is < 1 or > StadiumFile.PitchWidth || height is < 1 or > StadiumFile.PitchHeight ||
            pixels.Length != width * height || pixels.Span.IndexOfAnyExceptInRange((byte)0, (byte)64) >= 0 ||
            pixels.Span.IndexOfAnyExcept((byte)0) < 0)
            throw new InvalidDataException("Invalid or empty stadium picture");
        Width = width;
        Height = height;
        Pixels = pixels.ToArray();
    }

    /// <summary>Make a smaller, independent source only if the destination map requires it.</summary>
    public StadiumPicture FitInside(int maxWidth, int maxHeight)
    {
        if (maxWidth < 1 || maxHeight < 1) throw new ArgumentOutOfRangeException();
        if (Width <= maxWidth && Height <= maxHeight) return this;
        int w = Math.Min(Width, maxWidth), h = Math.Min(Height, maxHeight);
        if (Width * h > Height * w) h = Math.Max(1, (Height * w + Width / 2) / Width);
        else w = Math.Max(1, (Width * h + Height / 2) / Height);
        var pixels = new byte[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            pixels[y * w + x] = Sample(x, y, w, h);
        return new StadiumPicture(w, h, pixels);
    }

    internal byte Sample(int x, int y, int width, int height) =>
        Pixels.Span[((2 * y + 1) * Height / (2 * height)) * Width + (2 * x + 1) * Width / (2 * width)];
}

/// <summary>One timed advertisement. Pictures are embedded at up to board resolution.</summary>
public sealed record StadiumSlide(string Text, int Seconds = 2, StadiumPicture? Picture = null)
{
    public const int Limit = 12, MaxSeconds = 60, MaxWidth = 256, MaxHeight = 96;
    internal bool Valid() => Seconds is >= 1 and <= MaxSeconds && Text is { Length: <= StadiumObject.MaxText } &&
        !Array.Exists(Text.ToCharArray(), char.IsControl) &&
        (Picture == null || (Picture.Width <= MaxWidth && Picture.Height <= MaxHeight && Text.Length == 0));
}

/// <summary>Maximum vertical travel in pixels and display ticks per wave phase.</summary>
public sealed record StadiumCloth(int Amplitude = 4, int Ticks = 3);

/// <summary>One non-destructive layer. Positions are in background pixels, colours are NES index + 1.</summary>
public sealed partial record StadiumObject(StadiumObjectKind Kind, bool Stands, int X, int Y, int Width, int Height,
    byte Primary, byte Secondary, string Team = "", string Text = "")
{
    public const int MinSize = 8, MaxText = 32;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StadiumPicture? Picture { get; init; }
    // A portable custom team badge stays attached until the editor picks a new team.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReadOnlyMemory<byte>? Badge { get; init; }
    public byte[]? ResolveBadge(Func<string, byte[]?> emblem) =>
        Kind is StadiumObjectKind.Emblem or StadiumObjectKind.Flag && Team.Length > 0
            ? Badge?.ToArray() ?? emblem(Team) : null;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StadiumSlide[]? Slides { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StadiumCrowd? Crowd { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StadiumCloth? Cloth { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StadiumEffect? Effect { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StadiumAnimation? Animation { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StadiumTimeline? Timeline { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Group { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hidden { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Locked { get; init; }

    public StadiumObject Copy() => Slides == null && Crowd == null && Animation == null && Timeline == null ? this :
        this with { Slides = Slides?.ToArray(), Crowd = Crowd?.Copy(), Animation = Animation?.Copy(), Timeline = Timeline?.Copy() };
    [JsonIgnore] public int Minimum => Kind is StadiumObjectKind.Picture or StadiumObjectKind.Animation ? 1 : MinSize;

    internal bool Valid()
    {
        int w = Stands ? StadiumFile.StandWidth : StadiumFile.PitchWidth;
        int h = Stands ? StadiumFile.StandHeight : StadiumFile.PitchHeight;
        if (Badge is { } badge && (Kind is not (StadiumObjectKind.Emblem or StadiumObjectKind.Flag)
            || string.IsNullOrEmpty(Team) || badge.Length != T358SpriteImage.EmblemSize * T358SpriteImage.EmblemSize
            || badge.Span.IndexOfAnyExceptInRange((byte)0, (byte)64) >= 0)) return false;
        if (Timeline?.Valid() == false || !StadiumLayers.ValidName(Name) || !StadiumLayers.ValidName(Group) ||
            (Kind == StadiumObjectKind.Animation) != (Animation != null) || Animation?.Valid() == false) return false;
        if ((Kind is StadiumObjectKind.Drum or StadiumObjectKind.Smoke or StadiumObjectKind.Confetti) != (Effect != null))
            return false;
        if (Effect is { } fx && (fx.Side is < -1 or > 1 || fx.Speed is < 1 or > 10 || fx.Density is < 1 or > 10 ||
            (Kind != StadiumObjectKind.Smoke && fx.GoalOnly))) return false;
        if (Cloth != null && (Kind is not (StadiumObjectKind.Flag or StadiumObjectKind.Banner)
            || Cloth.Amplitude is < 1 or > 12 || Cloth.Ticks is < 1 or > 12)) return false;
        if (Crowd != null && (Kind != StadiumObjectKind.Fans || !Crowd.Valid())) return false;
        if (Slides != null && (Kind != StadiumObjectKind.Banner || Slides.Length is < 1 or > StadiumSlide.Limit ||
            Array.Exists(Slides, slide => slide == null || !slide.Valid()))) return false;
        return Enum.IsDefined(Kind) && (Kind == StadiumObjectKind.Picture) == (Picture != null) &&
            (Picture == null || (Picture.Width <= w && Picture.Height <= h)) &&
            Width >= Minimum && Width <= w && Height >= Minimum && Height <= h &&
            X >= 0 && X <= w - Width && Y >= 0 && Y <= h - Height &&
            Primary is >= 1 and <= 64 && Secondary is >= 1 and <= 64 &&
            Team is { Length: <= 160 } && (Kind != StadiumObjectKind.Emblem || Team.Length > 0) &&
            Text is { Length: <= MaxText } && !Array.Exists(Text.ToCharArray(), char.IsControl);
    }

    /// <summary>Rasterize once when opening a match, or when the editor preview changes.
    /// The live skin still protects the scoreboard and applies the game's palette fade.</summary>
    public void Draw(byte[] layer, PixelFont font, Func<string, byte[]?> emblem,
        byte[]? owners = null, byte owner = 0, int slide = 0)
    {
        int stride = Stands ? StadiumFile.StandWidth : StadiumFile.PitchWidth;
        if (!Valid() || (owners != null && owners.Length != layer.Length) || layer.Length != stride * (Stands ? StadiumFile.StandHeight : StadiumFile.PitchHeight))
            throw new ArgumentException("Invalid stadium object or destination");
        if (Hidden || Effect != null || Animation != null) return; // Procedural elements are composed with moving fabric.
        const int size = T358SpriteImage.EmblemSize;
        byte[]? badge = ResolveBadge(emblem);
        if (badge != null && badge.Length != size * size) throw new ArgumentException("Invalid team emblem");
        if (Kind == StadiumObjectKind.Emblem && badge == null) return;

        var board = Kind == StadiumObjectKind.Banner ? BannerPixels(font, slide) : null;

        var supporter = Crowd is { Enabled: true } ? FanPixels(Crowd.Reactions[0][0]) : null;
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            byte ink = Kind switch
            {
                StadiumObjectKind.Picture => Picture!.Sample(x, y, Width, Height),
                StadiumObjectKind.Emblem => badge![y * size / Height * size + x * size / Width],
                StadiumObjectKind.Flag => Flag(x, y, badge),
                StadiumObjectKind.Banner => board![y * Width + x],
                _ => Fan(x, y, supporter)
            };
            if (ink == 0) continue;
            int dest = (Y + y) * stride + X + x;
            layer[dest] = ink;
            if (owners != null) owners[dest] = owner;
        }
    }

    public byte[] BannerPixels(PixelFont font, int slide)
    {
        if (Kind != StadiumObjectKind.Banner || !Valid()) throw new InvalidOperationException("Invalid advertising board");
        var page = Slides?[slide];
        string text = page?.Text ?? Text;
        int textWidth = PixelFont.Measure(text);
        var glyphs = new byte[textWidth * PixelFont.Size];
        if (textWidth > 0) font.Draw(glyphs, textWidth, 0, 0, text, Secondary);
        var pixels = new byte[Width * Height];
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
            pixels[y * Width + x] = Banner(x, y, glyphs, textWidth);

        if (page?.Picture is { } picture)
        {
            int w = Width - 4, h = Height - 4;
            if (w * picture.Height > h * picture.Width) w = Math.Max(1, h * picture.Width / picture.Height);
            else h = Math.Max(1, w * picture.Height / picture.Width);
            int start = (Height - h) / 2 * Width + (Width - w) / 2;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                byte ink = picture.Sample(x, y, w, h);
                if (ink != 0) pixels[start + y * Width + x] = ink;
            }
        }
        return pixels;
    }

    private byte Banner(int x, int y, byte[] glyphs, int textWidth)
    {
        if (x == 0 || y == 0 || x == Width - 1 || y == Height - 1) return Secondary;
        if (textWidth == 0) return Primary;
        int scale = Math.Max(1, Math.Min((Width - 4) / textWidth, (Height - 4) / PixelFont.Size));
        int w = Math.Min(Width - 4, textWidth * scale), h = Math.Min(Height - 4, PixelFont.Size * scale);
        x -= (Width - w) / 2;
        y -= (Height - h) / 2;
        if ((uint)x >= w || (uint)y >= h) return Primary;
        byte ink = glyphs[y * PixelFont.Size / h * textWidth + x * textWidth / w];
        return ink == 0 ? Primary : ink;
    }

    // Keep the original fixed silhouette for legacy objects. An animated flag carries
    // the same badge on a flat source and the presenter bends the entire column.
    public byte[] FlagPixels(byte[]? badge)
    {
        if (Kind != StadiumObjectKind.Flag || !Valid() ||
            (badge != null && badge.Length != T358SpriteImage.EmblemSize * T358SpriteImage.EmblemSize))
            throw new ArgumentException("Invalid flag or emblem");
        var data = new byte[Width * Height];
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++) data[y * Width + x] = Flag(x, y, badge, flat: true);
        return data;
    }

    private byte Flag(int x, int y, byte[]? badge, bool flat = false)
    {
        int pole = Math.Max(1, Width / 32);
        if (x < pole) return 0x31;
        x -= pole;
        int w = Width - pole, h = Height * 2 / 3;
        int wave = (x * 16 / w) switch { < 2 => 1, < 6 => 0, < 8 => 1, < 10 => 2, < 14 => 3, _ => 2 };
        if (!flat) y -= wave * Math.Max(1, Height / 24);
        if ((uint)y >= h) return 0;
        if (badge != null)
        {
            const int size = T358SpriteImage.EmblemSize;
            int side = Math.Min(w, h) * 3 / 4;
            int u = x - (w - side) / 2, v = y - (h - side) / 2;
            if ((uint)u < side && (uint)v < side && badge[v * size / side * size + u * size / side] is > 0 and var ink)
                return ink;
        }
        return y * 2 < h ? Primary : Secondary;
    }

    // Original 12 × 14 supporter motif. Resizing extends the crowd without stretching faces.
    private static readonly string[] Supporter =
    {
        "...######...", "..#AAAAAA#..", "..#BBBBBB#..", "..#SSSSSS#..",
        "S.#S#SS#S#.S", "S.#SSSSSS#.S", "A.#S#WW#S#.A", "A..#SSSS#..A",
        ".AA######AA.", "..ABBBBBBA..", "..AAAAAAAA..", "..AABBBBAA..",
        "..AAAAAAAA..", ".##########."
    };

    private byte Fan(int x, int y, byte[]? sprite)
    {
        int row = y / 14;
        x += (row & 1) * 6;
        bool alternate = ((x / 12 + row) & 1) != 0;
        if (sprite != null) return sprite[(alternate ? 168 : 0) + (y % 14) * 12 + x % 12];
        return Supporter[y % 14][x % 12] switch
        {
            'A' => alternate ? Secondary : Primary,
            'B' => alternate ? Primary : Secondary,
            'S' => 0x28,
            'W' => 0x31,
            _ => 0x10
        };
    }
}
