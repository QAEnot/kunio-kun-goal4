using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Kunio.Game.Core;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// Builds the classic base pack (docs/CONTENT_PACKS.md, format 1) from a verified ROM and the inventory
    /// <c>data/rom-ranges.json</c> (E8.a/E8.b): <c>rom/prg.bin</c> + <c>rom/prg.index.json</c> (the PRG ranges, adjacent
    /// ones merged), <c>rom/chr.bin</c> (the whole CHR ROM), <c>audio/dmc.bin</c> + <c>audio/dmc.index.json</c> (the DMC
    /// samples, <see cref="ClassicDmcSamples"/>), <c>LICENSE.txt</c> and <c>manifest.json</c> with sizes and
    /// SHA-256. The output is ROM-derived: it is written only where the caller says (the tool refuses the repository,
    /// except <c>artifacts/</c>) and is never committed.
    /// </summary>
    public static class ClassicPackBuilder
    {
        public const string PackId = "classic";
        public const string PackVersion = "1.0.0";
        public const string Builder = "Kunio.PackBuilder 1.0.0";

        /// <summary>The PRG ranges of an inventory file (kind "prg"), sorted and with adjacent or overlapping ranges merged.</summary>
        public static List<(int Start, int Length)> ReadPrgRanges(string inventoryJson)
        {
            using JsonDocument doc = JsonDocument.Parse(inventoryJson);
            var raw = new List<(int Start, int Length)>();
            foreach (JsonElement r in doc.RootElement.GetProperty("ranges").EnumerateArray())
            {
                if (r.GetProperty("kind").GetString() != "prg") continue;
                string start = r.GetProperty("start").GetString() ?? throw new FormatException("range without start");
                int s = int.Parse(start.StartsWith("0x", StringComparison.Ordinal) ? start.Substring(2) : start, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                int length = r.GetProperty("length").GetInt32();
                if (s < 0 || length < 1 || s + length > ClassicPrgRom.Size) throw new FormatException($"PRG range 0x{s:X5}+{length} is outside the PRG ROM.");
                raw.Add((s, length));
            }
            raw.Sort((a, b) => a.Start.CompareTo(b.Start));
            var merged = new List<(int Start, int Length)>();
            foreach ((int start, int length) in raw)
            {
                if (merged.Count > 0 && start <= merged[^1].Start + merged[^1].Length)
                {
                    (int ms, int ml) = merged[^1];
                    merged[^1] = (ms, Math.Max(ms + ml, start + length) - ms);
                }
                else merged.Add((start, length));
            }
            return merged;
        }

        /// <summary>The bytes of <paramref name="ranges"/> concatenated, and their index (format of rom/prg.index.json).</summary>
        private static (byte[] Blob, string Index) Ranges(ReadOnlySpan<byte> prg, IReadOnlyList<(int Start, int Length)> ranges)
        {
            var blob = new MemoryStream();
            var index = new StringBuilder("{\"ranges\":[\n");
            for (int i = 0; i < ranges.Count; i++)
            {
                (int start, int length) = ranges[i];
                index.Append(CultureInfo.InvariantCulture, $"  {{\"start\":\"0x{start:X5}\",\"length\":{length},\"offset\":{blob.Length}}}{(i + 1 < ranges.Count ? "," : "")}\n");
                blob.Write(prg.Slice(start, length));
            }
            index.Append("]}\n");
            return (blob.ToArray(), index.ToString());
        }

        /// <summary>Writes the pack into <paramref name="outDir"/> (created; must be empty or absent). Returns the manifest's file list.</summary>
        public static IReadOnlyList<PackFileEntry> Build(ClassicRomImage rom, string inventoryJson, string outDir) =>
            Build(rom, inventoryJson, outDir, null);

        /// <summary>As <see cref="Build(ClassicRomImage, string, string)"/>, plus <c>palette/nes.pal</c> when
        /// <paramref name="systemPalette"/> (192 bytes, 64 × RGB: the Mesen palette export, §3.3) is given.</summary>
        public static IReadOnlyList<PackFileEntry> Build(ClassicRomImage rom, string inventoryJson, string outDir, byte[]? systemPalette) =>
            Build(rom, inventoryJson, outDir, systemPalette, null);

        /// <summary>As above, plus <c>font/font.json</c> (<see cref="T358Font"/>, E15.b) and the players' names <c>text/ru.json</c>,
        /// <c>text/en.json</c> (<see cref="T358Names"/>, E14.h.3), the sound image <c>audio/t358-music.bin</c> (<see cref="T358Music"/>, E14.h.5), the sprite image <c>graphics/t358-sprites.bin</c> (<see cref="T358Sprites"/>, E16.c), the title picture <c>graphics/t358-title.bin</c> (<see cref="T358Title"/>, E18.p), the intro pictures <c>graphics/t358-intro.bin</c> (<see cref="T358Intro"/>, E18.q), the stadium tiles <c>graphics/t358-stadium.bin</c> (<see cref="T358Stadium"/>, E22.c) extracted from <paramref name="t358"/> (the developer's T358 ROM file,
        /// checked by its SHA-256).</summary>
        public static IReadOnlyList<PackFileEntry> Build(ClassicRomImage rom, string inventoryJson, string outDir, byte[]? systemPalette, byte[]? t358)
        {
            byte[]? font = t358 != null ? T358Font.PackFile(t358) : null;                // checked before anything is written
            IReadOnlyList<(string Path, byte[] Bytes)> names = t358 != null ? T358Names.PackFiles(t358) : Array.Empty<(string, byte[])>();
            byte[]? music = t358 != null ? T358Music.PackFile(t358) : null;
            byte[]? sprites = t358 != null ? T358Sprites.PackFile(t358) : null;
            byte[]? title = t358 != null ? T358Title.PackFile(t358) : null;
            byte[]? intro = t358 != null ? T358Intro.PackFile(t358) : null;
            byte[]? stadium = t358 != null ? T358Stadium.PackFile(t358) : null;
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (systemPalette != null && systemPalette.Length != ContentPack.PaletteBytes)
                throw new FormatException($"A system palette is {ContentPack.PaletteBytes} bytes (64 x RGB), not {systemPalette.Length}.");
            if (Directory.Exists(outDir) && Directory.EnumerateFileSystemEntries(outDir).Any())
                throw new IOException($"'{outDir}' is not empty; the pack builder writes only into a new or empty folder.");
            Directory.CreateDirectory(Path.Combine(outDir, "rom"));

            List<(int Start, int Length)> ranges = ReadPrgRanges(inventoryJson);
            ReadOnlySpan<byte> prg = rom.Prg.Bytes;
            (byte[] prgBlob, string prgIndex) = Ranges(prg, ranges);
            // E8.e: the DMC samples the APU plays (not read by Core, so not in the inventory).
            var samples = ClassicDmcSamples.Find(rom.Prg).Values.Select(v => v.Sample);
            (byte[] dmcBlob, string dmcIndex) = Ranges(prg, ClassicDmcSamples.PrgRanges(samples));

            var files = new List<(string Path, string Kind, byte[] Bytes, string? Index)>
            {
                ("rom/prg.bin", "prg-ranges", prgBlob, "rom/prg.index.json"),
                ("rom/prg.index.json", "prg-index", Encoding.UTF8.GetBytes(prgIndex), null),
                ("rom/chr.bin", "chr", rom.Prg.Chr.ToArray(), null),
                ("audio/dmc.bin", "dmc-samples", dmcBlob, "audio/dmc.index.json"),
                ("audio/dmc.index.json", "dmc-index", Encoding.UTF8.GetBytes(dmcIndex), null),
            };
            Directory.CreateDirectory(Path.Combine(outDir, "audio"));
            if (systemPalette != null)
            {
                Directory.CreateDirectory(Path.Combine(outDir, "palette"));
                files.Add(("palette/nes.pal", "system-palette", (byte[])systemPalette.Clone(), null));
            }
            if (font != null)
            {
                Directory.CreateDirectory(Path.Combine(outDir, "font"));
                files.Add(("font/font.json", "font", font, null));
            }
            if (names.Count > 0) Directory.CreateDirectory(Path.Combine(outDir, "text"));
            foreach ((string path, byte[] bytes) in names) files.Add((path, "text", bytes, null));    // E14.h.3: the players' names
            if (music != null) files.Add(("audio/t358-music.bin", "sound-image", music, null));       // E14.h.5
            if (sprites != null) files.Add((T358Sprites.Path, "sprite-image", sprites, null));       // E16.c
            if (title != null) files.Add((T358Title.Path, "title-image", title, null));             // E18.p
            if (intro != null) files.Add((T358Intro.Path, "intro-image", intro, null));             // E18.q
            if (stadium != null) files.Add((T358Stadium.Path, "stadium-image", stadium, null));     // E22.c
            foreach ((string path, _, byte[] bytes, _) in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(outDir, path.Replace('/', Path.DirectorySeparatorChar)))!);
                File.WriteAllBytes(Path.Combine(outDir, path.Replace('/', Path.DirectorySeparatorChar)), bytes);
            }
            File.WriteAllText(Path.Combine(outDir, "LICENSE.txt"),
                "Classic content pack built locally from the user's own ROM of Kunio-kun no Nekketsu Soccer League (Japan).\n" +
                "Non-commercial use among fans only. Do not sell or bundle it. Not part of the source repository.\n");

            var entries = files.Select(f => new PackFileEntry(f.Path, f.Kind, Hex(SHA256.HashData(f.Bytes)), f.Bytes.Length, f.Index)).ToList();
            using (var stream = File.Create(Path.Combine(outDir, "manifest.json")))
            using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                json.WriteStartObject();
                json.WriteNumber("format", PackManifest.Format);
                json.WriteString("id", PackId);
                json.WriteString("name", "Nekketsu Soccer League (classic)");
                json.WriteString("version", PackVersion);
                json.WriteString("kind", "base");
                json.WriteStartObject("provides"); json.WriteString("core", "classic-1"); json.WriteEndObject();
                json.WriteStartArray("requires"); json.WriteEndArray();
                json.WriteStartObject("source");
                json.WriteString("romSha256", rom.Sha256.ToLowerInvariant());
                json.WriteString("builder", Builder);
                json.WriteEndObject();
                json.WriteStartArray("files");
                foreach (PackFileEntry e in entries)
                {
                    json.WriteStartObject();
                    json.WriteString("path", e.Path);
                    json.WriteString("kind", e.Kind);
                    json.WriteString("sha256", e.Sha256);
                    json.WriteNumber("size", e.Size);
                    if (e.Index != null) json.WriteString("index", e.Index);
                    json.WriteEndObject();
                }
                json.WriteEndArray();
                json.WriteEndObject();
            }
            return entries;
        }

        private static string Hex(byte[] bytes) => Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
