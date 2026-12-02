using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// E14.h.3: the players' names of the T358 hack (developer, 2026-12-02: "take the names from T358"), read from the developer's own T358 ROM
    /// by the pack builder into the local pack (<c>text/ru.json</c>, <c>text/en.json</c>); only where they lie is in the repository.
    /// <para>Where (tasks/E14-new-ui/h-lineup-screen/3-player-names/NOTES.md): the CHR at $78000 holds one $200-byte block a T358 team id
    /// (0-13): an ASCII title ("JAPAN 1"), the tactics screen's player cards as name-table bytes ($30-$12F: the card number $90 + n − 1,
    /// a blank, the name), "END_LINE", "TEAM'S NAME" and the team's name. The bytes are the font's tiles (<see cref="T358Font"/>):
    /// $80 + digit, $A0 + capital (А..Я, $A6 the dots of Ё), $C0 + small letter (а..ю), $EF я; $02 is the blank (a space inside a name).</para>
    /// </summary>
    public static class T358Names
    {
        public const int Teams = 14, Players = 6;
        private const int PrgSize = 0x200000, Header = 16, Blocks = PrgSize + 0x78000, BlockSize = 0x200, CardsStart = 0x30, CardsEnd = 0x130;
        private const byte Blank = 0x02;
        private const string Capitals = "АБВГДЕ\0ЖЗИЙКЛМНОПРСТУФХЦЧШЩЬЫЭЮЯ", Small = "абвгдеёжзийклмнопрстуфхцчшщъыьэю";

        /// <summary>Text id of a player: T358 team id and position on the card list (0-5).</summary>
        public static string Id(int team, int player) => $"player.{team}.{player}";

        /// <summary>The character of a name byte, or null for anything else.</summary>
        public static char? Char(byte b)
        {
            if (b >= 0x80 && b <= 0x89) return (char)('0' + b - 0x80);
            if (b >= 0xA0 && b <= 0xBF && Capitals[b - 0xA0] != '\0') return Capitals[b - 0xA0];
            if (b >= 0xC0 && b <= 0xDF) return Small[b - 0xC0];
            if (b == 0xEF) return 'я';
            return null;
        }

        /// <summary>The names, [team id][player 0-5]. Throws <see cref="ArgumentException"/> for another file or a block not as expected.</summary>
        public static IReadOnlyList<string[]> Extract(byte[] t358)
        {
            if (t358 is null) throw new ArgumentNullException(nameof(t358));
            string sha = Convert.ToHexString(SHA256.HashData(t358)).ToLowerInvariant();
            if (sha != T358Font.Sha256) throw new ArgumentException($"Not the T358 ROM the name offsets belong to (SHA-256 {sha}, expected {T358Font.Sha256}).", nameof(t358));
            var teams = new List<string[]>();
            for (int team = 0; team < Teams; team++)
            {
                ReadOnlySpan<byte> block = t358.AsSpan(Header + Blocks + team * BlockSize, BlockSize);
                var names = new string[Players];
                int first = -1;
                for (int i = CardsStart; i < CardsEnd - 2; i++)
                {
                    byte b = block[i];
                    if (b < 0x90 || b > 0x9B || block[i + 1] != Blank || Char(block[i + 2]) == null) continue;
                    if (first < 0) first = b;
                    int player = b - first;
                    if (player < 0 || player >= Players) throw new ArgumentException($"T358 team {team}: card number ${b:X2} out of order.", nameof(t358));
                    var name = new StringBuilder();
                    int j = i + 2;
                    while (j < CardsEnd)
                    {
                        if (Char(block[j]) is char c) { name.Append(c); j++; }
                        else if (block[j] == Blank && j + 1 < CardsEnd && Char(block[j + 1]) != null) { name.Append(' '); j++; }
                        else break;
                    }
                    names[player] = name.ToString();
                    i = j;
                }
                for (int p = 0; p < Players; p++)
                    if (string.IsNullOrEmpty(names[p])) throw new ArgumentException($"T358 team {team}: no name for player {p + 1}.", nameof(t358));
                teams.Add(names);
            }
            return teams;
        }

        private static readonly string[] Latin =
        {
            "A", "B", "V", "G", "D", "E", "Yo", "Zh", "Z", "I", "Y", "K", "L", "M", "N", "O", "P", "R", "S", "T", "U", "F", "Kh", "Ts", "Ch", "Sh",
            "Shch", "", "Y", "", "E", "Yu", "Ya",
        };

        /// <summary>A plain transliteration for the English table (the original's romanised names are not in the ROM as text).</summary>
        public static string Transliterate(string name)
        {
            if (name is null) throw new ArgumentNullException(nameof(name));
            const string alphabet = "абвгдеёжзийклмнопрстуфхцчшщъыьэюя";
            var s = new StringBuilder();
            foreach (char c in name)
            {
                int i = alphabet.IndexOf(char.ToLowerInvariant(c));
                if (i < 0) { s.Append(c); continue; }
                string l = Latin[i];
                s.Append(char.IsUpper(c) && l.Length > 0 ? char.ToUpperInvariant(l[0]) + l.Substring(1).ToLowerInvariant() : l.ToLowerInvariant());
            }
            return s.ToString();
        }

        /// <summary>The pack files <c>text/ru.json</c> (the names) and <c>text/en.json</c> (transliterated) of <paramref name="t358"/>.</summary>
        public static IReadOnlyList<(string Path, byte[] Bytes)> PackFiles(byte[] t358)
        {
            IReadOnlyList<string[]> names = Extract(t358);
            return new[]
            {
                ("text/ru.json", Table("ru", "Русский", names, n => n)),
                ("text/en.json", Table("en", "English", names, Transliterate)),
            };
        }

        private static byte[] Table(string language, string own, IReadOnlyList<string[]> names, Func<string, string> map)
        {
            using var stream = new MemoryStream();
            using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                json.WriteStartObject();
                json.WriteString("language", language);
                json.WriteString("name", own);
                json.WriteStartObject("strings");
                for (int team = 0; team < names.Count; team++)
                    for (int p = 0; p < Players; p++) json.WriteString(Id(team, p), map(names[team][p]));
                json.WriteEndObject();
                json.WriteEndObject();
            }
            return stream.ToArray();
        }
    }
}
