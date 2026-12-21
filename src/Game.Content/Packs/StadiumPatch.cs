using System;
using System.Collections.Generic;

namespace Kunio.Game.Content.Packs;

public enum PixelTurn { MirrorX, MirrorY, Clockwise, Counterclockwise }

// A detached indexed rectangle. All operations return new pixels, including overlapping pastes.
public sealed class StadiumPatch
{
    public int Width { get; }
    public int Height { get; }
    public ReadOnlyMemory<byte> Pixels => _pixels;
    private readonly byte[] _pixels;

    public StadiumPatch(int width, int height, ReadOnlySpan<byte> pixels)
    {
        if (!StadiumAnimation.Fits(width, height, 1) || pixels.Length != width * height)
            throw new ArgumentException("Invalid patch size");
        Width = width;
        Height = height;
        _pixels = pixels.ToArray();
    }

    private void Check(int x, int y, int width, int height)
    {
        if (width <= 0 || height <= 0 || x < 0 || y < 0 || x > Width - width || y > Height - height)
            throw new ArgumentOutOfRangeException(nameof(x), "Patch exceeds the canvas");
    }

    public StadiumPatch Crop(int x, int y, int width, int height)
    {
        Check(x, y, width, height);
        var data = new byte[width * height];
        for (int j = 0; j < height; j++)
            Array.Copy(_pixels, (y + j) * Width + x, data, j * width, width);
        return new(width, height, data);
    }

    public StadiumPatch Paste(int x, int y, StadiumPatch patch, bool skipTransparent = false)
    {
        Check(x, y, patch.Width, patch.Height);
        var data = (byte[])_pixels.Clone();
        for (int j = 0; j < patch.Height; j++)
        for (int i = 0; i < patch.Width; i++)
        {
            byte ink = patch._pixels[j * patch.Width + i];
            if (ink != 0 || !skipTransparent) data[(y + j) * Width + x + i] = ink;
        }
        return new(Width, Height, data);
    }

    public StadiumPatch Turn(PixelTurn turn)
    {
        bool swap = turn is PixelTurn.Clockwise or PixelTurn.Counterclockwise;
        int w = swap ? Height : Width;
        var data = new byte[_pixels.Length];
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            int target = turn switch
            {
                PixelTurn.MirrorX => y * w + Width - 1 - x,
                PixelTurn.MirrorY => (Height - 1 - y) * w + x,
                PixelTurn.Clockwise => x * w + Height - 1 - y,
                PixelTurn.Counterclockwise => (Width - 1 - x) * w + y,
                _ => throw new ArgumentOutOfRangeException(nameof(turn))
            };
            data[target] = _pixels[y * Width + x];
        }
        return new(w, swap ? Width : Height, data);
    }

    public StadiumPatch Shift(int dx, int dy)
    {
        var data = new byte[_pixels.Length];
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
            if ((uint)(x + dx) < Width && (uint)(y + dy) < Height)
                data[(y + dy) * Width + x + dx] = _pixels[y * Width + x];
        return new(Width, Height, data);
    }

    // Fill each selected frame from its own seed colour, within this patch.
    public StadiumPatch Fill(int x, int y, byte ink)
    {
        Check(x, y, 1, 1);
        byte old = _pixels[y * Width + x];
        if (ink == old) return this;
        var data = (byte[])_pixels.Clone();
        var queue = new Queue<int>();
        void Visit(int index)
        {
            if (data[index] != old) return;
            data[index] = ink;
            queue.Enqueue(index);
        }
        Visit(y * Width + x);
        while (queue.TryDequeue(out int index))
        {
            if (index % Width > 0) Visit(index - 1);
            if (index % Width < Width - 1) Visit(index + 1);
            if (index >= Width) Visit(index - Width);
            if (index < data.Length - Width) Visit(index + Width);
        }
        return new(Width, Height, data);
    }
}
