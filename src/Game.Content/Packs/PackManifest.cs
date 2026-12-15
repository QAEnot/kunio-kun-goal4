using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kunio.Game.Content.Packs
{
    /// <summary>One entry of <c>files</c> (docs/CONTENT_PACKS.md §2–§3).</summary>
    public sealed record PackFileEntry(string Path, string Kind, string Sha256, long Size, string? Index)
    {
        /// <summary>E16.b: kind <c>sprite-sheet</c>, the first CHR tile the sheet replaces.</summary>
        public int? ChrTile { get; init; }
    }

    /// <summary>One entry of <c>requires</c>.</summary>
    public sealed record PackRequirement(string Id, string Range);

    /// <summary>Parsed and validated <c>manifest.json</c> (format 1, docs/CONTENT_PACKS.md §2).</summary>
    public sealed class PackManifest
    {
        public const int Format = 1;
        public const int MaxManifestBytes = 1024 * 1024;

        /// <summary>File kinds of §3. Kinds whose content is defined by a later task are accepted by the manifest
        /// but rejected by the loader with <see cref="PackError.KindNotSupported"/>.</summary>
        public static readonly IReadOnlyCollection<string> Kinds = new[]
        {
            "prg-ranges", "prg-index", "chr", "system-palette", "dmc-samples", "dmc-index", "patch", "team", "player", "shot", "graphics", "music", "sfx", "text", "font", "sound-image", "sprite-image", "kits", "sprite-sheet", "title-image", "intro-image", "stadium-image", "team-art", "super", "super-art",
        };

        private static readonly Regex IdPattern = new Regex("^[a-z0-9][a-z0-9-]{0,47}$", RegexOptions.CultureInvariant);
        private static readonly Regex HexSha = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);
        private static readonly HashSet<string> TopFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "format", "id", "name", "version", "kind", "provides", "requires", "source", "files", "description", "authors", "homepage",
        };
        private static readonly HashSet<string> FileFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "path", "kind", "sha256", "size", "index", "chrTile", "chrBank", "banks", "song", "track", "id",
        };

        private PackManifest(string id, string name, PackVersion version, bool isBase, string? core,
            IReadOnlyList<PackRequirement> requires, string? romSha256, IReadOnlyList<PackFileEntry> files)
        {
            Id = id; Name = name; Version = version; IsBase = isBase; Core = core;
            Requires = requires; RomSha256 = romSha256; Files = files;
        }

        public string Id { get; }
        public string Name { get; }
        public PackVersion Version { get; }
        public bool IsBase { get; }
        /// <summary><c>provides.core</c> of a base pack (e.g. <c>classic-1</c>).</summary>
        public string? Core { get; }
        public IReadOnlyList<PackRequirement> Requires { get; }
        /// <summary><c>source.romSha256</c>, when present.</summary>
        public string? RomSha256 { get; }
        public IReadOnlyList<PackFileEntry> Files { get; }

        public static PackManifest Parse(byte[] json)
        {
            if (json.Length > MaxManifestBytes) throw Invalid(PackError.LimitExceeded, null, "manifest larger than 1 MiB");
            JsonDocument doc;
            try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 64 }); }
            catch (JsonException e) { throw Invalid(PackError.ManifestInvalid, null, $"not valid JSON: {e.Message}"); }
            using (doc)
            {
                JsonElement root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) throw Invalid(PackError.ManifestInvalid, null, "the manifest is not a JSON object");
                foreach (JsonProperty p in root.EnumerateObject())
                    if (!TopFields.Contains(p.Name)) throw Invalid(PackError.UnknownField, null, $"unknown field '/{p.Name}'");

                if (!root.TryGetProperty("format", out JsonElement format) || format.ValueKind != JsonValueKind.Number)
                    throw Invalid(PackError.ManifestInvalid, null, "missing integer field '/format'");
                if (!format.TryGetInt32(out int f) || f != Format) throw Invalid(PackError.UnsupportedFormat, null, $"format {format.GetRawText()} is not supported (this loader reads format {Format})");

                string id = String(root, "id", null);
                if (!IdPattern.IsMatch(id)) throw Invalid(PackError.ManifestInvalid, null, $"'/id' must match {IdPattern}");
                string name = String(root, "name", id);
                if (name.Length < 1 || name.Length > 80) throw Invalid(PackError.ManifestInvalid, id, "'/name' must have 1..80 characters");
                PackVersion version = PackVersion.Parse(String(root, "version", id), id, "/version");
                string kind = String(root, "kind", id);
                if (kind != "base" && kind != "mod") throw Invalid(PackError.ManifestInvalid, id, "'/kind' must be \"base\" or \"mod\"");
                bool isBase = kind == "base";

                string? core = null;
                if (root.TryGetProperty("provides", out JsonElement provides))
                {
                    if (!isBase) throw Invalid(PackError.ManifestInvalid, id, "only base packs have '/provides'");
                    if (provides.ValueKind != JsonValueKind.Object) throw Invalid(PackError.ManifestInvalid, id, "'/provides' must be an object");
                    foreach (JsonProperty p in provides.EnumerateObject())
                        if (p.Name != "core") throw Invalid(PackError.UnknownField, id, $"unknown field '/provides/{p.Name}'");
                    core = String(provides, "core", id, "/provides/");
                }

                var requires = new List<PackRequirement>();
                if (root.TryGetProperty("requires", out JsonElement req))
                {
                    if (req.ValueKind != JsonValueKind.Array) throw Invalid(PackError.ManifestInvalid, id, "'/requires' must be an array");
                    int i = 0;
                    foreach (JsonElement r in req.EnumerateArray())
                    {
                        string at = $"/requires/{i++}/";
                        if (r.ValueKind != JsonValueKind.Object) throw Invalid(PackError.ManifestInvalid, id, $"'{at}' must be an object");
                        foreach (JsonProperty p in r.EnumerateObject())
                            if (p.Name != "id" && p.Name != "version") throw Invalid(PackError.UnknownField, id, $"unknown field '{at}{p.Name}'");
                        string range = String(r, "version", id, at);
                        PackVersion.CheckRange(range, id, at + "version");
                        requires.Add(new PackRequirement(String(r, "id", id, at), range));
                    }
                }
                if (isBase && requires.Count > 0) throw Invalid(PackError.ManifestInvalid, id, "a base pack has no '/requires'");
                if (!isBase && requires.Count == 0) throw Invalid(PackError.ManifestInvalid, id, "a mod needs at least one '/requires' entry");

                string? romSha = null;
                if (root.TryGetProperty("source", out JsonElement source))
                {
                    if (source.ValueKind != JsonValueKind.Object) throw Invalid(PackError.ManifestInvalid, id, "'/source' must be an object");
                    foreach (JsonProperty p in source.EnumerateObject())
                        if (p.Name != "romSha256" && p.Name != "builder") throw Invalid(PackError.UnknownField, id, $"unknown field '/source/{p.Name}'");
                    if (source.TryGetProperty("romSha256", out _)) romSha = String(source, "romSha256", id, "/source/");
                }

                if (!root.TryGetProperty("files", out JsonElement files) || files.ValueKind != JsonValueKind.Array)
                    throw Invalid(PackError.ManifestInvalid, id, "missing array '/files'");
                if (files.GetArrayLength() > PackFiles.MaxEntries) throw Invalid(PackError.LimitExceeded, id, $"more than {PackFiles.MaxEntries} files");
                var entries = new List<PackFileEntry>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                int n = 0;
                foreach (JsonElement e in files.EnumerateArray())
                {
                    string at = $"/files/{n++}/";
                    if (e.ValueKind != JsonValueKind.Object) throw Invalid(PackError.ManifestInvalid, id, $"'{at}' must be an object");
                    foreach (JsonProperty p in e.EnumerateObject())
                        if (!FileFields.Contains(p.Name)) throw Invalid(PackError.UnknownField, id, $"unknown field '{at}{p.Name}'");
                    string path = String(e, "path", id, at);
                    PackFiles.CheckPath(id, path);
                    if (!seen.Add(path)) throw Invalid(PackError.ManifestInvalid, id, $"'{path}' is listed twice");
                    string fileKind = String(e, "kind", id, at);
                    if (!Kinds.Contains(fileKind)) throw Invalid(PackError.ManifestInvalid, id, $"'{at}kind' \"{fileKind}\" is not a file kind of format 1");
                    string sha = String(e, "sha256", id, at);
                    if (!HexSha.IsMatch(sha)) throw Invalid(PackError.ManifestInvalid, id, $"'{at}sha256' must be 64 lowercase hex digits");
                    if (!e.TryGetProperty("size", out JsonElement size) || !size.TryGetInt64(out long bytes) || bytes < 0)
                        throw Invalid(PackError.ManifestInvalid, id, $"'{at}size' must be a non-negative integer");
                    string? index = e.TryGetProperty("index", out _) ? String(e, "index", id, at) : null;
                    if (index != null) PackFiles.CheckPath(id, index);
                    if ((fileKind == "prg-ranges" || fileKind == "dmc-samples") && index == null) throw Invalid(PackError.ManifestInvalid, id, $"'{at}index' is required for kind {fileKind}");
                    int? chrTile = null;
                    if (e.TryGetProperty("chrTile", out JsonElement tile))
                    {
                        if (tile.ValueKind != JsonValueKind.Number || !tile.TryGetInt32(out int t) || t < 0)
                            throw Invalid(PackError.ManifestInvalid, id, $"'{at}chrTile' must be a non-negative integer");
                        chrTile = t;
                    }
                    if (fileKind == "sprite-sheet" && chrTile == null) throw Invalid(PackError.ManifestInvalid, id, $"'{at}chrTile' is required for kind sprite-sheet");
                    entries.Add(new PackFileEntry(path, fileKind, sha, bytes, index) { ChrTile = chrTile });
                }
                return new PackManifest(id, name, version, isBase, core, requires, romSha, entries);
            }
        }

        private static string String(JsonElement obj, string field, string? id, string at = "/")
        {
            if (!obj.TryGetProperty(field, out JsonElement v) || v.ValueKind != JsonValueKind.String)
                throw Invalid(PackError.ManifestInvalid, id, $"missing string field '{at}{field}'");
            return v.GetString()!;
        }

        private static PackValidationException Invalid(PackError code, string? id, string detail) =>
            new PackValidationException(code, id, "manifest.json", detail);
    }

    /// <summary>Semantic version MAJOR.MINOR.PATCH and comparator ranges (docs/CONTENT_PACKS.md §2).</summary>
    public readonly struct PackVersion : IComparable<PackVersion>
    {
        private static readonly Regex Pattern = new Regex(@"^(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})$", RegexOptions.CultureInvariant);
        private static readonly Regex Comparator = new Regex(@"^(>=|<=|>|<|=)(.+)$", RegexOptions.CultureInvariant);

        public PackVersion(int major, int minor, int patch) { Major = major; Minor = minor; Patch = patch; }
        public int Major { get; }
        public int Minor { get; }
        public int Patch { get; }

        public static PackVersion Parse(string text, string? id, string at)
        {
            Match m = Pattern.Match(text);
            if (!m.Success) throw new PackValidationException(PackError.ManifestInvalid, id, "manifest.json", $"'{at}' \"{text}\" is not MAJOR.MINOR.PATCH");
            return new PackVersion(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture));
        }

        /// <summary>Validates a range such as <c>"&gt;=1.0.0 &lt;2.0.0"</c>.</summary>
        public static void CheckRange(string range, string? id, string at) => Satisfies(new PackVersion(0, 0, 0), range, id, at);

        /// <summary>True when <paramref name="version"/> meets every space-separated comparator of <paramref name="range"/>.</summary>
        public static bool Satisfies(PackVersion version, string range, string? id = null, string at = "range")
        {
            string[] parts = range.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) throw new PackValidationException(PackError.ManifestInvalid, id, "manifest.json", $"'{at}' is empty");
            bool ok = true;
            foreach (string part in parts)
            {
                Match m = Comparator.Match(part);
                if (!m.Success) throw new PackValidationException(PackError.ManifestInvalid, id, "manifest.json", $"'{at}' comparator \"{part}\" must start with =, >=, >, <= or <");
                int c = version.CompareTo(Parse(m.Groups[2].Value, id, at));
                ok &= m.Groups[1].Value switch { ">=" => c >= 0, ">" => c > 0, "<=" => c <= 0, "<" => c < 0, _ => c == 0 };
            }
            return ok;
        }

        public int CompareTo(PackVersion other) =>
            Major != other.Major ? Major.CompareTo(other.Major) : Minor != other.Minor ? Minor.CompareTo(other.Minor) : Patch.CompareTo(other.Patch);

        public override string ToString() => $"{Major}.{Minor}.{Patch}";
    }
}
