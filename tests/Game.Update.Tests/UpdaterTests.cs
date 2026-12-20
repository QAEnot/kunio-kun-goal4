using System.Security.Cryptography;
using System.Diagnostics;
using System.Text;
using Kunio.Game.Update;
using Kunio.Updater;

namespace Kunio.Game.Update.Tests;

/// <summary>E30.i (docs/UPDATES.md §7): the updater's install (staging → versions/&lt;v&gt;/, packs and mods copied, nothing old deleted),
/// the installed versions and the newest-version start with its loop guard, the command line, and a smoke of the real
/// Kunio.Updater executable starting a fake client.</summary>
public sealed class UpdaterTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kunio-updater-" + Guid.NewGuid().ToString("N"));

    public UpdaterTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); }
        catch (IOException) { }
    }

    private static void Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    // A component's files and manifest in <root>/<folder>/; marked complete (as E30.h's downloader does) when root is a staging folder.
    private PackageManifest Package(string root, string component, string version, IReadOnlyDictionary<string, string> files,
        string entry = "Kunio.exe", bool mark = false)
    {
        string dir = Path.Combine(root, InstallLayout.FolderOf(component));
        foreach ((string path, string text) in files) Write(Path.Combine(dir, path.Replace('/', Path.DirectorySeparatorChar)), text);
        PackageManifest m = PackageManifest.FromFolder(dir, component, version, 8, 1, "windows-x64", entry, files.Keys);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string keys = Directory.CreateDirectory(Path.Combine(_dir, "kunio", PublisherTrust.DirectoryName)).FullName;
        File.WriteAllText(Path.Combine(keys, PublisherTrust.Fingerprint(key) + ".pem"), key.ExportSubjectPublicKeyInfoPem());
        m = PublisherTrust.Sign(m, key);
        File.WriteAllBytes(Path.Combine(dir, PackageManifest.FileName(component)), m.ToBytes());
        if (mark) File.WriteAllText(Path.Combine(root, InstallLayout.CompletePrefix + component), m.Sha256Hex);
        return m;
    }

    private static Dictionary<string, string> Client(string version) => new()
    {
        ["Kunio.exe"] = "exe " + version,
        ["Kunio.pck"] = "pck " + version,
        ["Kunio.Updater.exe"] = "updater " + version,
        ["data_Kunio.Client_windows_x86_64/Kunio.Game.Core.dll"] = "core " + version,
    };

    private static Dictionary<string, string> Editor(string version) => new()
    {
        ["KunioTeamEditor.exe"] = "exe " + version,
        ["KunioTeamEditor.pck"] = "editor pck " + version,
    };

    // <root>/game/ of version 0.1.1 with a pack and a mod.
    private string Root(string version = "0.1.1")
    {
        string root = Path.Combine(_dir, "kunio");
        Package(root, PackageManifest.Client, version, Client(version));
        Write(Path.Combine(root, "game", "packs", "classic", "manifest.json"), "pack");
        Write(Path.Combine(root, "game", "packs", "classic", "teams", "teams.json"), "teams");
        Write(Path.Combine(root, "game", "mods", "my-mod", "mod.json"), "mod");
        return root;
    }

    [Fact]
    public void Updater_InstallMovesOnlyCompletePackagesAndKeepsTheOldVersion()
    {
        string root = Root();
        var layout = new InstallLayout(root);
        string staging = layout.StagingDir("0.2.0"), target = layout.VersionDir("0.2.0");
        PackageManifest client = Package(staging, PackageManifest.Client, "0.2.0", Client("0.2.0"), mark: true);
        Package(staging, PackageManifest.Editor, "0.2.0", Editor("0.2.0"), "KunioTeamEditor.exe");       // not marked: a broken download
        Write(Path.Combine(layout.PartsDir("0.2.0"), "abc-10"), "part");
        var log = new List<string>();

        InstallResult r = UpdateInstaller.Install(staging, target, Path.Combine(root, "game"), log.Add);

        Assert.Equal(new[] { PackageManifest.Client }, r.Moved);
        Assert.Single(r.Skipped);
        Assert.Contains("editor: not marked complete", r.Skipped[0]);
        Assert.True(client.Verify(Path.Combine(target, "game")).Complete);
        Assert.True(File.Exists(Path.Combine(target, "game", "manifest.json")));
        Assert.False(File.Exists(Path.Combine(staging, "game", "Kunio.exe")));
        Assert.False(File.Exists(Path.Combine(staging, InstallLayout.CompletePrefix + PackageManifest.Client)));
        Assert.True(File.Exists(Path.Combine(staging, "game", "KunioTeamEditor.exe")));                  // left for a resume
        Assert.True(File.Exists(Path.Combine(layout.PartsDir("0.2.0"), "abc-10")));
        Assert.False(File.Exists(Path.Combine(target, "game", "KunioTeamEditor.exe")));
        Assert.Equal("exe 0.1.1", File.ReadAllText(Path.Combine(root, "game", "Kunio.exe")));            // nothing old touched
        Assert.Contains(log, l => l.StartsWith("installed client 0.2.0", StringComparison.Ordinal));

        // The installed client is listed; the staged editor is not installed.
        Assert.Contains(layout.Installed(), p => p.Manifest.Component == PackageManifest.Client && p.Manifest.Version == "0.2.0" && !p.Staged);
        Assert.DoesNotContain(layout.Installed(), p => p.Manifest.Component == PackageManifest.Editor);
    }

    [Fact]
    public void Updater_InstallCopiesPacksAndModsKeepingFilesThere()
    {
        string root = Root();
        var layout = new InstallLayout(root);
        string staging = layout.StagingDir("0.2.0"), target = layout.VersionDir("0.2.0");
        Package(staging, PackageManifest.Client, "0.2.0", Client("0.2.0"), mark: true);
        Write(Path.Combine(target, "game", "mods", "my-mod", "mod.json"), "newer mod");

        InstallResult r = UpdateInstaller.Install(staging, target, Path.Combine(root, "game"));

        Assert.Equal(2, r.CopiedFiles);
        Assert.Equal("pack", File.ReadAllText(Path.Combine(target, "game", "packs", "classic", "manifest.json")));
        Assert.Equal("teams", File.ReadAllText(Path.Combine(target, "game", "packs", "classic", "teams", "teams.json")));
        Assert.Equal("newer mod", File.ReadAllText(Path.Combine(target, "game", "mods", "my-mod", "mod.json")));
        Assert.Equal("mod", File.ReadAllText(Path.Combine(root, "game", "mods", "my-mod", "mod.json")));
        Assert.False(Directory.Exists(staging));                                                       // nothing left: gone with its parts
    }

    [Fact]
    public void Updater_InstallLeavesAPackageWhoseFilesChangedAfterTheCheck()
    {
        string root = Root();
        var layout = new InstallLayout(root);
        string staging = layout.StagingDir("0.2.0"), target = layout.VersionDir("0.2.0");
        Package(staging, PackageManifest.Client, "0.2.0", Client("0.2.0"), mark: true);
        File.WriteAllText(Path.Combine(staging, "game", "Kunio.pck"), "tampered");
        Package(staging, PackageManifest.Editor, "0.2.0", Editor("0.2.0"), "KunioTeamEditor.exe", mark: true);
        File.WriteAllText(Path.Combine(staging, InstallLayout.CompletePrefix + PackageManifest.Editor), "00");   // another manifest's mark

        InstallResult r = UpdateInstaller.Install(staging, target, Path.Combine(root, "game"));

        Assert.Empty(r.Moved);
        Assert.Equal(2, r.Skipped.Count);
        Assert.Contains("files differ (0 missing, 1 wrong)", r.Skipped[0]);
        Assert.False(Directory.Exists(Path.Combine(target, "game")));
        Assert.Equal(0, r.CopiedFiles);                                                                // no new game folder to copy into
    }

    [Fact]
    public void Updater_ListsVersionsNewestFirstAndComparesByNumbers()
    {
        Assert.True(VersionStart.Compare("0.1.10", "0.1.9") > 0);
        Assert.True(VersionStart.Compare("0.2", "0.1.99") > 0);
        Assert.True(VersionStart.Compare("0.1", "0.1.0") < 0);
        Assert.Equal(0, VersionStart.Compare("1.2.3", "1.2.3"));
        Assert.True(VersionStart.Compare("0.1.1-b", "0.1.1-a") > 0);

        string root = Root();
        var layout = new InstallLayout(root);
        Package(layout.VersionDir("0.1.9"), PackageManifest.Client, "0.1.9", Client("0.1.9"));
        Package(layout.VersionDir("0.1.10"), PackageManifest.Client, "0.1.10", Client("0.1.10"));
        Package(layout.VersionDir("0.1.10"), PackageManifest.Editor, "0.1.10", Editor("0.1.10"), "KunioTeamEditor.exe");
        Package(layout.StagingDir("0.3.0"), PackageManifest.Client, "0.3.0", Client("0.3.0"), mark: true);   // staged: not installed

        IReadOnlyList<InstalledVersion> clients = VersionStart.Clients(layout);

        Assert.Equal(new[] { "game", "versions/0.1.10", "versions/0.1.9" }, clients.Select(v => v.Id));
        Assert.Equal(new[] { "0.1.1", "0.1.10", "0.1.9" }, clients.Select(v => v.Version));
        Assert.Equal("versions/0.1.10", VersionStart.Newest(clients)!.Id);
        Assert.Equal(Path.Combine(layout.VersionDir("0.1.10"), "game", "Kunio.exe"), clients[1].EntryPath);
    }

    [Fact]
    public void Updater_RootGameStartsTheNewestOrTheChosenVersionWithALoopGuard()
    {
        string root = Root();
        var layout = new InstallLayout(root);
        string game = Path.Combine(root, "game");
        string[] none = Array.Empty<string>();
        Assert.Null(VersionStart.Redirect(layout, game, none, redirected: false));                     // only itself installed

        Package(layout.VersionDir("0.1.0"), PackageManifest.Client, "0.1.0", Client("0.1.0"));
        Assert.Null(VersionStart.Redirect(layout, game, none, false));                                 // older only: itself is the newest

        Package(layout.VersionDir("0.2.0"), PackageManifest.Client, "0.2.0", Client("0.2.0"));
        Assert.Equal("versions/0.2.0", VersionStart.Redirect(layout, game, none, false)?.Id);
        Assert.Null(VersionStart.Redirect(layout, game, new[] { "--", "--no-redirect" }, false));      // the escape
        Assert.Null(VersionStart.Redirect(layout, game, none, redirected: true));                      // started by a redirect
        Assert.Null(VersionStart.Redirect(layout, Path.Combine(layout.VersionDir("0.2.0"), "game"), none, false));   // only the root redirects
        Assert.Null(VersionStart.Redirect(layout, Path.Combine(layout.VersionDir("0.1.0"), "game"), none, false));

        VersionStart.WriteChoice(layout, "versions/0.1.0");                                            // the player's choice in Settings
        Assert.Equal("versions/0.1.0", VersionStart.ReadChoice(layout));
        Assert.Equal("versions/0.1.0", VersionStart.Redirect(layout, game, none, false)?.Id);
        VersionStart.WriteChoice(layout, "game");
        Assert.Null(VersionStart.Redirect(layout, game, none, false));
        VersionStart.WriteChoice(layout, "versions/9.9.9");                                            // gone: the newest again
        Assert.Equal("versions/0.2.0", VersionStart.Redirect(layout, game, none, false)?.Id);
        VersionStart.WriteChoice(layout, null);
        Assert.Null(VersionStart.ReadChoice(layout));

        File.Delete(Path.Combine(layout.VersionDir("0.2.0"), "game", "Kunio.exe"));                    // no exe: never a dead start
        Assert.Null(VersionStart.Redirect(layout, game, none, false));

        // The started client never redirects again: it gets --no-redirect (and the updater's environment variable).
        List<string> args = VersionStart.StartArgs(new[] { "--", "--pack", "p", "--no-redirect", "--join", "old:1" }, "10.0.0.5:7777");
        Assert.Equal(new[] { "--", "--no-redirect", "--pack", "p", "--join", "10.0.0.5:7777" }, args);
        Assert.Null(VersionStart.Redirect(layout, game, args, false));
        Assert.Equal("10.0.0.5:7777", VersionStart.JoinOf(args));
        Assert.True(VersionStart.TrySplitAddress("10.0.0.5:7777", out string host, out int port) && host == "10.0.0.5" && port == 7777);
        Assert.True(VersionStart.TrySplitAddress("[::1]:7777", out host, out port) && host == "::1" && port == 7777);
        Assert.False(VersionStart.TrySplitAddress("10.0.0.5", out _, out _));
        Assert.False(VersionStart.TrySplitAddress("h:70000", out _, out _));
    }

    [Fact]
    public void Updater_CommandLineRoundTripsAndRejectsBadArguments()
    {
        var c = new UpdaterCommand(1234, @"C:\k\versions\0.2.0\.staging", @"C:\k\versions\0.2.0", "game/Kunio.exe", @"C:\k\game", "h:7777");
        Assert.True(UpdaterCommand.TryParse(c.ToArgs(), out UpdaterCommand? back, out string? error), error);
        Assert.Equal((1234, c.Staging, c.Target, c.Exe, c.From, c.Join), (back!.Pid, back.Staging, back.Target, back.Exe, back.From, back.Join));
        Assert.DoesNotContain(c.ToArgs(), a => a.Contains("key", StringComparison.OrdinalIgnoreCase));  // the room key is never passed

        Assert.False(UpdaterCommand.TryParse(new[] { "--pid", "1", "--staging", "s", "--target", "t" }, out _, out error));
        Assert.Equal("--exe is missing", error);
        Assert.False(UpdaterCommand.TryParse(new[] { "--pid", "x", "--staging", "s", "--target", "t", "--exe", "e" }, out _, out error));
        Assert.False(UpdaterCommand.TryParse(new[] { "--pid", "1", "--staging", "s", "--target", "t", "--exe", "e", "--key", "k" }, out _, out error));
        Assert.Equal("unknown argument --key", error);
        Assert.False(UpdaterCommand.TryParse(new[] { "--pid", "1", "--pid", "2", "--staging", "s", "--target", "t", "--exe", "e" }, out _, out _));
    }

    private sealed class FakeHost : IUpdaterHost
    {
        public bool Exits = true;
        public readonly List<int> Waited = new();
        public readonly List<(string Exe, IReadOnlyList<string> Args)> Started = new();
        public readonly List<string> Lines = new();

        public bool WaitForExit(int pid, TimeSpan timeout) { Waited.Add(pid); return Exits; }
        public void Start(string exe, IReadOnlyList<string> args) => Started.Add((exe, args.ToList()));
        public void Log(string line) => Lines.Add(line);
    }

    [Fact]
    public void Updater_RevocationBlocksStagingAndLaunchButKeepsRoot()
    {
        var layout = new InstallLayout(Root());
        string staging = layout.StagingDir("0.3.0");
        Package(staging, PackageManifest.Client, "0.3.0", Client("0.3.0"), mark: true);
        Package(layout.VersionDir("0.2.0"), PackageManifest.Client, "0.2.0", Client("0.2.0"));
        string exe = Path.Combine(layout.VersionDir("0.2.0"), "game", "Kunio.exe");
        Assert.True(layout.CanLaunch(exe));
        Assert.False(layout.CanLaunch(Path.ChangeExtension(exe, "pck")));
        foreach (string key in Directory.GetFiles(Path.Combine(layout.Root, PublisherTrust.DirectoryName))) File.Delete(key);
        Assert.False(layout.CanLaunch(exe));
        Assert.True(layout.CanLaunch(Path.Combine(layout.Root, "game", "Kunio.exe")));
        Assert.Single(VersionStart.Clients(layout));
        Assert.Empty(UpdateInstaller.Install(staging, layout.VersionDir("0.3.0"), null).Moved);
    }

    [Fact]
    public void Updater_RunWaitsInstallsAndStartsTheNewClientWithJoin()
    {
        string root = Root();
        var layout = new InstallLayout(root);
        string staging = layout.StagingDir("0.2.0"), target = layout.VersionDir("0.2.0");
        Package(staging, PackageManifest.Client, "0.2.0", Client("0.2.0"), mark: true);
        var cmd = new UpdaterCommand(4321, staging, target, "game/Kunio.exe", Path.Combine(root, "game"), "192.168.1.2:7777");

        var stuck = new FakeHost { Exits = false };
        Assert.Equal(UpdaterProgram.GameRunning, UpdaterProgram.Run(cmd.ToArgs(), stuck));
        Assert.Empty(stuck.Started);
        Assert.True(File.Exists(Path.Combine(staging, "game", "Kunio.exe")));                          // nothing moved while the game runs

        var host = new FakeHost();
        Assert.Equal(UpdaterProgram.Ok, UpdaterProgram.Run(cmd.ToArgs(), host));
        Assert.Equal(new[] { 4321 }, host.Waited);
        var (exe, args) = Assert.Single(host.Started);
        Assert.Equal(Path.Combine(target, "game", "Kunio.exe"), exe);
        Assert.Equal(new[] { "--", "--no-redirect", "--join", "192.168.1.2:7777" }, args);
        Assert.True(File.Exists(Path.Combine(target, "game", "packs", "classic", "manifest.json")));

        Assert.Equal(UpdaterProgram.BadArgs, UpdaterProgram.Run(new[] { "--pid" }, new FakeHost()));
        var missing = new FakeHost();
        Assert.Equal(UpdaterProgram.StartFailed, UpdaterProgram.Run(
            new UpdaterCommand(1, staging, target, "game/Nothing.exe").ToArgs(), missing));
        Assert.Equal(UpdaterProgram.StartFailed, UpdaterProgram.Run(
            new UpdaterCommand(1, staging, target, "game/Kunio.Updater.exe").ToArgs(), missing));
        File.AppendAllText(exe, "changed");
        Assert.Equal(UpdaterProgram.StartFailed, UpdaterProgram.Run(cmd.ToArgs(), missing));
        Assert.Empty(missing.Started);
    }

    // The real executable (the test's build output, framework-dependent; KUNIO_UPDATER_EXE names another one, e.g. the published
    // single file): a game process that exits after about two seconds, a staged
    // client whose "exe" is a batch file writing its arguments and environment, then the updater: it must wait for the game, install,
    // and start the batch file with -- --no-redirect --join <address> and KUNIO_REDIRECTED=1.
    [Fact]
    public void Updater_SmokeTheExecutableStartsTheStagedClientWithJoin()
    {
        if (!OperatingSystem.IsWindows()) return;                                                      // the fake client is a .cmd
        string updater = Environment.GetEnvironmentVariable("KUNIO_UPDATER_EXE") is { Length: > 0 } other ? other
            : Path.Combine(AppContext.BaseDirectory, UpdaterCommand.FileName);
        Assert.True(File.Exists(updater), updater);
        string root = Root();
        var layout = new InstallLayout(root);
        string staging = layout.StagingDir("0.2.0"), target = layout.VersionDir("0.2.0");
        var files = Client("0.2.0");
        files["Kunio.cmd"] = "@echo %KUNIO_REDIRECTED% %*> \"%~dp0started.txt\"\r\n";
        Package(staging, PackageManifest.Client, "0.2.0", files, "Kunio.cmd", mark: true);

        using Process game = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul") { CreateNoWindow = true, UseShellExecute = false })!;
        var cmd = new UpdaterCommand(game.Id, staging, target, "game/Kunio.cmd", Path.Combine(root, "game"), "127.0.0.1:7777");
        var info = new ProcessStartInfo(updater) { UseShellExecute = false, RedirectStandardOutput = true };
        foreach (string a in cmd.ToArgs()) info.ArgumentList.Add(a);
        string dotnetRoot = Path.GetFullPath(Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));
        info.Environment["DOTNET_ROOT"] = dotnetRoot;                                                  // the workspace SDK's runtime
        var watch = Stopwatch.StartNew();
        using Process run = Process.Start(info)!;
        string output = run.StandardOutput.ReadToEnd();
        Assert.True(run.WaitForExit(30_000), output);
        Assert.True(game.HasExited, "the updater did not wait for the game");
        Assert.Equal(0, run.ExitCode);

        string started = Path.Combine(target, "game", "started.txt");
        for (int i = 0; i < 100 && !File.Exists(started); i++) Thread.Sleep(50);
        Assert.True(File.Exists(started), output);
        string line = "";
        for (int i = 0; i < 40; i++)                                                                   // the batch file may still be writing
        {
            try { line = File.ReadAllText(started, Encoding.ASCII).Trim(); if (line.Length > 0) break; }
            catch (IOException) { }
            Thread.Sleep(50);
        }
        Assert.Equal("1 -- --no-redirect --join 127.0.0.1:7777", line);
        Assert.True(File.Exists(Path.Combine(target, "game", "packs", "classic", "manifest.json")));
        Assert.False(Directory.Exists(staging));
        string log = File.ReadAllText(Path.Combine(target, UpdaterCommand.LogName));
        Assert.Contains("installed client 0.2.0", log);
        Assert.Contains("started ", log);
        Assert.True(watch.Elapsed >= TimeSpan.FromSeconds(1), $"returned after {watch.Elapsed}");
    }
}
