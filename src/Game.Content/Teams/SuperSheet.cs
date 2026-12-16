using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Shots;

namespace Kunio.Game.Content.TeamFiles
{
    /// <summary>E27.d: the ball's pixels for a look (animation byte, sprite set, CHR bank): offsets from the ball's point and the sprite
    /// palette index 4 × row + colour (1-3, 5-7, 9-11, 13-15), as the match draws it.</summary>
    public delegate void BallLook(byte animation, byte spriteSet, byte bank, List<(int X, int Y, int Index)> into);

    /// <summary>E27.d: what the export says about the super besides its path.</summary>
    public sealed class SuperInfo
    {
        public int Id { get; set; }
        public string NameRu { get; set; } = "";
        public string NameEn { get; set; } = "";
        public ShotRule Rule { get; set; }

        /// <summary>The power added by the kicker's character (TeamRecord), or null without a kicker.</summary>
        public int? Power { get; set; }

        public string Kicker { get; set; } = "";
    }

    /// <summary>
    /// E27.d: a super exported for modders (docs/CONTENT_PACKS.md §3.6 "Export"): a PNG sheet of the ball's looks in order of first use
    /// (indexed: 0 background, 4 × row + colour the ball's sprite palette indices, PLTE the match's colours; 253 labels, 254 grid; the
    /// ball's point at <see cref="AnchorX"/>, <see cref="AnchorY"/> of a cell; label: frame id and CHR bank) and a JSON description: the
    /// phases (link id, subtype, speed scale, vertical speed, timer, next, touch-down wait, frames, looks) and the path per frame
    /// (x, y, z, phase, look). The JSON is the starting point of a custom super (E27.e).
    /// </summary>
    public static class SuperSheet
    {
        public const int Format = 1, Columns = 8, Label = 7;
        public const byte Background = 0, LabelIndex = 253, Grid = 254;

        /// <summary>The distinct looks of <paramref name="path"/> in order of first use (animation byte, sprite set, bank).</summary>
        public static IReadOnlyList<(byte Animation, byte SpriteSet, byte Bank)> Looks(ShotPath path)
        {
            if (path is null) throw new ArgumentNullException(nameof(path));
            var looks = new List<(byte, byte, byte)>();
            foreach (ShotFrame f in path.Frames)
                if (!looks.Contains((f.Animation, f.SpriteSet, f.Bank))) looks.Add((f.Animation, f.SpriteSet, f.Bank));
            return looks;
        }

        /// <summary>The PNG sheet of <paramref name="path"/>'s looks. <paramref name="rowColours"/>: 16 RGB triples (48 bytes) of the sprite
        /// palette indices 0-15.</summary>
        public static byte[] Png(ShotPath path, BallLook look, ReadOnlySpan<byte> rowColours, out int cellWidth, out int cellHeight, out int anchorX, out int anchorY)
        {
            if (look is null) throw new ArgumentNullException(nameof(look));
            if (rowColours.Length < 48) throw new ArgumentException("16 RGB colours are required.", nameof(rowColours));
            var looks = Looks(path);
            var pixels = new List<List<(int X, int Y, int Index)>>();
            int x0 = 0, y0 = 0, x1 = 1, y1 = 1;
            foreach (var (animation, set, bank) in looks)
            {
                var p = new List<(int, int, int)>();
                look(animation, set, bank, p);
                pixels.Add(p);
                foreach ((int x, int y, int _) in p) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x + 1); y1 = Math.Max(y1, y + 1); }
            }
            anchorX = 2 - x0; anchorY = 2 - y0;
            cellWidth = Math.Max(x1 - x0 + 4, 4 * 4 + 4);                           // room for the 4-digit label
            cellHeight = y1 - y0 + 4 + Label;
            int columns = Math.Max(1, Math.Min(Columns, looks.Count)), rows = Math.Max(1, (looks.Count + columns - 1) / columns);
            int width = columns * cellWidth + 1, height = rows * cellHeight + 1;
            var sheet = new byte[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (x % cellWidth == 0 || y % cellHeight == 0) sheet[y * width + x] = Grid;
            for (int i = 0; i < looks.Count; i++)
            {
                int left = i % columns * cellWidth, top = i / columns * cellHeight;
                foreach ((int x, int y, int index) in pixels[i]) sheet[(top + anchorY + y) * width + left + anchorX + x] = (byte)index;
                TeamArtSheet.DrawHex(sheet, width, left + 2, top + cellHeight - Label + 1, looks[i].Animation & 0x7F);
                TeamArtSheet.DrawHex(sheet, width, left + 11, top + cellHeight - Label + 1, looks[i].Bank);
            }
            var palette = new byte[256 * 3];
            for (int i = 1; i < 16; i++) rowColours.Slice(i * 3, 3).CopyTo(palette.AsSpan(i * 3));
            new byte[] { 48, 52, 64 }.CopyTo(palette, Background * 3);
            new byte[] { 255, 220, 64 }.CopyTo(palette, LabelIndex * 3);
            new byte[] { 24, 26, 32 }.CopyTo(palette, Grid * 3);
            return IndexedPng.Encode(width, height, sheet, palette);
        }

        /// <summary>The JSON description of <paramref name="path"/> (sheet <paramref name="sheetFile"/>, its cell size and anchor); E27.p: with
        /// <paramref name="notes"/> (the editor's language) <c>//</c> comments say what each block means, what the import reads and how to make
        /// a new super from it.</summary>
        public static string Json(ClassicPrgRom rom, ShotPath path, SuperInfo info, string sheetFile, int cellWidth, int cellHeight, int anchorX, int anchorY,
            Strings? notes = null)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (path is null) throw new ArgumentNullException(nameof(path));
            if (info is null) throw new ArgumentNullException(nameof(info));
            var looks = Looks(path);
            var phases = Phases(path);
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                w.WriteStartObject();
                JsonNotes.Note(w, notes, "superjson.f1.header");
                JsonNotes.Note(w, notes, "superjson.f1.format");
                w.WriteNumber("format", Format);
                JsonNotes.Note(w, notes, "superjson.f1.super");
                w.WriteString("super", Hex(info.Id));
                JsonNotes.Note(w, notes, "superjson.name");
                w.WriteStartObject("name");
                w.WriteString("ru", info.NameRu);
                w.WriteString("en", info.NameEn);
                w.WriteEndObject();
                JsonNotes.Note(w, notes, "superjson.f1.rule");
                w.WriteString("rule", info.Rule == ShotRule.Hack ? "hack" : "original");
                if (info.Power is int power)
                {
                    JsonNotes.Note(w, notes, "superjson.f1.power");
                    w.WriteNumber("power", power);
                }
                if (info.Kicker.Length > 0)
                {
                    JsonNotes.Note(w, notes, "superjson.f1.kicker");
                    w.WriteString("kicker", info.Kicker);
                }
                JsonNotes.Note(w, notes, "superjson.f1.end");
                w.WriteString("end", path.End.ToString().ToLowerInvariant());
                JsonNotes.Note(w, notes, "superjson.f1.kick");
                w.WriteStartObject("kick");
                w.WriteNumber("x", ShotPreview.KickX); w.WriteNumber("y", ShotPreview.KickY); w.WriteNumber("z", ShotPreview.KickZ);
                w.WriteEndObject();
                JsonNotes.Note(w, notes, "superjson.f1.sheet");
                w.WriteStartObject("sheet");
                JsonNotes.Note(w, notes, "superjson.f1.sheet.file");
                w.WriteString("file", sheetFile);
                JsonNotes.Note(w, notes, "superjson.f2.art.cell");
                w.WriteNumber("cellWidth", cellWidth); w.WriteNumber("cellHeight", cellHeight);
                JsonNotes.Note(w, notes, "superjson.f2.art.anchor");
                w.WriteNumber("anchorX", anchorX); w.WriteNumber("anchorY", anchorY);
                JsonNotes.Note(w, notes, "superjson.f1.sheet.columns");
                w.WriteNumber("columns", Math.Max(1, Math.Min(Columns, looks.Count)));
                JsonNotes.Note(w, notes, "superjson.f1.sheet.indices");
                w.WriteString("indices", "0 background, 4 x palette row + colour 1-3 (the ball's sprite palette), 253 labels, 254 grid");
                w.WriteEndObject();
                JsonNotes.Note(w, notes, "superjson.f1.looks");
                w.WriteStartArray("looks");
                int cell = 0;
                foreach (var (animation, set, bank) in looks)
                {
                    w.WriteStartObject();
                    JsonNotes.Note(w, notes, "superjson.f1.look", cell, cell % Columns, cell / Columns, animation, Hex(animation));
                    cell++;
                    w.WriteString("frame", Hex(animation & 0x7F));
                    w.WriteBoolean("mirrored", animation < 0x80);
                    w.WriteString("spriteSet", Hex(set));
                    w.WriteString("bank", Hex(bank));
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                JsonNotes.Note(w, notes, "superjson.f1.phases");
                w.WriteStartArray("phases");
                int index = 0;
                foreach ((int link, int from, int to) in phases)
                {
                    ShotFrame first = path.Frames[from];
                    SuperLink l = ShotPreview.Link(rom, info.Rule, link);
                    w.WriteStartObject();
                    JsonNotes.Note(w, notes, "superjson.f1.phase", index++, from, to);
                    w.WriteString("link", Hex(link));
                    w.WriteNumber("subtype", first.Subtype);
                    w.WriteNumber("speedScale", Scale(rom, first.Subtype));
                    w.WriteNumber("verticalSpeed", VerticalSpeed(rom, first.Subtype));
                    int timer = Timer(rom, first.Subtype);
                    if (timer >= 0x80) w.WriteString("timer", "distance");
                    else w.WriteNumber("timer", timer);
                    w.WriteString("next", Hex(l.Next & 0x7F));
                    w.WriteBoolean("waitTouchdown", l.WaitsTouchdown);
                    w.WriteNumber("from", from);
                    w.WriteNumber("to", to);
                    w.WriteStartArray("looks");
                    for (int f = from; f <= to; f++)
                    {
                        int k = Index(looks, path.Frames[f]);
                        if (f == from || k != Index(looks, path.Frames[f - 1])) w.WriteNumberValue(k);
                    }
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                JsonNotes.Note(w, notes, "superjson.f1.path");
                w.WriteStartArray("path");
                int phase = 0;
                for (int f = 0; f < path.Frames.Count; f++)
                {
                    while (phase < phases.Count - 1 && f > phases[phase].To) phase++;
                    ShotFrame frame = path.Frames[f];
                    w.WriteStartArray();
                    w.WriteNumberValue(frame.X); w.WriteNumberValue(frame.Y); w.WriteNumberValue(frame.Z);
                    w.WriteNumberValue(phase); w.WriteNumberValue(Index(looks, frame));
                    w.WriteEndArray();
                }
                w.WriteEndArray();
                w.WriteString("pathColumns", "x, y, z (field units), phase, look");
                w.WriteEndObject();
            }
            return Encoding.UTF8.GetString(JsonNotes.Apply(stream.ToArray(), notes));
        }

        /// <summary>The path's phases: runs of frames with the same link and subtype (link id, first and last frame).</summary>
        public static IReadOnlyList<(int Link, int From, int To)> Phases(ShotPath path)
        {
            var phases = new List<(int, int, int)>();
            int start = 0;
            for (int f = 1; f <= path.Frames.Count; f++)
            {
                if (f < path.Frames.Count && path.Frames[f].Super == path.Frames[start].Super && path.Frames[f].Subtype == path.Frames[start].Subtype) continue;
                phases.Add((path.Frames[start].Super, start, f - 1));
                start = f;
            }
            return phases;
        }

        private static int Index(IReadOnlyList<(byte, byte, byte)> looks, ShotFrame f)
        {
            for (int i = 0; i < looks.Count; i++)
                if (looks[i] == (f.Animation, f.SpriteSet, f.Bank)) return i;
            return -1;
        }

        // The physics row of the subtype the frames ran with (04:BBEC reads it by $0510; a link may run with another subtype than its
        // table's: $03's rebound sets subtype 4, RunHandler).
        private static byte B4(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(4, (ushort)address));
        private static int Scale(ClassicPrgRom rom, int subtype) => B4(rom, 0xBD4A + ((subtype << 1) & 0xFF));
        private static int VerticalSpeed(ClassicPrgRom rom, int subtype) => B4(rom, 0xBD4B + ((subtype << 1) & 0xFF));
        private static int Timer(ClassicPrgRom rom, int subtype) => B4(rom, 0xBD5E + subtype);

        private static string Hex(int value) => "$" + value.ToString("X2", CultureInfo.InvariantCulture);
    }
}
