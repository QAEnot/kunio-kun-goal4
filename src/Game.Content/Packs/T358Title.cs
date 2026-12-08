using System;
using System.Security.Cryptography;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// E18.p: the background of the T358 hack's title screen 01/0A (logo, credits, "Нажмите Старт!", © 1993 TECHNOS JAPAN CORP.), built
    /// by the pack builder from the developer's own T358 ROM into the local pack as a picture of NES colour indices (kind
    /// <c>title-image</c>, docs/CONTENT_PACKS.md §3.16). Only where each tile lies, the attribute table and the colour choice are in the
    /// repository; the tiles come from the ROM.
    /// <para>Evidence (tasks/E18-t358-screens/p-title/NOTES.md): T358Machine run to 01/0A (frame 449). Background table 0 with MMC3 R0 = 4,
    /// R1 = 6 and outer bits 0: the 256 tiles of CHR $2000-$3FFF (32-byte tiles, planes at +0, +8, +16, +24). The name table below and
    /// attributes as read from its VRAM; the hack's colours of palette rows 0-3 ($3F00-$3F3F, RGB through $401B) are four: blue
    /// (0, 112, 236), white, red (228, 0, 88) and black, here NES $12, $30, $15, $0F. The picture equals the emulator's frame without
    /// sprites (Nes.Oracle.Tests T358TitleTests).</para>
    /// </summary>
    public static class T358Title
    {
        public const string Path = "graphics/t358-title.bin";
        public const int Width = 256, Height = 240, Bytes = 8 + Width * Height;

        private const int Header = 16, Prg = 0x200000, ChrBase = 0x2000, TileBytes = 32;
        private static readonly byte[] Magic = { (byte)'K', (byte)'T', (byte)'3', (byte)'5', (byte)'8', (byte)'T', (byte)'I', (byte)'1' };

        // Rows filled with a tile other than 0 (0-2 and 27-29 black, 26 the bottom band).
        private static readonly (int Row, int Tile)[] Fills = { (0, 3), (1, 3), (2, 3), (26, 0x0D), (27, 3), (28, 3), (29, 3) };

        // (row, column, first tile, count, step): runs of tiles; step 1 counts up, 0 repeats.
        private static readonly (int Row, int Column, int Tile, int Count, int Step)[] Runs =
        {
            (3, 4, 0x29, 1, 0), (3, 10, 0x29, 1, 0),
            (4, 4, 0x04, 12, 1), (5, 4, 0x14, 12, 1), (6, 4, 0x10, 2, 1),
            (7, 4, 0x20, 9, 1), (7, 13, 0x50, 12, 1), (8, 4, 0x30, 9, 1), (8, 13, 0x60, 12, 1), (9, 4, 0x40, 9, 1), (9, 13, 0x70, 16, 1),
            (10, 3, 0x80, 16, 1), (11, 3, 0x90, 16, 1), (12, 3, 0xA0, 16, 1), (13, 3, 0xB0, 16, 1), (14, 3, 0xC0, 16, 1), (15, 3, 0xD0, 10, 1),
            (22, 8, 0xE1, 7, 1), (22, 16, 0xE8, 6, 1), (23, 6, 0xDA, 18, 0),
            (25, 2, 0x02, 1, 0), (25, 3, 0xDB, 1, 0), (25, 4, 0x02, 1, 0), (25, 5, 0xDC, 4, 1), (25, 9, 0x02, 1, 0), (25, 10, 0xF0, 7, 1),
            (25, 17, 0x02, 1, 0), (25, 18, 0xF7, 5, 1), (25, 23, 0x02, 1, 0), (25, 24, 0xFC, 4, 1), (25, 28, 0xEF, 1, 0), (26, 3, 0xEE, 1, 0),
        };

        /// <summary>"Нажмите Старт!": name table row 22, columns 8-21 (it blinks: <see cref="PressStartShown"/>).</summary>
        public const int PressStartRow = 22, PressStartFirstColumn = 8, PressStartLastColumn = 21;

        // The attribute table ($23C0-$23FF): palette row 1 on the red word of the logo, 2 from tile row 12.
        private static readonly byte[] Attributes =
        {
            0, 0, 0, 0, 0, 0, 0, 0,
            0, 0x50, 0x10, 0, 0, 0, 0, 0,
            0, 0x05, 0x01, 0, 0, 0, 0, 0,
            0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA,
            0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA,
            0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA,
            0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA, 0xAA,
            0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A,
        };

        private const byte Blue = 0x12, White = 0x30, Red = 0x15, Black = 0x0F;

        // Palette rows 0-3 as NES colours (colour 0 of every row is the backdrop, blue).
        private static readonly byte[][] Rows =
        {
            new byte[] { Blue, White, Red, Black, Black, Black, Black, Black, Black, Black, Black, Black, Black, Black, Black, Black },
            new byte[] { Blue, White, Black, Red, Black, Black, Black, Black, Blue, Blue, Blue, Blue, Blue, Blue, Blue, Blue },
            new byte[] { Blue, White, Blue, Black, Black, Blue, Blue, Blue, Blue, Blue, Blue, Blue, Blue, Blue, Blue, Blue },
            new byte[] { Blue, White, Blue, Black, Black, Blue, Blue, Blue, Blue, Blue, Blue, Blue, Blue, Blue, Blue, Blue },
        };

        /// <summary>The background colour (NES $12).</summary>
        public const byte Backdrop = Blue;

        /// <summary>T358 01/0A: "Нажмите Старт!" is shown in frame <paramref name="frame"/> since the screen opened (0-4 hidden, 5-7 shown,
        /// then 12 hidden and 12 shown; T358Machine).</summary>
        public static bool PressStartShown(long frame) => frame >= 5 && (frame < 8 || (frame - 8) / 12 % 2 == 1);

        /// <summary>The name table: tile of each of the 30 × 32 cells.</summary>
        public static byte[] NameTable()
        {
            var cells = new byte[30 * 32];
            foreach ((int row, int tile) in Fills) cells.AsSpan(row * 32, 32).Fill((byte)tile);
            foreach ((int row, int column, int tile, int count, int step) in Runs)
                for (int i = 0; i < count; i++) cells[row * 32 + column + i] = (byte)(tile + i * step);
            return cells;
        }

        /// <summary>The picture file of <paramref name="t358"/> (the whole ROM file). Throws <see cref="ArgumentException"/> for another file.</summary>
        public static byte[] PackFile(byte[] t358)
        {
            if (t358 is null) throw new ArgumentNullException(nameof(t358));
            string sha = Convert.ToHexString(SHA256.HashData(t358)).ToLowerInvariant();
            if (sha != T358Font.Sha256) throw new ArgumentException($"Not the T358 ROM the title offsets belong to (SHA-256 {sha}, expected {T358Font.Sha256}).", nameof(t358));
            ReadOnlySpan<byte> chr = t358.AsSpan(Header + Prg + ChrBase, 256 * TileBytes);
            byte[] cells = NameTable();
            var file = new byte[Bytes];
            Magic.CopyTo(file, 0);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    int tx = x >> 3, ty = y >> 3;
                    int a = cells[ty * 32 + tx] * TileBytes + (y & 7), bit = 7 - (x & 7);
                    int c = (chr[a] >> bit & 1) | (chr[a + 8] >> bit & 1) << 1 | (chr[a + 16] >> bit & 1) << 2 | (chr[a + 24] >> bit & 1) << 3;
                    int row = Attributes[(ty >> 2) * 8 + (tx >> 2)] >> (((ty & 2) << 1) | (tx & 2)) & 3;
                    file[8 + y * Width + x] = Rows[row][c];
                }
            return file;
        }

        /// <summary>The NES colour indices (<see cref="Width"/> × <see cref="Height"/>) of a picture file.</summary>
        public static byte[] Pixels(byte[] file)
        {
            if (file is null) throw new ArgumentNullException(nameof(file));
            if (file.Length != Bytes || !file.AsSpan(0, Magic.Length).SequenceEqual(Magic))
                throw new FormatException($"A title image is \"KT358TI1\" and {Width} x {Height} colour bytes ({Bytes} bytes).");
            for (int i = 8; i < file.Length; i++)
                if (file[i] >= 0x40) throw new FormatException($"Colour {file[i]:X2} at byte {i} is not a NES colour.");
            return file.AsSpan(8).ToArray();
        }

        /// <summary>Checks a title image file.</summary>
        public static void Parse(byte[] bytes, string packId, string path)
        {
            try { Pixels(bytes); }
            catch (FormatException e) { throw new PackValidationException(PackError.InvalidValue, packId, path, e.Message); }
        }
    }
}
