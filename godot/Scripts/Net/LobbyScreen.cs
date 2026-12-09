using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Net;

/// <summary>
/// E5.m: the room before and between matches (NETPLAY.md §5), plain controls until the E14/E18 screens are driven by LobbyState: the
/// twelve human numbers (odd: side 1, even: side 2; empty = the AI) with their players, ready and captain marks and a Take button,
/// the players with their health (§10) and a warning when the gameplay hash differs, and the actions of the phase: ready, team pick
/// (captains), start (host), next game or end of series (host, after a match). It rebuilds itself on every LobbyState or Players.
/// <para>E24.c: in the Room phase the captains' draft covers it (<see cref="NetDraftView"/>).</para>
/// <para>E20.l: in the Team select phase the game's team select screen covers it (<see cref="NetTeamSelectView"/>), with a Leave
/// button in the corner.</para>
/// <para>E20.m: in the Tactics phase the game's locker room covers it (<see cref="NetLockerView"/>, with Тактика and Форма as
/// <see cref="NetTacticsView"/> / <see cref="NetKitView"/>), the captain's wishes go out through <see cref="NetWishes"/>, and the host
/// starts the match once everybody is ready and the kits do not clash (as offline: the last captain's В игру starts it).</para>
/// </summary>
public partial class LobbyScreen : Control
{
    public const string ScenePath = "res://Scenes/Lobby.tscn";

    private VBoxContainer _column = null!;
    private Label _log = null!;
    private Strings _text = null!;
    private NetClient? _client;
    private bool _dirty = true, _leaving, _shot, _lockerShot, _refusedShot, _draftShot;

    // E20.l/E20.m: the game's screen over the lobby, by phase.
    private enum Overlay { None, Draft, Teams, Locker, Kit, Tactics }
    private Overlay _shown, _tacticsScreen = Overlay.Locker;
    private UiScreenView? _overlay;
    private Button? _overlayLeave;
    private NetWishes? _wishes;
    private int _startOn = -1;

    public override void _Ready()
    {
        _text = ClientText.For(new SettingsStore().Load());
        _column = GetNode<VBoxContainer>("%Column");
        _log = GetNode<Label>("%Log");
        _client = NetSession.Client;
        if (_client == null) { GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, JoinScreen.ScenePath); _leaving = true; return; }
        _client.LobbyChanged += MarkDirty;
        if (NetSession.SmokeSeconds > 0 && NetSession.Pilots.Count == 0) NetSmoke.AddPilots();
    }

    public override void _ExitTree()
    {
        if (_client != null) _client.LobbyChanged -= MarkDirty;
    }

    private void MarkDirty() => _dirty = true;

    public override void _Process(double delta)
    {
        if (_leaving || _client == null) return;
        NetSession.Tick(0);
        if (_client.Stage == NetClientStage.Closed)
        {
            _leaving = true;
            JoinScreen.Notice = _text.Format("net.closed", _client.CloseText ?? "");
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
        LobbyPhase? phase = _client.Lobby?.Phase;
        if (phase != LobbyPhase.Tactics) { _tacticsScreen = Overlay.Locker; _wishes = null; }
        else _wishes ??= new NetWishes(_client);
        ShowOverlay(phase switch
        {
            LobbyPhase.Room => Overlay.Draft,                                      // E24.c: the captains' draft
            LobbyPhase.TeamSelect => Overlay.Teams,
            LobbyPhase.Tactics => _tacticsScreen,
            _ => Overlay.None,
        });
        if (NetSession.SmokeSeconds > 0 && _overlay != null && _client.Lobby is { } now) NetSmoke.Drive(_overlay, now);
        _wishes?.Tick();
        StartWhenReady();
        if (_dirty) { _dirty = false; Rebuild(); }
        _log.Text = string.Join("\n", NetSession.Log.Skip(System.Math.Max(0, NetSession.Log.Count - 8)));
    }

    // E20.l/E20.m: the game's screen for the phase over the lobby (a Leave button in the corner).
    private void ShowOverlay(Overlay want)
    {
        var margin = GetNode<Control>("Margin");
        if (want != _shown)
        {
            _overlay?.QueueFree();
            _overlay = null;
            _shown = want;
            switch (want)
            {
                case Overlay.Draft:
                    _overlay = new NetDraftView();
                    break;
                case Overlay.Teams:
                    _overlay = new NetTeamSelectView();
                    break;
                case Overlay.Locker:
                    var locker = new NetLockerView { Wishes = _wishes! };
                    locker.Open += item => _tacticsScreen = item == LockerRoomScreen.Item.Kit ? Overlay.Kit : Overlay.Tactics;
                    _overlay = locker;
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
            if (_overlay != null)
            {
                if (NetSession.SmokeSeconds > 0) _overlay.ReadPads = false;      // E20.n: the smoke presses the pads (NetSmoke.Drive)
                AddChild(_overlay);
                if (_overlayLeave == null)
                {
                    _overlayLeave = new Button { Text = _text["net.leave_room"], Position = new Vector2(8, 8) };
                    _overlayLeave.Pressed += LeaveRoom;
                    AddChild(_overlayLeave);
                }
                MoveChild(_overlayLeave, -1);
                NetSession.AddLog($"{want} on the game's screen");
            }
            else
            {
                _overlayLeave?.QueueFree();
                _overlayLeave = null;
                _dirty = true;
            }
            margin.Visible = _overlay == null;
        }
        Screenshots();
    }

    // Smoke screenshots (KUNIO_SCREENSHOTS): the net team select once side 0 picked (E20.l), the net locker room (E20.m), В игру
    // refused on a clash (E20.n), the draft (E24.c).
    private void Screenshots()
    {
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

    private void Rebuild()
    {
        foreach (Node n in _column.GetChildren()) n.QueueFree();
        NetClient c = _client!;
        if (c.Lobby is not { } lobby)
        {
            _column.AddChild(new Label { Text = c.Stage == NetClientStage.Connecting ? _text["net.connecting"] : _text["net.waiting_lobby"] });
            AddLeave();
            return;
        }

        string phase = _text[$"net.phase.{(int)lobby.Phase}"];
        string port = NetSession.Host != null ? "  " + _text.Format("net.hosting", NetSession.Host.Port) : "";
        _column.AddChild(new Label { Text = _text.Format("net.room", lobby.RoomName, phase, c.PlayerId) + port });
        if (!c.SameGameplay) _column.AddChild(new Label { Text = _text["net.hash_mismatch"], Modulate = new Color(1f, 0.55f, 0.45f) });
        string shots = _text[lobby.Config.ShotRule == Kunio.Game.Core.Flow.ShotRule.Hack ? "options.super_shots.hack" : "options.super_shots.original"];
        _column.AddChild(new Label { Text = _text.Format("net.super_shots", shots) });   // E23: the host's rule

        int own = c.HumanNumber;
        var grid = new GridContainer { Columns = 3 };                                     // E24: numbers come from the draft
        for (int number = 1; number <= LobbyState.Humans; number++)
        {
            LobbySlot slot = lobby.Slots[number - 1];
            grid.AddChild(new Label { Text = _text.Format("net.slot", number, NetSession.SideOf(number) + 1) });
            string who = slot.PlayerId == 0 ? _text["net.ai"] : NameOf(c, slot.PlayerId);
            grid.AddChild(new Label { Text = who, CustomMinimumSize = new Vector2(200, 0) });
            grid.AddChild(new Label { Text = (slot.Ready ? _text["net.ready_mark"] : "") + (slot.Captain ? " " + _text["net.captain_mark"] : "") });
        }
        _column.AddChild(grid);

        var actions = new HBoxContainer();
        if (own != 0 && lobby.Phase != LobbyPhase.Match && lobby.Phase != LobbyPhase.Result)
        {
            bool ready = lobby.Slots[own - 1].Ready;
            var toggle = new Button { Text = ready ? _text["net.not_ready"] : _text["net.ready"] };
            toggle.Pressed += () => c.Request(ready ? LobbyAction.NotReady : LobbyAction.Ready);
            actions.AddChild(toggle);
        }
        if (lobby.Phase is LobbyPhase.TeamSelect or LobbyPhase.Tactics or LobbyPhase.Match)
        {
            // E20.k: both config teams' kit picks (field / keeper kit bytes) and the clash that holds the lobby.
            int left = lobby.Config.HostTeam;
            _column.AddChild(new Label { Text = _text.Format("net.kits", lobby.Pick(left), lobby.Pick(left ^ 1)) });
            if (lobby.KitClash) _column.AddChild(new Label { Text = _text["teams.kit_clash"], Modulate = Colors.Red });
        }
        if (c.IsHost && lobby.Phase == LobbyPhase.Tactics)
        {
            var start = new Button { Text = _text["net.start"] };
            start.Pressed += () => c.Request(LobbyAction.StartMatch);
            actions.AddChild(start);
        }
        if (c.IsHost && lobby.Phase == LobbyPhase.Result)
        {
            var next = new Button { Text = _text["net.next_game"] };
            next.Pressed += () => c.Edit(MenuEditKind.NextGame, 0);
            var end = new Button { Text = _text["net.end_series"] };
            end.Pressed += () => c.Edit(MenuEditKind.NextGame, 1);
            actions.AddChild(next);
            actions.AddChild(end);
        }
        _column.AddChild(actions);

        if (c.Players is { } players)
        {
            _column.AddChild(new Label { Text = _text["net.players"] });
            foreach (PlayerEntry p in players.Entries)
            {
                string state = _text[$"net.health.{p.Health}"] + (p.Waiting ? ", " + _text["net.waiting_join"] : "") + (p.Matches ? "" : ", " + _text["net.other_pack"]);
                string host = p.PlayerId == lobby.HostPlayerId ? " " + _text["net.host_mark"] : "";
                _column.AddChild(new Label { Text = $"  {p.PlayerId}. {p.Name}{host} ({state})" });
            }
        }
        AddLeave();
    }

    private static string NameOf(NetClient c, int playerId)
    {
        if (c.Players != null)
            foreach (PlayerEntry p in c.Players.Entries)
                if (p.PlayerId == playerId) return p.Name;
        return "#" + playerId;
    }

    private void AddLeave()
    {
        var leave = new Button { Text = _text["net.leave_room"], SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        leave.Pressed += LeaveRoom;
        _column.AddChild(leave);
    }
}
