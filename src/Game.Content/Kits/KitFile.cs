using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Kits
{
    /// <summary>One kit colour as a pack states it: an RGB colour or an NES colour index (shown through the system palette).</summary>
    public readonly struct KitValue : IEquatable<KitValue>
    {
        private KitValue(bool nes, byte index, byte r, byte g, byte b)
        {
            IsNes = nes; NesIndex = index; R = r; G = g; B = b;
        }

        public static KitValue Rgb(byte r, byte g, byte b) => new KitValue(false, 0, r, g, b);

        public static KitValue Nes(byte index) =>
            index < 0x40 ? new KitValue(true, index, 0, 0, 0) : throw new ArgumentOutOfRangeException(nameof(index));

        /// <summary>True: <see cref="NesIndex"/>; false: <see cref="R"/>, <see cref="G"/>, <see cref="B"/>.</summary>
        public bool IsNes { get; }
        public byte NesIndex { get; }
        public byte R { get; }
        public byte G { get; }
        public byte B { get; }

        public bool Equals(KitValue other) => IsNes == other.IsNes && NesIndex == other.NesIndex && R == other.R && G == other.G && B == other.B;
        public override bool Equals(object? obj) => obj is KitValue v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(IsNes, NesIndex, R, G, B);
        public override string ToString() => IsNes ? $"nes:{NesIndex:X2}" : $"#{R:X2}{G:X2}{B:X2}";
    }

    /// <summary>The colours one entry of a kit file gives a team's field players or its keeper; a role it leaves out keeps the
    /// default (the original's colour).</summary>
    public sealed class KitEntry
    {
        internal KitEntry(int team, bool keeper, IReadOnlyDictionary<string, KitValue> colours) : this(team, keeper, "", colours) { }

        internal KitEntry(int team, bool keeper, string name, IReadOnlyDictionary<string, KitValue> colours)
        {
            Team = team; Keeper = keeper; Name = name; Colours = colours;
        }

        /// <summary>The team in the numbering of the new modes (T358's, 0-13; <c>Kunio.Game.Core.Flow.Teams</c>).</summary>
        public int Team { get; }

        /// <summary>The keeper's kit (objects 10 and 11) instead of the field players'.</summary>
        public bool Keeper { get; }

        /// <summary>E20.b: the kit's name (<c>a-z 0-9 -</c>, 1-16 characters), or "" for the team's default kit.</summary>
        public string Name { get; }

        /// <summary>Role name (<see cref="KitFile.Roles"/>) → colour.</summary>
        public IReadOnlyDictionary<string, KitValue> Colours { get; }
    }

    /// <summary>
    /// A <c>kits/&lt;name&gt;.json</c> file (kind <c>kits</c>, docs/CONTENT_PACKS.md §3.14, E16.a):
    /// <code>{ "kits": [ { "team": 3, "keeper": false, "colours": { "shirt": "#E02020", "shorts": "nes:30" } } ] }</code>
    /// A colour is <c>#rrggbb</c> or <c>nes:XX</c> (hex NES colour $00-$3F). Roles are <see cref="Roles"/>.
    /// </summary>
    public static class KitFile
    {
        /// <summary>Teams of the new modes (<c>MatchConfig.TeamCount</c>).</summary>
        public const int Teams = 14;

        /// <summary>E20.b: at most this many kits (default and named) per team and keeper flag in one file.</summary>
        public const int MaxKitsPerTeam = 8;

        /// <summary>At most this many entries in one file (14 teams, field players and keeper, <see cref="MaxKitsPerTeam"/> kits each).</summary>
        public const int MaxEntries = 2 * Teams * MaxKitsPerTeam;

        /// <summary>E20.b: the longest kit name.</summary>
        public const int MaxNameLength = 16;

        /// <summary>The colour roles of a kit, in the order of <c>Kunio.Game.Presentation.Modern.KitRole</c>.</summary>
        public static readonly IReadOnlyList<string> Roles = new[] { "outline", "skin", "hair", "shirt", "shirtShade", "shorts", "shortsShade", "socks" };

        /// <summary>Parses and validates a kit file; errors are <see cref="PackValidationException"/> naming <paramref name="packId"/>
        /// and <paramref name="path"/>.</summary>
        public static IReadOnlyList<KitEntry> Parse(byte[] json, string? packId, string path)
        {
            if (json is null) throw new ArgumentNullException(nameof(json));
            if (json.Length > ContentPack.MaxJsonBytes) throw Error(PackError.LimitExceeded, packId, path, "JSON file larger than 4 MiB");
            JsonDocument doc;
            try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 64 }); }
            catch (JsonException e) { throw Error(PackError.ManifestInvalid, packId, path, $"not valid JSON: {e.Message}"); }
            using (doc)
            {
                JsonElement root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) throw Error(PackError.ManifestInvalid, packId, path, "expected {\"kits\": [...]}");
                foreach (JsonProperty p in root.EnumerateObject())
                    if (p.Name != "kits") throw Error(PackError.UnknownField, packId, path, $"unknown field '/{p.Name}'");
                if (!root.TryGetProperty("kits", out JsonElement kits) || kits.ValueKind != JsonValueKind.Array)
                    throw Error(PackError.ManifestInvalid, packId, path, "missing array '/kits'");
                if (kits.GetArrayLength() > MaxEntries) throw Error(PackError.LimitExceeded, packId, path, $"more than {MaxEntries} kits");

                var list = new List<KitEntry>();
                var seen = new HashSet<(int, bool, string)>();
                var perTeam = new Dictionary<(int, bool), int>();
                int i = 0;
                foreach (JsonElement kit in kits.EnumerateArray())
                {
                    string at = $"/kits/{i.ToString(CultureInfo.InvariantCulture)}";
                    if (kit.ValueKind != JsonValueKind.Object) throw Error(PackError.InvalidValue, packId, path, $"'{at}' must be an object");
                    foreach (JsonProperty p in kit.EnumerateObject())
                        if (p.Name != "team" && p.Name != "keeper" && p.Name != "name" && p.Name != "colours") throw Error(PackError.UnknownField, packId, path, $"unknown field '{at}/{p.Name}'");
                    if (!kit.TryGetProperty("team", out JsonElement t) || t.ValueKind != JsonValueKind.Number || !t.TryGetInt32(out int team) || team < 0 || team >= Teams)
                        throw Error(PackError.InvalidValue, packId, path, $"'{at}/team' must be a team number 0..{Teams - 1}");
                    bool keeper = false;
                    if (kit.TryGetProperty("keeper", out JsonElement k))
                    {
                        if (k.ValueKind != JsonValueKind.True && k.ValueKind != JsonValueKind.False)
                            throw Error(PackError.InvalidValue, packId, path, $"'{at}/keeper' must be true or false");
                        keeper = k.GetBoolean();
                    }
                    string name = "";
                    if (kit.TryGetProperty("name", out JsonElement n))
                    {
                        if (n.ValueKind != JsonValueKind.String || !IsName(n.GetString()!))
                            throw Error(PackError.InvalidValue, packId, path, $"'{at}/name' must be 1..{MaxNameLength} characters a-z, 0-9 or '-'");
                        name = n.GetString()!;
                    }
                    if (!seen.Add((team, keeper, name)))
                        throw Error(PackError.InvalidValue, packId, path, $"'{at}': team {team}{(keeper ? " keeper" : "")}{(name.Length > 0 ? $" kit '{name}'" : "")} is listed twice");
                    perTeam[(team, keeper)] = perTeam.TryGetValue((team, keeper), out int count) ? count + 1 : 1;
                    if (perTeam[(team, keeper)] > MaxKitsPerTeam)
                        throw Error(PackError.LimitExceeded, packId, path, $"'{at}': more than {MaxKitsPerTeam} kits for team {team}{(keeper ? " keeper" : "")}");
                    if (!kit.TryGetProperty("colours", out JsonElement colours) || colours.ValueKind != JsonValueKind.Object)
                        throw Error(PackError.ManifestInvalid, packId, path, $"missing object '{at}/colours'");
                    var map = new Dictionary<string, KitValue>(StringComparer.Ordinal);
                    foreach (JsonProperty c in colours.EnumerateObject())
                    {
                        if (!Contains(c.Name)) throw Error(PackError.UnknownField, packId, path, $"'{at}/colours/{c.Name}' is not a kit role ({string.Join(", ", Roles)})");
                        if (c.Value.ValueKind != JsonValueKind.String || !TryParseColour(c.Value.GetString()!, out KitValue value))
                            throw Error(PackError.InvalidValue, packId, path, $"'{at}/colours/{c.Name}' must be \"#rrggbb\" or \"nes:XX\" ($00-$3F)");
                        map[c.Name] = value;
                    }
                    list.Add(new KitEntry(team, keeper, name, map));
                    i++;
                }
                return list;
            }
        }

        /// <summary><c>#rrggbb</c> or <c>nes:XX</c> (hex digits, either case).</summary>
        public static bool TryParseColour(string text, out KitValue value)
        {
            value = default;
            if (text is null) return false;
            if (text.Length == 7 && text[0] == '#' && int.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb))
            {
                value = KitValue.Rgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
                return true;
            }
            if (text.Length == 6 && text.StartsWith("nes:", StringComparison.Ordinal)
                && int.TryParse(text.AsSpan(4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int nes) && nes < 0x40)
            {
                value = KitValue.Nes((byte)nes);
                return true;
            }
            return false;
        }

        /// <summary>E20.b: a kit name: 1-16 characters, each a-z, 0-9 or '-'.</summary>
        public static bool IsName(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > MaxNameLength) return false;
            foreach (char c in text)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-')) return false;
            return true;
        }

        private static bool Contains(string role)
        {
            foreach (string r in Roles) if (r == role) return true;
            return false;
        }

        private static PackValidationException Error(PackError code, string? packId, string path, string detail) => new PackValidationException(code, packId, path, detail);
    }
}
