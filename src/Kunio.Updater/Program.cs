using System.Diagnostics;
using Kunio.Game.Update;

namespace Kunio.Updater;

/// <summary>What the updater does to the world (a test replaces it).</summary>
public interface IUpdaterHost
{
    /// <summary>Waits until process <paramref name="pid"/> is gone; false when it still runs after <paramref name="timeout"/>.</summary>
    bool WaitForExit(int pid, TimeSpan timeout);

    /// <summary>Starts <paramref name="exe"/> with <paramref name="args"/> in its folder, as a client that never redirects.</summary>
    void Start(string exe, IReadOnlyList<string> args);

    void Log(string line);
}

/// <summary>
/// E30.i (docs/UPDATES.md §7): <c>Kunio.Updater --pid &lt;n&gt; --staging &lt;dir&gt; --target &lt;dir&gt; --exe &lt;path&gt; [--from
/// &lt;dir&gt;] [--join &lt;address&gt;]</c> (<see cref="UpdaterCommand"/>): waits for the game to exit, installs the staged packages
/// (<see cref="UpdateInstaller"/>), starts the exe with <c>-- --no-redirect [--join &lt;address&gt;]</c>. Exit codes: 0 started, 1 bad
/// arguments, 2 the install failed, 3 the game did not exit, 4 no exe to start or it did not start. Logs to
/// <c>&lt;target&gt;/updater.log</c>.
/// </summary>
public static class UpdaterProgram
{
    public const int Ok = 0, BadArgs = 1, InstallFailed = 2, GameRunning = 3, StartFailed = 4;

    /// <summary>How long the game may take to exit after it started the updater.</summary>
    public static TimeSpan ExitTimeout { get; set; } = TimeSpan.FromSeconds(60);

    public static int Main(string[] args)
    {
        string? log = null;
        if (UpdaterCommand.TryParse(args, out UpdaterCommand? c, out _)) log = Path.Combine(c!.Target, UpdaterCommand.LogName);
        return Run(args, new SystemHost(log));
    }

    public static int Run(IReadOnlyList<string> args, IUpdaterHost host)
    {
        if (!UpdaterCommand.TryParse(args, out UpdaterCommand? command, out string? error))
        {
            host.Log("bad arguments: " + error);
            return BadArgs;
        }
        UpdaterCommand c = command!;
        host.Log($"updater {string.Join(' ', c.ToArgs())}");
        if (!host.WaitForExit(c.Pid, ExitTimeout))
        {
            host.Log($"the game (process {c.Pid}) did not exit in {ExitTimeout.TotalSeconds:0} s: nothing done");
            return GameRunning;
        }
        try
        {
            InstallResult r = UpdateInstaller.Install(c.Staging, c.Target, c.From, host.Log);
            host.Log($"moved {r.Moved.Count} packages, left {r.Skipped.Count}, copied {r.CopiedFiles} files");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            host.Log("install failed: " + e.Message);
            return InstallFailed;
        }
        string exe = c.ExePath;
        var target = new DirectoryInfo(c.Target);
        if (target.Parent?.Parent is not { } root ||
            !UpdateInstaller.SamePath(Path.GetDirectoryName(exe)!, Path.Combine(target.FullName, InstallLayout.GameFolder)) ||
            !new InstallLayout(root.FullName).CanLaunch(exe))
        {
            host.Log($"nothing to start: {exe} is missing or untrusted");
            return StartFailed;
        }
        List<string> start = VersionStart.StartArgs(Array.Empty<string>(), c.Join);
        try { host.Start(exe, start); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            host.Log($"cannot start {exe}: {e.Message}");
            return StartFailed;
        }
        host.Log($"started {exe} {string.Join(' ', start)}");
        return Ok;
    }

    private sealed class SystemHost : IUpdaterHost
    {
        private readonly string? _log;

        public SystemHost(string? log) => _log = log;

        public bool WaitForExit(int pid, TimeSpan timeout)
        {
            Process game;
            try { game = Process.GetProcessById(pid); }
            catch (ArgumentException) { return true; }                         // gone already
            using (game) return game.WaitForExit(timeout);
        }

        public void Start(string exe, IReadOnlyList<string> args)
        {
            var info = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! };
            foreach (string a in args) info.ArgumentList.Add(a);
            info.Environment[VersionStart.RedirectedVariable] = "1";
            using Process? p = Process.Start(info);
            if (p == null) throw new InvalidOperationException("no process");
        }

        public void Log(string line)
        {
            string text = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}";
            Console.WriteLine(text);
            if (_log == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_log)!);
                File.AppendAllText(_log, text + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
