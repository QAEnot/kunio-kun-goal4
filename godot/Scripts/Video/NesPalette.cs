using System;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Client.Video;

/// <summary>
/// The 64 display colours of the NES colour indices: 192 bytes, 64 × (R, G, B), from the content pack's
/// <c>palette/nes.pal</c> (the classic value is Mesen's palette, measured by scripts/Export-MesenPalette.ps1).
/// Emphasis bits are not used by the game, so the index is the low 6 bits.
/// </summary>
public sealed class NesPalette
{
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
        if (indices.Length == 0) throw new ArgumentException("No pixels.", nameof(indices));
        if (rgb.Length < indices.Length * 3) throw new ArgumentException("The RGB buffer is too small.", nameof(rgb));
        for (int i = 0, o = 0; i < indices.Length; i++, o += 3)
        {
            int index = indices[i];
            if (extra != null && index >= 64)
            {
                int e = (index - 64) * 3;
                rgb[o] = extra[e]; rgb[o + 1] = extra[e + 1]; rgb[o + 2] = extra[e + 2];
                continue;
            }
            int c = (index & 0x3F) * 3;
            rgb[o] = _rgb[c]; rgb[o + 1] = _rgb[c + 1]; rgb[o + 2] = _rgb[c + 2];
        }
    }
}
