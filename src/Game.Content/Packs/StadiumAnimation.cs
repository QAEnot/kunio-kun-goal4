using System;
using System.IO;
using System.Linq;

namespace Kunio.Game.Content.Packs;

public enum ClipMode { Loop, PingPong, Once }
public enum ClipTrigger { Always, Goal, HomeGoal, AwayGoal, Miss, Victory }

/// <summary>Immutable indexed pixels. Zero is transparent, including fully blank cels.</summary>
public sealed class StadiumCel
{
    public int Ticks { get; }
    public ReadOnlyMemory<byte> Pixels { get; }

    public StadiumCel(int ticks, ReadOnlyMemory<byte> pixels)
    {
        if (ticks is < 1 or > 600 || pixels.Length is < 1 or > StadiumAnimation.MaxPixels ||
            pixels.Span.IndexOfAnyExceptInRange((byte)0, (byte)64) >= 0)
            throw new InvalidDataException("Invalid animation frame");
        Ticks = ticks;
        Pixels = pixels.ToArray();
    }
}

public sealed record StadiumAnimation(int Width, int Height, StadiumCel[] Frames,
    ClipMode Mode = ClipMode.Loop, ClipTrigger Trigger = ClipTrigger.Always)
{
    public const int Limit = 32, MaxWidth = 256, MaxHeight = 192;
    // Keep a clip within the same on-disk pixel budget as a full pitch picture.
    public const int MaxPixels = StadiumFile.PitchWidth * StadiumFile.PitchHeight;

    public static bool Fits(int w, int h, int count) =>
        w is >= 1 and <= MaxWidth && h is >= 1 and <= MaxHeight &&
        count is >= 1 and <= Limit && w * h * count <= MaxPixels;

    internal bool Valid() => Frames != null && Fits(Width, Height, Frames.Length) &&
        Enum.IsDefined(Mode) && Enum.IsDefined(Trigger) &&
        Frames.All(f => f != null && f.Pixels.Length == Width * Height);

    public StadiumAnimation Copy() => this with { Frames = Frames.ToArray() };

    public static StadiumAnimation FromSheet(int width, int height, ReadOnlySpan<byte> pixels,
        int columns, int rows, int ticks)
    {
        if (columns is < 1 or > Limit || rows is < 1 or > Limit || width % columns != 0 || height % rows != 0 ||
            !Fits(width / columns, height / rows, columns * rows) || pixels.Length != width * height)
            throw new InvalidDataException("Invalid PNG grid or animation size");
        int w = width / columns, h = height / rows;
        var frames = new StadiumCel[columns * rows];
        var cell = new byte[w * h];
        for (int i = 0; i < frames.Length; i++)
        {
            for (int y = 0; y < h; y++)
                pixels.Slice((i / columns * h + y) * width + i % columns * w, w).CopyTo(cell.AsSpan(y * w));
            frames[i] = new StadiumCel(ticks, cell);
        }
        return new(w, h, frames);
    }

    public byte[] Sheet(int columns)
    {
        if (!Valid() || columns <= 0 || Frames.Length % columns != 0)
            throw new InvalidDataException("Incomplete PNG grid");
        var sheet = new byte[Width * Height * Frames.Length];
        for (int i = 0; i < Frames.Length; i++)
        for (int y = 0; y < Height; y++)
            Frames[i].Pixels.Span.Slice(y * Width, Width).CopyTo(
                sheet.AsSpan(((i / columns * Height + y) * columns + i % columns) * Width));
        return sheet;
    }
}
