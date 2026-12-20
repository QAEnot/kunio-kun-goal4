using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kunio.Game.Update
{
    /// <summary>What <see cref="UpdateInstaller.Install"/> did.</summary>
    public sealed class InstallResult
    {
        /// <summary>The components moved from the staging folder into the version's folder.</summary>
        public List<string> Moved { get; } = new();

        /// <summary>The components left in the staging folder, each with the reason (not marked complete, files differ).</summary>
        public List<string> Skipped { get; } = new();

        /// <summary>Files of <c>packs/</c> and <c>mods/</c> copied from the running version.</summary>
        public int CopiedFiles { get; set; }
    }

    /// <summary>
    /// E30.i (docs/UPDATES.md §7): the updater's work once the game has exited. Each package in <c>versions/&lt;v&gt;/.staging/</c> whose
    /// <c>.complete-&lt;component&gt;</c> marker holds its manifest's SHA-256 (E30.h) and whose files still match the manifest is moved,
    /// file by file, to <c>versions/&lt;v&gt;/game/</c> (or <c>server/</c>), checked there again and its marker removed; a package that is
    /// not complete stays (a later download resumes it). <c>packs/</c> and <c>mods/</c> of the running version are copied into the new
    /// <c>game/</c> (files already there are kept). Nothing is ever deleted outside the staging folder: the old version stays (rollback =
    /// start it).
    /// </summary>
    public static class UpdateInstaller
    {
        /// <summary>The folders copied from the running version's <c>game/</c> (the content pack and the mods, E8, E7.k).</summary>
        public static readonly IReadOnlyList<string> CopiedFolders = new[] { "packs", "mods" };

        /// <summary>Moves the complete packages of <paramref name="staging"/> into <paramref name="target"/> and copies <c>packs/</c> and
        /// <c>mods/</c> from <paramref name="fromGame"/> (the running version's <c>game/</c>; null: none) into <c>target/game/</c>.
        /// Throws <see cref="IOException"/> when a moved package does not check out in its new place.</summary>
        public static InstallResult Install(string staging, string target, string? fromGame, Action<string>? log = null)
        {
            staging = Path.GetFullPath(staging);
            target = Path.GetFullPath(target);
            var version = new DirectoryInfo(target);
            if (version.Parent?.Name != InstallLayout.VersionsFolder || version.Parent.Parent == null
                || !SamePath(staging, Path.Combine(target, InstallLayout.StagingFolder)))
                throw new ArgumentException("Expected a versions/<version>/.staging install.");
            string root = version.Parent.Parent.FullName;
            var result = new InstallResult();
            var ready = new List<(PackageManifest Manifest, string From, string To)>();
            if (Directory.Exists(staging))
                foreach ((string component, string folder) in InstallLayout.Components)
                {
                    string from = Path.Combine(staging, folder), file = Path.Combine(from, PackageManifest.FileName(component));
                    if (!File.Exists(file)) continue;
                    if (!PackageManifest.TryParse(File.ReadAllBytes(file), out PackageManifest? m, out string? error) || m!.Component != component)
                    { Skip(result, log, component, "bad manifest: " + (error ?? "another component")); continue; }
                    string marker = Path.Combine(staging, InstallLayout.CompletePrefix + component);
                    if (!File.Exists(marker) || File.ReadAllText(marker).Trim() != m.Sha256Hex) { Skip(result, log, component, "not marked complete"); continue; }
                    if (m.Version != version.Name || !PublisherTrust.Allows(root, m))
                    { Skip(result, log, component, PackageDownloader.PublisherError); continue; }
                    PackageCheck check = m.Verify(from);                      // checked once more: the staging folder could be touched
                    if (!check.Complete) { Skip(result, log, component, $"files differ ({check.Missing.Count} missing, {check.Wrong.Count} wrong)"); continue; }
                    ready.Add((m, from, Path.Combine(target, folder)));
                }

            foreach ((PackageManifest m, string from, string to) in ready)    // every check first: two packages share a folder
            {
                foreach (string path in m.Files.Select(f => f.Path).Append(PackageManifest.FileName(m.Component)))
                    Move(Combine(from, path), Combine(to, path));
                PackageCheck check = m.Verify(to);
                if (!check.Complete)
                    throw new IOException($"{m.Component} {m.Version} does not check out in {to}: "
                        + string.Join(", ", check.Missing.Concat(check.Wrong).Take(5)));
                File.Delete(Path.Combine(staging, InstallLayout.CompletePrefix + m.Component));
                result.Moved.Add(m.Component);
                log?.Invoke($"installed {m.Component} {m.Version} into {to} ({m.Files.Count} files)");
            }

            if (Directory.Exists(staging)) Tidy(staging, result);

            string game = Path.Combine(target, InstallLayout.GameFolder);
            if (fromGame != null && Directory.Exists(game) && !SamePath(Path.GetFullPath(fromGame), game))
                foreach (string name in CopiedFolders)
                {
                    int n = CopyMissing(Path.Combine(fromGame, name), Path.Combine(game, name));
                    result.CopiedFiles += n;
                    if (n > 0) log?.Invoke($"copied {n} files of {name}/ from {fromGame}");
                }
            return result;
        }

        private static void Skip(InstallResult result, Action<string>? log, string component, string why)
        {
            result.Skipped.Add($"{component}: {why}");
            log?.Invoke($"left {component} in the staging folder: {why}");
        }

        private static string Combine(string dir, string path) => Path.Combine(dir, path.Replace('/', Path.DirectorySeparatorChar));

        private static void Move(string from, string to)
        {
            if (!File.Exists(from)) return;                                    // moved already (a shared path) or checked missing
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Move(from, to, overwrite: true);
        }

        // Without a staged package left, the parts are leftovers: the staging folder goes when nothing else is in it.
        private static void Tidy(string staging, InstallResult result)
        {
            bool left = InstallLayout.Components.Any(c => File.Exists(Path.Combine(staging, c.Folder, PackageManifest.FileName(c.Component))));
            string parts = Path.Combine(staging, InstallLayout.PartsFolder);
            if (!left && Directory.Exists(parts)) Directory.Delete(parts, recursive: true);
            RemoveEmpty(staging);
        }

        private static void RemoveEmpty(string dir)
        {
            foreach (string sub in Directory.GetDirectories(dir)) RemoveEmpty(sub);
            if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
        }

        /// <summary>Copies the files of <paramref name="from"/> that <paramref name="to"/> lacks (existing files are kept); the count.</summary>
        public static int CopyMissing(string from, string to)
        {
            if (!Directory.Exists(from)) return 0;
            int n = 0;
            foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            {
                string dest = Path.Combine(to, Path.GetRelativePath(from, file));
                if (File.Exists(dest)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(file, dest);
                n++;
            }
            return n;
        }

        /// <summary>The same folder (case ignored on Windows, trailing separators ignored).</summary>
        public static bool SamePath(string a, string b) => string.Equals(
            a.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), b.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }
}
