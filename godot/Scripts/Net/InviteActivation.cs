using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Kunio.Game.Net.Client;
using Microsoft.Win32;

namespace Kunio.Client.Net;

// Only validated room data crosses the pipe. Never ask a running game to open a path.
internal static class InviteActivation
{
    private static readonly Lazy<string> Name = new(() =>
    {
        if (!OperatingSystem.IsWindows()) return "";
        using var user = System.Security.Principal.WindowsIdentity.GetCurrent();
        return "Kunio.Invites." + user.User?.Value;
    });
    private static string PipeName => Name.Value;

    internal static string? ReadFile(string path)
    {
        try
        {
            if (!path.EndsWith(".kunio", StringComparison.OrdinalIgnoreCase) || !Path.IsPathFullyQualified(path)
                || path.StartsWith(@"\\", StringComparison.Ordinal)) return null;
            using var file = new FileStream(path, FileMode.Open, System.IO.FileAccess.Read, FileShare.Read);
            if (file.Length is < 1 or > 512) return null;
            byte[] data = new byte[file.Length];
            file.ReadExactly(data);
            string text = new UTF8Encoding(false, true).GetString(data);
            return RoomInvite.TryParse(text, out _) ? text : null;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException)
        { return null; }
    }

    internal static bool Forward(string text, string? testPipe = null)
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            using var pipe = new NamedPipeClientStream(".", testPipe ?? PipeName, PipeDirection.InOut,
                PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
            pipe.Connect(350);
            using var timeout = new CancellationTokenSource(1500);
            byte[] data = Encoding.ASCII.GetBytes(text + "\n");
            pipe.WriteAsync(data.AsMemory(), timeout.Token).AsTask().GetAwaiter().GetResult();
            return pipe.ReadAsync(data.AsMemory(0, 1), timeout.Token).AsTask().GetAwaiter().GetResult() == 1 && data[0] == 1;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or TimeoutException or OperationCanceledException)
        { return false; }
    }

    internal static async Task Listen(Func<string, bool> receive, CancellationToken stop, string? testPipe = null)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            using var pipe = new NamedPipeServerStream(testPipe ?? PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance);
            while (!stop.IsCancellationRequested)
            {
                await pipe.WaitForConnectionAsync(stop).ConfigureAwait(false);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
                timeout.CancelAfter(2000);
                try
                {
                    byte[] data = new byte[RoomInvite.Limit + 1];
                    int size = 0;
                    while (size < data.Length)
                    {
                        int n = await pipe.ReadAsync(data.AsMemory(size), timeout.Token).ConfigureAwait(false);
                        if (n == 0) break;
                        size += n;
                        if (data[size - 1] != 10) continue;
                        string value = Encoding.ASCII.GetString(data, 0, size - 1);
                        if (RoomInvite.TryParse(value, out _) && receive(value))
                            await pipe.WriteAsync(new byte[] { 1 }, timeout.Token).ConfigureAwait(false);
                        break;
                    }
                }
                catch (Exception e) when (e is IOException or OperationCanceledException) { }
                finally { pipe.Disconnect(); }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException) { }
    }

    // An explicit choice in the network menu. Do not take over a different program's association.
    internal static bool Register(string executable)
    {
        if (!OperatingSystem.IsWindows() || !Path.IsPathFullyQualified(executable)) return false;
        try
        {
            using var classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes");
            using var file = classes.CreateSubKey(".kunio");
            using var link = classes.CreateSubKey("kunio");
            if (file.GetValue("") is string f && f != "Kunio.Invite" ||
                link.GetValue("") is string l && l != "URL:Kunio Lobby") return false;
            string exe = executable.Replace('/', '\\');
            string command = "\"" + exe + "\" -- --invite \"%1\"";
            foreach (string key in new[] { "Kunio.Invite", "kunio" })
            {
                using var entry = classes.CreateSubKey(key);
                entry.SetValue("", key == "kunio" ? "URL:Kunio Lobby" : "Kunio Lobby");
                using var icon = entry.CreateSubKey("DefaultIcon");
                icon.SetValue("", "\"" + exe + "\",0");
                using var open = entry.CreateSubKey(@"shell\open\command");
                open.SetValue("", command);
            }
            file.SetValue("", "Kunio.Invite");
            link.SetValue("URL Protocol", "");
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return false; }
    }
}
