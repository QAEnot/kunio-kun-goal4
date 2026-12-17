using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kunio.Game.Update
{
    /// <summary>An installed game client: the release's own <c>&lt;root&gt;/game/</c> (<see cref="Id"/> "game") or
    /// <c>versions/&lt;v&gt;/game/</c> (<see cref="Id"/> "versions/&lt;v&gt;").</summary>
    public sealed class InstalledVersion
    {
        public InstalledVersion(string id, InstalledPackage package)
        {
            Id = id;
            Package = package;
        }

        public string Id { get; }
        public InstalledPackage Package { get; }
        public string Version => Package.Manifest.Version;
        public string GameDir => Package.Dir;
        public string EntryPath => Package.EntryPath;
        public bool IsRoot => Id == InstallLayout.GameFolder;
    }

    /// <summary>
    /// E30.i (docs/UPDATES.md §7): which installed version the game starts. The client started from <c>&lt;root&gt;/game/</c> starts
    /// the newest installed client (<see cref="Compare"/>) unless the player chose one in Settings → «Версии» (<see cref="ChoiceFile"/>
    /// in <c>versions/</c>, shared by every version of the install). Loop guard: only <c>&lt;root&gt;/game/</c> redirects, never to
    /// itself, never with <see cref="NoRedirect"/> in its arguments or <see cref="RedirectedVariable"/> in its environment, and the
    /// started one gets both.
    /// </summary>
    public static class VersionStart
    {
        public const string NoRedirect = "--no-redirect", Join = "--join";
        /// <summary>Godot's separator: the arguments after it are the game's (<c>OS.GetCmdlineUserArgs</c>).</summary>
        public const string UserArgs = "--";
        /// <summary>Set (to "1") for a client started by a redirect, the updater or a version start: it never redirects again.</summary>
        public const string RedirectedVariable = "KUNIO_REDIRECTED";
        /// <summary>The player's choice in <c>versions/</c>: one line, the version's <see cref="InstalledVersion.Id"/>; absent: the newest.</summary>
        public const string ChoiceFile = "start.txt";

        /// <summary>The installed (not staged) clients: the root's <c>game/</c> first, then <c>versions/*</c> newest first.</summary>
        public static IReadOnlyList<InstalledVersion> Clients(InstallLayout layout)
        {
            var list = new List<InstalledVersion>();
            foreach (InstalledPackage p in layout.Installed())
            {
                if (p.Staged || p.Manifest.Component != PackageManifest.Client) continue;
                string? id = IdOf(layout, p.Dir);
                if (id != null) list.Add(new InstalledVersion(id, p));
            }
            return list.OrderBy(v => v.IsRoot ? 0 : 1).ThenByDescending(v => v.Version, Comparer<string>.Create(Compare)).ToList();
        }

        private static string? IdOf(InstallLayout layout, string gameDir)
        {
            if (UpdateInstaller.SamePath(gameDir, Path.Combine(layout.Root, InstallLayout.GameFolder))) return InstallLayout.GameFolder;
            DirectoryInfo? version = Directory.GetParent(gameDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (version?.Parent is { } versions && UpdateInstaller.SamePath(versions.FullName, layout.VersionsDir)
                && Path.GetFileName(gameDir.TrimEnd(Path.DirectorySeparatorChar)) == InstallLayout.GameFolder)
                return InstallLayout.VersionsFolder + "/" + version.Name;
            return null;
        }

        /// <summary>Game versions in order: dot-, dash- or plus-separated parts, numbers by value, other parts ordinally, a missing part
        /// first ("0.1.10" &gt; "0.1.9" &gt; "0.1").</summary>
        public static int Compare(string? a, string? b)
        {
            string[] x = (a ?? "").Split('.', '-', '+'), y = (b ?? "").Split('.', '-', '+');
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                if (i >= x.Length) return -1;
                if (i >= y.Length) return 1;
                int c = ulong.TryParse(x[i], out ulong m) && ulong.TryParse(y[i], out ulong n) ? m.CompareTo(n) : string.CompareOrdinal(x[i], y[i]);
                if (c != 0) return Math.Sign(c);
            }
            return 0;
        }

        /// <summary>The newest installed client (the root's on a tie: it needs no redirect).</summary>
        public static InstalledVersion? Newest(IReadOnlyList<InstalledVersion> clients)
        {
            InstalledVersion? best = null;
            foreach (InstalledVersion v in clients)
                if (best == null || Compare(v.Version, best.Version) > 0) best = v;
            return best;
        }

        /// <summary>The player's choice (an <see cref="InstalledVersion.Id"/>), null: the newest.</summary>
        public static string? ReadChoice(InstallLayout layout)
        {
            string file = Path.Combine(layout.VersionsDir, ChoiceFile);
            try { return File.Exists(file) ? File.ReadAllText(file).Trim() is { Length: > 0 } s ? s : null : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>Saves the player's choice (null: the newest, the file is removed).</summary>
        public static void WriteChoice(InstallLayout layout, string? id)
        {
            string file = Path.Combine(layout.VersionsDir, ChoiceFile);
            if (id == null) { if (File.Exists(file)) File.Delete(file); return; }
            Directory.CreateDirectory(layout.VersionsDir);
            File.WriteAllText(file, id + "\n");
        }

        /// <summary>The version a client started from <paramref name="ownGameDir"/> with <paramref name="args"/> should start instead of
        /// itself; null: it runs itself (not the root's <c>game/</c>, <see cref="NoRedirect"/>, <paramref name="redirected"/>, the
        /// choice or the newest is itself, or its exe is missing).</summary>
        public static InstalledVersion? Redirect(InstallLayout layout, string ownGameDir, IReadOnlyList<string> args, bool redirected)
        {
            if (redirected || args.Contains(NoRedirect)) return null;
            if (!UpdateInstaller.SamePath(Path.GetFullPath(ownGameDir), Path.Combine(layout.Root, InstallLayout.GameFolder))) return null;
            IReadOnlyList<InstalledVersion> clients = Clients(layout);
            string? choice = ReadChoice(layout);
            InstalledVersion? target = (choice != null ? clients.FirstOrDefault(v => v.Id == choice) : null) ?? Newest(clients);
            if (target == null || target.IsRoot || UpdateInstaller.SamePath(target.GameDir, Path.GetFullPath(ownGameDir))) return null;
            return File.Exists(target.EntryPath) ? target : null;
        }

        /// <summary>The arguments of a started client: Godot's <c>--</c> (what follows are the game's own arguments), <see cref="NoRedirect"/>,
        /// then <paramref name="passed"/> (without another <c>--</c>, <see cref="NoRedirect"/> or <see cref="Join"/>), then
        /// <c>--join &lt;address&gt;</c> when given.</summary>
        public static List<string> StartArgs(IEnumerable<string> passed, string? join)
        {
            var args = new List<string> { UserArgs, NoRedirect };
            List<string> rest = passed.ToList();
            for (int i = 0; i < rest.Count; i++)
            {
                if (rest[i] == NoRedirect || rest[i] == UserArgs) continue;
                if (rest[i] == Join) { i++; continue; }
                args.Add(rest[i]);
            }
            if (!string.IsNullOrEmpty(join)) { args.Add(Join); args.Add(join!); }
            return args;
        }

        /// <summary>The <c>--join</c> address of <paramref name="args"/> (null: none).</summary>
        public static string? JoinOf(IReadOnlyList<string> args)
        {
            for (int i = 0; i + 1 < args.Count; i++)
                if (args[i] == Join && args[i + 1].Length > 0) return args[i + 1];
            return null;
        }

        /// <summary>Splits <c>host:port</c> (the last colon; an IPv6 host in brackets loses them); false when the port is not 1-65535.</summary>
        public static bool TrySplitAddress(string address, out string host, out int port)
        {
            host = "";
            port = 0;
            int colon = address.LastIndexOf(':');
            if (colon <= 0 || !int.TryParse(address[(colon + 1)..], System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out port) || port < 1 || port > 65535) return false;
            host = address[..colon].Trim('[', ']');
            return host.Length > 0;
        }
    }
}
