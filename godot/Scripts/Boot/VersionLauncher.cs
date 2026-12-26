using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kunio.Client.Net;
using Kunio.Client.Ui;
using Kunio.Game.Update;

namespace Kunio.Client.Boot;

/// <summary>
/// E30.i (docs/UPDATES.md §7): starting another installed version of the game. The client started from <c>&lt;root&gt;/game/</c> starts
/// the newest installed one (or the one chosen in Settings → «Версии») at boot (<see cref="TryRedirect"/>; <c>--no-redirect</c> and
/// <see cref="VersionStart.RedirectedVariable"/> keep it from looping); the update dialog's «Запустить версию X» starts an installed
/// version directly and «Перезапустить в версии X» hands a staged one to <c>Kunio.Updater</c> (<see cref="RunUpdater"/>), both with
/// <c>--join &lt;address&gt;</c> (the room key is asked again); the game then quits. <c>--join</c> at boot opens the join screen with
/// the address filled in (<see cref="TakeJoin"/>).
/// </summary>
public static class VersionLauncher
{
    private static bool s_joinTaken;

    /// <summary>The game's arguments: Godot's main ones and those after <c>--</c> (both: an argument Godot does not know stays in the
    /// main list).</summary>
    public static string[] Args => OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()).ToArray();

    /// <summary>The folder of the running exe.</summary>
    public static string OwnDir => Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".";

    /// <summary>The release install the game runs from (null: the Godot editor or a development build).</summary>
    public static InstallLayout? Layout => OS.HasFeature("editor") ? null : NetSession.OwnLayout;

    /// <summary>The updater next to the running exe (null: none, a development build).</summary>
    public static string? UpdaterPath
    {
        get
        {
            string path = Path.Combine(OwnDir, UpdaterCommand.FileName);
            return Layout != null && File.Exists(path) ? path : null;
        }
    }

    /// <summary>Started by a redirect, the updater or a version start (never redirects).</summary>
    public static bool Redirected => System.Environment.GetEnvironmentVariable(VersionStart.RedirectedVariable) == "1";

    /// <summary>The <c>--join</c> address of the command line, once (the boot opens the join screen with it); null: none or taken.</summary>
    public static string? TakeJoin()
    {
        if (s_joinTaken) return null;
        s_joinTaken = true;
        return VersionStart.JoinOf(Args);
    }

    /// <summary>At boot: starts the version this one should hand over to and quits (true); false: this one runs.</summary>
    public static async Task<bool> TryRedirect(RomPicker boot)
    {
        if (Layout is not { } layout || Kunio.Client.TeamEditor.TeamEditorView.Requested()) return false;   // the editor runs itself
        InstalledVersion? target;
        try { target = VersionStart.Redirect(layout, OwnDir, Args, Redirected); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PrintErr("versions: " + e.Message); return false; }
        if (target == null) return false;
        GD.Print($"KUNIO VERSIONS start {target.Version} ({target.EntryPath}) instead of {OwnDir}");
        if (!await Task.Run(() => layout.CanLaunch(target.EntryPath)) || !Active(boot)) return false;
        var forwarded = VersionStart.StartArgs(OS.GetCmdlineUserArgs(), VersionStart.JoinOf(Args));
        // A file dropped on the executable arrives before Godot's user-argument separator.
        if (!forwarded.Contains("--invite") && Args.FirstOrDefault(a => a.EndsWith(".kunio", StringComparison.OrdinalIgnoreCase)) is { } path
            && !forwarded.Contains(path)) forwarded.Add(path);
        if (!Start(target.EntryPath, forwarded)) return false;
        boot.GetTree().Quit();
        return true;
    }

    /// <summary>Starts an installed client (never redirecting) joining <paramref name="join"/> when given, then leaves the room and
    /// quits; false (nothing done) when it cannot be started.</summary>
    public static async Task<bool> Launch(UiScreenView view, string exe, string? join)
    {
        if (Layout is not { } layout || !await Verify(view, () => layout.CanLaunch(exe))) return false;
        if (!Start(exe, VersionStart.StartArgs(Array.Empty<string>(), join))) return false;
        Quit();
        return true;
    }

    /// <summary>Hands the staged client <paramref name="staged"/> to the updater (it waits for this process, installs it into
    /// <c>versions/&lt;v&gt;/</c>, copies packs and mods, starts it joining <paramref name="join"/>), then quits.</summary>
    public static async Task<bool> RunUpdater(UiScreenView view, InstalledPackage staged, string? join)
    {
        if (UpdaterPath is not { } updater || Layout is not { } layout) return false;
        if (!await Verify(view, () => PublisherTrust.Allows(layout.Root, staged.Manifest) && layout.CanLaunch(updater, updater: true))) return false;
        string version = staged.Manifest.Version;
        string exe = InstallLayout.FolderOf(staged.Manifest.Component) + "/" + staged.Manifest.Entry;
        var command = new UpdaterCommand(System.Environment.ProcessId, layout.StagingDir(version), layout.VersionDir(version), exe, OwnDir,
            string.IsNullOrEmpty(join) ? null : join);
        if (!Start(updater, command.ToArgs())) return false;
        Quit();
        return true;
    }

    private static bool Active(Node node) => GodotObject.IsInstanceValid(node) && node.IsInsideTree() && !node.IsQueuedForDeletion();

    // Hash files off the UI thread. A disconnect or reset can remove the requesting screen in the meantime.
    private static async Task<bool> Verify(UiScreenView view, Func<bool> check)
    {
        if (view.Busy) return false;
        view.SetBusy(view.Screen.Text["net.check_files"]);
        try { return await Task.Run(check) && Active(view); }
        finally { if (Active(view)) view.SetBusy(null); }
    }

    private static bool Start(string exe, IReadOnlyList<string> args)
    {
        try
        {
            var info = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) ?? "." };
            foreach (string a in args) info.ArgumentList.Add(a);
            info.Environment[VersionStart.RedirectedVariable] = "1";
            using Process? p = Process.Start(info);
            GD.Print($"KUNIO VERSIONS started {exe}");
            return p != null;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            GD.PrintErr($"versions: cannot start {exe}: {e.Message}");
            NetSession.AddLog($"update: cannot start {exe}: {e.Message}");
            return false;
        }
    }

    private static void Quit()
    {
        NetSession.Leave();
        (Engine.GetMainLoop() as SceneTree)?.Quit();
    }
}
