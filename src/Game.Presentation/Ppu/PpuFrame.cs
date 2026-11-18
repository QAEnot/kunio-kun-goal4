using System;

namespace Kunio.Game.Presentation.Ppu
{
    /// <summary>
    /// One rendered frame: 256×240 NES colour indices (6 bits, palette RAM values) and, per pixel,
    /// whether the background was opaque (needed for sprite priority).
    /// </summary>
    public sealed class PpuFrame
    {
        public const int Width = 256;
        public const int Height = 240;

        public byte[] Pixels { get; } = new byte[Width * Height];

        /// <summary>True where the background pixel had a non-zero pattern value.</summary>
        public bool[] BackgroundOpaque { get; } = new bool[Width * Height];

        public byte this[int x, int y] => Pixels[(y * Width) + x];

        internal Span<byte> Line(int y) => Pixels.AsSpan(y * Width, Width);
    }
}
