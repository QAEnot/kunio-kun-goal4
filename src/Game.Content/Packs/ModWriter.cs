using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kunio.Game.Content.TeamFiles;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// E7.l: the team editor's writes to a mods folder (docs/CONTENT_PACKS.md §2, §3.5, §3.19): a team file saved into a mod (its
    /// manifest created or updated with the file's sha256 and size, the patch version raised), or removed from it. A mod left
    /// without files is removed with its folder when the folder holds nothing else.
    /// </summary>
    public static class ModWriter
    {
        /// <summary>The mod the editor saves new teams into.</summary>
        public const string EditorPackId = "my-teams";

        /// <summary>The folder of mod <paramref name="packId"/> in <paramref name="modsDir"/>: the one whose manifest has the id, or a
        /// new folder named after it.</summary>
        public static string Folder(string modsDir, string packId)
        {
            foreach (string dir in ModSet.Folders(modsDir, null))
            {
                try
                {
                    if (JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "manifest.json")))?["id"]?.GetValue<string>() == packId) return dir;
                }
                catch (Exception e) when (e is JsonException or IOException or InvalidOperationException) { }
            }
            return Path.Combine(modsDir, packId);
        }

        /// <summary>Writes <paramref name="draft"/> into mod <paramref name="packId"/> (created when missing, requiring
        /// <paramref name="basePackId"/> of <paramref name="baseVersion"/>'s major version). A new team (<paramref name="isNew"/>) may not
        /// take a file name the mod already has. E7.u: <paramref name="art"/> (a <c>TeamArt</c> file) is written as the team's
        /// <c>graphics/&lt;id&gt;.art.bin</c> (kind <c>team-art</c>) and named by the team file. Returns the mod folder.</summary>
        public static string SaveTeam(string modsDir, string packId, string packName, string basePackId, string baseVersion, TeamDraft draft, bool isNew,
            byte[]? art = null)
        {
            if (draft is null) throw new ArgumentNullException(nameof(draft));
            if (art != null) draft.ArtFile = ArtPath(draft.Id);
            byte[] json = draft.ToJson(packId);
            string dir = Folder(modsDir, packId);
            JsonObject manifest = Read(dir) ?? New(packId, packName, basePackId, baseVersion);
            JsonArray files = manifest["files"]!.AsArray();
            JsonObject? entry = files.OfType<JsonObject>().FirstOrDefault(f => (string?)f["path"] == draft.Path);
            if (isNew && entry != null)
                throw new PackValidationException(PackError.DuplicateTeam, packId, draft.Path, $"team '{packId}/{draft.Id}' already exists");
            if (entry == null)
            {
                entry = new JsonObject { ["path"] = draft.Path, ["kind"] = "team" };
                files.Add(entry);
            }
            entry["sha256"] = Sha(json);
            entry["size"] = json.Length;
            if (art != null)
            {
                JsonObject? a = files.OfType<JsonObject>().FirstOrDefault(f => (string?)f["path"] == draft.ArtFile);
                if (a == null)
                {
                    a = new JsonObject { ["path"] = draft.ArtFile, ["kind"] = "team-art" };
                    files.Add(a);
                }
                a["sha256"] = Sha(art);
                a["size"] = art.Length;
                Directory.CreateDirectory(Path.Combine(dir, "graphics"));
                File.WriteAllBytes(Path.Combine(dir, draft.ArtFile!), art);
            }
            if (Read(dir) != null) manifest["version"] = Bump((string?)manifest["version"]);
            Directory.CreateDirectory(Path.Combine(dir, "teams"));
            File.WriteAllBytes(Path.Combine(dir, draft.Path), json);
            Write(dir, manifest);
            return dir;
        }

        /// <summary>Removes team <paramref name="teamId"/> (its file and manifest entry) from mod <paramref name="packId"/>; returns true
        /// when the mod was left empty and its folder removed.</summary>
        public static bool DeleteTeam(string modsDir, string packId, string teamId)
        {
            string dir = Folder(modsDir, packId);
            JsonObject manifest = Read(dir) ?? throw new DirectoryNotFoundException($"mod '{packId}' is not in {modsDir}");
            JsonArray files = manifest["files"]!.AsArray();
            foreach (string path in new[] { $"teams/{teamId}.team.json", ArtPath(teamId) })
            {
                JsonNode? entry = files.FirstOrDefault(f => (string?)f?["path"] == path);
                if (entry != null) files.Remove(entry);
                string file = Path.Combine(dir, path);
                if (File.Exists(file)) File.Delete(file);
                string folder = Path.GetDirectoryName(file)!;
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
            }
            if (files.Count == 0 && Directory.EnumerateFileSystemEntries(dir).All(p => Path.GetFileName(p) == "manifest.json"))
            {
                Directory.Delete(dir, true);
                return true;
            }
            manifest["version"] = Bump((string?)manifest["version"]);
            Write(dir, manifest);
            return false;
        }

        /// <summary>E7.u: the path of team <paramref name="teamId"/>'s art file in its mod.</summary>
        public static string ArtPath(string teamId) => $"graphics/{teamId}.art.bin";

        private static JsonObject? Read(string dir)
        {
            string path = Path.Combine(dir, "manifest.json");
            return File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path))!.AsObject() : null;
        }

        private static JsonObject New(string packId, string packName, string basePackId, string baseVersion)
        {
            int major = int.TryParse(baseVersion.Split('.')[0], NumberStyles.None, CultureInfo.InvariantCulture, out int m) ? m : 1;
            return new JsonObject
            {
                ["format"] = 1,
                ["id"] = packId,
                ["name"] = packName,
                ["version"] = "1.0.0",
                ["kind"] = "mod",
                ["requires"] = new JsonArray(new JsonObject { ["id"] = basePackId, ["version"] = $">={major}.0.0 <{major + 1}.0.0" }),
                ["files"] = new JsonArray(),
            };
        }

        private static void Write(string dir, JsonObject manifest)
        {
            Directory.CreateDirectory(dir);
            var options = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            File.WriteAllText(Path.Combine(dir, "manifest.json"), manifest.ToJsonString(options));
        }

        // 1.2.3 -> 1.2.4 (a changed mod is a new version; peers compare the gameplay hash, not the version).
        private static string Bump(string? version)
        {
            string[] p = (version ?? "1.0.0").Split('.');
            return p.Length == 3 && int.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out int patch)
                ? $"{p[0]}.{p[1]}.{(patch + 1).ToString(CultureInfo.InvariantCulture)}" : "1.0.1";
        }

        private static string Sha(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }
}
