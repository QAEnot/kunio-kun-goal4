using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Shots;

namespace Kunio.Game.Content.TeamFiles
{
    /// <summary>E27.g: the cell layout of a super's art PNG (docs/CONTENT_PACKS.md §3.6: the export's layout): <see cref="Columns"/> =
    /// min(8, looks) cells of <see cref="CellWidth"/> × <see cref="CellHeight"/> with a grid line left and on top, the ball's point at
    /// <see cref="AnchorX"/>, <see cref="AnchorY"/> of a cell.</summary>
    public sealed class SuperArtLayout
    {
        public const int MaxCell = 64, MaxLooks = 64;

        public SuperArtLayout(int cellWidth, int cellHeight, int anchorX, int anchorY, int looks)
        {
            CellWidth = cellWidth; CellHeight = cellHeight; AnchorX = anchorX; AnchorY = anchorY; Looks = looks;
        }

        public int CellWidth { get; }
        public int CellHeight { get; }
        public int AnchorX { get; }
        public int AnchorY { get; }
        public int Looks { get; }
        public int Columns => Math.Max(1, Math.Min(SuperSheet.Columns, Looks));
        public int Rows => Math.Max(1, (Looks + Columns - 1) / Columns);
        public int Width => Columns * CellWidth + 1;
        public int Height => Rows * CellHeight + 1;

        public string? Problem()
        {
            if (CellWidth < 4 || CellWidth > MaxCell || CellHeight < 4 || CellHeight > MaxCell) return $"cells must be 4..{MaxCell} pixels";
            if (AnchorX < 1 || AnchorX >= CellWidth || AnchorY < 1 || AnchorY >= CellHeight) return "the anchor must be inside a cell";
            if (Looks < 1 || Looks > MaxLooks) return $"looks must be 1..{MaxLooks}";
            return null;
        }
    }

    /// <summary>E27.g: one pixel of a super's look: offset from the ball's point and its colour (RGB).</summary>
    public readonly struct SuperPixel
    {
        public SuperPixel(int x, int y, byte r, byte g, byte b) { X = x; Y = y; R = r; G = g; B = b; }
        public int X { get; }
        public int Y { get; }
        public byte R { get; }
        public byte G { get; }
        public byte B { get; }
    }

    /// <summary>E27.g: a super's own art decoded: per look its pixels. Index 0 transparent, 1-252 colours (own RGB from PLTE), 253-255
    /// ignored (labels, grid), grid lines skipped.</summary>
    public sealed class SuperArt
    {
        public const byte FirstIgnored = 253;

        private SuperArt(SuperArtLayout layout, IReadOnlyList<IReadOnlyList<SuperPixel>> looks) { Layout = layout; Looks = looks; }

        public SuperArtLayout Layout { get; }
        public IReadOnlyList<IReadOnlyList<SuperPixel>> Looks { get; }

        /// <summary>Decodes <paramref name="png"/> laid out as <paramref name="layout"/>; throws <see cref="FormatException"/> with the
        /// problem (size, not indexed).</summary>
        public static SuperArt Decode(byte[] png, SuperArtLayout layout)
        {
            if (png is null) throw new ArgumentNullException(nameof(png));
            if (layout is null) throw new ArgumentNullException(nameof(layout));
            IndexedPng image;
            try { image = IndexedPng.Decode(png); }
            catch (Exception e) when (e is not OutOfMemoryException) { throw new FormatException($"not an indexed PNG: {e.Message}"); }
            if (image.Width != layout.Width || image.Height != layout.Height)
                throw new FormatException($"{image.Width}x{image.Height} pixels, the layout needs {layout.Width}x{layout.Height}");
            var looks = new List<IReadOnlyList<SuperPixel>>();
            for (int i = 0; i < layout.Looks; i++)
            {
                int left = i % layout.Columns * layout.CellWidth, top = i / layout.Columns * layout.CellHeight;
                var pixels = new List<SuperPixel>();
                for (int y = 1; y < layout.CellHeight; y++)
                    for (int x = 1; x < layout.CellWidth; x++)
                    {
                        byte index = image.Pixels[(top + y) * image.Width + left + x];
                        if (index == 0 || index >= FirstIgnored) continue;
                        int p = index * 3;
                        byte r = p + 2 < image.Palette.Length ? image.Palette[p] : (byte)0;
                        byte g = p + 2 < image.Palette.Length ? image.Palette[p + 1] : (byte)0;
                        byte b = p + 2 < image.Palette.Length ? image.Palette[p + 2] : (byte)0;
                        pixels.Add(new SuperPixel(x - layout.AnchorX, y - layout.AnchorY, r, g, b));
                    }
                looks.Add(pixels);
            }
            return new SuperArt(layout, looks);
        }
    }

    /// <summary>
    /// E27.g: a <c>super</c> file of a mod (docs/CONTENT_PACKS.md §3.6 "Custom supers", format 2): names, optional art and up to 6
    /// phases of parts. <see cref="Super"/> is what Core plays (key <c>&lt;pack&gt;/&lt;id&gt;</c>). <see cref="ToJson"/> writes a file
    /// that <see cref="Parse"/> reads back.
    /// </summary>
    public sealed class SuperFile
    {
        public const int Format = 2, MaxName = 40;

        private static readonly Regex IdPattern = new("^[a-z0-9][a-z0-9-]{0,31}$", RegexOptions.CultureInvariant);

        public SuperFile(string id, string nameRu, string nameEn, CustomSuper super)
        {
            Id = id; NameRu = nameRu; NameEn = nameEn; Super = super;
        }

        public string Id { get; }
        public string NameRu { get; }
        public string NameEn { get; }
        public CustomSuper Super { get; }
        public string? ArtFile { get; set; }
        public SuperArtLayout? ArtLayout { get; set; }

        /// <summary>The file's path in its mod.</summary>
        public string Path => PathOf(Id);

        // E27.p: the phase fields the comment before "phases" explains, in the order a phase is written.
        private static readonly string[] PhaseNotes =
            { "speed", "lift", "gravity", "aim", "duration", "wait", "strength", "limit", "next", "sound", "frames", "after" };

        public static string PathOf(string id) => $"supers/{id}.super.json";

        public static string ArtPathOf(string id) => $"graphics/{id}.super.png";

        public static bool IsId(string id) => id != null && IdPattern.IsMatch(id);

        public static SuperFile Parse(byte[] json, string? packId, string path)
        {
            if (json is null) throw new ArgumentNullException(nameof(json));
            if (json.Length > ContentPack.MaxJsonBytes) throw Error(PackError.LimitExceeded, packId, path, "JSON file larger than 4 MiB");
            JsonDocument doc;
            try { doc = JsonDocument.Parse(json, JsonNotes.ReadOptions); }               // E27.p: comments skipped
            catch (JsonException e) { throw Error(PackError.ManifestInvalid, packId, path, $"not valid JSON: {e.Message}"); }
            using (doc)
            {
                var r = new Reader(packId, path);
                JsonElement root = doc.RootElement;
                r.Fields(root, "", "format", "id", "name", "startSound", "art", "phases");
                if (r.Int(root, "", "format", 2, 2, true) != Format) throw r.Invalid("/format", "must be 2");
                string id = r.String(root, "", "id") ?? throw r.Missing("", "id");
                if (!IsId(id)) throw r.Invalid("/id", "must match ^[a-z0-9][a-z0-9-]{0,31}$");
                JsonElement name = r.Object(root, "", "name");
                r.Fields(name, "/name", "ru", "en");
                string ru = r.String(name, "/name", "ru") ?? throw r.Missing("/name", "ru");
                string en = r.String(name, "/name", "en") ?? throw r.Missing("/name", "en");
                if (ru.Length > MaxName) throw r.Invalid("/name/ru", $"must be 1..{MaxName} characters");
                if (en.Length > MaxName) throw r.Invalid("/name/en", $"must be 1..{MaxName} characters");
                var super = new CustomSuper($"{packId}/{id}") { StartSound = r.Int(root, "", "startSound", 0, 255, false) ?? 0 };
                SuperArtLayout? layout = null;
                string? artFile = null;
                if (root.TryGetProperty("art", out JsonElement art))
                {
                    r.Fields(art, "/art", "file", "cellWidth", "cellHeight", "anchorX", "anchorY", "looks");
                    artFile = r.String(art, "/art", "file") ?? throw r.Missing("/art", "file");
                    layout = new SuperArtLayout(r.Int(art, "/art", "cellWidth", 4, SuperArtLayout.MaxCell, true)!.Value,
                        r.Int(art, "/art", "cellHeight", 4, SuperArtLayout.MaxCell, true)!.Value,
                        r.Int(art, "/art", "anchorX", 1, SuperArtLayout.MaxCell, true)!.Value,
                        r.Int(art, "/art", "anchorY", 1, SuperArtLayout.MaxCell, true)!.Value,
                        r.Int(art, "/art", "looks", 1, SuperArtLayout.MaxLooks, true)!.Value);
                    if (layout.Problem() is { } lp) throw r.Invalid("/art", lp);
                    super.OwnArt = true;
                }
                if (!root.TryGetProperty("phases", out JsonElement phases) || phases.ValueKind != JsonValueKind.Array ||
                    phases.GetArrayLength() < 1 || phases.GetArrayLength() > CustomSuper.MaxPhases)
                    throw r.Invalid("/phases", $"must be an array of 1..{CustomSuper.MaxPhases} phases");
                int count = phases.GetArrayLength(), i = 0;
                foreach (JsonElement p in phases.EnumerateArray())
                    super.Phases.Add(Phase(r, p, $"/phases/{(i++).ToString(CultureInfo.InvariantCulture)}", count, layout));
                if (super.Problem() is { } problem) throw r.Invalid("/phases", problem);
                return new SuperFile(id, ru, en, super) { ArtFile = artFile, ArtLayout = layout };
            }
        }

        private static SuperPhase Phase(Reader r, JsonElement o, string at, int count, SuperArtLayout? layout)
        {
            r.Fields(o, at, "speed", "lift", "gravity", "aim", "duration", "waitTouchdown", "strength", "speedLimit", "next", "sound",
                "frames", "after", "loopFrom");
            var p = new SuperPhase
            {
                Speed = r.Int(o, at, "speed", 0, SuperPhase.MaxSpeed, true)!.Value,
                Lift = r.Int(o, at, "lift", -SuperPhase.MaxLift, SuperPhase.MaxLift, false) ?? 0,
                Gravity = r.Int(o, at, "gravity", 0, 255, false) ?? 0x80,
                WaitTouchdown = r.Bool(o, at, "waitTouchdown") ?? false,
                Strength = r.Int(o, at, "strength", 1, 2, false) ?? 2,
                SpeedLimit = r.Bool(o, at, "speedLimit") ?? true,
                Sound = r.Int(o, at, "sound", 0, 255, false) ?? 0,
            };
            if (o.TryGetProperty("aim", out JsonElement aim))
            {
                r.Fields(aim, at + "/aim", "x", "y");
                p.AimX = r.Int(aim, at + "/aim", "x", -SuperPhase.MaxAim, SuperPhase.MaxAim, false) ?? 0;
                p.AimY = r.Int(aim, at + "/aim", "y", -SuperPhase.MaxAim, SuperPhase.MaxAim, false) ?? 0;
            }
            if (!o.TryGetProperty("duration", out JsonElement duration)) throw r.Missing(at, "duration");
            if (duration.ValueKind == JsonValueKind.String)
            {
                p.End = duration.GetString() switch
                {
                    "distance" => PhaseEnd.Distance,
                    "landing" => PhaseEnd.Landing,
                    _ => throw r.Invalid(at + "/duration", "must be 1..127, \"distance\" or \"landing\""),
                };
            }
            else p.Frames = r.Int(o, at, "duration", 1, SuperPhase.MaxFrames, true)!.Value;
            if (o.TryGetProperty("next", out JsonElement next))
            {
                if (next.ValueKind == JsonValueKind.String && next.GetString() == "end") p.Next = -1;
                else p.Next = r.Int(o, at, "next", 0, count - 1, true)!.Value;
            }
            if (o.TryGetProperty("after", out JsonElement after))
            {
                p.After = after.ValueKind == JsonValueKind.String ? after.GetString() switch
                {
                    "loop" => FramesEnd.Loop,
                    "hold" => FramesEnd.Hold,
                    "next" => FramesEnd.Next,
                    _ => throw r.Invalid(at + "/after", "must be \"loop\", \"hold\" or \"next\""),
                } : throw r.Invalid(at + "/after", "must be \"loop\", \"hold\" or \"next\"");
            }
            p.LoopFrom = r.Int(o, at, "loopFrom", 0, 255, false) ?? 0;
            if (!o.TryGetProperty("frames", out JsonElement frames) || frames.ValueKind != JsonValueKind.Array || frames.GetArrayLength() == 0)
                throw r.Invalid(at + "/frames", "must be an array of 1 or more steps");
            int k = 0;
            foreach (JsonElement f in frames.EnumerateArray())
            {
                string fa = $"{at}/frames/{(k++).ToString(CultureInfo.InvariantCulture)}";
                r.Fields(f, fa, "ticks", "look", "sound");
                int look = r.Int(f, fa, "look", 0, layout == null ? 255 : layout.Looks - 1, true)!.Value;
                p.Steps.Add(new SuperStep(r.Int(f, fa, "ticks", 1, SuperPhase.MaxTicks, true)!.Value, look, r.Int(f, fa, "sound", 0, 255, false) ?? 0));
            }
            return p;
        }

        /// <summary>The super file (format 2) of <paramref name="super"/>, checked by <see cref="Parse"/>; E27.p: with <paramref name="notes"/>
        /// (the editor's language) <c>//</c> comments say what each block does, how to make a new super and where the ball's look comes from.</summary>
        public static byte[] ToJson(string id, string nameRu, string nameEn, CustomSuper super, string? artFile = null, SuperArtLayout? layout = null,
            string? packId = null, Strings? notes = null)
        {
            if (super is null) throw new ArgumentNullException(nameof(super));
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                bool art = artFile != null && layout != null;
                w.WriteStartObject();
                JsonNotes.Note(w, notes, "superjson.f2.header");
                JsonNotes.Note(w, notes, art ? "superjson.f2.looks_art" : "superjson.f2.looks_rom");
                JsonNotes.Note(w, notes, "superjson.f2.format");
                w.WriteNumber("format", Format);
                JsonNotes.Note(w, notes, "superjson.f2.id");
                w.WriteString("id", id);
                JsonNotes.Note(w, notes, "superjson.name");
                w.WriteStartObject("name");
                w.WriteString("ru", nameRu);
                w.WriteString("en", nameEn);
                w.WriteEndObject();
                if (super.StartSound != 0)
                {
                    JsonNotes.Note(w, notes, "superjson.f2.start_sound");
                    w.WriteNumber("startSound", super.StartSound);
                }
                if (art)
                {
                    JsonNotes.Note(w, notes, "superjson.f2.art");
                    w.WriteStartObject("art");
                    JsonNotes.Note(w, notes, "superjson.f2.art.file");
                    w.WriteString("file", artFile!);
                    JsonNotes.Note(w, notes, "superjson.f2.art.cell");
                    w.WriteNumber("cellWidth", layout!.CellWidth); w.WriteNumber("cellHeight", layout.CellHeight);
                    JsonNotes.Note(w, notes, "superjson.f2.art.anchor");
                    w.WriteNumber("anchorX", layout.AnchorX); w.WriteNumber("anchorY", layout.AnchorY);
                    JsonNotes.Note(w, notes, "superjson.f2.art.looks", layout.Looks - 1);
                    w.WriteNumber("looks", layout.Looks);
                    w.WriteEndObject();
                }
                else JsonNotes.Note(w, notes, "superjson.f2.no_art");
                JsonNotes.Note(w, notes, "superjson.f2.phases");
                foreach (string field in PhaseNotes) JsonNotes.Note(w, notes, "superjson.f2.p." + field);
                w.WriteStartArray("phases");
                int index = 0;
                foreach (SuperPhase p in super.Phases)
                {
                    w.WriteStartObject();
                    JsonNotes.Note(w, notes, "superjson.f2.phase", index++);
                    w.WriteNumber("speed", p.Speed);
                    w.WriteNumber("lift", p.Lift);
                    if (p.Gravity != 0x80) w.WriteNumber("gravity", p.Gravity);
                    if ((p.AimX | p.AimY) != 0)
                    {
                        w.WriteStartObject("aim");
                        w.WriteNumber("x", p.AimX); w.WriteNumber("y", p.AimY);
                        w.WriteEndObject();
                    }
                    if (p.End == PhaseEnd.Distance) w.WriteString("duration", "distance");
                    else if (p.End == PhaseEnd.Landing) w.WriteString("duration", "landing");
                    else w.WriteNumber("duration", p.Frames);
                    if (p.WaitTouchdown) w.WriteBoolean("waitTouchdown", true);
                    w.WriteNumber("strength", p.Strength);
                    if (!p.SpeedLimit) w.WriteBoolean("speedLimit", false);
                    if (p.Next < 0) w.WriteString("next", "end");
                    else w.WriteNumber("next", p.Next);
                    if (p.Sound != 0) w.WriteNumber("sound", p.Sound);
                    w.WriteStartArray("frames");
                    foreach (SuperStep s in p.Steps)
                    {
                        w.WriteStartObject();
                        w.WriteNumber("ticks", s.Ticks);
                        w.WriteNumber("look", s.Look);
                        if (s.Sound != 0) w.WriteNumber("sound", s.Sound);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteString("after", p.After switch { FramesEnd.Hold => "hold", FramesEnd.Next => "next", _ => "loop" });
                    if (p.After == FramesEnd.Loop && p.LoopFrom != 0) w.WriteNumber("loopFrom", p.LoopFrom);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            byte[] json = JsonNotes.Apply(stream.ToArray(), notes);
            Parse(json, packId, PathOf(id));
            return json;
        }

        private static PackValidationException Error(PackError code, string? packId, string path, string detail) => new(code, packId, path, detail);

        private sealed class Reader
        {
            private readonly string? _packId;
            private readonly string _path;

            public Reader(string? packId, string path) { _packId = packId; _path = path; }

            public PackValidationException Invalid(string at, string detail) => Error(PackError.InvalidValue, _packId, _path, $"'{at}' {detail}");
            public PackValidationException Missing(string at, string name) => Error(PackError.ManifestInvalid, _packId, _path, $"missing '{at}/{name}'");

            public void Fields(JsonElement o, string at, params string[] known)
            {
                if (o.ValueKind != JsonValueKind.Object) throw Invalid(at.Length == 0 ? "/" : at, "must be an object");
                foreach (JsonProperty p in o.EnumerateObject())
                    if (!known.Contains(p.Name)) throw Error(PackError.UnknownField, _packId, _path, $"unknown field '{at}/{p.Name}'");
            }

            public JsonElement Object(JsonElement o, string at, string name)
            {
                if (!o.TryGetProperty(name, out JsonElement v)) throw Missing(at, name);
                if (v.ValueKind != JsonValueKind.Object) throw Invalid($"{at}/{name}", "must be an object");
                return v;
            }

            public string? String(JsonElement o, string at, string name)
            {
                if (!o.TryGetProperty(name, out JsonElement v)) return null;
                if (v.ValueKind != JsonValueKind.String || v.GetString()!.Length == 0) throw Invalid($"{at}/{name}", "must be a non-empty string");
                return v.GetString();
            }

            public int? Int(JsonElement o, string at, string name, int min, int max, bool required)
            {
                if (!o.TryGetProperty(name, out JsonElement v)) return required ? throw Missing(at, name) : null;
                if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out int value) || value < min || value > max)
                    throw Invalid($"{at}/{name}", $"must be {min}..{max}");
                return value;
            }

            public bool? Bool(JsonElement o, string at, string name)
            {
                if (!o.TryGetProperty(name, out JsonElement v)) return null;
                if (v.ValueKind != JsonValueKind.True && v.ValueKind != JsonValueKind.False) throw Invalid($"{at}/{name}", "must be true or false");
                return v.GetBoolean();
            }
        }
    }
}
