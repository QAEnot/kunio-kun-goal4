using System.Linq;
using Godot;
using Kunio.Game.Net.Client;

namespace Kunio.Client.Net;

/// <summary>
/// E5.m smoke (<c>--smoke-netplay</c>, with <c>--smoke-pack</c>): this process hosts (<see cref="NetSession.StartHost"/> on a free UDP
/// port) and joins it with two clients over loopback (LiteNetLib, the real path): the own client through the Lobby and NetMatch scenes
/// (the picture runs), the second one ticked alongside; <see cref="LobbyPilot"/>s take numbers 1 and 2 and start the match. After
/// <see cref="NetSession.SmokeSeconds"/> of match (default 10) it compares the confirmed-state hashes of both clients with the host's at
/// every 20th step and prints <c>KUNIO SMOKE NETPLAY hashes-equal</c> (exit 0) or the first difference (exit 1).
/// </summary>
public static class NetSmoke
{
    private const string Key = "smoke-key";

    public static void Start(SceneTree tree, double seconds)
    {
        NetSession.SmokeSeconds = seconds;
        var host = NetSession.StartHost(0, Key, "smoke");
        NetSession.Join("127.0.0.1", host.Port, Key, "one");
        NetSession.JoinExtra("127.0.0.1", host.Port, Key, "two");
        tree.CallDeferred(SceneTree.MethodName.ChangeSceneToFile, LobbyScreen.ScenePath);
    }

    public static void AddPilots()
    {
        NetSession.Pilots.Add(new LobbyPilot(NetSession.Client!, 1, 3));
        NetSession.Pilots.Add(new LobbyPilot(NetSession.Extra[0], 2, 5));
    }

    public static void Finish(Node node, long shownFrames, string audio = "")
    {
        NetClient own = NetSession.Client!;
        var a = NetSession.ClientHashes[0];
        var b = NetSession.ClientHashes[1];
        System.Collections.Generic.Dictionary<int, ulong> host;
        lock (NetSession.HostHashes) host = new(NetSession.HostHashes);
        int[] steps = host.Keys.Where(k => a.ContainsKey(k) && b.ContainsKey(k)).OrderBy(k => k).ToArray();
        int bad = steps.FirstOrDefault(k => a[k] != host[k] || b[k] != host[k], -1);
        var session = own.Match?.Session;
        string stats = $"checked={steps.Length} last={(steps.Length > 0 ? steps[^1] : -1)} present={session?.Present ?? -1} " +
                       $"rollbacks={session?.Rollbacks ?? -1} held={own.Match?.HeldSteps ?? -1} rtt={own.Timing.Rtt} delay={session?.Delay ?? -1} frames={shownFrames} {audio}";
        bool ok = steps.Length >= 3 && bad < 0;
        if (ok) GD.Print($"KUNIO SMOKE NETPLAY hashes-equal {stats}");
        else GD.PrintErr(bad >= 0
            ? $"KUNIO SMOKE NETPLAY FAILED: step {bad}: one {a[bad]:X16}, two {b[bad]:X16}, host {host[bad]:X16}; {stats}"
            : $"KUNIO SMOKE NETPLAY FAILED: only {steps.Length} hashes to compare; {stats}");
        NetSession.SmokeSeconds = 0;
        NetSession.Leave();
        node.GetTree().Quit(ok ? 0 : 1);
    }
}
