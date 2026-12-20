using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kunio.Game.Update
{
    /// <summary>A package manifest found on disk: the folder its paths are relative to, and where it was found.</summary>
    public sealed class InstalledPackage
    {
        public InstalledPackage(string dir, PackageManifest manifest, bool staged)
        {
            Dir = dir;
            Manifest = manifest;
            Staged = staged;
        }

        /// <summary>The component's folder (<c>game/</c> or <c>server/</c> of an install, a version or a staging folder).</summary>
        public string Dir { get; }
        public PackageManifest Manifest { get; }
        /// <summary>Downloaded and verified into <c>versions/&lt;v&gt;/.staging/</c>, not yet moved in by the updater (E30.i).</summary>
        public bool Staged { get; }

        /// <summary>The full path of the manifest's entry (the exe to start).</summary>
        public string EntryPath => Path.Combine(Dir, Manifest.Entry.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>
    /// E30.h (docs/UPDATES.md §7): an install of the release side by side with other versions: <c>&lt;root&gt;/game/</c> (and
    /// <c>server/</c>) the first version, <c>&lt;root&gt;/versions/&lt;v&gt;/game/</c> the others; a download is staged in
    /// <c>versions/&lt;v&gt;/.staging/game/</c> (and <c>server/</c>), its deflated parts in <c>.staging/.parts/</c>, and a verified
    /// package is marked by <c>.staging/.complete-&lt;component&gt;</c> (the manifest's SHA-256 in hex) for the updater (E30.i), which
    /// moves <c>.staging/game/</c> to <c>versions/&lt;v&gt;/game/</c>.
    /// </summary>
    public sealed class InstallLayout
    {
        public const string GameFolder = "game", ServerFolder = "server", VersionsFolder = "versions";
        public const string StagingFolder = ".staging", PartsFolder = ".parts", CompletePrefix = ".complete-";

        /// <summary>The components and the folder of a version each lives in (two share each folder, E30.f).</summary>
        public static readonly IReadOnlyList<(string Component, string Folder)> Components = new[]
        {
            (PackageManifest.Client, GameFolder), (PackageManifest.Editor, GameFolder),
            (PackageManifest.ServerWindowsX64, ServerFolder), (PackageManifest.ServerLinuxX64, ServerFolder),
        };

        public InstallLayout(string root) => Root = Path.GetFullPath(root ?? throw new ArgumentNullException(nameof(root)));

        public string Root { get; }

        public string VersionsDir => Path.Combine(Root, VersionsFolder);

        /// <summary>The layout of the running game from the folder of its exe: <c>&lt;root&gt;/game/</c> or
        /// <c>&lt;root&gt;/versions/&lt;v&gt;/game/</c>; null when that folder has no <c>manifest.json</c> (not a release install: the
        /// Godot editor, a development build).</summary>
        public static InstallLayout? FromGameFolder(string gameDir)
        {
            string dir = Path.GetFullPath(gameDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!File.Exists(Path.Combine(dir, PackageManifest.FileName(PackageManifest.Client)))) return null;
            DirectoryInfo? version = Directory.GetParent(dir);
            if (version == null) return null;
            DirectoryInfo? versions = version.Parent;
            if (versions != null && versions.Name == VersionsFolder && versions.Parent != null) return new InstallLayout(versions.Parent.FullName);
            return new InstallLayout(version.FullName);
        }

        /// <summary>The folder of a version's component (<c>game</c> for the client and the editor, <c>server</c> for the servers).</summary>
        public static string FolderOf(string component) =>
            component.StartsWith("server", StringComparison.Ordinal) ? ServerFolder : GameFolder;

        public string VersionDir(string version)
        {
            if (!PackagePaths.ValidVersion(version)) throw new ArgumentException($"Bad version: {version}", nameof(version));
            return Path.Combine(VersionsDir, version);
        }

        public string StagingDir(string version) => Path.Combine(VersionDir(version), StagingFolder);

        public string PartsDir(string version) => Path.Combine(StagingDir(version), PartsFolder);

        public string CompleteMarker(string version, string component) => Path.Combine(StagingDir(version), CompletePrefix + component);

        /// <summary>Every readable manifest of the install: <c>game/</c>, <c>server/</c>, each <c>versions/*/</c> and each staged
        /// package (only those marked complete). A manifest whose component is not its file name's is skipped.</summary>
        public IEnumerable<InstalledPackage> Installed()
        {
            var roots = new List<(string Dir, string? Version, bool Staged)> { (Root, null, false) };
            if (Directory.Exists(VersionsDir))
                foreach (string v in Directory.GetDirectories(VersionsDir).OrderBy(d => d, StringComparer.Ordinal))
                {
                    string name = Path.GetFileName(v);
                    if (!PackagePaths.ValidVersion(name)) continue;
                    roots.Add((v, name, false));
                    roots.Add((Path.Combine(v, StagingFolder), name, true));
                }

            foreach ((string dir, string? version, bool staged) in roots)
                foreach ((string component, string folder) in Components)
                {
                    string root = Path.Combine(dir, folder);
                    PackageManifest? m = Read(Path.Combine(root, PackageManifest.FileName(component)));
                    if (m == null || m.Component != component) continue;
                    if (version != null && (m.Version != version || !PublisherTrust.Allows(Root, m))) continue;
                    if (staged && !IsComplete(version!, m)) continue;
                    yield return new InstalledPackage(root, m, staged);
                }
        }

        /// <summary>The installed (or staged) component of <paramref name="version"/>: the one with the manifest
        /// <paramref name="manifestSha256"/> first, else one with that version string and the same protocol and simulation.</summary>
        public InstalledPackage? Find(string component, string version, ReadOnlySpan<byte> manifestSha256, int protocol, int simulation)
        {
            InstalledPackage? same = null;
            foreach (InstalledPackage p in Installed())
            {
                if (p.Manifest.Component != component) continue;
                if (p.Manifest.Sha256.SequenceEqual(manifestSha256)) return p;
                if (same == null && p.Manifest.Version == version && p.Manifest.Protocol == protocol && p.Manifest.Simulation == simulation) same = p;
            }
            return same;
        }

        /// <summary>The package is staged and was verified (its marker names this manifest).</summary>
        public bool IsComplete(string version, PackageManifest manifest)
        {
            string marker = CompleteMarker(version, manifest.Component);
            try { return File.Exists(marker) && File.ReadAllText(marker).Trim() == manifest.Sha256Hex; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // Re-read at the execution boundary, even if a version was listed earlier.
        public bool CanLaunch(string path, bool updater = false)
        {
            try
            {
                string full = Path.GetFullPath(path);
                string? game = Path.GetDirectoryName(full);
                if (game == null) return false;
                var m = Read(Path.Combine(game, PackageManifest.FileName(PackageManifest.Client)));
                if (m == null || m.Component != PackageManifest.Client) return false;
                string entry = updater ? UpdaterCommand.FileName : m.Entry;
                if (!UpdateInstaller.SamePath(full, Path.Combine(game, entry)) || !m.Files.Any(f => f.Path == entry))
                    return false;
                bool local = UpdateInstaller.SamePath(game, Path.Combine(Root, GameFolder));
                if (!local && (!UpdateInstaller.SamePath(game, Path.Combine(VersionDir(m.Version), GameFolder))
                    || !PublisherTrust.Allows(Root, m))) return false;
                return m.Verify(game).Complete;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
        }

        private static PackageManifest? Read(string file)
        {
            if (!File.Exists(file)) return null;
            try { return PackageManifest.TryParse(File.ReadAllBytes(file), out PackageManifest? m, out _) ? m : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }
}
