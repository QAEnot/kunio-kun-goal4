using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Net;

/// <summary>
/// E5.m smoke (<c>--smoke-netplay</c>, with <c>--smoke-pack</c>): this process hosts (<see cref="NetSession.StartHost"/> on a free UDP
/// port) and joins it with two clients over loopback (LiteNetLib, the real path): the own client through the Lobby and NetMatch scenes
/// (the picture runs), the second one ticked alongside; <see cref="LobbyPilot"/>s take numbers 1 and 2 and start the match. After
/// <see cref="NetSession.SmokeSeconds"/> of match (default 10) it compares the confirmed-state hashes of both clients with the host's at
/// every 20th step and prints <c>KUNIO SMOKE NETPLAY hashes-equal</c> (exit 0) or the first difference (exit 1).
/// <para>E20.k: in Team select the side-0 captain first wears side 1's shirt (the lobby must hold on the clash), then another kit;
/// the line gets <c>kits=…</c>, and a Start without the captain's pick or without the held clash fails.</para>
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

    private const int Team0 = 3, Team1 = 5;
    private static readonly KitPick Fixed = new(0x5B, 0x11);
    private static bool _clashSeen;

    /// <summary>In Tactics the own pilot (the host: it readies and starts the match) waits until the clash was seen and ended.</summary>
    public static bool HoldsOwnPilot { get; private set; }

    public static void AddPilots()
    {
        NetSession.Pilots.Add(new LobbyPilot(NetSession.Client!, 1, Team0));
        NetSession.Pilots.Add(new LobbyPilot(NetSession.Extra[0], 2, Team1));
        NetSession.SavedKits = false;                                       // the smoke sends its own kits
        _clashSeen = false;
        HoldsOwnPilot = false;
        NetClient own = NetSession.Client!;
        // E20.k: the side-0 captain wears side 1's shirt: with T358's table the lobby must hold (KitClash: no Tactics, or no Start);
        // then it changes to Fixed and the lobby moves on. Sent again on every state until the lobby has it (an edit on a revision the
        // server has moved past is refused as stale).
        own.LobbyChanged += () =>
        {
            HoldsOwnPilot = false;
            if (own.Lobby is not { } lobby || lobby.Phase is not (LobbyPhase.TeamSelect or LobbyPhase.Tactics)
                || lobby.Phase == LobbyPhase.TeamSelect && lobby.Series.Pick(0) < 0) return;
            if (lobby.KitClash) _clashSeen = true;
            bool table = KunioSession.SpriteImage != null;
            KitPick wanted = _clashSeen || !table ? Fixed : new KitPick(KitPick.Of(KitPick.Shirt(lobby.Pick(1).Field), 0), 0x11);
            HoldsOwnPilot = lobby.Phase == LobbyPhase.Tactics && lobby.Pick(0) != Fixed;
            if (lobby.Pick(0) != wanted) own.Edit(MenuEditKind.Kit, MatchKitChoice.NetPayload(0, wanted));
        };
    }

    // The clash held the lobby, the change ended it, and Start carries the picks (the server's kits from them with the table).
    private static string KitCheck(NetClient own, out bool ok)
    {
        ok = true;
        if (own.LastStart is not { } start) return "kits=skipped";
        var config = start.Config;
        KitPick other = KitPick.Default(config.HostTeam == 1 ? 0 : 1);
        bool picks = start.Pick(0) == Fixed && start.Pick(1) == other;
        bool table = KunioSession.SpriteImage is not { } image
            || _clashSeen && SameKits(start.Kits, KitPick.ToMatchKits(image, start.Pick(config.HostTeam), start.Pick(config.HostTeam ^ 1)));
        ok = picks && table;
        return $"kits={(ok ? "picks" : "WRONG")} {start.Pick(0)}/{start.Pick(1)} clash-held={_clashSeen}";
    }

    private static bool SameKits(MatchKits a, MatchKits b)
    {
        for (int side = 0; side < 2; side++)
            for (int k = 0; k < 2; k++)
                if (!Same(a.For(side, k == 1), b.For(side, k == 1))) return false;
        return true;
    }

    private static bool Same(Kit a, Kit b)
    {
        for (int r = 0; r < Kit.Roles; r++) if (!a[(KitRole)r].Equals(b[(KitRole)r])) return false;
        return true;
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
        string kitText = KitCheck(own, out bool kitsOk);
        stats += " " + kitText;
        bool ok = steps.Length >= 3 && bad < 0 && kitsOk;
        if (ok) GD.Print($"KUNIO SMOKE NETPLAY hashes-equal {stats}");
        else GD.PrintErr(bad >= 0
            ? $"KUNIO SMOKE NETPLAY FAILED: step {bad}: one {a[bad]:X16}, two {b[bad]:X16}, host {host[bad]:X16}; {stats}"
            : !kitsOk ? $"KUNIO SMOKE NETPLAY FAILED: {kitText}; {stats}"
            : $"KUNIO SMOKE NETPLAY FAILED: only {steps.Length} hashes to compare; {stats}");
        NetSession.SmokeSeconds = 0;
        NetSession.Leave();
        node.GetTree().Quit(ok ? 0 : 1);
    }
}
