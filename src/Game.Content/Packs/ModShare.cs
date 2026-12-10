using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// E7.w: the mods a server offers to its clients (docs/NETPLAY.md §5 "Mods"): each mod folder's manifest id and version and the files
    /// its manifest lists, manifest.json first. The base pack is never offered (it is built from the player's own ROM).
    /// </summary>
    public static class ModShare
    {
        /// <summary>Mod <paramref name="folder"/>: id, version, files (path, bytes).</summary>
        public static (string Id, string Version, IReadOnlyList<(string Path, byte[] Bytes)> Files) Read(string folder)
        {
            byte[] manifest = File.ReadAllBytes(Path.Combine(folder, "manifest.json"));
            JsonObject m = JsonNode.Parse(manifest)?.AsObject() ?? throw new InvalidDataException($"{folder}: empty manifest");
            if ((string?)m["kind"] != "mod") throw new InvalidDataException($"{folder}: not a mod");
            var files = new List<(string, byte[])> { ("manifest.json", manifest) };
            foreach (JsonNode? f in m["files"]?.AsArray() ?? new JsonArray())
            {
                string path = (string?)f?["path"] ?? throw new InvalidDataException($"{folder}: a file without a path");
                files.Add((path, File.ReadAllBytes(Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar)))));
            }
            return ((string?)m["id"] ?? "", (string?)m["version"] ?? "", files);
        }

        /// <summary>The mods of loaded content (<see cref="ResolvedContent.PackList"/>, "id@version, …", the base pack first) found in
        /// <paramref name="folders"/>, in load order; a folder that cannot be read is left out.</summary>
        public static IReadOnlyList<(string Id, string Version, IReadOnlyList<(string Path, byte[] Bytes)> Files)> ForContent(
            IEnumerable<string> folders, string packList)
        {
            if (folders is null) throw new ArgumentNullException(nameof(folders));
            if (packList is null) throw new ArgumentNullException(nameof(packList));
            var read = new Dictionary<string, (string, string, IReadOnlyList<(string, byte[])>)>(StringComparer.Ordinal);
            foreach (string folder in folders)
            {
                try
                {
                    var mod = Read(folder);
                    read[$"{mod.Id}@{mod.Version}"] = mod;
                }
                catch (Exception e) when (e is IOException or InvalidDataException or JsonException or InvalidOperationException or UnauthorizedAccessException) { }
            }
            return packList.Split(',').Select(p => p.Trim()).Skip(1).Where(read.ContainsKey).Select(p => read[p]).ToList();
        }
    }
}
