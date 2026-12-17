using System;
using System.Collections.Generic;
using System.Globalization;

namespace Kunio.Game.Update
{
    /// <summary>
    /// E30.i (docs/UPDATES.md §7): the command line of <c>Kunio.Updater</c>, written by the game and read by the updater with the same
    /// code: <c>--pid &lt;game's process id&gt; --staging &lt;versions/v/.staging&gt; --target &lt;versions/v&gt; --exe &lt;the exe to
    /// start, relative to the target or absolute&gt; [--from &lt;the running version's game folder&gt;] [--join &lt;address:port&gt;]</c>.
    /// The room key is never on it: the started game asks for it again.
    /// </summary>
    public sealed class UpdaterCommand
    {
        public const string FileName = "Kunio.Updater.exe";
        public const string LogName = "updater.log";

        public UpdaterCommand(int pid, string staging, string target, string exe, string? from = null, string? join = null)
        {
            Pid = pid;
            Staging = staging;
            Target = target;
            Exe = exe;
            From = from;
            Join = join;
        }

        public int Pid { get; }
        public string Staging { get; }
        public string Target { get; }
        public string Exe { get; }
        public string? From { get; }
        public string? Join { get; }

        /// <summary>The exe's full path (<see cref="Exe"/> against <see cref="Target"/>).</summary>
        public string ExePath => System.IO.Path.GetFullPath(System.IO.Path.Combine(Target, Exe));

        public List<string> ToArgs()
        {
            var a = new List<string> { "--pid", Pid.ToString(CultureInfo.InvariantCulture), "--staging", Staging, "--target", Target, "--exe", Exe };
            if (From != null) { a.Add("--from"); a.Add(From); }
            if (Join != null) { a.Add("--join"); a.Add(Join); }
            return a;
        }

        public static bool TryParse(IReadOnlyList<string> args, out UpdaterCommand? command, out string? error)
        {
            command = null;
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < args.Count; i++)
            {
                string name = args[i];
                if (name is not ("--pid" or "--staging" or "--target" or "--exe" or "--from" or "--join")) { error = $"unknown argument {name}"; return false; }
                if (i + 1 >= args.Count || args[i + 1].Length == 0) { error = $"{name} needs a value"; return false; }
                if (values.ContainsKey(name)) { error = $"{name} twice"; return false; }
                values[name] = args[++i];
            }
            foreach (string need in new[] { "--pid", "--staging", "--target", "--exe" })
                if (!values.ContainsKey(need)) { error = $"{need} is missing"; return false; }
            if (!int.TryParse(values["--pid"], NumberStyles.None, CultureInfo.InvariantCulture, out int pid) || pid <= 0)
            { error = "--pid is not a process id"; return false; }
            values.TryGetValue("--from", out string? from);
            values.TryGetValue("--join", out string? join);
            command = new UpdaterCommand(pid, values["--staging"], values["--target"], values["--exe"], from, join);
            error = null;
            return true;
        }
    }
}
