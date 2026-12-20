using System.Diagnostics;
using System.Globalization;
using Kunio.Game.Content.Packs;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Transport;

namespace Kunio.Game.Server;

/// <summary>
/// E5.l: <c>probe</c>, a deploy check: connects to a server as a client, runs the handshake (NETPLAY.md §4) with the room key, waits
/// for the first LobbyState, prints the room and leaves. With <c>--pack</c> it also compares the server's gameplay hash with that pack's.
/// Exit codes: 0 welcomed (and the hash equal when checked), 1 refused, rejected, timed out or another hash, 2 bad arguments.
/// </summary>
public static class ProbeCommand
{
    public const string Usage =
@"Usage: Kunio.Game.Server probe [--host <address>] [--port <n>] --key-file <file> [--name <player>] [--pack <dir>]

Connects to a server like a client, authenticates with the room key and prints the room (deploy check).
  --host <address>   server address (default 127.0.0.1)
  --port <n>         UDP port (default 7777)
  --key-file <file>  file whose first line is the room key
  --name <player>    player name (default probe)
  --pack <dir>       also check that the server's gameplay hash equals this pack's";

    private const int TimeoutMs = 8000;

    public static int Execute(string[] args, TextWriter output, TextWriter error)
    {
        string host = "127.0.0.1", name = "probe";
        string? keyFile = null, pack = null;
        int port = HostOptions.DefaultPort;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (a is "--help" or "-h") { output.WriteLine(Usage); return 0; }
            if (i + 1 >= args.Length) { error.WriteLine($"probe: {a} needs a value"); return 2; }
            string v = args[++i];
            switch (a)
            {
                case "--host": host = v; break;
                case "--name": name = v; break;
                case "--key-file": keyFile = v; break;
                case "--pack": pack = v; break;
                case "--port" when int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out port) && port is >= 1 and <= 65535: break;
                default: error.WriteLine($"probe: bad option {a} {v}"); error.WriteLine(Usage); return 2;
            }
        }
        if (keyFile == null) { error.WriteLine("probe: --key-file is required"); return 2; }
        string key;
        try { key = File.ReadAllText(keyFile).Split('\n')[0].Trim(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error.WriteLine($"probe: {e.Message}"); return 1; }

        string? packHash = null;
        if (pack != null)
        {
            try { packHash = ContentPack.LoadSet(pack).GameplayHash; }
            catch (Exception e) when (e is PackValidationException or IOException) { error.WriteLine($"probe: pack {pack}: {e.Message}"); return 1; }
        }

        Stopwatch watch = Stopwatch.StartNew();
        using LiteNetTransport transport = LiteNetTransport.Connect(host, port, RoomKey.FromText(key));
        int server = -1;
        ClientHandshake? handshake = null;
        LobbyState? lobby = null;
        string? left = null;
        transport.Connected += peer =>
        {
            server = peer;
            handshake = new ClientHandshake(transport, peer, RoomKey.FromText(key), Hello.CurrentGameVersion, name, () => watch.ElapsedMilliseconds);
            handshake.Begin();
        };
        transport.Disconnected += (peer, why) => { handshake?.OnDisconnected(peer); left ??= why; };
        transport.Received += (peer, channel, data) =>
        {
            if (handshake == null || handshake.OnReceived(peer, data.Span)) return;
            Message m;
            try { m = MessageCodec.Read(data.Span); }
            catch (FormatException) { return; }
            if (m is LobbyState s) lobby ??= s;
            else if (m is Leave l) left ??= $"server sent Leave({l.Reason})";
        };

        while (watch.ElapsedMilliseconds < TimeoutMs && lobby == null && left == null && handshake?.State != HandshakeState.Failed)
        {
            transport.Poll();
            handshake?.Tick();
            Thread.Sleep(5);
        }

        if (handshake == null) { output.WriteLine($"no answer from {host}:{port}" + (left != null ? $" ({left})" : "") + ": down, blocked or not allowed"); return 1; }
        if (handshake.State == HandshakeState.Failed) { output.WriteLine($"handshake failed: {handshake.Failure}"); return 1; }
        if (lobby == null) { output.WriteLine($"welcomed as player {handshake.PlayerId}, but no lobby state" + (left != null ? $" ({left})" : "")); return 1; }

        string serverHash = Convert.ToHexString(lobby.GameplayHash).ToLowerInvariant();
        output.WriteLine($"welcomed by {host}:{port}: room {handshake.RoomId} '{lobby.RoomName}', player {handshake.PlayerId}, phase {lobby.Phase}, " +
                         $"host player {lobby.HostPlayerId}, game {Hello.CurrentGameVersion}, gameplay hash {serverHash[..16]}...");
        int code = 0;
        if (packHash != null)
        {
            bool same = string.Equals(packHash, serverHash, StringComparison.OrdinalIgnoreCase);
            output.WriteLine(same ? "the pack's gameplay hash is the server's" : $"another gameplay hash: the pack has {packHash[..16]}...");
            if (!same) code = 1;
        }

        transport.Send(server, Channels.Reliable, MessageCodec.ToBytes(new Leave(CloseReason.Quit)));
        long until = watch.ElapsedMilliseconds + 300;
        while (watch.ElapsedMilliseconds < until) { transport.Poll(); Thread.Sleep(5); }
        return code;
    }
}
