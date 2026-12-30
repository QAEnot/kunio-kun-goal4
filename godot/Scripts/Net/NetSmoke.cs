using Kunio.Game.Core;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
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
/// <para>E42.ae: "three" follows the captain read-only. Chat reaches the team in the lobby and spectators in the match.</para>
/// <para>E30.o: the half time is set to the shortest (1 min) and the match runs to the held half break (at most
/// <see cref="MatchCap"/> s): "four" drops during the first half, the spectator "watcher" waits on the waiting screen with the
/// captains' state, the own captain readies in the break's locker room and casts its vote on the vote screen, "two" readies and votes
/// to go on, the match resumes (<c>break=ok N</c>). In the Room a spectator "modless" with the base pack only downloads the room's
/// mods on the waiting screen with the progress line and is placed with the room's hash (<c>mod=ok bytes</c>; the room's mod needs
/// <c>--mods &lt;empty folder&gt;</c>, <c>scripts/Test-GodotClient.ps1 -Netplay</c>). In the match "info", a floor-only client of
/// simulation <c>--smoke-simulation n</c> (default the current + 1; smoke only), watches the room's RoomInfo on the Watch overlay
/// (<c>watch=ok N</c>). Pictures <c>e30o-break.png</c>, <c>e30o-break-vote.png</c>, <c>e30o-mod.png</c>, <c>e30o-watch.png</c>.</para>
/// </summary>
public static class NetSmoke
{
    private const string Key = "smoke-key";
    private static string? _localTrack;
    internal static bool InvalidNsf { get; private set; }
    private static int _fallbacksAtBreak;
    private static int _musicRevision;
    private static bool _playedFirstHalf, _playedSecondHalf;

    /// <summary>E30.o: the longest match of the smoke (s): the held break of a 1 min half came after 1869 steps and 5657 shown
    /// frames (about 95 s with the stoppages, 2026-12-17).</summary>
    public const double MatchCap = 240;

    private static void CheckSkippedKickoffMusic()
    {
        var config = new Game.Core.Flow.MatchConfig(1, 0);
        var state = Game.Core.Flow.MatchStarter.Start(config, KunioSession.Prg!, 25376).Ram.ToArray();
        new ClassicMatchEditor(state).SetFieldTune(4);
        var pads = new byte[4];
        foreach (bool forward in new[] { false, true })
        {
            using var field = new Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!, state)
                { Rules = Game.Core.Flow.MatchRules.ForNetplay(config) };
            field.ObserveAudio();
            field.StepQuietly(pads, preserveMusic: forward);
            field.Step(pads);
            var commands = new System.Collections.Generic.List<int>();
            field.DropQueued(commands);
            if (commands.Count(word => word == Audio.SoundMix.Request(4, true, 4)) != (forward ? 1 : 0))
                throw new System.InvalidOperationException($"Unexpected kickoff music count, forward={forward}");
        }
    }

    public static void Start(SceneTree tree, double seconds)
    {
        CheckBusyPanel();
        CheckSkippedKickoffMusic();
        AudioOutputProbe.Check();
        RollbackEffectSmoke.Check();
        if (System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_SPLIT_EFFECTS") == "1")
            Audio.Soundtrack.Preferences.Music = 0; // smoke preferences are never saved
        NetSession.SmokeSeconds = System.Math.Max(seconds, MatchCap);          // E30.o: ended by BreakFrame once the break is over
        UseModTeam();
        _localTrack = null;
        InvalidNsf = System.Environment.GetEnvironmentVariable("KUNIO_TEST_NSF_FAILURE") == "1";
        _fallbacksAtBreak = 0;
        _musicRevision = -1;
        _playedFirstHalf = _playedSecondHalf = false;
        if (System.Environment.GetEnvironmentVariable("KUNIO_TEST_MUSIC_MODS") is { Length: > 0 } mods)
        {
            // Read only the trusted local library. Room mods are still isolated in the smoke directory.
            Audio.Soundtrack.Reload(mods);
            _localTrack = Audio.Soundtrack.Library.Tracks.Values.First(t => t.Visible && t.Volume > 0).Id;
        }
        var host = NetSession.StartHost(0, Key, "smoke");
        _port = host.Port;
        NetSession.Join("127.0.0.1", host.Port, Key, "one");                   // E24: "two" and "three" join in turn (AddPilots)
        tree.CallDeferred(SceneTree.MethodName.ChangeSceneToFile, LobbyScreen.ScenePath);
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") != null)
            tree.Root.CallDeferred(Node.MethodName.AddChild, new JoinScreen { ReadPads = false });   // E22.l: a picture of the join screen
    }

    private static void CheckBusyPanel()
    {
        var canvas = new UiCanvas(ClientText.Font());
        int cancelled = 0;
        var panel = new BusyPanel(canvas, Text["net.cancel_wait"], () => cancelled++) { Message = Text["net.rejoining"] };
        var palette = new Video.NesPalette(KunioSession.Palette!);
        var colours = new byte[192 * 3];
        UiColors.TabRgb.CopyTo(colours, 3 * (UiColors.Tab - 64));
        byte[] Picture()
        {
            var rgb = new byte[canvas.Width * canvas.Height * 3];
            rgb[0] = 100;
            panel.Draw(rgb, canvas.Width, palette, colours);
            return rgb;
        }
        byte[] first = Picture();
        var ball = new WaitingBall(KunioSession.Prg!, KunioSession.Chr!);
        panel.Advance((ball.Period + 0.5) / 60);
        if (first[0] != 50 || first.SequenceEqual(Picture())) throw new System.InvalidOperationException("Static or undimmed wait panel.");
        panel.Pointer(0, 0, true);
        panel.Pointer(canvas.Width / 2, canvas.Height / 2 + 27, true);
        if (cancelled != 1 || panel.Handle(PadBits.Right) || !panel.Handle(PadBits.B) || cancelled != 2)
            throw new System.InvalidOperationException("Connection cancellation failed.");
        var checking = new BusyPanel(canvas, "", null);
        if (checking.Handle(PadBits.Start)) throw new System.InvalidOperationException("Launch verification consumed Start as cancel.");
        GD.Print("KUNIO SMOKE LOADER ok");
    }

    // Side 1's team: Brazil, or (E7.x) the registry number of the smoke mod's "wolves" (Brazil's look, other HP).
    private static int Team1 = 5;
    private static string? _modDir;
    private static bool _modDirIsArg;                                          // E30.o: the --mods folder (only its "smoke" is ours)

    /// <summary>E7.x: without a mod team in the content, the smoke loads the pack with a mods folder holding the smoke mod (one team,
    /// "smoke/wolves") before the host starts, and side 1 plays it: the server and both clients build its record from the registry.</summary>
    private static void UseModTeam()
    {
        if (KunioSession.Content is not { } content) return;
        if (!content.Teams.ModTeams.Any() && RomPicker.PackPath is { Length: > 0 } pack)
        {
            // E30.o: an empty --mods folder takes the smoke mod, so the host offers it (NetSession.OwnMods reads that folder).
            string? mods = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--mods") >= 0 ? RomPicker.ModsFolder() : null;
            _modDirIsArg = mods != null && (!System.IO.Directory.Exists(mods) || !System.IO.Directory.EnumerateFileSystemEntries(mods).Any());
            _modDir = _modDirIsArg ? mods!
                : System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kunio-smoke-net-mods-" + System.Guid.NewGuid().ToString("N"));
            ClientSmoke.WriteSmokeMod(System.IO.Path.Combine(_modDir, "smoke"), ownSuper: true);   // E27.i: with a custom super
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
    private static int _botStep;
    private static bool TestBots => System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_BOTS") == "1";
    private static bool _clashSeen, _refused, _changed;
    private static LockerRoomScreen? _watched;
    private static KitPick? _twoKit;

    /// <summary>E20.n: the own pilot acts in the Room only (readies the own captain, E24: once the draft is done); from Team select on
    /// the own client goes through the game's screens (<see cref="Drive"/>).</summary>
    public static bool HoldsOwnPilot =>
        NetSession.Client?.Lobby is not { Phase: LobbyPhase.Room } r || _draft.Step != DraftStep.Done || r.Draft.List.Count > 0;

    private static NetClient? _spectator;
    private static System.Collections.Generic.Dictionary<int, ulong>? _spectatorHashes;

    /// <summary>E30.d: each match frame from frame 120 (NetMatchRunner): "watcher" joins the running match as a spectator once. E30.o:
    /// then the floor-only "info" and the held break (<see cref="MatchFrame"/>).</summary>
    public static void JoinSpectator()
    {
        if (_spectator == null)
        {
            _spectator = NetSession.JoinExtra("127.0.0.1", _port, Key, "watcher", HelloRole.Watch);
            _spectatorHashes = NetSession.ClientHashes[^1];
            return;
        }
        MatchFrame();
    }

    // E30.d: the spectator watches the match the host runs.
    private static string SpectatorCheck(System.Collections.Generic.Dictionary<int, ulong> host, out bool ok)
    {
        ok = false;
        if (_spectator is not { } w || _spectatorHashes is not { } hashes) return "spectator=WRONG not joined";
        int[] steps = host.Keys.Where(hashes.ContainsKey).ToArray();
        bool same = steps.All(k => hashes[k] == host[k]);
        bool role = InviteSmoke
            ? _accepted && !w.IsSpectator && w.HumanNumber > 0 && w.Match?.Session.Human == w.HumanNumber &&
              w.Match.Session.Match.PositionOf(w.HumanNumber) == _invitedObject
            : w.IsSpectator && w.HumanNumber == 0;
        ok = role && w.Stage == NetClientStage.Match && steps.Length >= 2 && same;
        if (InviteSmoke) GD.Print($"KUNIO SMOKE MATCH RETURN invited human={w.HumanNumber} object={_invitedObject} ok={ok}");
        return ok ? $"spectator=ok {steps.Length}"
            : $"spectator=WRONG flagged={w.IsSpectator} human={w.HumanNumber} stage={w.Stage} checked={steps.Length} same={same}";
    }

    public static void AddPilots()
    {
        WaitingFrames = 0;
        _chatSent = false;
        _follower = null;
        _spectator = null;
        _spectatorHashes = null;
        ResetE30o();
        NetSession.Pilots.Add(new LobbyPilot(NetSession.Client!, 1, 0));
        _clashSeen = _refused = _changed = false;
        _settingsOpened = _settingsOk = _settingsShot = _conditionsOk = false;
        _conditionsStep = _botStep = 0;
        _rainWant = -1;
        _settingsWant = 0;
        _draft = new DraftPilot();
        _tabStep = 0;
        _watched = null;
        _twoKit = null;
        NetClient own = NetSession.Client!;
        own.LobbyChanged += () =>
        {
            if (own.Lobby is { Phase: LobbyPhase.Tactics, KitClash: true }) _clashSeen = true;
            if (own.Lobby is { Phase: LobbyPhase.Tactics } tactics && tactics.Config.Rain == _rainWant) _conditionsOk = true;
            if (_settingsWant > 0 && own.Lobby is { } any && any.Config.HalfSeconds == _settingsWant * 60
                && any.Config.SimulationFps == _rateWant
                && (KunioSession.SmokeScreen is not { } format || any.Config.ViewRule == (Game.Core.ClassicViewRule)format)) _settingsOk = true;
            // E24: the captains are the first two players to join: "two" joins once "one" is side 0's captain, "three" once "two"
            // captains side 1 ("three" waits in the list for the own captain's pick, E24.c's screenshot).
            if (own.Lobby is not { Phase: LobbyPhase.Room } room) return;
            if (NetSession.Extra.Count == 0 && room.Draft.Captain(0) == own.PlayerId) AddTwo();
            else if (NetSession.Extra.Count == 1 && room.Draft.Captain(1) != 0) AddThree();
            else if (NetSession.Extra.Count == 2 && Id(1) != 0 && room.Draft.List.Contains((byte)Id(1)))         // E24.d
                NetSession.JoinExtra("127.0.0.1", _port, Key, "four");
            ObserveDraft(room.Draft, own.PlayerId);
        };
    }

    // The player id of extra client i (0: "two", 1: "three", 2: "four"), 0 before it is welcomed.
    private static int Id(int extra) => NetSession.Extra.Count > extra ? NetSession.Extra[extra].PlayerId : 0;

    // E24.d: "three", captain for a moment, gives the captaincy back to "one" (a list player: they swap again).
    private static void AddThree()
    {
        NetClient three = NetSession.JoinExtra("127.0.0.1", _port, Key, "three");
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
            NetBotsView => _botStep++ switch
            {
                0 or 1 or 3 or 4 or 5 => PadBits.Right, // all Medium, one Prime
                2 => PadBits.Down,
                _ => PadBits.Start
            },
            NetLockerView locker => LockerPress(locker.Locker, lobby),
            NetKitView kit => KitPress((KitScreen)kit.Screen, lobby),
            NetDraftView draft => DraftWaited(draft.Draft, lobby),
            NetRoomSettingsView room when lobby.Phase == LobbyPhase.TeamSelect => ConditionsPress(room),
            NetRoomSettingsView room => SettingsPress(room),
            _ => PadBits.B,                                                     // Тактика is not part of the run: back
        };
        view.Screen.Update(Pressed);
    }

    private static bool _settingsOpened, _settingsOk, _settingsShot;
    private static int _settingsWant;
    private static bool _conditionsOk;
    private static int _conditionsStep, _rainWant;

    private static byte ConditionsPress(NetRoomSettingsView view)
    {
        // Conditions tab, first row, one step of rain. Check the echoed config in Tactics.
        switch (_conditionsStep++)
        {
            case 0: return PadBits.Right;
            case 1: return PadBits.Down;
            case 2:
                _rainWant = (view.Room.ToConfig().Rain + 1) % 5;
                return PadBits.Right;
        }
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } shots)
        {
            view.Redraw();
            view.SavePng(System.IO.Path.Combine(shots, "e47p-net-conditions.png"));
        }
        return PadBits.Start;
    }

    private static int _rateWant;

    /// <summary>E5.s: true once, for the host in the Room: the lobby opens the match settings (the half time to change is noted).</summary>
    public static bool WantsSettings(NetClient client)
    {
        if (_settingsOpened || !client.IsHost || client.Lobby is not { Phase: LobbyPhase.Room } lobby) return false;
        _settingsOpened = true;
        int from = lobby.Config.HalfSeconds / 60;
        // E30.o: the shortest half, so the match reaches the held break (a 1 min half is 1200 steps of the clock, 07:D6E7)
        _settingsWant = from != MatchSettingsScreen.MinMinutes ? MatchSettingsScreen.MinMinutes : from + 1;
        _rateWant = System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_MATCH_FPS") is { } rate
            ? Game.Core.Flow.MatchRate.Validate(int.Parse(rate)) : lobby.Config.SimulationFps;
        return true;
    }

    // E5.s: down to the half time row, left/right to the wanted minutes, a picture, Start (sends the edit and closes).
    private static byte SettingsPress(NetRoomSettingsView view)
    {
        RoomSettingsScreen s = view.Room;
        if (s.Minutes != _settingsWant)
        {
            if (s.Focused != s.HalfRow) return PadBits.Down;
            return s.Minutes < _settingsWant ? PadBits.Right : PadBits.Left;
        }
        if (KunioSession.SmokeScreen is { } format && RoomSettingsScreen.Views[s.View] != (Game.Core.ClassicViewRule)format)
            return s.Focused == s.ViewRow ? PadBits.Right : PadBits.Down;
        if (s.SimulationFps != _rateWant)
            return s.Focused != s.RateRow ? PadBits.Down : s.SimulationFps < _rateWant ? PadBits.Right : PadBits.Left;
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
    private static DraftPilot _draft = new();

    private static void ObserveDraft(LobbyDraft d, int one)
    {
        var previous = _draft.Step;
        _draft.Observe(d, one, Id(1), Id(2));
        if (previous == _draft.Step) return;
        NetSession.AddLog($"draft step: {previous} -> {_draft.Step}");
        // The extra clients already have scripted turns. Let the generic pilots
        // ready them only after the final redraft, never during the handover.
        if (_draft.Step != DraftStep.Done) return;
        NetSession.Pilots.Add(new LobbyPilot(NetSession.Extra[0], 2, Team1));
        NetSession.Pilots.Add(new LobbyPilot(NetSession.Extra[1], 3, 0));
        NetSession.Pilots.Add(new LobbyPilot(NetSession.Extra[2], 4, 0));
    }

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
        int three = Id(1);
        if (s.OwnSide != 0 || s.AwaitingSelection) return 0;
        // The first pick, swap and return use the same canvas gestures as the user's mouse.
        // The owed pick and redraft still exercise the pad path.
        if (_draft.Step is DraftStep.PickThree or DraftStep.Swap or DraftStep.Return)
        {
            int position = d.Place(three).Position;
            bool list = _draft.Step == DraftStep.PickThree, returning = _draft.Step == DraftStep.Return;
            int x = list ? 112 : 32, y = 50 + (list ? 12 * IndexIn(d, three) : 16 * position);
            int tx = returning ? 115 : 35, ty = returning ? 136 : 50 + (list ? 16 * FirstEmpty(d, 0) : 0);
            s.BeginGesture(x, y);
            bool accepted = s.MoveGesture(tx, ty);
            s.EndGesture(tx, ty);
            if (accepted)
            {
                _draft.Sent(NetSession.Client!.Lobby!.Revision, _frame, drag: true);
                NetSession.AddLog($"draft drag: {_draft.Step}");
            }
            return 0;
        }
        switch (_draft.Step)
        {
            case DraftStep.Offer:
                if (s.Offer == three) return PadBits.A;                                 // Да
                return Go(s, DraftScreen.Column.List, IndexIn(d, three)) ?? PadBits.Start;
            case DraftStep.Owed:
            case DraftStep.Redraft:
                if (!d.List.Contains((byte)three)) return 0;
                if (d.Turn != 0 && d.Owed(0) == 0) return 0;
                if (d.Selected(0) != three) return Go(s, DraftScreen.Column.List, IndexIn(d, three)) ?? PadBits.A;
                return Go(s, DraftScreen.Column.Left, FirstEmpty(d, 0)) ?? PadBits.A;
            case DraftStep.Reset:
                return Go(s, DraftScreen.Column.Items, 1) ?? PadBits.A;
            default:
                return 0;
        }
    }

    private static byte DraftWaited(DraftScreen s, LobbyState lobby)
    {
        // The last welcome can reach an extra client after the room's list reaches us.
        if (_draft.Step == DraftStep.Gather) ObserveDraft(lobby.Draft, s.PlayerId);
        if (!_draft.CanAct(s.Draft, lobby, _frame)) return 0;
        byte press = DraftPress(s);
        if ((press & PadBits.A) != 0) _draft.Sent(lobby.Revision, _frame, drag: false);
        return press;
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
        TeamSelectScreen.KitStage.Field or TeamSelectScreen.KitStage.Keeper when s.Kits is { } kits && kits.ShirtClashes(s.KitOf(0).For(s.StageOf(0) == TeamSelectScreen.KitStage.Keeper), lobby.Pick(1)) => PadBits.Right,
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
        if (TestBots && _botStep == 0) return s.Cursor == (int)LockerRoomScreen.Item.Players ? PadBits.A : PadBits.Up;
        if (_localTrack != null && lobby.Tracks[0] != _localTrack)
        {
            if (_musicRevision != lobby.Revision)
            {
                _musicRevision = lobby.Revision;
                NetSession.Client.Edit(MenuEditKind.Music, [0, 4, .. System.Text.Encoding.ASCII.GetBytes(_localTrack)]);
            }
            return 0;
        }
        return (byte)(play ? PadBits.A : PadBits.B);                                      // B puts the cursor on В игру
    }

    private static byte KitPress(KitScreen s, LobbyState lobby)
    {
        if (!s.Clash) { _changed |= _refused; return PadBits.B; }
        int target = KitPick.Clashes(KunioSession.SpriteImage!, s.Pick.Field, lobby.Pick(1)) ? 0 : 2;
        return (byte)(s.Item == target ? PadBits.Right : s.Item > target ? PadBits.Up : PadBits.Down);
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
        bool picks = _twoKit is { } twoKit && start.Pick(1) == twoKit && !KitPick.Clashes(image, start.Pick(0), start.Pick(1));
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

    private static int WaitingFrames;
    private static NetLockerView? _follower;
    private static bool _chatSent;

    public static void CheckRoom(Node lobby, Kunio.Game.Content.Text.Strings text)
    {
        ModFrame(lobby, text);
        if (NetSession.Extra.Count < 2) return;
        NetClient three = NetSession.Extra[1];
        if (!_chatSent && three.Lobby != null && RoomChatOverlay.Instance is { } chat && chat.IsNodeReady() && !PadReader.Blocked)
        {
            var viewport = lobby.GetViewport();
            viewport.PushInput(new InputEventKey { Pressed = true, PhysicalKeycode = (Key)0x60 });
            if (!PadReader.Blocked || viewport.GuiGetFocusOwner() is not LineEdit entry)
                throw new System.InvalidOperationException("Chat did not capture input.");
            entry.Text = "Привет из лобби";
            viewport.PushInput(new InputEventKey { Pressed = true, Keycode = Godot.Key.Enter });
            if (PadReader.Blocked) throw new System.InvalidOperationException("Chat held the pad after sending.");
            _chatSent = true;
        }
        if (three.Lobby?.Phase != LobbyPhase.Tactics || three.Preview is not { Page: LockerPage.Menu } preview) return;
        if (NetWaiting.Of(three, false) != NetWaiting.Kind.None) throw new System.InvalidOperationException("Teammate is waiting.");
        if (_follower == null)
        {
            _follower = new NetLockerView { Wishes = new NetWishes(three), Visible = false };
            lobby.AddChild(_follower);
            lobby.MoveChild(_follower, 0);
        }
        _follower.Wishes.Mirror.Sync(three, _follower.Screen, false);
        if (_follower.ReadPads || _follower.Locker.Cursor != preview.State[0] || _follower.Locker.Enabled.Count < 2)
            throw new System.InvalidOperationException("Teammate's locker is not following read-only.");
        WaitingFrames++;
    }

    // ---------------------------------------------------------------------------------------------------------------- E30.o

    private static Kunio.Game.Content.Text.Strings? _text;
    private static Kunio.Game.Content.Text.Strings Text => _text ??= ClientText.For(new SettingsStore().Load());

    private static void Save(UiScreenView view, string name)
    {
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is not { } dir) return;
        System.IO.Directory.CreateDirectory(dir);
        view.Redraw();
        view.SavePng(System.IO.Path.Combine(dir, name));
    }

    private static T? ChildOf<T>(Node parent) where T : Node
    {
        foreach (Node n in parent.GetChildren())
            if (n is T t && GodotObject.IsInstanceValid(t) && !t.IsQueuedForDeletion()) return t;
        return null;
    }

    private static void ResetE30o()
    {
        _matchFrames = _breakFrames = _resumedFrames = _presentAtResume = 0;
        _break = BreakStep.Play;
        _breakText = "break=WRONG no held break";
        _breakView = null;
        _breakInfo = null;
        _breakShot = _breakInfoOk = _voteShot = _voted = _voteSeen = _ownReady = _absentSeen = _watcherWaits = false;
        _twoSentAt = -1;
        _four = null;
        _modJoined = _modDone = _modShot = false;
        _modBot = null;
        _modDownload = null;
        _modChunks.Clear();
        _modView = null;
        _modFrames = _modDoneAt = 0;
        _modText = "mod=WRONG no ModList (the room offers no mods: run with --mods <empty folder>)";
        _info = null;
        _infoHandshake = null;
        _infoServer = -1;
        _infoCount = _watchFrames = 0;
        _infoRecord = null;
        _infoVersion = "";
        _watchView = null;
        _watchText = "watch=WRONG no RoomInfo of the match";
    }

    // ---- the room's mod: "modless" downloads it

    private static NetClient? _modBot;
    private static Kunio.Game.Net.Mods.ModDownload? _modDownload;
    private static readonly System.Collections.Generic.Queue<ModChunk> _modChunks = new();
    private static WaitingView? _modView;
    private static string? _modCache;
    private static bool _modJoined, _modDone, _modShot;
    private static int _modFrames, _modDoneAt;
    private static string _modText = "";

    // "modless" joins the Room as a spectator with the base pack's gameplay hash and pack list (a player whose mods folder lacks the room's
    // mods): the server's ModList starts its download, as NetSession.BeginDownload does for the own client (the smoke's other clients share
    // the own content and never download).
    private static void JoinModless()
    {
        _modJoined = true;
        if (KunioSession.Prg is not { } prg || RomPicker.PackPath is not { Length: > 0 } pack) { _modText = "mod=WRONG no base pack"; return; }
        Kunio.Game.Content.Packs.ResolvedContent plain = Kunio.Game.Content.Packs.ContentPack.LoadSet(pack);
        _modCache = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kunio-smoke-net-modcache-" + System.Guid.NewGuid().ToString("N"));
        NetClient bot = new NetClient(LiteNetTransport.Connect("127.0.0.1", _port, RoomKey.FromText(Key)), RoomKey.FromText(Key), Hello.CurrentGameVersion, "modless",
            System.Convert.FromHexString(plain.GameplayHash), plain.PackList, () => NetSession.Now,
            start => ClassicNetMatch.Create(prg, start.Config, start.Seed), role: HelloRole.Watch, platform: NetSession.Platform);
        bot.Log += line => NetSession.AddLog("modless: " + line);
        bot.Other += m =>
        {
            if (m is ModList list && _modDownload == null)
            {
                _modDownload = new Kunio.Game.Net.Mods.ModDownload(list, _modCache!, bot.Send);
                NetSession.AddLog($"modless: the room has {string.Join(",", list.Mods.Select(x => $"{x.Id}@{x.Version}"))}; {_modDownload.Total} bytes to download");
                _modDownload.Start();
            }
            else if (m is ModChunk chunk) _modChunks.Enqueue(chunk);
        };
        _modBot = bot;
        NetSession.AddLog($"modless: joins with {plain.PackList} only");
    }

    // Each lobby frame: the download on "modless"'s waiting screen (hidden under the lobby, one part taken every 4 frames so that the
    // progress line shows), then the room's content loaded and its hash sent; ok once the server lists it with the room's hash.
    private static void ModFrame(Node lobby, Kunio.Game.Content.Text.Strings text)
    {
        if (!_modJoined && NetSession.Client?.Lobby is { Phase: LobbyPhase.Room }) JoinModless();
        if (_modBot is not { } bot) return;
        bot.Tick(0);
        if (bot.Stage == NetClientStage.Closed) { _modText = "mod=WRONG closed: " + bot.CloseText; EndModless(); return; }
        _modFrames++;
        if (_modDownload is not { } d) return;
        if (d.Error != null) { _modText = "mod=WRONG " + d.Error; EndModless(); return; }
        if (!_modDone)
        {
            if (_modView == null)
            {
                if (bot.Lobby == null) return;
                _modView = NetWaiting.View(bot, NetWaiting.Kind.Mods, text);
                _modView.Visible = false;
                lobby.AddChild(_modView);
                lobby.MoveChild(_modView, 0);
                return;
            }
            if (!_modView.IsNodeReady()) return;
            NetWaiting.Fill(_modView, bot, NetWaiting.Kind.Mods, text);
            _modView.Progress = (d.Received, d.Total);                          // NetWaiting.Fill reads the own client's download
            if (!_modShot && (d.Received > 0 || d.Done))
            {
                _modShot = true;
                Save(_modView, "e30o-mod.png");
                NetSession.AddLog($"modless: on the waiting screen «{_modView.Message}», {d.Received} / {d.Total} bytes");
            }
            if (d.Done) { LoadRoomMods(bot, d); return; }
            if (_modFrames % 4 == 0 && _modChunks.Count > 0) d.OnChunk(_modChunks.Dequeue());
            return;
        }
        bool listed = false;
        foreach (PlayerEntry p in bot.Players?.Entries ?? new System.Collections.Generic.List<PlayerEntry>())
            if (p.PlayerId == bot.PlayerId) listed = p.Matches;
        if (listed && bot.SameGameplay && bot.Stage == NetClientStage.Lobby && NetWaiting.Of(bot, false) != NetWaiting.Kind.Mods)
        {
            _modText = $"mod=ok {d.Received}";
            NetSession.AddLog($"modless: back in the lobby ({bot.Lobby!.Phase}) with the room's hash after {_modFrames - _modDoneAt} frames");
            EndModless();
        }
        else if (_modFrames - _modDoneAt > 600)
        {
            _modText = $"mod=WRONG not placed: listed={listed} same={bot.SameGameplay} stage={bot.Stage}";
            EndModless();
        }
    }

    // The downloaded mods with the base pack, as NetSession.Finish loads them; the hash must be the room's.
    private static void LoadRoomMods(NetClient bot, Kunio.Game.Net.Mods.ModDownload d)
    {
        _modDone = true;
        _modDoneAt = _modFrames;
        _modView?.QueueFree();
        _modView = null;
        try
        {
            var content = Kunio.Game.Content.Packs.ContentPack.LoadSet(RomPicker.PackPath!, d.Folders.ToArray());
            string room = System.Convert.ToHexString(bot.Lobby!.GameplayHash);
            if (!string.Equals(room, content.GameplayHash, System.StringComparison.OrdinalIgnoreCase))
            {
                _modText = $"mod=WRONG hash {content.GameplayHash[..12]} not the room's {room[..12]}";
                EndModless();
                return;
            }
            bot.UpdateGameplay(System.Convert.FromHexString(content.GameplayHash), content.PackList);
            NetSession.AddLog($"modless: loaded {content.PackList} ({d.Received} bytes downloaded)");
        }
        catch (System.Exception e) when (e is Kunio.Game.Content.Packs.PackValidationException or System.IO.IOException or System.InvalidOperationException)
        {
            _modText = "mod=WRONG the room's mods do not load: " + e.Message;
            EndModless();
        }
    }

    private static void EndModless()
    {
        if (_modBot is { } bot) { bot.Quit(); bot.Dispose(); }
        _modBot = null;
        if (_modView != null && GodotObject.IsInstanceValid(_modView)) _modView.QueueFree();
        _modView = null;
        if (_modCache != null && System.IO.Directory.Exists(_modCache))
            try { System.IO.Directory.Delete(_modCache, true); } catch (System.IO.IOException) { }
        _modCache = null;
    }

    // ---- the Watch overlay of a floor-only client

    private static LiteNetTransport? _info;
    private static ClientHandshake? _infoHandshake;
    private static int _infoServer = -1, _infoCount, _watchFrames;
    private static RoomInfoRecord? _infoRecord;
    private static string _infoVersion = "";
    private static WaitingView? _watchView;
    private static string _watchText = "";

    /// <summary>The simulation version "info" says it runs (<c>--smoke-simulation n</c>, smoke only; default the current + 1: floor-only).</summary>
    public static ushort SmokeSimulation
    {
        get
        {
            string[] args = OS.GetCmdlineUserArgs();
            int at = System.Array.IndexOf(args, "--smoke-simulation");
            return at >= 0 && at + 1 < args.Length && ushort.TryParse(args[at + 1], out ushort v) ? v
                : (ushort)(Kunio.Game.Core.SimulationVersion.Current + 1);
        }
    }

    // "info" is a client of another simulation version (as an older or newer release would be): the handshake alone, then only the
    // frozen floor's messages (UpdateOffer, RoomInfo); NetClient has no simulation version to set, so the smoke drives the handshake.
    private static void JoinInfo()
    {
        ushort simulation = SmokeSimulation;
        LiteNetTransport t = LiteNetTransport.Connect("127.0.0.1", _port, RoomKey.FromText(Key));
        _info = t;
        t.Connected += peer =>
        {
            if (_infoServer >= 0) return;
            _infoServer = peer;
            _infoHandshake = new ClientHandshake(t, peer, RoomKey.FromText(Key), Hello.CurrentGameVersion, "info", () => NetSession.Now, null,
                HelloRole.Watch, simulation, NetSession.Platform);
            _infoHandshake.Begin();
        };
        t.Disconnected += (_, why) => NetSession.AddLog("info: disconnected: " + why);
        t.Received += (peer, _, data) =>
        {
            if (_infoHandshake is not { } h) return;
            if (h.OnReceived(peer, data.Span))
            {
                if (h.State == HandshakeState.Welcomed) NetSession.AddLog($"info: welcomed (simulation {simulation}, floor-only)");
                return;
            }
            if (h.State != HandshakeState.Welcomed) return;
            try
            {
                switch (MessageCodec.Read(data.Span))
                {
                    case RoomInfo info:
                        _infoRecord = RoomInfoRecord.Read(info);
                        _infoCount++;
                        break;
                    case UpdateOffer offer:
                        _infoVersion = offer.GameVersion;
                        break;
                }
            }
            catch (System.FormatException e) { NetSession.AddLog("info: malformed: " + e.Message); }
        };
    }

    // Each match frame: the Watch overlay (as LobbyScreen.FillWatch fills it) from the newest RoomInfo of the running match, hidden over
    // the match; after 30 frames a picture, the check (the room's name, the score) and "info" leaves.
    private static void WatchFrame(Node scene)
    {
        if (_info is not { } t) return;
        t.Poll();
        if (_infoHandshake is { State: HandshakeState.Failed } failed) { _watchText = "watch=WRONG handshake: " + failed.Failure; EndInfo(); return; }
        if (_infoRecord is not { Phase: LobbyPhase.Match, Score: { } score } r) return;
        if (_watchView == null)
        {
            _watchView = new WaitingView { Visible = false };
            FillWatch(_watchView, r);
            scene.AddChild(_watchView);
            return;
        }
        if (!_watchView.IsNodeReady()) return;
        FillWatch(_watchView, r);
        if (++_watchFrames < 30) return;
        Save(_watchView, "e30o-watch.png");
        System.Collections.Generic.IReadOnlyList<string> header = _watchView.Info?.Header ?? new System.Collections.Generic.List<string>();
        string scoreText = $"{score[0]}:{score[1]}";
        bool ok = header.Count >= 2 && header[0].StartsWith("smoke", System.StringComparison.Ordinal) && header[1].Contains(scoreText, System.StringComparison.Ordinal);
        if (KunioSession.Content?.Teams.Entries is { } teams && Team1 >= InfoSpectator.ClassicTeams)   // E30.u: the mod team by its own name
            ok &= header[1].EndsWith(" " + teams[Team1].Name(Text), System.StringComparison.Ordinal);
        ok &= _watchView is { Left: not null, Right: not null };
        // E30.u: the number of a mod team this client has under another name (another mods folder): no figures on that side.
        var (known, lacking) = InfoSpectator.Figures(new RoomInfoRecord { Teams = new[] { 0, InfoSpectator.ClassicTeams }, TeamNames = new[] { "", "not here" } });
        ok &= known != null && lacking == null;
        _watchView.SetFigures(known, lacking);
        Save(_watchView, "e30u-watch-lacks.png");
        _watchText = ok ? $"watch=ok {scoreText} infos={_infoCount}" : $"watch=WRONG header={string.Join(" | ", header)}";
        NetSession.AddLog($"info: Watch overlay «{_watchView.Message}» {string.Join(" | ", header)}");
        EndInfo();
    }

    private static void FillWatch(WaitingView view, RoomInfoRecord r)
    {
        view.Message = InfoSpectator.Message(r, Text, _infoVersion);
        view.Info = InfoSpectator.Info(r, Text, _infoVersion);
        var (left, right) = InfoSpectator.Figures(r);
        view.SetFigures(left, right);
    }

    private static void EndInfo()
    {
        if (_info is { } t)
        {
            if (_infoServer >= 0) t.Send(_infoServer, Channels.Reliable, MessageCodec.ToBytes(new Leave(CloseReason.Quit)));
            t.Poll();
            t.Dispose();
        }
        _info = null;
        if (_watchView != null && GodotObject.IsInstanceValid(_watchView)) _watchView.QueueFree();
        _watchView = null;
    }

    // ---- the held break with a dropped human

    private enum BreakStep { Play, Held, Resumed, Done }
    private static BreakStep _break;
    private static int _matchFrames, _breakFrames, _resumedFrames, _presentAtResume;
    private static NetClient? _four;
    private static WaitingView? _breakView;
    private static WaitingInfo? _breakInfo;
    private static bool _breakShot, _breakInfoOk, _voteShot, _voted, _voteSeen, _ownReady, _absentSeen, _watcherWaits;
    private static long _twoSentAt;
    private static string _breakText = "";

    private static bool InviteSmoke => System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_INVITE") == "1";
    private static int _invitedObject = -1;
    private static bool _accepted;

    private static void InviteWatcher()
    {
        if (_spectator is not { Lobby: { } state, Match: not null } watcher ||
            NetSession.Client is not { Lobby: { } lobby } captain || !lobby.CanInvite(watcher.PlayerId)) return;
        if (state.Invitation is { } seat)
        {
            _invitedObject = (seat.Team ^ state.Config.HostTeam) + 2 * seat.Position;
            if (seat.Accepted) { _accepted = true; return; }
            var answer = new SettingsMenuScreen(Text, new SettingsStore().Load(), PadBindings.Load(), [("", "Auto")], KunioSession.SpriteImage);
            answer.SeatChosen += data => watcher.Edit(MenuEditKind.SeatInvite, data);
            answer.ShowSeats(watcher);
            if (answer.Focused != answer.Rows["seatNo"]) throw new System.InvalidOperationException("Invitation must require explicit consent");
            answer.Rows["seatYes"].Activate();
        }
        else if (lobby.Invitation == null && !SettingsOverlay.IsOpen && _matchFrames % 12 == 0)
        {
            var overlay = SettingsOverlay.Instance!;
            overlay.Open();
            var view = overlay.View!;
            view.Live = false;
            view.Menu.Rows["seat"].Activate();
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } shots)
            {
                view.Redraw();
                view.SavePng(System.IO.Path.Combine(shots, "e47t-invite.png"));
            }
            view.Menu.Rows["seatSend"].Activate();
        }
    }

    private static void MatchFrame()
    {
        _matchFrames++;
        if ((Engine.GetMainLoop() as SceneTree)?.CurrentScene is not { } scene) return;
        if (_matchFrames == 120) _spectator?.Send(new RoomChat("Зритель в матче"));
        if (_matchFrames == 60) JoinInfo();
        WatchFrame(scene);
        if (_matchFrames == 160)
        {
            var viewport = scene.GetViewport();
            viewport.PushInput(new InputEventKey { Pressed = true, PhysicalKeycode = (Key)0x60 });
            if (!RoomChatOverlay.Active || !RoomChatOverlay.Instance!.HistoryText.Contains("Привет из лобби"))
                throw new System.InvalidOperationException("Lobby conversation lost on entering the match.");
            viewport.PushInput(new InputEventKey { Pressed = true, Keycode = Godot.Key.Escape });
            if (PadReader.Blocked || SettingsOverlay.IsOpen) throw new System.InvalidOperationException("Esc leaked out of chat.");
        }
        if (_matchFrames == 180) DropFour();
        if (InviteSmoke && _matchFrames > 240 && !_accepted) InviteWatcher();
        BreakFrame(scene);
    }

    // "four" (side 1, no captain) loses its connection: the transport closes without a Leave, so the server keeps its slot (§10).
    private static void DropFour()
    {
        NetClient? four = NetSession.Extra.FirstOrDefault(c => c.Name == "four");
        if (four == null) { _breakText = "break=WRONG no four to drop"; return; }
        NetSession.Extra.Remove(four);
        NetSession.Pilots.RemoveAll(p => p.Number == 4);
        four.Dispose();
        _four = four;
        NetSession.AddLog("smoke: four's connection dropped");
    }

    private static void BreakFrame(Node scene)
    {
        if (_four == null || NetSession.Client is not { Match: { } match } own) return;
        bool held = match.Session.InHeldBreak;
        var mix = scene.GetNodeOrNull<Audio.ApuPlayer>("Audio")?.Mix;
        if (held) _fallbacksAtBreak = mix?.DecoderFailures ?? 0;
        if (_localTrack != null && !held && own.Lobby?.MatchTrack == _localTrack && mix != null &&
            (InvalidNsf ? mix.DecoderFailures > _fallbacksAtBreak && !mix.Playing : mix.MixedTrack == _localTrack))
        {
            if (_break == BreakStep.Play) _playedFirstHalf = true;
            if (_break == BreakStep.Resumed) _playedSecondHalf = true;
        }
        switch (_break)
        {
            case BreakStep.Play:
                if (!held) return;
                _break = BreakStep.Held;
                NetSession.AddLog($"smoke: the held break at step {match.Session.Present}");
                return;
            case BreakStep.Held:
                if (!held)
                {
                    _break = BreakStep.Resumed;
                    _presentAtResume = match.Session.Present;
                    if (_breakView != null && GodotObject.IsInstanceValid(_breakView)) _breakView.QueueFree();
                    _breakView = null;
                    return;
                }
                _breakFrames++;
                _absentSeen |= BreakWait.Votes(own);
                WatcherWaits(scene);
                OwnCaptain(scene, own);
                TwoReadies();
                return;
            case BreakStep.Resumed:
                if (++_resumedFrames < 120) return;
                // Render callbacks can outnumber simulation steps many times over.
                // Give the second kickoff time to reach the field and the audio queue.
                if (_localTrack != null && !_playedSecondHalf && match.Session.Present - _presentAtResume < 120) return;
                bool on = match.Session.Present > _presentAtResume;
                bool ok = on && _breakShot && _breakInfoOk && _voteShot && _voteSeen && _absentSeen && _watcherWaits;
                _breakText = ok ? $"break=ok {_breakFrames}" : $"break=WRONG {BreakState()} resumed={on}";
                _break = BreakStep.Done;
                NetSession.SmokeSeconds = 1e-9;                                    // NetMatchRunner finishes on its next frame
                return;
        }
    }

    private static string BreakState() =>
        $"step={_break} frames={_breakFrames} absent={_absentSeen} watcher-waits={_watcherWaits} shot={_breakShot} captains={_breakInfoOk} " +
        $"own-ready={_ownReady} vote-shot={_voteShot} voted={_voted} vote-seen={_voteSeen}";

    // The spectator "watcher" has no vote: the waiting screen (NetMatchRunner's BreakScreen.Wait) with each captain's state under its
    // figures; a picture once the own captain is ready and "two" is still in the locker room.
    private static void WatcherWaits(Node scene)
    {
        if (_spectator is not { } w) return;
        if (_breakView == null)
        {
            _breakView = NetWaiting.View(w, NetWaiting.Kind.None, Text);
            _breakView.Visible = false;
            scene.AddChild(_breakView);
            return;
        }
        if (!_breakView.IsNodeReady()) return;
        int half = System.Math.Clamp(NetSession.Tap is { } tap ? new ClassicScoreboard(tap.Inner.Match.Ram).Half : 1, 1, 4);   // as NetMatchRunner.BreakHalf
        _breakInfo = BreakWait.Info(w, Text, half);
        _breakView.Info = _breakInfo;
        _watcherWaits = w.IsSpectator && !BreakWait.Votes(w);
        if (_breakShot || !_ownReady || _breakFrames < 30) return;
        _breakShot = true;
        Save(_breakView, "e30o-break.png");
        string ready = Text["net.break_ready"], locker = Text["net.break_locker"];
        bool Side(System.Collections.Generic.IReadOnlyList<string> s, string name, string state) => s.Count == 2 && s[0] == name + " *" && s[1] == state;
        _breakInfoOk = Side(_breakInfo.Left, "one", ready) && Side(_breakInfo.Right, "two", locker)
                       || Side(_breakInfo.Right, "one", ready) && Side(_breakInfo.Left, "two", locker);
        NetSession.AddLog($"smoke: watcher's waiting screen: {string.Join(" | ", _breakInfo.Header)}; " +
                          $"{string.Join(" ", _breakInfo.Left)} / {string.Join(" ", _breakInfo.Right)}");
    }

    // The own captain in the break's locker room: В игру (B puts the cursor on it, A); then, somebody being absent, the vote screen
    // (BreakWait): a picture and A on the vote ("go on"), once.
    private static void OwnCaptain(Node scene, NetClient own)
    {
        if (own.Lobby is not { } lobby || own.HumanNumber == 0) return;
        _ownReady = lobby.Slots[own.HumanNumber - 1].Ready;
        bool press = _breakFrames % 2 == 0;
        if (!_ownReady)
        {
            if (ChildOf<NetLockerView>(scene) is not { } locker || !locker.IsNodeReady()) return;
            Pressed[0] = locker.Locker.Cursor == (int)LockerRoomScreen.Item.Play ? PadBits.A : PadBits.B;
            locker.Screen.Update(press ? Pressed : Released);
            return;
        }
        if (ChildOf<RoomInfoView>(scene) is not { } vote || !vote.IsNodeReady() || vote.Info.Actions.Count == 0) return;
        if (!_voteShot)
        {
            _voteShot = true;
            Save(vote, "e30o-break-vote.png");
            return;
        }
        if (_voted)
        {
            string mine = Text.Format("net.break_my_vote", Text["net.break_go_on"]);
            _voteSeen |= vote.Info.Lines.Any(l => l.Text == mine);
            return;
        }
        if (vote.Info.Actions[vote.Info.Cursor].Id != BreakWait.Vote) { Pressed[0] = PadBits.Up; }
        else Pressed[0] = PadBits.A;
        vote.Screen.Update(press ? Pressed : Released);
        if (press && Pressed[0] == PadBits.A) _voted = true;
    }

    // "two" (side 1's captain, its side waits for "four") readies and votes to go on once the pictures are taken, again every 400 ms
    // until the break is over.
    private static void TwoReadies()
    {
        if (!_breakShot || !_voteSeen || NetSession.Extra.Count == 0) return;
        if (_twoSentAt >= 0 && NetSession.Now - _twoSentAt < NetWishes.Retry) return;
        _twoSentAt = NetSession.Now;
        NetClient two = NetSession.Extra[0];
        if (two.Lobby is not { } lobby || two.HumanNumber == 0) return;
        if (!lobby.Slots[two.HumanNumber - 1].Ready) two.Command(MatchCommands.EndBreak(lobby.Config));
        two.Command(MatchCommands.BreakVote(wait: false));
    }

    /// <summary>E22.f: the settings over the network match kept it running (null: not tried).</summary>
    public static bool? Esc;

    private static int _tabStep;
    public static void CheckPingSidebar(PingSidebar table, long frames)
    {
        if (frames < 12 || _tabStep >= 4) return;
        if (table.Visible != (_tabStep is 1 or 2))
            throw new System.InvalidOperationException($"Tab visibility at step {_tabStep}");
        if (_tabStep is 0 or 2)
        {
            Godot.Input.ParseInputEvent(new InputEventKey { Keycode = Godot.Key.Tab, PhysicalKeycode = Godot.Key.Tab, Pressed = _tabStep == 0 });
            Godot.Input.FlushBufferedEvents();
        }
        _tabStep++;
    }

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
        string seen = _draft.Trace;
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
        stats += _tabStep == 4 ? " tab=held" : " tab=WRONG";
        kitsOk &= _tabStep == 4;
        bool fillOk = Filled > 0 && Unfilled == 0;                                     // E22.n: the lobby's screens fill the lobby
        string fillText = $"fill={(fillOk ? "ok" : "WRONG")} {Filled}/{Unfilled}";
        string settingsText = $"settings={(_settingsOk ? "ok" : "WRONG")} {_settingsWant} min {_rateWant} fps";
        settingsText += $" home-rain={(_conditionsOk ? "ok" : "WRONG")}";
        stats += " " + kitText + " " + draftText + " " + fillText + " " + settingsText;
        if (TestBots)
        {
            var levels = NetSession.Client!.Lobby!.Config.BotLevels;
            int[] codes = Enumerable.Range(0, 6).Select(p => (int)levels.Code(0, p)).ToArray();
            settingsText += " position-bots=" + string.Join(",", codes);
            kitsOk &= codes.Contains(2) && codes.Count(v => v == 4) == 1;
        }
        kitsOk &= draftOk && fillOk && _settingsOk && _conditionsOk;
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
        bool chatOk = NetSession.Client!.Chat.Any(line => line.Text == "Привет из лобби")
            && NetSession.Extra.Any(c => c.Name == "three" && c.Chat.Any(line => line.Text == "Привет из лобби"))
            && NetSession.Client.Chat.Any(line => line.Sender == "watcher" && line.Text == "Зритель в матче");
        stats += $" chat={(chatOk ? "ok" : "WRONG")}";
        bool waitingOk = WaitingFrames > 0 && chatOk;
        string waitingText = $"waiting={(waitingOk ? "ok" : "WRONG")} {WaitingFrames}";
        stats += " " + waitingText;
        kitsOk &= waitingOk;
        if (!waitingOk) kitText = waitingText;
        if (_break is BreakStep.Play or BreakStep.Held && _four != null) _breakText = $"break=WRONG {BreakState()}";   // E30.o
        foreach (string e30o in new[] { _breakText, _modText, _watchText })
        {
            bool e30oOk = e30o.Contains("=ok", System.StringComparison.Ordinal);
            stats += " " + e30o;
            kitsOk &= e30oOk;
            if (!e30oOk) kitText = e30o;
        }
        EndModless();
        EndInfo();
        if (!_settingsOk || !_conditionsOk) kitText = settingsText;
        if (!fillOk) kitText = fillText;
        if (!draftOk) kitText = draftText;
        if (_localTrack != null)
        {
            string check = InvalidNsf ? "fallback-halves" : "nsf-halves";
            stats += $" {check}={_playedFirstHalf}/{_playedSecondHalf} since-resume={session?.Present - _presentAtResume} selected={own.Lobby?.MatchTrack == _localTrack}";
            if (!_playedFirstHalf || !_playedSecondHalf)
            {
                kitsOk = false;
                kitText = $"music check failed ({check})";
            }
        }
        bool ok = steps.Length >= 3 && bad < 0 && kitsOk;
        if (ok) GD.Print($"KUNIO SMOKE NETPLAY hashes-equal {stats}");
        else GD.PrintErr(bad >= 0
            ? $"KUNIO SMOKE NETPLAY FAILED: step {bad}: one {a[bad]:X16}, two {b[bad]:X16}, host {host[bad]:X16}; {stats}"
            : !kitsOk ? $"KUNIO SMOKE NETPLAY FAILED: {kitText}; {stats}"
            : $"KUNIO SMOKE NETPLAY FAILED: only {steps.Length} hashes to compare; {stats}");
        NetSession.SmokeSeconds = 0;
        if (ok && (System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_RETURN") == "1" ||
            System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_REMATCH") == "1" ||
                   System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_END_SERIES") == "1"))
        {
            CheckReturn(node.GetTree(), own, NetSession.Extra[0]);
            return;
        }
        EndRun(node.GetTree(), ok);
    }

    // After normal lockstep and break checks, have the guest propose a cancellation.
    // The host answers through the real overlay, then the lobby must offer conditions again.
    private static void CheckReturn(SceneTree tree, NetClient own, NetClient guest)
    {
        ulong deadline = Time.GetTicksMsec() + 15000;
        int first = own.HumanNumber, second = guest.HumanNumber;
        bool answered = false;
        bool restart = System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_REMATCH") == "1";
        bool finish = System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_END_SERIES") == "1";
        var action = finish ? ReturnAction.EndSeries : restart ? ReturnAction.Rematch : ReturnAction.Request;
        var before = own.Match;
        byte[] opening = (InviteSmoke ? own.Lobby!.Config : own.LastStart!.Config).ToBytes();
        guest.Edit(MenuEditKind.ReturnToTeams, (byte)action);
        tree.ProcessFrame += Check;
        void Check()
        {
            if (!answered && own.Lobby?.ReturnAskedBy == guest.PlayerId)
            {
                answered = true;
                var overlay = SettingsOverlay.Instance!;
                overlay.Open();
                var options = overlay.View!;
                options.Live = false;
                if (options.Menu.ReturnMode == SettingsMenuScreen.ReturnKind.Answer && options.Menu.Choice == action &&
                    options.Menu.Focused == options.Menu.Rows["keep"])
                    options.Menu.Rows["confirm"].Activate();
            }
            bool ok = answered && tree.CurrentScene is LobbyScreen { ShownView: NetRoomSettingsView } &&
                own.Lobby is { Phase: LobbyPhase.TeamSelect, Reselecting: true } lobby &&
                guest.Lobby?.Phase == LobbyPhase.TeamSelect && lobby.Series.Games == 0 &&
                own.HumanNumber == first && guest.HumanNumber == second && own.IsHost &&
                !SettingsOverlay.IsOpen && own.Match == null && guest.Match == null;
            if (finish)
                ok = answered && tree.CurrentScene is LobbyScreen && own.Lobby is { Phase: LobbyPhase.Room, Series.Games: 0 } &&
                    guest.Lobby?.Phase == LobbyPhase.Room && own.Match == null && guest.Match == null &&
                    !SettingsOverlay.IsOpen && !NetSession.CurrentReport && NetSession.Reports.Count == 0;
            if (restart)
                ok = answered && tree.CurrentScene is NetMatchRunner && own.Match != before &&
                    own.Match?.Session.ConfirmedSteps > 30 && guest.Match?.Session.ConfirmedSteps > 30 &&
                    own.LastStart!.Config.ToBytes().SequenceEqual(opening) && guest.LastStart!.Config.ToBytes().SequenceEqual(opening) &&
                    own.Lobby?.Series.Games == 0 && own.HumanNumber == first && guest.HumanNumber == second && !SettingsOverlay.IsOpen &&
                    (!InviteSmoke || _spectator is { IsSpectator: false, Match.Session.Human: > 0 });
            if (!ok && Time.GetTicksMsec() < deadline) return;
            tree.ProcessFrame -= Check;
            if (ok) GD.Print($"KUNIO SMOKE MATCH RETURN network ok restart={restart} finish={finish}");
            else GD.PrintErr($"KUNIO SMOKE MATCH RETURN FAILED answered={answered} phase={own.Lobby?.Phase}");
            EndRun(tree, ok);
        }
    }

    private static void EndRun(SceneTree tree, bool ok)
    {
        NetSession.Leave();
        if (_modDir != null)                                                            // E30.o: of a --mods folder only our "smoke"
            try { System.IO.Directory.Delete(_modDirIsArg ? System.IO.Path.Combine(_modDir, "smoke") : _modDir, true); } catch (System.IO.IOException) { }
        tree.Quit(ok ? 0 : 1);
    }
}
