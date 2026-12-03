using System;
using System.IO;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// A sprite sheet (kind <c>sprite-sheet</c>, docs/CONTENT_PACKS.md §3.15, E16.b): an indexed PNG of 8 × 8 cells that replace CHR
    /// tiles <see cref="FirstTile"/>, <see cref="FirstTile"/> + 1, … (cells left to right, then top to bottom) in the modern view's
    /// players. Pixel index 0 is transparent, 1-8 the kit roles (outline, skin, hair, shirt, shirt shade, shorts, shorts shade, socks),
    /// 9-15 the sheet's own colours (PLTE entries 9-15).
    /// </summary>
    public sealed class SpriteSheet
    {
        /// <summary>CHR ROM tiles (16 bytes each).</summary>
        public const int ChrTiles = ContentPack.ChrBytes / 16;

        public const int Roles = 8, OwnColours = 7, MaxIndex = 15;

        internal SpriteSheet(int firstTile, int tileCount, byte[] pixels, byte[] colours)
        {
            FirstTile = firstTile; TileCount = tileCount; Pixels = pixels; Colours = colours;
        }

        /// <summary>The first CHR ROM tile replaced (CHR offset / 16).</summary>
        public int FirstTile { get; }

        public int TileCount { get; }

        /// <summary>64 indices per tile (row by row), tile after tile.</summary>
        public byte[] Pixels { get; }

        /// <summary>RGB of indices 9-15 (21 bytes; an index past the PLTE is black).</summary>
        public byte[] Colours { get; }

        /// <summary>Parses a sheet; errors are <see cref="PackValidationException"/> (<see cref="PackError.InvalidValue"/>).</summary>
        public static SpriteSheet Parse(byte[] png, int firstTile, string? packId, string path)
        {
            IndexedPng image;
            try { image = IndexedPng.Decode(png); }
            catch (InvalidDataException e) { throw Error(packId, path, $"not a supported indexed PNG: {e.Message}"); }
            if (image.Width % 8 != 0 || image.Height % 8 != 0) throw Error(packId, path, "the image must be a whole number of 8 × 8 cells");
            int columns = image.Width / 8, count = columns * (image.Height / 8);
            if (firstTile < 0 || firstTile + count > ChrTiles)
                throw Error(packId, path, $"'chrTile' {firstTile} + {count} cells must lie inside the {ChrTiles} CHR tiles");
            var pixels = new byte[count * 64];
            for (int t = 0; t < count; t++)
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 8; x++)
                    {
                        byte v = image.Pixels[((t / columns) * 8 + y) * image.Width + (t % columns) * 8 + x];
                        if (v > MaxIndex) throw Error(packId, path, $"pixel index {v} in cell {t}: indices are 0-{MaxIndex}");
                        pixels[t * 64 + y * 8 + x] = v;
                    }
            var colours = new byte[OwnColours * 3];
            for (int i = 0; i < OwnColours; i++)
            {
                int at = (Roles + 1 + i) * 3;
                if (at + 3 <= image.Palette.Length) image.Palette.AsSpan(at, 3).CopyTo(colours.AsSpan(i * 3));
            }
            return new SpriteSheet(firstTile, count, pixels, colours);
        }

        private static PackValidationException Error(string? packId, string path, string detail) =>
            new PackValidationException(PackError.InvalidValue, packId, path, detail);
    }
}
