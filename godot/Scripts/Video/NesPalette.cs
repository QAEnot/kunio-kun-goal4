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

    /// <summary>Converts 256×240 colour indices to RGB (row-major, 3 bytes per pixel).</summary>
    public void ToRgb(ReadOnlySpan<byte> indices, byte[] rgb)
    {
        if (indices.Length != PpuFrame.Width * PpuFrame.Height) throw new ArgumentException("A frame is 256x240 indices.", nameof(indices));
        if (rgb.Length < indices.Length * 3) throw new ArgumentException("The RGB buffer is too small.", nameof(rgb));
        for (int i = 0, o = 0; i < indices.Length; i++, o += 3)
        {
            int c = (indices[i] & 0x3F) * 3;
            rgb[o] = _rgb[c]; rgb[o + 1] = _rgb[c + 1]; rgb[o + 2] = _rgb[c + 2];
        }
    }
}
