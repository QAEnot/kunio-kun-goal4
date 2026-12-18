using Kunio.Game.Net.Update;
using Kunio.Game.Update;

namespace Kunio.Game.Server.Tests;

/// <summary>E30.g (docs/UPDATES.md §4): <c>--update &lt;dir&gt;</c> reads an unpacked release's manifests (E30.f) into packages.</summary>
public sealed class UpdateReleaseTests
{
    [Fact]
    public void AReleaseFolderBecomesItsPackages()
    {
        string dir = Directory.CreateTempSubdirectory("kunio-release-").FullName;
        string cache = Path.Combine(dir, "cache");
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "game", "data"));
            Directory.CreateDirectory(Path.Combine(dir, "server"));
            File.WriteAllText(Path.Combine(dir, "game", "Kunio.exe"), "exe bytes");
            File.WriteAllText(Path.Combine(dir, "game", "data", "a.dll"), new string('a', 10_000));
            File.WriteAllText(Path.Combine(dir, "server", "Kunio.Game.Server"), "linux server");
            Write(dir, "game", PackageManifest.FromFolder(Path.Combine(dir, "game"), PackageManifest.Client, "0.2.0", 8, 1, "windows-x64",
                "Kunio.exe", new[] { "Kunio.exe", "data/a.dll" }));
            Write(dir, "server", PackageManifest.FromFolder(Path.Combine(dir, "server"), PackageManifest.ServerLinuxX64, "0.2.0", 8, 1,
                "linux-x64", "Kunio.Game.Server", new[] { "Kunio.Game.Server" }));
            File.WriteAllText(Path.Combine(dir, "game", "manifest.editor.json"), "{ not json");
            var log = new List<string>();
            using (UpdateStore? store = UpdateRelease.Load(dir, log.Add, cache))
            {
                Assert.NotNull(store);
                Assert.Equal(new[] { "client", "server-linux-x64" }, store!.Packages.Select(p => p.Name));
                Assert.Equal(3, store.Packages[0].FileCount);                                // the manifest and two files
                Assert.Equal(PackageManifest.Load(Path.Combine(dir, "game", "manifest.json")).Sha256.ToArray(), store.Packages[0].ManifestSha256);
                Assert.Contains(log, l => l.Contains("manifest.editor.json"));               // a bad manifest is skipped, logged
                Assert.True(Directory.Exists(cache));
            }
            Assert.False(Directory.Exists(cache));                                           // the cache goes with the store

            File.WriteAllText(Path.Combine(dir, "game", "Kunio.exe"), "changed");          // no longer what the manifest says
            log.Clear();
            using (UpdateStore? store = UpdateRelease.Load(dir, log.Add, cache))
                Assert.Equal("server-linux-x64", Assert.Single(store!.Packages).Name);
            Assert.Contains(log, l => l.Contains("left out") && l.Contains("Kunio.exe"));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    // E30.v: the release's server manifests list server.default.conf, never server.conf; the operator edits server.conf (also to
    // switch "update .." on) and every package is still offered, server.conf in none of them.
    [Fact]
    public void AnEditedServerConfLeavesNoPackageOut()
    {
        string dir = Directory.CreateTempSubdirectory("kunio-release-").FullName;
        try
        {
            string server = Path.Combine(dir, "server");
            Directory.CreateDirectory(Path.Combine(server, "linux"));
            File.WriteAllText(Path.Combine(server, "Kunio.Game.Server.exe"), "windows server");
            File.WriteAllText(Path.Combine(server, "linux", "Kunio.Game.Server"), "linux server");
            File.WriteAllText(Path.Combine(server, "server.default.conf"), "port 7777\n# update ..\n");
            File.WriteAllText(Path.Combine(server, "server.conf"), "port 7777\n# update ..\n");
            Write(dir, "server", PackageManifest.FromFolder(server, PackageManifest.ServerWindowsX64, "0.3.0", 8, 1, "windows-x64",
                "Kunio.Game.Server.exe", new[] { "Kunio.Game.Server.exe", "server.default.conf" }));
            Write(dir, "server", PackageManifest.FromFolder(server, PackageManifest.ServerLinuxX64, "0.3.0", 8, 1, "linux-x64",
                "linux/Kunio.Game.Server", new[] { "linux/Kunio.Game.Server", "server.default.conf" }));
            File.WriteAllText(Path.Combine(server, "server.conf"), "port 7777\nupdate ..\nname Моя комната\n");   // the operator's
            var log = new List<string>();
            using UpdateStore? store = UpdateRelease.Load(dir, log.Add, Path.Combine(dir, "cache"));
            Assert.Equal(new[] { "server-windows-x64", "server-linux-x64" }, store!.Packages.Select(p => p.Name));
            Assert.DoesNotContain(log, l => l.Contains("left out"));
            foreach ((string component, _) in UpdateRelease.Components.Where(c => c.Folder == "server"))
                Assert.DoesNotContain(PackageManifest.Load(Path.Combine(server, PackageManifest.FileName(component))).Files,
                    f => f.Path == "server.conf");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void UpdateOptionsParse()
    {
        Assert.True(HostOptions.TryParse(new[] { "--update", "rel", "--update-rate", "0.5" }, out HostOptions o, out string error), error);
        Assert.Equal("rel", o.UpdateDir);
        Assert.Equal(500_000, o.UpdateRate);
        Assert.True(HostOptions.TryParse(Array.Empty<string>(), out o, out _));
        Assert.Null(o.UpdateDir);
        Assert.Equal(4_000_000, o.UpdateRate);
        Assert.False(HostOptions.TryParse(new[] { "--update-rate", "0" }, out _, out error));
        Assert.Contains("--update-rate", error);
    }

    private static void Write(string dir, string folder, PackageManifest m) =>
        File.WriteAllBytes(Path.Combine(dir, folder, PackageManifest.FileName(m.Component)), m.ToBytes());
}
