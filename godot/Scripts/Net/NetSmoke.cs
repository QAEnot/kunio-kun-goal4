using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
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
/// <para>E20.n: from Team select on the own client is driven through the game's screens by pad presses (<see cref="Drive"/>): it picks
/// its team and kit on the team select screen; in Tactics the second captain puts on the same shirt, the locker room refuses В игру,
/// Форма changes the shirt, В игру readies and the host starts. The line gets <c>kits=…</c>; the run fails unless the clash was held,
/// В игру refused, the kit changed and both clients' Start carry the same picks and kits.</para>
/// </summary>
public static class NetSmoke
{
    private const string Key = "smoke-key";

    public static void Start(SceneTree tree, double seconds)
    {
        NetSession.SmokeSeconds = seconds;
        var host = NetSession.StartHost(0, Key, "smoke");
        _port = host.Port;
        NetSession.Join("127.0.0.1", host.Port, Key, "one");                   // E24: "two" and "three" join in turn (AddPilots)
        tree.CallDeferred(SceneTree.MethodName.ChangeSceneToFile, LobbyScreen.ScenePath);
    }

    private const int Team1 = 5;
    private static int _port;
    private static readonly byte[] Released = new byte[PadBindings.Pads];
    private static readonly byte[] Pressed = new byte[PadBindings.Pads];
    private static long _frame;
    private static bool _clashSeen, _refused, _changed;
    private static LockerRoomScreen? _watched;
    private static KitPick? _twoKit;

    /// <summary>E20.n: the own pilot acts in the Room only (readies the own captain, E24: once the draft is done); from Team select on
    /// the own client goes through the game's screens (<see cref="Drive"/>).</summary>
    public static bool HoldsOwnPilot { get; private set; }

    public static void AddPilots()
    {
        NetSession.Pilots.Add(new LobbyPilot(NetSession.Client!, 1, 0));
        _clashSeen = _refused = _changed = false;
        _watched = null;
        _twoKit = null;
        HoldsOwnPilot = false;
        NetClient own = NetSession.Client!;
        own.LobbyChanged += () =>
        {
            // The own pilot readies the own captain in the Room only, once "three" has joined and was picked (one captain alone would
            // start at once: a side without a captain is the AI's).
            HoldsOwnPilot = own.Lobby is not { Phase: LobbyPhase.Room } r || Placed(r.Draft) < 3 || r.Draft.List.Count > 0;
            if (own.Lobby is { Phase: LobbyPhase.Tactics, KitClash: true }) _clashSeen = true;
            // E24: the captains are the first two players to join: "two" joins once "one" is side 0's captain, "three" once "two"
            // captains side 1 ("three" waits in the list for the own captain's pick, E24.c's screenshot).
            if (own.Lobby is not { Phase: LobbyPhase.Room } room) return;
            if (NetSession.Extra.Count == 0 && room.Draft.Captain(0) == own.PlayerId) AddTwo();
            else if (NetSession.Extra.Count == 1 && room.Draft.Captain(1) != 0)
                NetSession.Pilots.Add(new LobbyPilot(NetSession.JoinExtra("127.0.0.1", _port, Key, "three"), 3, 0));
        };
    }

    private static int Placed(LobbyDraft d)
    {
        int n = 0;
        for (int side = 0; side < 2; side++)
            for (int p = 0; p < LobbyDraft.Positions; p++)
                if (d.At(side, p) != 0) n++;
        return n;
    }

    private static void AddTwo()
    {
        NetClient two = NetSession.JoinExtra("127.0.0.1", _port, Key, "two");
        NetSession.Pilots.Add(new LobbyPilot(two, 2, Team1));
        // E20.n: in Tactics the second captain puts on the own side's shirt once (a clash of two humans: no Start), sent again on every
        // state until the lobby has it (an edit on a revision the server has moved past is refused as stale).
        two.LobbyChanged += () =>
        {
            if (two.Lobby is not { Phase: LobbyPhase.Tactics } lobby || KunioSession.SpriteImage == null) return;
            _twoKit ??= new KitPick(KitPick.Of(KitPick.Shirt(lobby.Pick(0).Field), 0), 0x11);
            if (!_changed && lobby.Pick(1) != _twoKit) two.Edit(MenuEditKind.Kit, MatchKitChoice.NetPayload(1, _twoKit.Value));
        };
    }

    /// <summary>
    /// E20.n: pad 0 of the own client (side 0's captain, the host) on the game's screen over the lobby, a press every other frame
    /// (the screens act on a press). Team select: A on the team under the cursor, the field shirt changed while it clashes with side
    /// 1's kit, A, A. Locker room: once the lobby reports the second captain's clash, В игру (refused: the cursor goes to Форма), A on
    /// Форма; there the field shirt changes until it no longer clashes, B back; В игру once the lobby has no clash. Without T358's
    /// image there are no kits to choose: A on В игру.
    /// </summary>
    public static void Drive(UiScreenView view, LobbyState lobby)
    {
        if (_frame++ % 2 == 1) { view.Screen.Update(Released); return; }
        Pressed[0] = view switch
        {
            NetTeamSelectView teams => TeamSelectPress(teams.TeamSelect, lobby),
            NetLockerView locker => LockerPress(locker.Locker, lobby),
            NetKitView kit => KitPress((KitScreen)kit.Screen),
            NetDraftView draft => DraftPress(draft.Draft),
            _ => PadBits.B,                                                     // Тактика is not part of the run: back
        };
        view.Screen.Update(Pressed);
    }

    // E24.c: the own captain (side 0) picks every playable list player on its turn: A on the name in the list, then A on the first
    // empty own position; the pilots ready the captains once the list is empty.
    private static byte DraftPress(DraftScreen s)
    {
        LobbyDraft d = s.Draft;
        int own = s.OwnSide;
        if (own < 0 || s.Question) return own < 0 ? (byte)0 : PadBits.B;
        int waiting = -1;
        for (int i = 0; i < d.List.Count; i++)
            if (s.Playable(d.List[i])) { waiting = i; break; }
        if (waiting < 0 || d.Turn != own && d.Owed(own) == 0) return 0;
        var column = DraftScreen.Column.List;
        int row = waiting;
        if (d.Selected(own) == d.List[waiting])
        {
            column = own == 0 ? DraftScreen.Column.Left : DraftScreen.Column.Right;
            row = 0;
            while (row < DraftScreen.Positions && d.At(own, row) != 0) row++;
            if (row == DraftScreen.Positions) return 0;
        }
        if (s.CursorColumn == DraftScreen.Column.Items) return PadBits.Up;
        if (s.CursorColumn != column) return s.CursorColumn < column ? PadBits.Right : PadBits.Left;
        if (s.CursorRow != row) return s.CursorRow < row ? PadBits.Down : PadBits.Up;
        return PadBits.A;
    }

    private static byte TeamSelectPress(TeamSelectScreen s, LobbyState lobby) => s.StageOf(0) switch
    {
        TeamSelectScreen.KitStage.Team => PadBits.A,
        TeamSelectScreen.KitStage.Field when s.Kits is { } kits && kits.Clashes(s.KitOf(0).Field, lobby.Pick(1).Field) => PadBits.Right,
        TeamSelectScreen.KitStage.Field or TeamSelectScreen.KitStage.Keeper => PadBits.A,
        _ => 0,
    };

    private static byte LockerPress(LockerRoomScreen s, LobbyState lobby)
    {
        if (_watched != s)
        {
            _watched = s;
            s.PlayRefused += () => _refused = true;
        }
        int own = NetSession.Client!.HumanNumber;
        if (own == 0 || lobby.Slots[own - 1].Ready) return 0;
        bool play = s.Cursor == (int)LockerRoomScreen.Item.Play;
        if (KunioSession.SpriteImage == null) return (byte)(play ? PadBits.A : PadBits.B);
        if (!_refused) return (byte)(lobby.KitClash && play ? PadBits.A : 0);              // wait for the clash, then В игру
        if (!_changed) return (byte)(s.Cursor == (int)LockerRoomScreen.Item.Kit ? PadBits.A : 0);
        if (lobby.KitClash) return 0;                                             // the change is not in the lobby yet
        return (byte)(play ? PadBits.A : PadBits.B);                                      // B puts the cursor on В игру
    }

    private static byte KitPress(KitScreen s)
    {
        if (!s.Clash) { _changed |= _refused; return PadBits.B; }
        return (byte)(s.Item == 0 ? PadBits.Right : PadBits.Up);                          // item 0: the field player's shirt
    }

    // The clash held the lobby, В игру was refused, the change ended it, and both clients' Start carries the same picks and kits (the
    // server's kits from the picks with the table).
    private static string KitCheck(NetClient own, out bool ok)
    {
        ok = true;
        if (own.LastStart is not { } start) return "kits=skipped";
        NetClient two = NetSession.Extra[0];
        var config = start.Config;
        if (KunioSession.SpriteImage is not { } image) return $"kits=no-table {start.Pick(0)}/{start.Pick(1)}";
        bool picks = _twoKit is { } twoKit && start.Pick(1) == twoKit && !KitPick.Clashes(image, start.Pick(0).Field, start.Pick(1).Field);
        bool table = SameKits(start.Kits, KitPick.ToMatchKits(image, start.Pick(config.HostTeam), start.Pick(config.HostTeam ^ 1)));
        bool same = two.LastStart is { } other && other.Pick(0) == start.Pick(0) && other.Pick(1) == start.Pick(1) && SameKits(other.Kits, start.Kits);
        ok = picks && table && same && _clashSeen && _refused && _changed;
        return $"kits={(ok ? "picks" : "WRONG")} {start.Pick(0)}/{start.Pick(1)} clash-held={_clashSeen} refused={_refused} changed={_changed} " +
               $"table={table} both-clients={same}";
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
