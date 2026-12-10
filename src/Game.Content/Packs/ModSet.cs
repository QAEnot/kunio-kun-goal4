using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// E7.k: the base pack and the mods of a mods folder (docs/CONTENT_PACKS.md §4): every sub-folder with a <c>manifest.json</c>, in the
    /// player's <c>order</c> (folder names) and then the others by name; a mod that cannot be loaded or resolved is skipped with its
    /// error, the others still load.
    /// </summary>
    public static class ModSet
    {
        /// <summary>The mod folders of <paramref name="modsDir"/> in load order.</summary>
        public static IReadOnlyList<string> Folders(string? modsDir, IEnumerable<string>? order)
        {
            if (modsDir == null || !Directory.Exists(modsDir)) return Array.Empty<string>();
            var found = Directory.GetDirectories(modsDir).Where(d => File.Exists(Path.Combine(d, "manifest.json")))
                .Select(Path.GetFileName).OfType<string>().ToList();
            var list = new List<string>();
            foreach (string name in order ?? Array.Empty<string>())
                if (found.Contains(name, StringComparer.Ordinal) && !list.Contains(name, StringComparer.Ordinal)) list.Add(name);
            list.AddRange(found.Where(f => !list.Contains(f, StringComparer.Ordinal)).OrderBy(f => f, StringComparer.Ordinal));
            return list.Select(n => Path.Combine(modsDir, n)).ToList();
        }

        /// <summary>Loads <paramref name="basePath"/> and the mods of <paramref name="modsDir"/>; <paramref name="errors"/> names each
        /// skipped mod folder with its reason.</summary>
        public static ResolvedContent Load(string basePath, string? modsDir, IEnumerable<string>? order, out IReadOnlyList<string> errors)
        {
            ContentPack basePack = ContentPack.Load(basePath);
            var accepted = new List<ContentPack>();
            var skipped = new List<string>();
            foreach (string dir in Folders(modsDir, order))
            {
                try
                {
                    ContentPack mod = ContentPack.Load(dir);
                    ContentPack.Resolve(basePack, accepted.Append(mod).ToList());   // the mod fits after the ones before it
                    accepted.Add(mod);
                }
                catch (Exception e) when (e is PackValidationException or IOException or UnauthorizedAccessException)
                {
                    skipped.Add($"{Path.GetFileName(dir)}: {e.Message}");
                }
            }
            errors = skipped;
            return ContentPack.Resolve(basePack, accepted);
        }
    }
}
