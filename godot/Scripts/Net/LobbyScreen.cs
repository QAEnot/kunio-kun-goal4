using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Net;

/// <summary>
/// E5.m: the room before and between matches (NETPLAY.md §5), plain controls until the E14/E18 screens are driven by LobbyState: the
/// twelve human numbers (odd: side 1, even: side 2; empty = the AI) with their players, ready and captain marks and a Take button,
/// the players with their health (§10) and a warning when the gameplay hash differs, and the actions of the phase: ready, team pick
/// (captains), start (host), next game or end of series (host, after a match). It rebuilds itself on every LobbyState or Players.
/// <para>E22.l: otherwise (connecting, the match being set up, the result) <see cref="RoomInfoView"/> shows the room in the game's UI
/// kit: the room, the players, the host's next game / end of series and Выйти из комнаты.</para>
/// <para>E24.c: in the Room phase the captains' draft covers it (<see cref="NetDraftView"/>).</para>
/// <para>E5.s: there a Настройки матча button next to Leave opens the room's match settings (<see cref="NetRoomSettingsView"/>): the
/// host edits them, the others see them.</para>
/// <para>E20.l: in the Team select phase the game's team select screen covers it (<see cref="NetTeamSelectView"/>), with a Leave
/// button in the corner.</para>
/// <para>E20.m: in the Tactics phase the game's locker room covers it (<see cref="NetLockerView"/>, with Тактика and Форма as
/// <see cref="NetTacticsView"/> / <see cref="NetKitView"/>), the captain's wishes go out through <see cref="NetWishes"/>, and the host
/// starts the match once everybody is ready and the kits do not clash (as offline: the last captain's В игру starts it).</para>
/// <para>E30.d: the spectators (names, n / 16) on the info screen and the draft; В зрители / В список (LobbyRequest 11 / 12) next to
/// Leave on the game's screens and among the info screen's actions, disabled with the reason when the server would refuse it (В список
/// with another gameplay hash, В зрители for a player of the running match).</para>
/// <para>E30.h: the server's UpdateOffer (<see cref="NetSession.Update"/>) covers it as a dialog in the UI kit (each component ticked
/// with A, Скачать выбранное, Играть / Смотреть без обновления), the download as the waiting screen with its ball loader and progress
/// (Скрыть puts it away, the info screen's Обновление brings it back), then Перезапустить в версии X (disabled until the updater,
/// E30.i).</para>
/// <para>E30.j: a floor-only client (another protocol or simulation) that declined or could not take the update watches the room as an
/// info spectator: the waiting screen with the server's RoomInfo (<see cref="InfoSpectator"/>: teams, score, half, clock, names, phase)
/// instead of the info screen, Выйти из комнаты and Обновление до X (when the offer is hidden) in the corner.</para>
/// <para>E30.l: whoever only waits gets the waiting screen instead of the captains' screens (<see cref="NetWaiting"/>): not a captain in
/// Team select (readied at once here) and in the locker room (readied by <see cref="NetWishes"/>), the wait for the start, the room's
/// mod download with its progress; Leave and В зрители / В список stay in the corner.</para>
/// <para>E31.f: in the local debug room the screens are drawn and sent for <see cref="NetSession.Acting"/> (the captain the room waits
/// for); top right the button Управление: name (also Tab) switches to the other captain, Пинг и потери opens the bots' links
/// (<see cref="NetDebugLagView"/>).</para>
/// </summary>
public partial class LobbyScreen : Control
{
    public const string ScenePath = "res://Scenes/Lobby.tscn";

    private Strings _text = null!;
    private NetClient? _client;
    private NetClient _act = null!;                                             // E31.f: whom the screens act for (else _client)
    private readonly Dictionary<NetClient, NetWishes> _allWishes = new();
    private GameButton? _actButton, _lagButton;
    private bool _lagOpen;
    private bool _reportShown, _viewingHighlights;
    private bool _dirty = true, _leaving, _shot, _lockerShot, _refusedShot, _draftShot, _infoShot;

    // E20.l/E20.m: the game's screen over the lobby, by phase.
    private enum Overlay { None, Draft, Coop, Career, Teams, Locker, Kit, Tactics, Settings, Bots, Music, Update, Download, Watch, Wait, Lag }
    private Overlay _shown = (Overlay)(-1), _tacticsScreen = Overlay.Locker, _roomScreen = Overlay.Draft;
    private UiScreenView? _overlay;
    private RoomInfoView? _info, _updateInfo;
    private GameButton? _overlayLeave, _settingsButton, _careerButton, _roleButton, _hideButton, _openUpdateButton;
    private RoomInfoRecord? _roomInfoShown;
    private (UpdateFlow?, bool, UpdateFlow.Step) _updateSeen;
    private NetWishes? _wishes;
    private bool _following;
    private int _startOn = -1;

    // E30.l: what this client waits for on the waiting screen, and the figures it was made with (a change makes it again).
    private NetWaiting.Kind _waitKind;
    // A settings retry belongs to exactly one actor, phase and game. Never let a
    // delayed owner edit cross into the new captain's turn, or vice versa.
    private const int SettingsTries = 20;
    private (NetClient Actor, LobbyPhase Phase, int Game, MatchConfig Config, int Interval)? _pendingSettings;
    private LobbyState? _checkedConditions;
    private bool _canSetConditions, _offeredConditions;
    private int _settingsSentOn = -1, _settingsTries;

    public override void _Ready()
    {
        _text = ClientText.For(new SettingsStore().Load());
        _client = NetSession.Client;
        if (_client == null) { GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, JoinScreen.ScenePath); _leaving = true; return; }
        _act = NetSession.Acting!;
        PingSidebar.Attach(this, _client, _text);
        _client.LobbyChanged += MarkDirty;
        _client.Other += InviteReply;
        RoomChatOverlay.Install(GetTree(), _client, _text);
        AddChild(NoticeBanner.For(_client, _text));                                     // E29.i
        if (NetSession.SmokeSeconds > 0 && NetSession.Pilots.Count == 0) NetSmoke.AddPilots();
    }

    public override void _ExitTree()
    {
        if (_share != null) _share.Hide();
        if (_client != null)
        {
            _client.LobbyChanged -= MarkDirty;
            _client.Other -= InviteReply;
        }
    }

    private void MarkDirty() => _dirty = true;

    public override void _Process(double delta)
    {
        if (_leaving || _client == null) return;
        NetSession.Tick(0);
        if (_client.Stage == NetClientStage.Closed)
        {
            _leaving = true;
            const string prefix = "disconnected: ";
            string why = _client.CloseText ?? "";
            if (NetSession.Mednafen && why.StartsWith(prefix + "net.med.", System.StringComparison.Ordinal))
                JoinScreen.Notice = _text.Get(why[prefix.Length..]);
            else if (why.StartsWith(prefix + "DTLS failed:", System.StringComparison.Ordinal))
                JoinScreen.Notice = _text[NetSession.ShareTicket ? "invite.unavailable" : "net.connect_failed"];
            else JoinScreen.Notice = _text.Format("net.closed", _client.CloseReason switch
            {
                CloseReason.Banned => _text.Get("net.reason.banned"),
                CloseReason.ServerShutdown when NetSession.Mednafen => _text.Get("net.med.left"),
                CloseReason.ServerShutdown => _text["net.reason.shutdown"],
                CloseReason.VersionMismatch or CloseReason.StartMismatch or CloseReason.PackMismatch => _text["net.reason.match"],
                CloseReason.BadKey => _text["net.reason.key"],
                CloseReason.Full => _text["net.reason.full"],
                CloseReason.Desync => _text["net.reason.desync"],
                CloseReason.Locked => _text.Get("net.reason.locked"),
                _ => why,
            });
            NetSession.Leave();
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, JoinScreen.ScenePath);
            return;
        }
        if (_client.Stage == NetClientStage.Match && NetSession.Tap != null)
        {
            _leaving = true;
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, NetMatchRunner.ScenePath);
            return;
        }
        // The host can return to the draft while a guest finishes the montage.
        // Keep pumping the connection above and switch immediately for a new match.
        if (_viewingHighlights) return;
        if (!ReferenceEquals(_act, NetSession.Acting))                             // E31.f: the screens again, for the other captain
        {
            _act = NetSession.Acting!;
            _shown = (Overlay)(-1);
            _tacticsScreen = Overlay.Locker;
            _roomScreen = Overlay.Draft;
            _checkedConditions = null;
            _canSetConditions = _offeredConditions = false;
        }
        LobbyPhase? phase = _act.Lobby?.Phase;
        if (phase != LobbyPhase.Tactics) { _tacticsScreen = Overlay.Locker; _wishes = null; _allWishes.Clear(); }
        else if (_allWishes.TryGetValue(_act, out NetWishes? known)) _wishes = known;
        else _allWishes[_act] = _wishes = new NetWishes(_act);
        if (NetSession.DebugRoom == null || phase is not (LobbyPhase.Room or LobbyPhase.TeamSelect or LobbyPhase.Tactics)) _lagOpen = false;
        if (!ReferenceEquals(_checkedConditions, _act.Lobby))
        {
            _checkedConditions = _act.Lobby;
            _canSetConditions = _checkedConditions?.CanEditConditions(_act.PlayerId) == true;
            if (phase != LobbyPhase.TeamSelect) _offeredConditions = false;
            if (phase != LobbyPhase.Room && !_canSetConditions) _roomScreen = Overlay.Draft;
            if (_canSetConditions && !_offeredConditions)
            {
                // A captain gets a turn before the first pick of each match.
                _offeredConditions = true;
                _roomScreen = Overlay.Settings;
                if (_shown == Overlay.Settings) _shown = (Overlay)(-1);
            }
        }
        if (NetSession.SmokeSeconds > 0 && NetSmoke.WantsSettings(_client)) OpenSettings();   // E5.s
        UpdateFlow? update = NetSession.Update;                                    // E30.h: the offer over everything
        if ((update, update?.Hidden ?? false, update?.Now ?? default) != _updateSeen)
        {
            _updateSeen = (update, update?.Hidden ?? false, update?.Now ?? default);
            _dirty = true;                                                          // the info screen's Обновление action
        }
        NetWaiting.Kind wait = NetWaiting.Of(_act, NetSession.Download != null);   // E30.l: who only waits
        _waitKind = wait;
        bool follow = phase == LobbyPhase.Tactics && wait == NetWaiting.Kind.None && !NetWaiting.IsCaptain(_act, _act.Lobby!);
        if (follow != _following)
        {
            _following = follow;
            _shown = (Overlay)(-1);
            _tacticsScreen = Overlay.Locker;
        }
        if (follow) _tacticsScreen = _act.Preview?.Page switch
        {
            LockerPage.Tactics => Overlay.Tactics,
            LockerPage.Kit => Overlay.Kit,
            LockerPage.Music => Overlay.Music,
            _ => Overlay.Locker,
        };
        ShowOverlay(update is { Hidden: false } ? (update.Now == UpdateFlow.Step.Downloading ? Overlay.Download : Overlay.Update)
            : _lagOpen ? Overlay.Lag                                               // E31.f: the bots' links
            : wait != NetWaiting.Kind.None ? Overlay.Wait : phase switch
        {
            LobbyPhase.Room => _roomScreen == Overlay.Draft && _act.Lobby?.Career != null ? Overlay.Coop : _roomScreen,                                        // E24.c: the captains' draft; E5.s: or the settings
            LobbyPhase.TeamSelect => _canSetConditions && _roomScreen == Overlay.Settings ? Overlay.Settings : Overlay.Teams,
            LobbyPhase.Tactics => _tacticsScreen,
            _ => _client.Lobby == null && update is { Optional: false } ? Overlay.Watch : Overlay.None,   // E30.j: an info spectator
        });
        if (_shown == Overlay.Watch && _overlay is WaitingView watch && !ReferenceEquals(_roomInfoShown, NetSession.RoomInfo)) FillWatch(watch);
        if (_updateInfo != null && update != null) FillUpdate(_updateInfo.Info, update);
        if (UpdateReleaseSmoke.On) UpdateReleaseSmoke.Lobby(_client, update, _overlay, _updateInfo, ChooseUpdate);   // E30.p: test-only
        if (_shown == Overlay.Download && _overlay is WaitingView waiting && update?.Downloader is { } download) waiting.Progress = download.Progress;
        if (_shown == Overlay.Wait && _overlay is WaitingView waits) NetWaiting.Fill(waits, _act, wait, _text);
        if (_wishes != null && _overlay != null && _shown is Overlay.Locker or Overlay.Tactics or Overlay.Kit or Overlay.Music)
            _wishes.Mirror.Sync(_act, _overlay.Screen, !_following);
        if (NetSession.SmokeSeconds > 0) NetSmoke.CheckRoom(this, _text);
        ShowHideButton(_shown == Overlay.Download);
        ShowOpenUpdateButton(_shown == Overlay.Watch && update is { Hidden: true });
        if (NetSession.SmokeSeconds > 0 && _overlay != null && _info == null && _client.Lobby is { } now) NetSmoke.Drive(_overlay, now);
        if (NetSession.SmokeSeconds > 0 && _overlay is { } shown && shown.IsNodeReady() && Size.X > 0)
        {
            if (shown.Size == Size) NetSmoke.Filled++; else NetSmoke.Unfilled++;   // E22.n
        }
        foreach (NetWishes wishes in _allWishes.Values) wishes.Tick();
        SendSettings();
        if (_overlay is NetTeamSelectView teams) teams.WaitingForSettings = _pendingSettings != null;
        StartWhenReady();
        if (_reportShown != NetSession.CurrentReport)
        {
            _reportShown = NetSession.CurrentReport;
            _dirty = true;
        }
        if (_dirty) { _dirty = false; Rebuild(); }
        _info?.Info.SetLog(NetSession.Log);
        ShowCareerButton();
        ShowRoleButton();
        ShowDebugButtons();
        ShowInvites();
        LayoutActions();
    }

    /// <summary>E31.f: the game's screen over the lobby now (the debug smoke presses its pads).</summary>
    public UiScreenView? ShownView => _overlay;

    /// <summary>E31.f: opens the bots' ping, jitter and loss (the button; the debug smoke).</summary>
    public void OpenLag() => _lagOpen = NetSession.DebugRoom != null;

    // E31.f: Tab: the control goes to the other captain (before Godot moves the focus between the buttons).
    public override void _Input(InputEvent e)
    {
        if (RoomChatOverlay.Active) return;
        if (_inviteButton is { Visible: true } && e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F6 })
        {
            GetViewport().SetInputAsHandled();
            ShowShareDialog();
            return;
        }
        if (NetSession.DebugRoom == null || e is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab }) return;
        GetViewport().SetInputAsHandled();
        NetSession.NextActing();
    }

    // E31.f: top right in the debug room: whom the player acts for (or how many bots have joined), and the bots' links.
    private void LayoutActions()
    {
        if (_overlay == null) return;
        float x = 6, y = 5;
        foreach (var child in GetChildren())
        {
            if (child is not GameButton button || !button.Visible || button.IsQueuedForDeletion()) continue;
            var size = button.GetCombinedMinimumSize();
            float k = Math.Min(1, Math.Max(1, Size.X - 12) / Math.Max(1, size.X));
            if (x > 6 && x + size.X * k > Size.X - 6) { x = 6; y += 36; }
            button.Scale = Vector2.One * k;
            button.Position = new Vector2(x, y);
            x += size.X * k + 5;
        }
        _overlay.ReserveTop(x > 6 ? (int)y + 36 : 0);
    }

    private void ShowDebugButtons()
    {
        if (NetSession.DebugRoom == null || _overlayLeave == null || _info != null)
        {
            _actButton?.QueueFree();
            _lagButton?.QueueFree();
            _actButton = _lagButton = null;
            return;
        }
        if (_actButton == null)
        {
            _actButton = new GameButton { FocusMode = FocusModeEnum.None };
            _actButton.Pressed += NetSession.NextActing;
            AddChild(_actButton);
            _lagButton = new GameButton { Caption = _text["net.debug.lag"], FocusMode = FocusModeEnum.None };
            _lagButton.Pressed += () => _lagOpen = !_lagOpen;
            AddChild(_lagButton);
        }
        int joined = NetSession.Bots.Count(b => b.Client?.Lobby != null);
        _actButton.Caption = joined < NetSession.Bots.Count ? _text.Format("net.debug.joining", joined, NetSession.Bots.Count)
            : _text.Format("net.debug.acting", _act.Name);
        MoveChild(_actButton, -1);
        MoveChild(_lagButton!, -1);
    }

    /// <summary>E30.d: the role switch of this client now: the action (11 В зрители or 12 В список), its label and why it is refused
    /// ("" when allowed). Null before the lobby.</summary>
    public static (LobbyAction Action, string Label, string Reason)? RoleSwitch(NetClient c, Strings text)
    {
        if (c.Lobby is not { } lobby || c.Players == null) return null;
        if (c.IsSpectator)
            return (LobbyAction.ToList, text["net.to_list"], c.SameGameplay ? "" : text["net.to_list.other_pack"]);
        bool plays = c.HumanNumber != 0 && lobby.Phase is LobbyPhase.Match or LobbyPhase.Result;
        return (LobbyAction.ToSpectators, text["net.to_spectators"], plays ? text["net.to_spectators.in_match"] : "");
    }

    // E30.d: В зрители / В список right of Leave (and Настройки матча) on the game's screens; disabled with the reason in a tooltip.
    private void ShowRoleButton()
    {
        bool show = _overlayLeave != null && _client != null && RoleSwitch(_client, _text) is not null;
        if (!show)
        {
            _roleButton?.QueueFree();
            _roleButton = null;
            return;
        }
        var (_, label, reason) = RoleSwitch(_client!, _text)!.Value;
        if (_roleButton == null)
        {
            _roleButton = new GameButton();
            _roleButton.Pressed += SwitchRole;
            AddChild(_roleButton);
        }
        _roleButton.Caption = label;
        _roleButton.Disabled = reason.Length > 0;
        _roleButton.TooltipText = reason;
        MoveChild(_roleButton, -1);
    }

    private void SwitchRole()
    {
        if (_client is not { } c || RoleSwitch(c, _text) is not { Reason.Length: 0 } role) return;
        NetSession.AddLog($"role: {role.Action}");
        c.Request(role.Action);
    }

    // E20.l/E20.m: the game's screen for the phase over the lobby (a Leave button in the corner).
    private void ShowOverlay(Overlay want)
    {
        if (want != _shown)
        {
            _overlay?.QueueFree();
            _overlay = null;
            _info = null;
            _updateInfo = null;
            _shown = want;
            switch (want)
            {
                case Overlay.Career:
                case Overlay.None:
                    _overlay = _info = new RoomInfoView();                          // E22.l: the room in the UI kit
                    _info.Chosen += Choose;
                    _dirty = true;
                    break;
                case Overlay.Coop:
                    _overlay = new CoopView { OpenSeason = OpenCareer };
                    break;
                case Overlay.Draft:
                    var draft = new NetDraftView();
                    draft.OpenCareer += OpenCareer;
                    _overlay = draft;
                    break;
                case Overlay.Update:                                                // E30.h: the offer
                    _overlay = _updateInfo = new RoomInfoView();
                    _updateInfo.Chosen += ChooseUpdate;
                    break;
                case Overlay.Download:                                              // E30.h: the ball loader with the progress
                    _overlay = new WaitingView
                    {
                        Message = _text.Format("net.update.downloading", NetSession.Update?.Version ?? ""),
                        Progress = NetSession.Update?.Downloader?.Progress,
                    };
                    break;
                case Overlay.Wait:                                                  // E30.l: who only waits
                    _overlay = NetWaiting.View(_act, _waitKind, _text);
                    break;
                case Overlay.Lag:                                                   // E31.f
                    var lag = new NetDebugLagView();
                    lag.Close += () => _lagOpen = false;
                    _overlay = lag;
                    break;
                case Overlay.Watch:                                                 // E30.j: the info spectator's waiting screen
                    var watch = new WaitingView();
                    FillWatch(watch);
                    _overlay = watch;
                    break;
                case Overlay.Settings:
                    var room = new NetRoomSettingsView();
                    room.Close += () => _roomScreen = Overlay.Draft;
                    room.Save += (config, interval) =>
                    {
                        if (_act.Lobby is not { } current) return;
                        _pendingSettings = (_act, current.Phase, current.Series.Games, config, interval);
                        _settingsSentOn = -1;
                        _settingsTries = 0;
                    };
                    _overlay = room;
                    break;
                case Overlay.Teams:
                    _overlay = new NetTeamSelectView();
                    break;
                case Overlay.Locker:
                    var locker = new NetLockerView { Wishes = _wishes! };
                    locker.Open += item => _tacticsScreen = item switch
                    {
                        LockerRoomScreen.Item.Players => Overlay.Bots,
                        LockerRoomScreen.Item.Kit => Overlay.Kit,
                        LockerRoomScreen.Item.Music => Overlay.Music,                   // E25.s
                        _ => Overlay.Tactics,
                    };
                    _overlay = locker;
                    break;
                case Overlay.Bots:
                    var bots = new NetBotsView { Wishes = _wishes! };
                    bots.Close += () => _tacticsScreen = Overlay.Locker;
                    _overlay = bots;
                    break;
                case Overlay.Music:
                    var music = new NetMusicView { Wishes = _wishes! };
                    music.Close += () => _tacticsScreen = Overlay.Locker;
                    _overlay = music;
                    break;
                case Overlay.Kit:
                    var kit = new NetKitView { Wishes = _wishes! };
                    kit.Close += () => _tacticsScreen = Overlay.Locker;
                    _overlay = kit;
                    break;
                case Overlay.Tactics:
                    var tactics = new NetTacticsView { Wishes = _wishes! };
                    tactics.Close += () => _tacticsScreen = Overlay.Locker;
                    _overlay = tactics;
                    break;
            }
            if (_following && want is Overlay.Locker or Overlay.Tactics or Overlay.Kit or Overlay.Music) _overlay!.ReadPads = false;
            if (NetSession.SmokeSeconds > 0 && _info == null) _overlay!.ReadPads = false;   // E20.n: the smoke presses the pads (NetSmoke.Drive)
            AddChild(_overlay);
            // Waiting screens and the non-captain locker deliberately ignore pads.
            if (_overlay is WaitingView) Audio.MenuMusic.TitleOrMenu(this, title: false);
            else if (_overlay is NetLockerView { ReadPads: false })
                Audio.MenuMusic.Want(this, Audio.MenuMusic.Menu, Audio.Soundtrack.Assigned("locker"));
            if (_overlay is NetDraftView or CoopView or NetLockerView)
                _overlay.Screen.Elements.Add(new NetWaiting.Hint(_act, _overlay.Screen));
            if (_info != null)
            {
                _overlayLeave?.QueueFree();                                         // Выйти из комнаты is one of its actions
                _overlayLeave = null;
            }
            else
            {
                if (_overlayLeave == null)
                {
                    _overlayLeave = new GameButton { Caption = _text["net.leave_room"], Position = new Vector2(8, 8) };
                    _overlayLeave.Pressed += LeaveRoom;
                    AddChild(_overlayLeave);
                }
                MoveChild(_overlayLeave, -1);
                NetSession.AddLog($"{want} on the game's screen");
            }
            if (want != Overlay.Draft) ShowSettingsButton(false);
        }
        // Welcome can precede the first LobbyState by several frames without a LobbyChanged event.
        // Never cover an update decision or an existing waiting screen.
        if (_info != null)
        {
            string? message = _client!.Lobby != null || NetSession.Update != null ? null
                : _text[NetSession.Migrating ? "net.med.migrating"
                    : _client.Stage != NetClientStage.Connecting ? "net.waiting_lobby"
                    : NetSession.LastRoom != null ? "net.rejoining"
                    : NetSession.Host != null ? "net.creating" : "net.connecting"];
            _info.SetBusy(message, LeaveRoom);
        }
        Screenshots();
    }

    // E30.h: Скрыть right of Leave while the download is shown: the room's own screens come back, the download goes on.
    private void ShowHideButton(bool show)
    {
        if (!show || _overlayLeave == null)
        {
            _hideButton?.QueueFree();
            _hideButton = null;
            return;
        }
        if (_hideButton == null)
        {
            _hideButton = new GameButton { Caption = _text["net.update.hide"] };
            _hideButton.Pressed += () => { if (NetSession.Update is { } u) u.Hidden = true; };
            AddChild(_hideButton);
        }
        MoveChild(_hideButton, -1);
    }

    // E30.j: Обновление до X right of Leave on the info spectator's waiting screen, when the offer was put away (declined or hidden).
    private void ShowOpenUpdateButton(bool show)
    {
        if (!show || _overlayLeave == null || NetSession.Update is not { } u)
        {
            _openUpdateButton?.QueueFree();
            _openUpdateButton = null;
            return;
        }
        if (_openUpdateButton == null)
        {
            _openUpdateButton = new GameButton { Caption = _text.Format("net.update.open", u.Version) };
            _openUpdateButton.Pressed += () => { if (NetSession.Update is { } offer) offer.Hidden = false; };
            AddChild(_openUpdateButton);
        }
        MoveChild(_openUpdateButton, -1);
    }

    // E30.j: the room's RoomInfo on the waiting screen (before the first one: the version note alone).
    private void FillWatch(WaitingView view)
    {
        RoomInfoRecord? r = NetSession.RoomInfo;
        _roomInfoShown = r;
        string version = NetSession.Update?.Offer.GameVersion ?? "";
        view.Message = InfoSpectator.Message(r, _text, version);
        view.Info = r != null ? InfoSpectator.Info(r, _text, version) : null;
        var (left, right) = InfoSpectator.Figures(r);                               // E30.u
        view.SetFigures(left, right);
    }

    /// <summary>E30.h: the offer dialog's lines and actions for <paramref name="u"/> now (static for a test or a screenshot).</summary>
    public static (string Title, List<RoomInfoScreen.Line> Lines, List<(string, string)> Actions) UpdateDialog(UpdateFlow u, Strings text)
    {
        var lines = new List<RoomInfoScreen.Line>();
        var actions = new List<(string, string)>();
        string version = u.Version;
        lines.Add(new(text.Format("net.update.versions", u.Offer.GameVersion, Hello.CurrentGameVersion), UiColors.Other));
        lines.Add(new(text[u.Optional ? "net.update.optional" : u.Offer.CanWatchFully ? "net.update.needed_watch" : "net.update.needed_info"],
            u.Optional ? UiColors.Other : UiColors.Used));
        if (u.Offer.Packages.Count == 0) lines.Add(new(text["net.update.none"], UiColors.Used));
        for (int i = 0; i < u.Offer.Packages.Count; i++)
            if (u.IsPresent(i)) lines.Add(new(text.Format("net.update.have", UpdateFlow.Label(text, u.Offer.Packages[i]), u.Offer.Packages[i].Version), UiColors.Dim));
        bool choosing = u.Now is UpdateFlow.Step.Offered or UpdateFlow.Step.Failed or UpdateFlow.Step.Declined;
        if (u.Now == UpdateFlow.Step.Staged) lines.Add(new(text.Format("net.update.staged", version), UiColors.Other));
        if (u.Now == UpdateFlow.Step.Failed) lines.Add(new(u.FailureText(text), UiColors.Used));
        if (u.Present is { } present)
        {
            if (!present.Staged) lines.Add(new(text.Format("net.update.installed", present.Manifest.Version), UiColors.Other));
            string start = text.Format(present.Staged ? "net.update.restart" : "net.update.launch", present.Manifest.Version);
            if (UpdateLauncher.Available) actions.Add(("restart", start));
            else
            {
                lines.Add(new(start, UiColors.Dim));                               // E30.i: the updater starts it
                lines.Add(new(text["net.update.later"], UiColors.Used));
            }
        }
        string? cannot = u.Offer.Packages.Count > 0 && choosing ? u.CannotDownload(text) : null;
        if (cannot != null) lines.Add(new(cannot, UiColors.Used));
        if (choosing)
        {
            IReadOnlyDictionary<int, long>? sizes = u.Sizes();                      // E30.r: what will travel, not the whole packages
            if (sizes != null && u.AnyTicked)
                lines.Add(new(text.Format("net.update.travels", UpdateFlow.Mib(sizes.Where(s => u.Ticked(s.Key)).Sum(s => s.Value))), UiColors.Other));
            else if (u.Estimate is { Ready: false, Error: null }) lines.Add(new(text["net.update.measuring"], UiColors.Dim));
            for (int i = 0; i < u.Offer.Packages.Count; i++)
            {
                if (u.IsPresent(i)) continue;
                PackageOffer p = u.Offer.Packages[i];
                actions.Add(($"pkg:{i}", $"{(u.Ticked(i) ? "*" : "·")} {UpdateFlow.Label(text, p)}"
                    + (sizes != null && sizes.TryGetValue(i, out long size) ? $" {UpdateFlow.Mib(size)} МБ" : "")));
            }
            if (cannot == null && u.AnyTicked) actions.Add(("get", u.GetLabel(text)));
        }
        if (u.Now != UpdateFlow.Step.Staged) actions.Add(("decline", text[u.Optional ? "net.update.decline_play" : "net.update.decline_watch"]));
        else actions.Add(("close", text["net.update.close"]));
        return (text["net.update.title"], lines, actions);
    }

    private void FillUpdate(RoomInfoScreen info, UpdateFlow u)
    {
        var (title, lines, actions) = UpdateDialog(u, _text);
        info.Title = title;
        info.Set(lines, actions);
        info.SetLog(NetSession.Log);
    }

    private async void ChooseUpdate(string id)
    {
        if (NetSession.Update is not { } u) return;
        if (id.StartsWith("pkg:", System.StringComparison.Ordinal) && int.TryParse(id[4..], out int i)) u.Toggle(i);
        else if (id == "get") u.Accept(_text);
        else if (id == "decline") u.Decline();
        else if (id == "close") u.Hidden = true;
        else if (id == "restart" && u.Present is { } present && _updateInfo is { Busy: false } dialog)
            await UpdateLauncher.Restart(dialog, present, NetSession.JoinedAddress ?? "");
    }

    /// <summary>E5.s: opens the room's match settings (the button; the smoke).</summary>
    public void OpenSettings()
    {
        if (_act.Lobby?.Phase == LobbyPhase.Room || _canSetConditions) _roomScreen = Overlay.Settings;
    }

    private void OpenCareer() => _roomScreen = Overlay.Career;

    private void ShowCareerButton()
    {
        if (_shown == Overlay.Coop && _settingsButton == null) ShowSettingsButton(true);
        if (_shown == Overlay.Teams && _canSetConditions != (_settingsButton != null))
            ShowSettingsButton(_canSetConditions);
        if (_shown != Overlay.Draft || _client?.Lobby == null || _overlayLeave == null)
        {
            _careerButton?.QueueFree();
            _careerButton = null;
            return;
        }
        bool active = _client.Lobby.Career != null;
        if (active == (_settingsButton != null)) ShowSettingsButton(!active);
        if (_careerButton == null)
        {
            _careerButton = new GameButton { Caption = _text["net.career.title"], TooltipText = "SELECT", FocusMode = FocusModeEnum.None };
            _careerButton.Pressed += OpenCareer;
            AddChild(_careerButton);
        }
        MoveChild(_careerButton, -1);
    }

    private void CareerMenu(RoomInfoScreen info, LobbyState lobby, bool host)
    {
        var lines = new List<RoomInfoScreen.Line>();
        var actions = new List<(string, string)>();
        info.Title = _text["net.career.title"];
        bool result = lobby.Phase == LobbyPhase.Result;
        if (lobby.Career is not { } season)
        {
            lines.Add(new(_text["net.career.about"], UiColors.Text));
            lines.Add(new(_text["career.intro"], UiColors.Other));
            lines.Add(new(_text["net.career.rules"], UiColors.Other));
            lines.Add(new(_text[NetSession.DebugRoom != null ? "net.career.session" : "net.career.resume"], UiColors.Other));
            if (host) actions.Add(("enterCareer", _text["net.career.play"]));
            else lines.Add(new(_text["net.settings.host_only"], UiColors.Used));
        }
        else
        {
            if (result)
            {
                string team = _text["team." + lobby.Config.Team(1)];
                lines.Add(new(_text.Format("net.career.result", season.LastGoals, season.LastAgainst, team), UiColors.Text));
            }
            lines.Add(new(_text.Format("net.career.standings", season.Wins, ClassicCareer.RequiredWins,
                season.Points, ClassicCareer.RequiredPoints), UiColors.Other));
            if (season.End == CareerEnd.None)
            {
                lines.Add(new(_text[season.Round < 0 ? "career.league" : $"career.round{season.Round}"], UiColors.Tab));
                lines.Add(new(_text["career.rival"] + " — " + _text["team." + season.Rival], UiColors.Text));
                if (season.Round < 0)
                    lines.Add(new(_text.Format("net.career.fixture", season.Meetings + 1, season.Award), UiColors.Other));
            }
            else lines.Add(new(_text["career." + season.End.ToString().ToLowerInvariant()], UiColors.Tab));
            lines.Add(new(_text[season.SaveFailed || NetSession.Careers?.Failed == true ? "career.error" :
                NetSession.Careers != null && _client?.HumanNumber > 0 ? "coop.saved" :
                !season.Persistent ? "net.career.session" : result ? "career.saved" : "career.auto"],
                season.SaveFailed || NetSession.Careers?.Failed == true ? UiColors.Used : UiColors.Other));
            if (result)
            {
                if (host && season.End == CareerEnd.None) actions.Add(("next", _text["net.career.go"]));
                if (NetSession.CurrentReport) actions.Add(("stats", _text["stats.title"]));
                if (host) actions.Add(("end", _text["net.career.leave"]));
                actions.Add(("leave", _text["net.leave_room"]));
                info.Set(lines, actions);
                return;
            }
            if (host && season.Round < 0)
            {
                actions.Add(("nextRival", _text["net.career.next"]));
                actions.Add(("prevRival", _text["net.career.prev"]));
            }
            actions.Add(("draft", _text["net.career.lineup"]));
            if (host) actions.Add(("leaveCareer", _text["net.career.leave"]));
        }
        if (lobby.Career == null) actions.Add(("draft", _text["career.back"]));
        info.Set(lines, actions);
    }

    // E5.s: Настройки матча right of Leave while the draft is shown.
    private void ShowSettingsButton(bool show)
    {
        if (!show)
        {
            _settingsButton?.QueueFree();
            _settingsButton = null;
            return;
        }
        if (_settingsButton == null)
        {
            _settingsButton = new GameButton { Caption = _text["net.settings.title"] };
            _settingsButton.Pressed += OpenSettings;
            AddChild(_settingsButton);
        }
        MoveChild(_settingsButton, -1);
    }

    // Smoke screenshots (KUNIO_SCREENSHOTS): the net team select once side 0 picked (E20.l), the net locker room (E20.m), В игру
    // refused on a clash (E20.n), the draft (E24.c).
    private void Screenshots()
    {
        string? shots0 = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
        if (_info is { } info && !_infoShot && shots0 != null)
        {
            _infoShot = true;                                                   // E22.l: the room in the UI kit (connecting, at the start)
            System.IO.Directory.CreateDirectory(shots0);
            Rebuild();
            info.Info.SetLog(NetSession.Log);
            info.Redraw();
            info.SavePng(System.IO.Path.Combine(shots0, "e22l-net-room.png"));
        }
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is not { } shots || _client!.Lobby is not { } lobby) return;
        if (_overlay is NetDraftView draft && !_draftShot && lobby.Draft.Selected(0) != 0 && lobby.Draft.List.Count > 0)
        {
            _draftShot = true;                                                  // E24.c: a list player selected by side 0's captain
            System.IO.Directory.CreateDirectory(shots);
            draft.Sync();
            draft.Redraw();
            draft.SavePng(System.IO.Path.Combine(shots, "e24c-net-draft.png"));
        }
        if (_overlay is NetTeamSelectView teams && !_shot && lobby.Series.Pick(0) >= 0 && teams.TeamSelect != null)
        {
            _shot = true;
            System.IO.Directory.CreateDirectory(shots);
            teams.Sync();
            teams.Redraw();
            teams.SavePng(System.IO.Path.Combine(shots, "e20l-net-team-select.png"));
        }
        if (_overlay is NetBotsView bots)
        {
            bots.Redraw();
            bots.SavePng(System.IO.Path.Combine(shots, "e47r-net-bots.png"));
        }
        if (_overlay is NetLockerView locker && !_lockerShot && locker.Locker != null)
        {
            _lockerShot = true;
            System.IO.Directory.CreateDirectory(shots);
            locker.Refresh();
            locker.Redraw();
            locker.SavePng(System.IO.Path.Combine(shots, "e20m-net-locker.png"));
        }
        if (_overlay is NetLockerView refused && !_refusedShot && refused.Locker is { Refused: true })
        {
            _refusedShot = true;                                                // E20.n: В игру refused on the kit clash
            refused.Refresh();
            refused.Redraw();
            refused.SavePng(System.IO.Path.Combine(shots, "e20n-net-locker-refused.png"));
        }
    }

    private void SendSettings()
    {
        if (_pendingSettings is not { } edit) return;
        var c = edit.Actor;
        if (c != _act || c.Lobby is not { } lobby || lobby.Phase != edit.Phase || lobby.Series.Games != edit.Game ||
            !(edit.Phase == LobbyPhase.Room ? c.IsHost : _canSetConditions) || _settingsTries >= SettingsTries)
        {
            _pendingSettings = null;
            return;
        }
        if (lobby.Revision == _settingsSentOn) return;
        if (lobby.HostInterval == edit.Interval && SameSettings(lobby.Config, edit.Config))
        {
            NetSession.AddLog("settings: the room has them");
            _pendingSettings = null;
            return;
        }
        _settingsSentOn = lobby.Revision;
        _settingsTries++;
        c.Edit(MenuEditKind.Settings, MenuEdit.SettingsPayload(edit.Config, edit.Interval));
    }

    // The fields the settings screen edits (ConfigEdit.Settings takes them; the people and teams stay the room's).
    private static bool SameSettings(Kunio.Game.Core.Flow.MatchConfig a, Kunio.Game.Core.Flow.MatchConfig b) =>
        a.GoalReplays == b.GoalReplays && a.ReplaySeconds == b.ReplaySeconds && a.ReplaySlowdown == b.ReplaySlowdown &&
        a.WinTarget == b.WinTarget && a.Rain == b.Rain && a.Wind == b.Wind && a.Surface == b.Surface &&
        a.Lightning == b.Lightning && a.Tornado == b.Tornado && a.AutobanCount == b.AutobanCount &&
        a.SelectSwitch == b.SelectSwitch && a.HostTeam == b.HostTeam && a.Mode == b.Mode && a.Overtime == b.Overtime && a.Penalties == b.Penalties && a.HalfSeconds == b.HalfSeconds && a.BotSpeed == b.BotSpeed &&
        a.Humidity == b.Humidity && a.ViewRule == b.ViewRule && a.ShotRule == b.ShotRule && a.SkillRule == b.SkillRule && a.SimulationFps == b.SimulationFps;

    // E20.m: the host starts the match once every human is ready and the kits do not clash (once per LobbyState).
    private void StartWhenReady()
    {
        if (_client is not { IsHost: true } c || c.Lobby is not { Phase: LobbyPhase.Tactics, KitClash: false } lobby || lobby.Revision == _startOn) return;
        bool any = false;
        foreach (LobbySlot slot in lobby.Slots)
        {
            if (slot.PlayerId == 0) continue;
            if (!slot.Ready) return;
            any = true;
        }
        if (!any) return;
        _startOn = lobby.Revision;
        c.Request(LobbyAction.StartMatch);
    }

    private void LeaveRoom()
    {
        _leaving = true;
        NetSession.Leave();
        GetTree().ChangeSceneToFile(JoinScreen.ScenePath);
    }

    // E22.l: the room's information and actions on the info screen (only while it is shown).
    private void Rebuild()
    {
        if (_info is not { } view) return;
        RoomInfoScreen info = view.Info;
        info.Awards = null;
        NetClient c = _client!;
        var lines = new List<RoomInfoScreen.Line>();
        var actions = new List<(string, string)>();
        if (c.Lobby is not { } lobby)
        {
            info.Title = _text["net.menu_title"];
            if (NetSession.Mednafen) lines.Add(new(NetSession.Migrating ? _text["net.med.migrating"] : "Mednafen", UiColors.Other));
            if (NetSession.Update is { Optional: false } floor)                 // E30.h: another protocol or simulation: watches
                lines.Add(new(_text.Format("net.update.watching", floor.Offer.GameVersion), UiColors.Text));
            else if (NetSession.Update != null) lines.Add(new(_text["net.waiting_lobby"], UiColors.Text));
            else
            {
                info.Set(lines, actions); // The connection panel owns the cancel action until the room arrives.
                return;
            }
            if (NetSession.Update is { Hidden: true } hidden) actions.Add(("update", _text.Format("net.update.open", hidden.Version)));
            actions.Add(("leave", _text["net.leave_room"]));
            info.Set(lines, actions);
            return;
        }

        if (_shown == Overlay.Career || lobby.Phase == LobbyPhase.Result && lobby.Career != null)
        {
            CareerMenu(info, lobby, lobby.Career == null || !lobby.Slots.Any(s => s.PlayerId != 0 && s.Captain)
                ? c.IsHost : NetWaiting.IsCaptain(c, lobby));
            return;
        }
        if (lobby.Phase == LobbyPhase.Result && lobby.Config.Mode == MatchMode.Minibattle)
        {
            var series = lobby.Series;
            int a = series.Wins(0), b = series.Wins(1);
            bool final = lobby.SeriesOver;
            info.Title = _text[lobby.EndedEarly ? "results.early" : final ? "results.final" : "results.title"];
            if (final) lines.Add(new(a == b ? _text["results.tied"] : _text.Format("results.champion", a > b ? 1 : 2), UiColors.Picked));
            lines.Add(new(_text.Format("results.series", a, b), UiColors.Text));
            lines.Add(new(_text.Format("results.games", series.Games, series.Games - a - b), UiColors.Tab));
            if (!final) lines.Add(new(_text.Format("results.target", lobby.Config.WinTarget), UiColors.Tab));
            var entries = NetSession.Reports;
            if ((NetSession.CurrentReport || lobby.EndedEarly) && entries.Count > 0 && entries[0].Report.Game == series.Games)
            {
                var teams = entries[0].Report.Teams.OrderBy(t => t.Team).ToArray();
                lines.Add(new($"{_text["results.last"]}  {teams[0].Score} : {teams[1].Score}", UiColors.Text));
                if (final)
                {
                    var leaders = entries[0].Read().Leaders ?? new Kunio.Game.Content.Statistics.MinibattleLeaders(entries.Select(e => e.Report));
                    if (leaders.Games == series.Games) info.Awards = leaders;
                }
            }
            if (entries.Count > 0 && (lobby.EndedEarly || NetSession.CurrentReport && entries[0].Report.Game == series.Games))
                actions.Add(("stats", _text["stats.title"]));
            if (final && Video.HighlightSession.Room.Available != null)
                actions.Add(("highlights", _text["highlights.title"]));
            if (final && info.Awards == null) lines.Add(new(_text["results.missing"], UiColors.Dim));
            if (c.IsHost && !final && lobby.ReturnAskedBy == 0) actions.Add(("next", _text["net.next_game"]));
            if (lobby.CanEndSeries(c.PlayerId) && lobby.ReturnAskedBy != c.PlayerId)
                actions.Add(("finishSeries", _text[lobby.ReturnAskedBy == 0 ? "settings.end" : "settings.return.reply"]));
            if (c.IsHost && (final || !lobby.Slots.Any(s => s.Captain && s.PlayerId != 0)))
                actions.Add(("end", _text["net.end_series"]));
            actions.Add(("leave", _text["net.leave_room"]));
            info.Set(lines, actions);
            return;
        }
        info.Title = lobby.RoomName;
        string phase = _text[$"net.phase.{(int)lobby.Phase}"];
        lines.Add(new(_text.Format("net.room", lobby.RoomName, phase, c.PlayerId), UiColors.Other));
        if (NetSession.Mednafen) lines.Add(new(_text[NetSession.Host != null ? "net.med.hosting" : "net.med.guest"], UiColors.Other));
        else if (NetSession.Host != null) lines.Add(new(_text.Format("net.hosting", NetSession.Host.Port), UiColors.Other));
        if (!c.SameGameplay)                                                    // E25.v: both hashes, to compare with the others'
        {
            string own = NetSession.GameplayHashText, roomHash = System.Convert.ToHexString(lobby.GameplayHash);
            lines.Add(new(_text.Format("net.hash_mismatch", own.Length >= 16 ? own[..16] : "-", roomHash[..16]), UiColors.Used));
        }
        string shots = _text[lobby.Config.ShotRule == Kunio.Game.Core.Flow.ShotRule.Hack ? "options.super_shots.hack" : "options.super_shots.original"];
        lines.Add(new(_text.Format("net.super_shots", shots), UiColors.Other));   // E23: the host's rule
        string skills = _text[lobby.Config.SkillRule == Kunio.Game.Core.Flow.SkillRule.Hack ? "options.super_shots.hack" : "options.super_shots.original"];
        lines.Add(new(_text.Format("net.skills", skills), UiColors.Other));       // E32.f: the host's rule
        Kunio.Game.Core.Flow.MatchConfig room = lobby.Config;                   // E5.s: the room's match settings
        string viewName = _text[room.ViewRule switch { Kunio.Game.Core.ClassicViewRule.Classic => "net.settings.view.classic",
            Kunio.Game.Core.ClassicViewRule.Fill => "settings.screen.fill", _ => "net.settings.view.wide" }];
        lines.Add(new(_text.Format("net.settings.summary", room.HalfSeconds / 60, viewName, _text[$"match.bot.{room.BotSpeed.ToString().ToLowerInvariant()}"]),
            UiColors.Other));
        if (lobby.Phase is LobbyPhase.TeamSelect or LobbyPhase.Tactics or LobbyPhase.Match)
        {
            // E20.k: both config teams' kit picks (field / keeper kit bytes) and the clash that holds the lobby.
            int left = lobby.Config.HostTeam;
            lines.Add(new(_text.Format("net.kits", lobby.Pick(left), lobby.Pick(left ^ 1)), UiColors.Other));
            if (lobby.KitClash) lines.Add(new(_text["teams.kit_clash"], UiColors.Used));
        }
        if (c.Players is { } players)
        {
            lines.Add(new(_text["net.players"], UiColors.Text));
            foreach (PlayerEntry p in players.Entries)
            {
                if (c.IsSpectatorEntry(p)) continue;                                      // E30.d: in their own block below
                string state = _text[$"net.health.{p.Health}"] + (p.Waiting ? ", " + _text["net.waiting_join"] : "") + (p.Matches ? "" : ", " + _text["net.other_pack"]);
                string host = p.PlayerId == lobby.HostPlayerId ? " " + _text["net.host_mark"] : "";
                int number = NumberOf(lobby, p.PlayerId);
                string slot = number == 0 ? "" : $" #{number}";
                lines.Add(new($"{p.Name}{slot}{host} ({state})", p.PlayerId == c.PlayerId ? UiColors.Text : UiColors.Dim));
            }
            if (c.SpectatorCount > 0)                                           // E30.d: the spectators, n / 16
            {
                lines.Add(new(_text.Format("net.spectators", c.SpectatorCount, Kunio.Game.Net.Lobbies.Lobby.DefaultMaxSpectators), UiColors.Text));
                foreach (PlayerEntry p in players.Entries)
                    if (c.IsSpectatorEntry(p))
                        lines.Add(new(p.Name + (p.PlayerId == lobby.HostPlayerId ? " " + _text["net.host_mark"] : ""),
                            p.PlayerId == c.PlayerId ? UiColors.Text : UiColors.Dim));
            }
        }
        if (RoleSwitch(c, _text) is { } role)                                   // E30.d: В зрители / В список, or why not
        {
            if (role.Reason.Length == 0) actions.Add(("role", role.Label));
            else lines.Add(new(role.Reason, UiColors.Used));
        }
        if (lobby.Phase == LobbyPhase.Result && NetSession.CurrentReport) actions.Add(("stats", _text["stats.title"]));
        if (c.IsHost && lobby.Phase == LobbyPhase.Result)
        {
            actions.Add(("next", _text["net.next_game"]));
            actions.Add(("end", _text["net.end_series"]));
        }
        if (NetSession.Update is { Hidden: true } update) actions.Add(("update", _text.Format("net.update.open", update.Version)));   // E30.h
        actions.Add(("leave", _text["net.leave_room"]));
        info.Set(lines, actions);
    }

    private void Choose(string id)
    {
        switch (id)
        {
            case "enterCareer":
            case "leaveCareer":
                _client?.Edit(MenuEditKind.Career, (byte)(id == "enterCareer" ? CareerAction.Enter : CareerAction.Leave));
                _roomScreen = Overlay.Draft;
                break;
            case "nextRival": _client?.Edit(MenuEditKind.Career, (byte)CareerAction.Next); break;
            case "prevRival": _client?.Edit(MenuEditKind.Career, (byte)CareerAction.Previous); break;
            case "draft": _roomScreen = Overlay.Draft; break;
            case "finishSeries": SettingsOverlay.Instance?.ConfirmEndSeries(); break;
            case "next": _client?.Edit(MenuEditKind.NextGame, 0); break;
            case "highlights" when _info != null && Video.HighlightSession.Room.Available is { } clips:
                if (HighlightView.Open(_info, clips) is { } view)
                {
                    _viewingHighlights = true;
                    view.TreeExiting += () => _viewingHighlights = false;
                }
                break;
            case "stats" when _info != null: StatisticsView.Open(_info, NetSession.Reports.ToArray()); break;
            case "end": _client?.Edit(MenuEditKind.NextGame, 1); break;
            case "leave": LeaveRoom(); break;
            case "role": SwitchRole(); break;
            case "update" when NetSession.Update is { } u: u.Hidden = false; break;   // E30.h
        }
    }

    private static int NumberOf(LobbyState lobby, int playerId)
    {
        for (int i = 0; i < lobby.Slots.Count; i++)
        {
            if (lobby.Slots[i].PlayerId != playerId) continue;
            if (lobby.Career != null) return i + 1;
            int team = i & 1;
            int position = lobby.Config.Lineup(team).Controllers.IndexOf((byte)(i + 1));
            if (position >= 0) return TeamLineup.PositionNumber(team, position);
        }
        return 0;
    }
}
