using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Text
{
    /// <summary>
    /// The 8 × 8 pixel font of the new interface (E15.b, docs/CONTENT_PACKS.md §3.11): one bit per pixel, a glyph is 8 bytes (rows top to
    /// bottom, bit 7 = left). Built from the glyphs drawn for this project (<c>data/font/extra.json</c>, built in) and the <c>font</c> files of
    /// the packs in load order (the classic pack's comes from the T358 ROM, <see cref="T358Font"/>). Every glyph advances 8 pixels.
    /// A character without a glyph: a Latin lowercase letter uses its uppercase (English text is written in capitals, as on the NES),
    /// anything else <see cref="Missing"/>.
    /// </summary>
    public sealed class PixelFont
    {
        public const int Size = 8;
        public const int MaxGlyphs = 4096;

        /// <summary>The box drawn for a character the font does not have.</summary>
        public static readonly byte[] Missing = { 0x7E, 0x42, 0x42, 0x42, 0x42, 0x42, 0x7E, 0x00 };

        private static readonly Lazy<IReadOnlyDictionary<string, byte[]>> s_extra = new Lazy<IReadOnlyDictionary<string, byte[]>>(LoadExtra);

        private readonly Dictionary<string, byte[]> _glyphs;

        private PixelFont(Dictionary<string, byte[]> glyphs) => _glyphs = glyphs;

        /// <summary>The glyphs drawn for this project (built in).</summary>
        public static IReadOnlyDictionary<string, byte[]> Extra => s_extra.Value;

        /// <summary>The built-in glyphs, then <paramref name="fonts"/> in order (a later glyph replaces an earlier one).</summary>
        public static PixelFont Create(IEnumerable<IReadOnlyDictionary<string, byte[]>>? fonts = null)
        {
            var glyphs = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (IReadOnlyDictionary<string, byte[]> font in new[] { Extra }.Concat(fonts ?? Enumerable.Empty<IReadOnlyDictionary<string, byte[]>>()))
                foreach (KeyValuePair<string, byte[]> g in font) glyphs[g.Key] = g.Value;
            return new PixelFont(glyphs);
        }

        /// <summary>The characters with a glyph of their own.</summary>
        public IEnumerable<string> Characters => _glyphs.Keys;

        /// <summary>True when <paramref name="c"/> is drawn with a glyph (its own or the uppercase one).</summary>
        public bool Covers(string c) => Lookup(c) != null;

        /// <summary>The 8 rows of <paramref name="c"/> (one text element), or <see cref="Missing"/>.</summary>
        public ReadOnlySpan<byte> Glyph(string c) => Lookup(c) ?? Missing;

        private byte[]? Lookup(string c)
        {
            if (_glyphs.TryGetValue(c, out byte[]? g)) return g;
            if (c.Length == 1 && c[0] >= 'a' && c[0] <= 'z' && _glyphs.TryGetValue(c.ToUpperInvariant(), out g)) return g;
            return null;
        }

        /// <summary>Width of <paramref name="text"/> in pixels (8 per character; the widest line).</summary>
        public static int Measure(string text) => (text ?? throw new ArgumentNullException(nameof(text))).Split('\n').Max(l => Elements(l).Count()) * Size;

        /// <summary>Draws <paramref name="text"/> into <paramref name="canvas"/> (<paramref name="width"/> pixels a row) at
        /// (<paramref name="x"/>, <paramref name="y"/>): set pixels get <paramref name="color"/>, clear ones <paramref name="background"/>
        /// (null: left as they are). Clipped at the canvas edges; '\n' starts a line 8 pixels lower.</summary>
        public void Draw(Span<byte> canvas, int width, int x, int y, string text, byte color, byte? background = null)
        {
            if (text is null) throw new ArgumentNullException(nameof(text));
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            int height = canvas.Length / width, cx = x;
            foreach (string c in Elements(text))
            {
                if (c == "\n") { cx = x; y += Size; continue; }
                ReadOnlySpan<byte> g = Glyph(c);
                for (int row = 0; row < Size; row++)
                {
                    int py = y + row;
                    if (py < 0 || py >= height) continue;
                    for (int col = 0; col < Size; col++)
                    {
                        int px = cx + col;
                        if (px < 0 || px >= width) continue;
                        bool set = (g[row] >> (7 - col) & 1) != 0;
                        if (set) canvas[py * width + px] = color;
                        else if (background is byte b) canvas[py * width + px] = b;
                    }
                }
                cx += Size;
            }
        }

        private static IEnumerable<string> Elements(string text)
        {
            TextElementEnumerator e = StringInfo.GetTextElementEnumerator(text);
            while (e.MoveNext()) yield return e.GetTextElement();
        }

        /// <summary>Parses a font file (<c>{"width": 8, "height": 8, "glyphs": {"Q": "3c4242424a443a00", ...}}</c>, optional "note").</summary>
        public static IReadOnlyDictionary<string, byte[]> Parse(byte[] json, string? packId, string path)
        {
            if (json is null) throw new ArgumentNullException(nameof(json));
            if (json.Length > ContentPack.MaxJsonBytes) throw Error(PackError.LimitExceeded, packId, path, "JSON file larger than 4 MiB");
            JsonDocument doc;
            try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 64 }); }
            catch (JsonException e) { throw Error(PackError.ManifestInvalid, packId, path, $"not valid JSON: {e.Message}"); }
            using (doc)
            {
                JsonElement root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) throw Error(PackError.ManifestInvalid, packId, path, "expected {\"width\", \"height\", \"glyphs\"}");
                foreach (JsonProperty p in root.EnumerateObject())
                    if (p.Name != "width" && p.Name != "height" && p.Name != "glyphs" && p.Name != "note") throw Error(PackError.UnknownField, packId, path, $"unknown field '/{p.Name}'");
                foreach (string field in new[] { "width", "height" })
                    if (!root.TryGetProperty(field, out JsonElement v) || !v.TryGetInt32(out int n) || n != Size)
                        throw Error(PackError.InvalidValue, packId, path, $"'/{field}' must be {Size} (format 1 has 8 x 8 glyphs)");
                if (!root.TryGetProperty("glyphs", out JsonElement glyphs) || glyphs.ValueKind != JsonValueKind.Object)
                    throw Error(PackError.ManifestInvalid, packId, path, "missing object '/glyphs'");
                var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                foreach (JsonProperty p in glyphs.EnumerateObject())
                {
                    if (new StringInfo(p.Name).LengthInTextElements != 1 || p.Name.Any(char.IsControl))
                        throw Error(PackError.InvalidValue, packId, path, $"glyph key \"{p.Name}\" must be one character");
                    string hex = p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString()! : "";
                    if (hex.Length != 2 * Size || !hex.All(Uri.IsHexDigit))
                        throw Error(PackError.InvalidValue, packId, path, $"glyph \"{p.Name}\" must be {2 * Size} hex digits (8 rows)");
                    if (!result.TryAdd(p.Name, Convert.FromHexString(hex))) throw Error(PackError.InvalidValue, packId, path, $"glyph \"{p.Name}\" is listed twice");
                    if (result.Count > MaxGlyphs) throw Error(PackError.LimitExceeded, packId, path, $"more than {MaxGlyphs} glyphs");
                }
                return result;
            }
        }

        /// <summary>A font file of <paramref name="glyphs"/> (keys sorted).</summary>
        public static byte[] Write(IReadOnlyDictionary<string, byte[]> glyphs, string? note = null)
        {
            using var stream = new MemoryStream();
            using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                json.WriteStartObject();
                json.WriteNumber("width", Size);
                json.WriteNumber("height", Size);
                if (note != null) json.WriteString("note", note);
                json.WriteStartObject("glyphs");
                foreach (KeyValuePair<string, byte[]> g in glyphs.OrderBy(g => g.Key, StringComparer.Ordinal))
                    json.WriteString(g.Key, Convert.ToHexString(g.Value).ToLowerInvariant());
                json.WriteEndObject();
                json.WriteEndObject();
            }
            stream.WriteByte((byte)'\n');
            return stream.ToArray();
        }

        private static IReadOnlyDictionary<string, byte[]> LoadExtra()
        {
            using Stream stream = typeof(PixelFont).Assembly.GetManifestResourceStream("font/extra.json")
                ?? throw new InvalidOperationException("The built-in glyphs (data/font/extra.json) are missing.");
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return Parse(memory.ToArray(), "built-in", "font/extra.json");
        }

        private static PackValidationException Error(PackError code, string? packId, string path, string detail) =>
            new PackValidationException(code, packId, path, detail);
    }
}
