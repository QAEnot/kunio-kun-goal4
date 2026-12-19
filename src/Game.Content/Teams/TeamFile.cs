using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.TeamFiles
{
    /// <summary>One character of a <see cref="TeamFile"/>; a null value is copied from the template.</summary>
    public sealed class CharacterFile
    {
        public IReadOnlyDictionary<string, string>? Names { get; internal set; }
        public int? Hp { get; internal set; }
        public int? SpeedClass { get; internal set; }
        public int? Contact { get; internal set; }
        public int? AiClass { get; internal set; }
        public int? Skills { get; internal set; }
        public int[]? Extra { get; internal set; }
        public int? SuperId { get; internal set; }
        public int? SuperPower { get; internal set; }

        /// <summary>E27.g: a custom super's stable id (<c>&lt;pack&gt;/&lt;id&gt;</c>, §3.6) instead of <see cref="SuperId"/>.</summary>
        public string? SuperRef { get; internal set; }
    }

    /// <summary>
    /// E7.j: a <c>team</c> file of a mod pack (docs/CONTENT_PACKS.md §3.5) as written: a field left out is null and is copied from
    /// <see cref="Template"/> when the registry builds the team (<see cref="TeamRegistry"/>). Without a template every field is required.
    /// </summary>
    public sealed class TeamFile
    {
        public const int Characters = 6;
        public const int MaxTeamName = 16, MaxPlayerName = 8;

        private static readonly Regex IdPattern = new("^[a-z0-9][a-z0-9-]{0,31}$", RegexOptions.CultureInvariant);
        private static readonly string[] Languages = { "ru", "en" };

        public string Id { get; private set; } = "";
        public string Path { get; private set; } = "";
        public string? Template { get; private set; }
        public IReadOnlyDictionary<string, string>? Names { get; private set; }
        public int? AiSet { get; private set; }
        public bool? ForceFormation1 { get; private set; }
        public bool? ScriptPose { get; private set; }
        public bool? KickoffFlag { get; private set; }
        public int[]? CarrierAi { get; private set; }
        public int? Stadium { get; private set; }
        public int? Field { get; private set; }
        public int? Weather { get; private set; }
        public int? Music { get; private set; }
        public int? SeriesPoints { get; private set; }
        public int[]? Palettes { get; private set; }
        public IReadOnlyList<CharacterFile>? Roster { get; private set; }
        public string? ArtFile { get; private set; }
        public IReadOnlyList<Kunio.Game.Core.Flow.CustomSkill>? CustomSkills { get; private set; }

        /// <summary>Super ids of format 1: the original's 0-$2B and T358's $2C, $2E-$30 (§3.6).</summary>
        public static bool IsSuper(int id) => id >= 0 && id <= 0x30 && id != 0x2D;

        /// <summary>Parses and checks a team file (§3.5, §8); a template's existence is checked by the registry.</summary>
        public static TeamFile Parse(byte[] json, string? packId, string path)
        {
            if (json is null) throw new ArgumentNullException(nameof(json));
            if (json.Length > ContentPack.MaxJsonBytes) throw Error(PackError.LimitExceeded, packId, path, "JSON file larger than 4 MiB");
            JsonDocument doc;
            try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 64 }); }
            catch (JsonException e) { throw Error(PackError.ManifestInvalid, packId, path, $"not valid JSON: {e.Message}"); }
            using (doc)
            {
                var r = new Reader(packId, path);
                JsonElement root = doc.RootElement;
                r.Fields(root, "", "id", "template", "names", "behaviour", "environment", "series", "palettes", "characters", "art", "customSkills");
                var t = new TeamFile { Path = path };
                string? id = r.String(root, "", "id");
                if (id == null || !IdPattern.IsMatch(id)) throw r.Invalid("/id", "must match ^[a-z0-9][a-z0-9-]{0,31}$");
                t.Id = id;
                t.Template = r.String(root, "", "template");
                bool all = t.Template == null;
                t.Names = r.Names(root, "", MaxTeamName, all);
                if (r.Object(root, "", "behaviour", all) is { } b)
                {
                    r.Fields(b, "/behaviour", "aiSet", "forceFormation1", "scriptPose", "kickoffFlag", "carrierAi");
                    t.AiSet = r.Int(b, "/behaviour", "aiSet", 0, 3, all);
                    t.ForceFormation1 = r.Bool(b, "/behaviour", "forceFormation1", all);
                    t.ScriptPose = r.Bool(b, "/behaviour", "scriptPose", all);
                    t.KickoffFlag = r.Bool(b, "/behaviour", "kickoffFlag", all);
                    t.CarrierAi = r.Bytes(b, "/behaviour", "carrierAi", 2, all);
                }
                if (r.Object(root, "", "environment", all) is { } e)
                {
                    r.Fields(e, "/environment", "stadium", "field", "weather", "music");
                    t.Stadium = r.Int(e, "/environment", "stadium", 0, 3, all);
                    t.Field = r.Int(e, "/environment", "field", 0, 3, all);
                    t.Weather = r.Int(e, "/environment", "weather", 0, 15, all);
                    t.Music = r.Int(e, "/environment", "music", 0, 255, all);
                }
                if (r.Object(root, "", "series", all) is { } s)
                {
                    r.Fields(s, "/series", "points");
                    t.SeriesPoints = r.Int(s, "/series", "points", 0, 255, all);
                }
                t.Palettes = r.Bytes(root, "", "palettes", 2, all);
                if (root.TryGetProperty("characters", out JsonElement list))
                {
                    if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() != Characters)
                        throw r.Invalid("/characters", $"must be an array of exactly {Characters} characters");
                    var roster = new List<CharacterFile>();
                    int i = 0;
                    foreach (JsonElement c in list.EnumerateArray()) roster.Add(Character(r, c, $"/characters/{(i++).ToString(CultureInfo.InvariantCulture)}", all));
                    t.Roster = roster;
                }
                else if (all) throw r.Missing("", "characters");
                if (root.TryGetProperty("customSkills", out var skills))
                {
                    try { t.CustomSkills = SkillDraft.Parse(skills); }
                    catch (Exception error) when (error is ArgumentException or JsonException or FormatException)
                    {
                        throw r.Invalid("/customSkills", error.Message);
                    }
                }
                if (r.Object(root, "", "art", false) is { } art)
                {
                    r.Fields(art, "/art", "file");
                    t.ArtFile = r.String(art, "/art", "file");
                }
                return t;
            }
        }

        private static CharacterFile Character(Reader r, JsonElement c, string at, bool all)
        {
            r.Fields(c, at, "names", "hp", "speedClass", "contact", "aiClass", "skills", "extra", "super");
            var ch = new CharacterFile
            {
                Names = r.Names(c, at, MaxPlayerName, all),
                Hp = r.Int(c, at, "hp", 0, 255, all),
                SpeedClass = r.Int(c, at, "speedClass", 0, 3, all),
                Contact = r.Int(c, at, "contact", 0, 3, all),
                AiClass = r.Int(c, at, "aiClass", 0, 3, all),
                Skills = r.Int(c, at, "skills", 0, 255, all),
                Extra = r.Bytes(c, at, "extra", 2, false),
            };
            if (ch.Extra != null && ((ch.Extra[0] & 0x03) != 0 || (ch.Extra[1] & ~0x3C) != 0))
                throw r.Invalid(at + "/extra", "holds only the record's other bits: byte 1 & $FC, byte 2 & $3C");
            if (r.Object(c, at, "super", all) is { } sup)
            {
                r.Fields(sup, at + "/super", "id", "ref", "power");
                if (sup.TryGetProperty("ref", out JsonElement reference))
                {
                    if (sup.TryGetProperty("id", out _)) throw r.Invalid(at + "/super", "names an id or a ref, not both");
                    string? key = reference.ValueKind == JsonValueKind.String ? reference.GetString() : null;
                    int slash = key?.IndexOf('/') ?? -1;
                    if (key == null || slash <= 0 || !SuperFile.IsId(key.Substring(slash + 1)))
                        throw r.Invalid(at + "/super/ref", "must be '<pack>/<super id>'");
                    ch.SuperRef = key;
                }
                else if (sup.TryGetProperty("id", out JsonElement id))
                {
                    if (!TryNumber(id, out int value) || !IsSuper(value))
                        throw Error(PackError.UnknownSuper, r.PackId, r.Path, $"'{at}/super/id' is not a super of format 1 (0-$2C, $2E-$30)");
                    ch.SuperId = value;
                }
                else if (all) throw r.Missing(at + "/super", "id");
                ch.SuperPower = r.Int(sup, at + "/super", "power", 0, 255, all);
            }
            return ch;
        }

        // A number, or a string "0x.." / decimal (§3.5 writes super ids as "0x0F").
        private static bool TryNumber(JsonElement e, out int value)
        {
            value = 0;
            if (e.ValueKind == JsonValueKind.Number) return e.TryGetInt32(out value);
            if (e.ValueKind != JsonValueKind.String) return false;
            string s = e.GetString()!;
            return s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? int.TryParse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value)
                : int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        private static PackValidationException Error(PackError code, string? packId, string path, string detail) => new(code, packId, path, detail);

        private sealed class Reader
        {
            public Reader(string? packId, string path) { PackId = packId; Path = path; }
            public string? PackId { get; }
            public string Path { get; }

            public PackValidationException Invalid(string at, string detail) => Error(PackError.InvalidValue, PackId, Path, $"'{at}' {detail}");
            public PackValidationException Missing(string at, string name) => Error(PackError.ManifestInvalid, PackId, Path, $"missing '{at}/{name}' (required without a template)");

            public void Fields(JsonElement o, string at, params string[] known)
            {
                if (o.ValueKind != JsonValueKind.Object) throw Invalid(at.Length == 0 ? "/" : at, "must be an object");
                foreach (JsonProperty p in o.EnumerateObject())
                    if (!known.Contains(p.Name)) throw Error(PackError.UnknownField, PackId, Path, $"unknown field '{at}/{p.Name}'");
            }

            public JsonElement? Object(JsonElement o, string at, string name, bool required)
            {
                if (o.TryGetProperty(name, out JsonElement v))
                {
                    if (v.ValueKind != JsonValueKind.Object) throw Invalid($"{at}/{name}", "must be an object");
                    return v;
                }
                if (required) throw Missing(at, name);
                return null;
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
                if (!TryNumber(v, out int value) || value < min || value > max) throw Invalid($"{at}/{name}", $"must be {min}..{max}");
                return value;
            }

            public bool? Bool(JsonElement o, string at, string name, bool required)
            {
                if (!o.TryGetProperty(name, out JsonElement v)) return required ? throw Missing(at, name) : null;
                if (v.ValueKind != JsonValueKind.True && v.ValueKind != JsonValueKind.False) throw Invalid($"{at}/{name}", "must be true or false");
                return v.GetBoolean();
            }

            public int[]? Bytes(JsonElement o, string at, string name, int count, bool required)
            {
                if (!o.TryGetProperty(name, out JsonElement v)) return required ? throw Missing(at, name) : null;
                if (v.ValueKind != JsonValueKind.Array || v.GetArrayLength() != count) throw Invalid($"{at}/{name}", $"must be {count} bytes");
                var b = new int[count];
                int i = 0;
                foreach (JsonElement e in v.EnumerateArray())
                {
                    if (!TryNumber(e, out int value) || value < 0 || value > 255) throw Invalid($"{at}/{name}/{i}", "must be 0..255");
                    b[i++] = value;
                }
                return b;
            }

            public IReadOnlyDictionary<string, string>? Names(JsonElement o, string at, int max, bool required)
            {
                if (Object(o, at, "names", required) is not { } n) return null;
                Fields(n, at + "/names", Languages);
                var d = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string lang in Languages)
                {
                    string? s = String(n, at + "/names", lang);
                    if (s == null) throw Missing(at + "/names", lang);
                    if (s.Length > max) throw Invalid($"{at}/names/{lang}", $"must be 1..{max} characters");
                    d[lang] = s;
                }
                return d;
            }
        }
    }
}
