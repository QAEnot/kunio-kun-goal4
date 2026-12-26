using System;
using System.Runtime.InteropServices;

namespace Kunio.Client.Video;

/// <summary>
/// The 64 display colours of the NES colour indices: 192 bytes, 64 × (R, G, B), from the content pack's
/// <c>palette/nes.pal</c> (the classic value is Mesen's palette, measured by scripts/Export-MesenPalette.ps1).
/// Emphasis bits are not used by the game, so the index is the low 6 bits.
/// </summary>
public sealed class NesPalette
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Rgb24 { public byte R, G, B; }

    public const int Bytes = 192;
    private readonly byte[] _rgb;

    public NesPalette(byte[] rgb)
    {
        if (rgb is null) throw new ArgumentNullException(nameof(rgb));
        if (rgb.Length != Bytes) throw new ArgumentException($"A NES palette is {Bytes} bytes (64 x RGB), not {rgb.Length}.", nameof(rgb));
        _rgb = (byte[])rgb.Clone();
    }

    /// <summary>Converts colour indices (any frame size) to RGB (row-major, 3 bytes per pixel).</summary>
    public void ToRgb(ReadOnlySpan<byte> indices, byte[] rgb) => ToRgb(indices, rgb, null);

    /// <summary>As above; with <paramref name="extra"/> the indices from 64 take their RGB from it (3 bytes each, E16.c: the T358
    /// players' colours), else only the low 6 bits count.</summary>
    public void ToRgb(ReadOnlySpan<byte> indices, Span<byte> rgb, byte[]? extra)
    {
        ToRgbRect(indices, indices.Length, (0, 0, indices.Length, 1), rgb, extra);
    }

    /// <summary>Convert only the visible rows. Each call owns its table so highlight encoding
    /// and presentation can use the same palette concurrently.</summary>
    internal void ToRgbRect(ReadOnlySpan<byte> indices, int stride, (int X, int Y, int Width, int Height) rect,
        Span<byte> rgb, byte[]? extra)
    {
        var (x, y, width, height) = rect;
        if (width <= 0 || height <= 0 || x < 0 || y < 0 || stride < width || x > stride - width ||
            ((long)y + height - 1) * stride + x + width > indices.Length)
            throw new ArgumentException("Invalid picture rectangle.", nameof(rect));
        if ((long)width * height > rgb.Length / 3)
            throw new ArgumentException("The RGB buffer is too small.", nameof(rgb));

        Span<byte> table = stackalloc byte[256 * 3];
        _rgb.CopyTo(table);
        if (extra == null)
        {
            // With no sprite colours the upper two bits are ignored.
            _rgb.CopyTo(table[Bytes..]);
            table[..(2 * Bytes)].CopyTo(table[(2 * Bytes)..]);
        }
        else
        {
            // Some previews supply just the extra colours in use.
            int count = Math.Min(extra.Length, table.Length - Bytes);
            extra.AsSpan(0, count).CopyTo(table[Bytes..]);
            table = table[..(Bytes + count)];
        }

        var palette = MemoryMarshal.Cast<byte, Rgb24>(table);
        var target = MemoryMarshal.Cast<byte, Rgb24>(rgb);
        for (int row = 0; row < height; row++)
        {
            var pixels = indices.Slice((y + row) * stride + x, width);
            var output = target.Slice(row * width, width);
            for (int i = 0; i < pixels.Length; i++)
                output[i] = palette[pixels[i]];
        }
    }
}
