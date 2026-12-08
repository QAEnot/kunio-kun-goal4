using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Kunio.Game.Content.Text;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// E15.b: the font of the T358 hack (developer, 2026-11-25: "the font is taken from T358"), read from the developer's own T358 ROM by
    /// the pack builder. Only where each character lies is in the repository; the glyphs go into the local pack (<c>font/font.json</c>).
    /// <para>Where (research/notes/T358-FONT.md): the CHR after the 2 MiB PRG holds 32-byte tiles; a glyph is plane 0, the first 8 bytes
    /// of its tile (plane 1 is its inverse). Pages: $4000 Latin capitals, $5000 digits and Cyrillic capitals, $5800 Cyrillic small letters and
    /// signs, $6000 the HUD's colon. Seen on the menus and the HUD (T358Machine run, tile dump of the background).</para>
    /// </summary>
    public static class T358Font
    {
        /// <summary>SHA-256 of the T358 ROM file the offsets belong to (research/notes/T358.md).</summary>
        public const string Sha256 = "9145c80712b027b796903a81e8a294256a6c2cb67779831982e06b97dba13a6a";

        private const int PrgSize = 0x200000, Header = 16, TileBytes = 32;

        /// <summary>E18.l: the glyph of the card icon "×" of 02/87 (<see cref="Masked"/>).</summary>
        public const string CardCross = "☹";

        /// <summary>E18.l: glyphs taken by shape: every pixel of a colour other than 0 and 2 (the background), not plane 0.</summary>
        public static IReadOnlyCollection<string> Masked => MaskedSet;

        private static readonly HashSet<string> MaskedSet = new(StringComparer.Ordinal) { CardCross };

        /// <summary>Character → CHR offset of its tile (after the PRG).</summary>
        public static IReadOnlyList<(string Char, int Offset)> Map { get; } = BuildMap();

        private static List<(string, int)> BuildMap()
        {
            var map = new List<(string, int)>();
            void Run(string chars, int page, int first)
            {
                for (int i = 0; i < chars.Length; i++)
                    if (chars[i] != '_') map.Add((chars[i].ToString(), page + (first + i) * TileBytes));
            }
            Run("0123456789", 0x5000, 0);
            Run("АБВГДЕ_ЖЗИЙКЛМНОПРСТУФХЦЧШЩЬЫЭЮЯ", 0x5000, 32);      // tile 38: the dots of Ё for the row above
            Run("абвгдеёжзийклмнопрстуфхцчшщъыьэю", 0x5800, 0);
            Run(".,?!", 0x5800, 32);
            Run("—", 0x5800, 36);
            Run("◀←→", 0x5800, 37);
            Run("♥☺★%▶▼я+-()", 0x5800, 41);
            Run("ABCDEFGHIJKLMNOP", 0x4000, 80);
            Run("RSTU_WX", 0x4000, 97);
            Run("'", 0x4000, 117);
            Run(":", 0x6000, 100);
            Run("⚽", 0x4000, 4);                                              // the ball of the menu headers (E14.a)
            Run("♪", 0x4000, 32);                                             // the locker room's "Музыка ♪" (E18.j, 02/84 cell $440)
            // E18.l, the tactics screen 02/87: the squares of the substitutes' numbers 1-6, the player markers 1-12 and the captain's C,
            // and the card icon "×" (a face, not a cross; its colour 6 has no plane-0 bit, so it is taken by its shape: Masked).
            Run("❶❷❸❹❺❻", 0x5000, 16);
            Run("①②③④⑤⑥⑦⑧⑨⑩⑪⑫ⓅⒸ", 0x4000, 64);
            Run(CardCross, 0x4000, 119);
            return map;
        }

        /// <summary>The glyphs of <paramref name="t358"/> (the whole ROM file). Throws <see cref="ArgumentException"/> for another file.</summary>
        public static IReadOnlyDictionary<string, byte[]> Extract(byte[] t358)
        {
            if (t358 is null) throw new ArgumentNullException(nameof(t358));
            string sha = Convert.ToHexString(SHA256.HashData(t358)).ToLowerInvariant();
            if (sha != Sha256) throw new ArgumentException($"Not the T358 ROM the font offsets belong to (SHA-256 {sha}, expected {Sha256}).", nameof(t358));
            var glyphs = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach ((string c, int offset) in Map)
                glyphs[c] = MaskedSet.Contains(c) ? Shape(t358.AsSpan(Header + PrgSize + offset, TileBytes))
                    : t358.AsSpan(Header + PrgSize + offset, PixelFont.Size).ToArray();
            return glyphs;
        }

        // Rows of the pixels whose 4-bit colour (planes 0-3, 8 bytes each) is neither 0 nor 2.
        private static byte[] Shape(ReadOnlySpan<byte> tile)
        {
            var rows = new byte[PixelFont.Size];
            for (int r = 0; r < 8; r++)
                for (int c = 0; c < 8; c++)
                {
                    int b = 7 - c, v = (tile[r] >> b & 1) | (tile[r + 8] >> b & 1) << 1 | (tile[r + 16] >> b & 1) << 2 | (tile[r + 24] >> b & 1) << 3;
                    if (v != 0 && v != 2) rows[r] |= (byte)(1 << b);
                }
            return rows;
        }

        /// <summary>The pack file <c>font/font.json</c> of <paramref name="t358"/>.</summary>
        public static byte[] PackFile(byte[] t358) => PixelFont.Write(Extract(t358), "Extracted locally from the T358 ROM (E15.b); not for the repository.");
    }
}
