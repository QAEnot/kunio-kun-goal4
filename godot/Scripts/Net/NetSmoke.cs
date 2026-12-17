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
/// <para>E24.d: four players; the Room is the captains' draft, the own captain on the pad (<see cref="DraftPress"/>): handover to a
/// list player and back, a pick in turn, the other captain's pick, a swap, a return and the owed pick, a reset both agree to, the
/// draft again; the line gets <c>draft=ok handover,pick,turns,swap,return,owed,reset,redraft</c> or the run fails.</para>
/// <para>E5.s: first the host opens Настройки матча (<see cref="WantsSettings"/>), moves the half time one minute up on the pad and
/// presses Start; the line gets <c>settings=ok N min</c> once the lobby's config has it, or the run fails.</para>
/// <para>E30.d: two seconds into the match a fifth client, "watcher", joins with the role wish Смотреть (<see cref="JoinSpectator"/>):
/// the server makes it a spectator and sends it the running match (Start + State); the line gets <c>spectator=ok N</c> when it is
/// flagged a spectator, has no human number, runs the match and its N confirmed hashes equal the host's, or the run fails.</para>
/// <para>E30.l: "three" is no captain: while <see cref="NetWaiting"/> says it waits (Team select, the locker room), the lobby keeps the
/// waiting view it would show (<see cref="ShowWaiting"/>, hidden behind the own captain's screen); the line gets <c>waiting=ok N</c>
/// with the frames it ran (with KUNIO_SCREENSHOTS: <c>e30l-waiting.png</c>), or the run fails.</para>
/// </summary>
public static class NetSmoke
{
    private const string Key = "smoke-key";

    public static void Start(SceneTree tree, double seconds)
    {
        NetSession.SmokeSeconds = seconds;
        UseModTeam();
        var host = NetSession.StartHost(0, Key, "smoke");
        _port = host.Port;
        NetSession.Join("127.0.0.1", host.Port, Key, "one");                   // E24: "two" and "three" join in turn (AddPilots)
        tree.CallDeferred(SceneTree.MethodName.ChangeSceneToFile, LobbyScreen.ScenePath);
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") != null)
            tree.Root.CallDeferred(Node.MethodName.AddChild, new JoinScreen { ReadPads = false });   // E22.l: a picture of the join screen
    }

    // Side 1's team: Brazil, or (E7.x) the registry number of the smoke mod's "wolves" (Brazil's look, other HP).
    private static int Team1 = 5;
    private static string? _modDir;

    /// <summary>E7.x: without a mod team in the content, the smoke loads the pack with a mods folder holding the smoke mod (one team,
    /// "smoke/wolves") before the host starts, and side 1 plays it: the server and both clients build its record from the registry.</summary>
    private static void UseModTeam()
    {
        if (KunioSession.Content is not { } content) return;
        if (!content.Teams.ModTeams.Any() && RomPicker.PackPath is { Length: > 0 } pack)
        {
            _modDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kunio-smoke-net-mods-" + System.Guid.NewGuid().ToString("N"));
            RomPicker.WriteSmokeMod(System.IO.Path.Combine(_modDir, "smoke"), ownSuper: true);   // E27.i: with a custom super
            KunioSession.UsePack(Kunio.Game.Content.Packs.ModSet.Load(pack, _modDir, null, out _));
            content = KunioSession.Content!;
        }
        var entries = content.Teams.Entries;
        for (int n = Kunio.Game.Core.Flow.MatchConfig.TeamCount; n < entries.Count; n++)
            if (entries[n].ClassicIndex == 5) { Team1 = n; return; }
    }

    // E7.x: both clients' Start carry side 1's mod team (or the smoke had none).
    private static string ModCheck(NetClient own, out bool ok)
    {
        ok = true;
        if (Team1 < Kunio.Game.Core.Flow.MatchConfig.TeamCount) return "mod-team=none";
        NetClient two = NetSession.Extra[0];
        ok = own.LastStart?.ModTeams[1] == Team1 && two.LastStart?.ModTeams[1] == Team1;
        string id = KunioSession.Content?.Teams.Entries[Team1].StableId ?? "?";
        return $"mod-team={(ok ? "ok" : "WRONG")} {id} #{Team1}";
    }
    private static int _port;
    private static readonly byte[] Released = new byte[PadBindings.Pads];
    private static readonly byte[] Pressed = new byte[PadBindings.Pads];
    private static long _frame;
    private static bool _clashSeen, _refused, _changed;
    private static LockerRoomScreen? _watched;
    private static KitPick? _twoKit;

    /// <summary>E20.n: the own pilot acts in the Room only (readies the own captain, E24: once the draft is done); from Team select on
    /// the own client goes through the game's screens (<see cref="Drive"/>).</summary>
    public static bool HoldsOwnPilot =>
        NetSession.Client?.Lobby is not { Phase: LobbyPhase.Room } r || _step != DraftStep.Done || r.Draft.List.Count > 0;

    private static NetClient? _spectator;
    private static System.Collections.Generic.Dictionary<int, ulong>? _spectatorHashes;

    /// <summary>E30.d: once, from the match: "watcher" joins the running match as a spectator.</summary>
    public static void JoinSpectator()
    {
        if (_spectator != null) return;
        _spectator = NetSession.JoinExtra("127.0.0.1", _port, Key, "watcher", HelloRole.Watch);
        _spectatorHashes = NetSession.ClientHashes[^1];
    }

    // E30.d: the spectator watches the match the host runs.
    private static string SpectatorCheck(System.Collections.Generic.Dictionary<int, ulong> host, out bool ok)
    {
        ok = false;
        if (_spectator is not { } w || _spectatorHashes is not { } hashes) return "spectator=WRONG not joined";
        int[] steps = host.Keys.Where(hashes.ContainsKey).ToArray();
        bool same = steps.All(k => hashes[k] == host[k]);
        ok = w.IsSpectator && w.HumanNumber == 0 && w.Stage == NetClientStage.Match && steps.Length >= 2 && same;
        return ok ? $"spectator=ok {steps.Length}"
            : $"spectator=WRONG flagged={w.IsSpectator} human={w.HumanNumber} stage={w.Stage} checked={steps.Length} same={same}";
    }

    public static void AddPilots()
    {
        WaitingFrames = 0;
        _waitingShot = false;
        _spectator = null;
        _spectatorHashes = null;
        NetSession.Pilots.Add(new LobbyPilot(NetSession.Client!, 1, 0));
        _clashSeen = _refused = _changed = false;
        _settingsOpened = _settingsOk = _settingsShot = false;
        _settingsWant = 0;
        _step = DraftStep.Gather;
        _draftSeen.Clear();
        _watched = null;
        _twoKit = null;
        NetClient own = NetSession.Client!;
        own.LobbyChanged += () =>
        {
            if (own.Lobby is { Phase: LobbyPhase.Tactics, KitClash: true }) _clashSeen = true;
            if (_settingsWant > 0 && own.Lobby is { } any && any.Config.HalfSeconds == _settingsWant * 60) _settingsOk = true;   // E5.s
            // E24: the captains are the first two players to join: "two" joins once "one" is side 0's captain, "three" once "two"
            // captains side 1 ("three" waits in the list for the own captain's pick, E24.c's screenshot).
            if (own.Lobby is not { Phase: LobbyPhase.Room } room) return;
            if (NetSession.Extra.Count == 0 && room.Draft.Captain(0) == own.PlayerId) AddTwo();
            else if (NetSession.Extra.Count == 1 && room.Draft.Captain(1) != 0) AddThree();
            else if (NetSession.Extra.Count == 2 && Id(1) != 0 && room.Draft.List.Contains((byte)Id(1)))         // E24.d
                NetSession.Pilots.Add(new LobbyPilot(NetSession.JoinExtra("127.0.0.1", _port, Key, "four"), 4, 0));
        };
    }

    // The player id of extra client i (0: "two", 1: "three", 2: "four"), 0 before it is welcomed.
    private static int Id(int extra) => NetSession.Extra.Count > extra ? NetSession.Extra[extra].PlayerId : 0;

    // E24.d: "three", captain for a moment, gives the captaincy back to "one" (a list player: they swap again).
    private static void AddThree()
    {
        NetClient three = NetSession.JoinExtra("127.0.0.1", _port, Key, "three");
        NetSession.Pilots.Add(new LobbyPilot(three, 3, 0));
        int actedOn = -1;
        three.LobbyChanged += () =>
        {
            if (three.Lobby is not { Phase: LobbyPhase.Room } room || room.Revision == actedOn) return;
            if (room.Draft.Captain(0) != three.PlayerId) return;
            actedOn = room.Revision;
            three.Request(LobbyAction.GiveCaptaincy, NetSession.Client!.PlayerId);
        };
    }

    private static void AddTwo()
    {
        NetClient two = NetSession.JoinExtra("127.0.0.1", _port, Key, "two");
        NetSession.Pilots.Add(new LobbyPilot(two, 2, Team1));
        // E24.d: side 1's captain picks "four" on its turn (select, then the first empty position) and says yes to a reset.
        int actedOn = -1;
        two.LobbyChanged += () =>
        {
            if (two.Lobby is not { Phase: LobbyPhase.Room } room || room.Revision == actedOn) return;
            LobbyDraft d = room.Draft;
            if (d.Captain(1) != two.PlayerId) return;
            int four = Id(2);
            if (d.ResetAskedBy == 0) { actedOn = room.Revision; two.Request(LobbyAction.ResetAnswer, 1); return; }
            if (four == 0 || d.Turn != 1 || !d.List.Contains((byte)four)) return;
            actedOn = room.Revision;
            if (d.Selected(1) != four) two.Request(LobbyAction.Select, four);
            else two.Request(LobbyAction.Place, 1, FirstEmpty(d, 1));
        };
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
            NetDraftView draft => DraftWaited(draft.Draft, lobby),
            NetRoomSettingsView room => SettingsPress(room),
            _ => PadBits.B,                                                     // Тактика is not part of the run: back
        };
        view.Screen.Update(Pressed);
    }

    private static bool _settingsOpened, _settingsOk, _settingsShot;
    private static int _settingsWant;

    /// <summary>E5.s: true once, for the host in the Room: the lobby opens the match settings (the half time to change is noted).</summary>
    public static bool WantsSettings(NetClient client)
    {
        if (_settingsOpened || !client.IsHost || client.Lobby is not { Phase: LobbyPhase.Room } lobby) return false;
        _settingsOpened = true;
        int from = lobby.Config.HalfSeconds / 60;
        _settingsWant = from < MatchSettingsScreen.MaxMinutes ? from + 1 : from - 1;
        return true;
    }

    // E5.s: down to the half time row, left/right to the wanted minutes, a picture, Start (sends the edit and closes).
    private static byte SettingsPress(NetRoomSettingsView view)
    {
        RoomSettingsScreen s = view.Room;
        if (s.Focused != s.HalfRow) return PadBits.Down;
        if (s.Minutes != _settingsWant) return s.Minutes < _settingsWant ? PadBits.Right : PadBits.Left;
        if (!_settingsShot && System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } shots)
        {
            _settingsShot = true;
            System.IO.Directory.CreateDirectory(shots);
            view.Redraw();
            view.SavePng(System.IO.Path.Combine(shots, "e5s-net-settings.png"));
        }
        return PadBits.Start;
    }

    // E24.d: the draft run, step by step: the own captain ("one", side 0) on the pad; "two" (side 1's captain) and "three" by requests.
    private enum DraftStep { Gather, Offer, Back, PickThree, WaitFour, Swap, Return, Owed, Reset, Answer, Redraft, Done }
    private static DraftStep _step;
    private static readonly System.Collections.Generic.List<string> _draftSeen = new();

    /// <summary>
    /// E24.d: Gather (all four in the room) → Offer: Start on "three" in the list, Да (a list player: they swap) → Back: "three" gives it
    /// back → PickThree: A on "three", A on the first empty own position (side 0's turn; the turn passes) → WaitFour: "two" picks "four"
    /// → Swap: "three" moved onto position 0 (the captain takes its place) → Return: "three" back to the list (one owed pick) → Owed:
    /// "three" again with the owed pick → Reset: Сброс, "two" says Да (everybody but the captains back to the list) → Redraft: "three"
    /// and "four" again in turns → Done (the pilots ready both captains).
    /// </summary>
    private static byte DraftPress(DraftScreen s)
    {
        LobbyDraft d = s.Draft;
        int one = s.PlayerId, three = Id(1), four = Id(2);
        Step(d, one, three, four);
        if (s.OwnSide != 0 || one == 0) return 0;
        switch (_step)
        {
            case DraftStep.Offer:
                if (s.Offer == three) return PadBits.A;                                 // Да
                return Go(s, DraftScreen.Column.List, IndexIn(d, three)) ?? PadBits.Start;
            case DraftStep.PickThree:
            case DraftStep.Owed:
            case DraftStep.Redraft:
                if (!d.List.Contains((byte)three)) return 0;
                if (d.Turn != 0 && d.Owed(0) == 0) return 0;
                if (d.Selected(0) != three) return Go(s, DraftScreen.Column.List, IndexIn(d, three)) ?? PadBits.A;
                return Go(s, DraftScreen.Column.Left, FirstEmpty(d, 0)) ?? PadBits.A;
            case DraftStep.Swap:
            case DraftStep.Return:
                if (d.Selected(0) != three) return Go(s, DraftScreen.Column.Left, d.Place(three).Position) ?? PadBits.A;
                return _step == DraftStep.Swap ? Go(s, DraftScreen.Column.Left, 0) ?? PadBits.A : Go(s, DraftScreen.Column.List, 0) ?? PadBits.A;
            case DraftStep.Reset:
                return Go(s, DraftScreen.Column.Items, 1) ?? PadBits.A;
            default:
                return 0;
        }
    }

    // A press that sends a request waits for the lobby's answer (a new revision, at most 40 frames for a refusal): a second press
    // on the old state could undo the first (A on a selected name clears it).
    private static int _waitRevision = -1;
    private static long _waitFrom;

    private static byte DraftWaited(DraftScreen s, LobbyState lobby)
    {
        if (lobby.Revision == _waitRevision && _frame - _waitFrom < 40) return 0;
        byte press = DraftPress(s);
        if ((press & PadBits.A) != 0)
        {
            _waitRevision = lobby.Revision;
            _waitFrom = _frame;
        }
        return press;
    }

    // The next draft step once the lobby shows the last one done.
    private static void Step(LobbyDraft d, int one, int three, int four)
    {
        bool inList(int id) => id != 0 && d.List.Contains((byte)id);
        DraftStep next = _step switch
        {
            DraftStep.Gather when inList(three) && inList(four) && d.Captain(0) == one && d.Captain(1) != 0 => DraftStep.Offer,
            DraftStep.Offer when d.Captain(0) == three => Seen("handover", DraftStep.Back),
            DraftStep.Back when d.Captain(0) == one && d.At(0, 0) == one => DraftStep.PickThree,
            DraftStep.PickThree when d.Place(three).Side == 0 && d.Turn == 1 => Seen("pick", DraftStep.WaitFour),
            DraftStep.WaitFour when d.Place(four).Side == 1 && d.Turn == 0 => Seen("turns", DraftStep.Swap),
            DraftStep.Swap when d.At(0, 0) == three && d.Place(one).Side == 0 => Seen("swap", DraftStep.Return),
            DraftStep.Return when inList(three) && d.Owed(0) == 1 => Seen("return", DraftStep.Owed),
            DraftStep.Owed when d.Place(three).Side == 0 && d.Owed(0) == 0 => Seen("owed", DraftStep.Reset),
            DraftStep.Reset when d.ResetAskedBy == 0 => DraftStep.Answer,
            DraftStep.Answer when d.ResetAskedBy < 0 && inList(three) && inList(four) && d.At(0, 0) == one => Seen("reset", DraftStep.Redraft),
            DraftStep.Redraft when d.List.Count == 0 => Seen("redraft", DraftStep.Done),
            _ => _step,
        };
        if (next != _step) NetSession.AddLog($"draft step: {_step} -> {next}");
        _step = next;
    }

    private static DraftStep Seen(string what, DraftStep next)
    {
        _draftSeen.Add(what);
        return next;
    }

    private static int IndexIn(LobbyDraft d, int id)
    {
        for (int i = 0; i < d.List.Count; i++)
            if (d.List[i] == id) return i;
        return -1;
    }

    internal static int FirstEmpty(LobbyDraft d, int side)
    {
        for (int p = 0; p < LobbyDraft.Positions; p++)
            if (d.At(side, p) == 0) return p;
        return 0;
    }

    // A press that brings the draft screen's cursor to (column, row), null when it is there.
    internal static byte? Go(DraftScreen s, DraftScreen.Column column, int row)
    {
        if (row < 0) return null;
        if (column == DraftScreen.Column.Items)
        {
            if (s.CursorColumn != DraftScreen.Column.Items) return PadBits.Down;
            return s.CursorRow != row ? PadBits.Right : null;
        }
        if (s.CursorColumn == DraftScreen.Column.Items) return PadBits.Up;
        if (s.CursorColumn != column) return s.CursorColumn < column ? PadBits.Right : PadBits.Left;
        if (s.CursorRow != row) return s.CursorRow < row ? PadBits.Down : PadBits.Up;
        return null;
    }

    private const string DraftSteps = "handover,pick,turns,swap,return,owed,reset,redraft";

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

    /// <summary>E30.l: the frames the waiting view of the non-captain "three" ran in the lobby.</summary>
    public static int WaitingFrames;

    private static WaitingView? _waiting;
    private static NetWaiting.Kind _waitingKind;
    private static bool _waitingShot;

    /// <summary>E30.l: each lobby frame: "three"'s waiting view, made by <see cref="NetWaiting"/> as its own lobby would, under
    /// <paramref name="lobby"/> and hidden (the own client is a captain and keeps its screens).</summary>
    public static void ShowWaiting(Node lobby, Kunio.Game.Content.Text.Strings text)
    {
        NetClient? three = NetSession.Extra.Count > 1 ? NetSession.Extra[1] : null;
        NetWaiting.Kind kind = three != null ? NetWaiting.Of(three, false) : NetWaiting.Kind.None;
        if (_waiting != null && (kind != _waitingKind || !GodotObject.IsInstanceValid(_waiting) || !_waiting.IsInsideTree()))
        {
            if (GodotObject.IsInstanceValid(_waiting)) _waiting.QueueFree();
            _waiting = null;
        }
        if (kind == NetWaiting.Kind.None) return;
        if (_waiting == null)
        {
            _waitingKind = kind;
            _waiting = NetWaiting.View(three!, kind, text);
            _waiting.Visible = false;
            lobby.AddChild(_waiting);
            lobby.MoveChild(_waiting, 0);
            return;
        }
        if (!_waiting.IsNodeReady()) return;
        NetWaiting.Fill(_waiting, three!, kind, text);
        WaitingFrames++;
        if (!_waitingShot && WaitingFrames >= 30 && System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } shots)
        {
            _waitingShot = true;
            System.IO.Directory.CreateDirectory(shots);
            _waiting.Redraw();
            _waiting.SavePng(System.IO.Path.Combine(shots, "e30l-waiting.png"));
        }
    }

    /// <summary>E22.f: the settings over the network match kept it running (null: not tried).</summary>
    public static bool? Esc;

    /// <summary>E22.n: lobby frames whose game screen had the lobby's size, and ones that did not.</summary>
    public static int Filled, Unfilled;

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
        string seen = string.Join(",", _draftSeen);
        bool draftOk = seen == DraftSteps;                                              // E24.d: every step of the draft, in order
        string draftText = $"draft={(draftOk ? "ok" : "WRONG")} {seen}";
        // E22.g: Ctrl+R in a network game asks first (the room is not left until the answer).
        ResetKey.Instance?.Request();
        bool resetAsks = ResetKey.Instance?.Asking == true && NetSession.Client != null;
        ResetKey.Instance?.Cancel();
        kitText += resetAsks ? " reset=asks" : " reset=WRONG";
        kitsOk &= resetAsks;
        kitText += Esc == true ? " esc=runs" : " esc=WRONG";                          // E22.f
        kitsOk &= Esc == true;
        bool fillOk = Filled > 0 && Unfilled == 0;                                     // E22.n: the lobby's screens fill the lobby
        string fillText = $"fill={(fillOk ? "ok" : "WRONG")} {Filled}/{Unfilled}";
        string settingsText = $"settings={(_settingsOk ? "ok" : "WRONG")} {_settingsWant} min";   // E5.s
        stats += " " + kitText + " " + draftText + " " + fillText + " " + settingsText;
        kitsOk &= draftOk && fillOk && _settingsOk;
        string modText = ModCheck(own, out bool modOk);                               // E7.x
        if (_modDir != null)                                                            // E27.i: the picture runs the mod's own super
        {
            bool superOk = NetMatchRunner.OwnSuper.StartsWith("own-super=ok", System.StringComparison.Ordinal);
            modText += " " + NetMatchRunner.OwnSuper;
            modOk &= superOk;
        }
        stats += " " + modText;
        kitsOk &= modOk;
        if (!modOk) kitText = modText;
        string spectatorText = SpectatorCheck(host, out bool spectatorOk);             // E30.d
        stats += " " + spectatorText;
        kitsOk &= spectatorOk;
        if (!spectatorOk) kitText = spectatorText;
        bool waitingOk = WaitingFrames > 0;                                             // E30.l
        string waitingText = $"waiting={(waitingOk ? "ok" : "WRONG")} {WaitingFrames}";
        stats += " " + waitingText;
        kitsOk &= waitingOk;
        if (!waitingOk) kitText = waitingText;
        if (!_settingsOk) kitText = settingsText;
        if (!fillOk) kitText = fillText;
        if (!draftOk) kitText = draftText;
        bool ok = steps.Length >= 3 && bad < 0 && kitsOk;
        if (ok) GD.Print($"KUNIO SMOKE NETPLAY hashes-equal {stats}");
        else GD.PrintErr(bad >= 0
            ? $"KUNIO SMOKE NETPLAY FAILED: step {bad}: one {a[bad]:X16}, two {b[bad]:X16}, host {host[bad]:X16}; {stats}"
            : !kitsOk ? $"KUNIO SMOKE NETPLAY FAILED: {kitText}; {stats}"
            : $"KUNIO SMOKE NETPLAY FAILED: only {steps.Length} hashes to compare; {stats}");
        NetSession.SmokeSeconds = 0;
        NetSession.Leave();
        if (_modDir != null) try { System.IO.Directory.Delete(_modDir, true); } catch (System.IO.IOException) { }
        node.GetTree().Quit(ok ? 0 : 1);
    }
}
