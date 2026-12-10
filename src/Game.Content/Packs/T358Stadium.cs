using System;
using System.Security.Cryptography;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// E22.c: the background tiles and colours of T358's stadium screens (00/05 after a goal, 00/08 half time, 00/0A victory, 00/0C tie),
    /// built by the pack builder from the developer's own T358 ROM into the local pack (kind <c>stadium-image</c>, docs/CONTENT_PACKS.md
    /// §3.18), with the tiles of the hack's HUD table that draw the "GOAL!" band. Only the colour choice is in the repository; the tiles
    /// come from the ROM.
    /// <para>Evidence (tasks/E22-screen-polish/c-goal-screen/NOTES.md): T358Machine at 00/08 (clock poked to 0:03) against the presentation's
    /// own 00/08: the name tables and attribute tables are the original's, cell for cell, except the ground rows 24-29 (T358 writes tiles
    /// $10, $20, $02, $02, $20, $20 where the original has $11, $21 ×5) and the score. Background tile n is the 32-byte tile at CHR $A000 +
    /// n × 32 (four planes at +0, +8, +16, +24). The hack's palette rows 0-3 hold colour values whose RGB ($401B) are the NES colours below
    /// (band $21/$12, ground $2A/$1A, scoreboard $00/$27, crowd $2B/$26, white $30, black $0F).</para>
    /// </summary>
    public static class T358Stadium
    {
        public const string Path = "graphics/t358-stadium.bin";
        public const int Tiles = 256, TilePixels = 64, Rows = 4, RowColours = 16;
        public const int PaletteOffset = 8, PixelOffset = PaletteOffset + Rows * RowColours, HudOffset = PixelOffset + Tiles * TilePixels,
            Bytes = HudOffset + Tiles * TilePixels;

        private const int Header = 16, Prg = 0x200000, ChrBase = 0xA000, HudChrBase = 0x0000, TileBytes = 32;
        private static readonly byte[] Magic = { (byte)'K', (byte)'T', (byte)'3', (byte)'5', (byte)'8', (byte)'S', (byte)'T', (byte)'1' };

        private const byte K = 0x0F, W = 0x30;

        // Palette rows 0-3 as NES colours (T358Machine 00/08: palette RAM values → RGB through $401B).
        private static readonly byte[][] Colours =
        {
            new byte[] { K, W, 0x21, 0x12, K, K, K, K, K, K, K, K, K, K, K, K },     // 0: TECHNOS band
            new byte[] { K, W, 0x2A, 0x1A, K, K, K, K, K, K, K, K, K, K, K, K },     // 1: ground (grass)
            new byte[] { K, W, 0x00, 0x27, K, K, K, K, K, K, K, K, K, K, K, K },     // 2: scoreboard
            new byte[] { K, W, 0x2B, 0x26, K, K, K, K, K, K, K, K, K, K, K, K },     // 3: crowd
        };

        /// <summary>The picture file of <paramref name="t358"/> (the whole ROM file). Throws <see cref="ArgumentException"/> for another file.</summary>
        public static byte[] PackFile(byte[] t358)
        {
            if (t358 is null) throw new ArgumentNullException(nameof(t358));
            string sha = Convert.ToHexString(SHA256.HashData(t358)).ToLowerInvariant();
            if (sha != T358Font.Sha256) throw new ArgumentException($"Not the T358 ROM the stadium offsets belong to (SHA-256 {sha}, expected {T358Font.Sha256}).", nameof(t358));
            var file = new byte[Bytes];
            Magic.CopyTo(file, 0);
            for (int r = 0; r < Rows; r++) Colours[r].CopyTo(file, PaletteOffset + r * RowColours);
            Decode(t358.AsSpan(Header + Prg + ChrBase, Tiles * TileBytes), file.AsSpan(PixelOffset, Tiles * TilePixels));
            Decode(t358.AsSpan(Header + Prg + HudChrBase, Tiles * TileBytes), file.AsSpan(HudOffset, Tiles * TilePixels));
            return file;
        }

        // 32-byte tiles (four planes at +0, +8, +16, +24) to one colour number per pixel.
        private static void Decode(ReadOnlySpan<byte> chr, Span<byte> pixels)
        {
            for (int t = 0; t < Tiles; t++)
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 8; x++)
                    {
                        int a = t * TileBytes + y, bit = 7 - x;
                        pixels[t * TilePixels + y * 8 + x] =
                            (byte)((chr[a] >> bit & 1) | (chr[a + 8] >> bit & 1) << 1 | (chr[a + 16] >> bit & 1) << 2 | (chr[a + 24] >> bit & 1) << 3);
                    }
        }

        /// <summary>The NES colours of palette rows 0-3 (<see cref="Rows"/> × <see cref="RowColours"/>) of a stadium file.</summary>
        public static byte[] Palette(byte[] file) => Check(file).AsSpan(PaletteOffset, Rows * RowColours).ToArray();

        /// <summary>The colour numbers (0-15) of the 256 stadium tiles, 64 per tile row by row, of a stadium file.</summary>
        public static byte[] TilePixelValues(byte[] file) => Check(file).AsSpan(PixelOffset, Tiles * TilePixels).ToArray();

        /// <summary>The colour numbers of the 256 tiles of T358's HUD table (CHR $0000: the "GOAL!" band after a goal), as
        /// <see cref="TilePixelValues"/>.</summary>
        public static byte[] HudPixelValues(byte[] file) => Check(file).AsSpan(HudOffset, Tiles * TilePixels).ToArray();

        private static byte[] Check(byte[] file)
        {
            if (file is null) throw new ArgumentNullException(nameof(file));
            if (file.Length != Bytes || !file.AsSpan(0, Magic.Length).SequenceEqual(Magic))
                throw new FormatException($"A stadium image is \"KT358ST1\", 64 palette bytes and 2 x 256 x 64 colour numbers ({Bytes} bytes).");
            for (int i = PaletteOffset; i < PixelOffset; i++)
                if (file[i] >= 0x40) throw new FormatException($"Colour {file[i]:X2} at byte {i} is not a NES colour.");
            for (int i = PixelOffset; i < Bytes; i++)
                if (file[i] >= RowColours) throw new FormatException($"Colour number {file[i]} at byte {i} is above 15.");
            return file;
        }

        /// <summary>Checks a stadium image file.</summary>
        public static void Parse(byte[] bytes, string packId, string path)
        {
            try { Check(bytes); }
            catch (FormatException e) { throw new PackValidationException(PackError.InvalidValue, packId, path, e.Message); }
        }
    }
}
