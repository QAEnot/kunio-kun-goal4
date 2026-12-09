using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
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
/// <para>E20.l: in the Team select phase the game's team select screen covers it (<see cref="NetTeamSelectView"/>), with a Leave
/// button in the corner.</para>
/// </summary>
public partial class LobbyScreen : Control
{
    public const string ScenePath = "res://Scenes/Lobby.tscn";

    private VBoxContainer _column = null!;
    private Label _log = null!;
    private Strings _text = null!;
    private NetClient? _client;
    private bool _dirty = true, _leaving, _shot;
    private NetTeamSelectView? _teams;
    private Button? _teamsLeave;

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
        ShowTeamSelect(_client.Lobby?.Phase == LobbyPhase.TeamSelect);
        if (_dirty) { _dirty = false; Rebuild(); }
        _log.Text = string.Join("\n", NetSession.Log.Skip(System.Math.Max(0, NetSession.Log.Count - 8)));
    }

    // E20.l: the game's team select over the lobby while the phase lasts.
    private void ShowTeamSelect(bool show)
    {
        var margin = GetNode<Control>("Margin");
        if (show && _teams == null)
        {
            _teams = new NetTeamSelectView();
            AddChild(_teams);
            _teamsLeave = new Button { Text = _text["net.leave_room"], Position = new Vector2(8, 8) };
            _teamsLeave.Pressed += LeaveRoom;
            AddChild(_teamsLeave);
            margin.Visible = false;
            NetSession.AddLog("team select on the game's screen");
        }
        else if (!show && _teams != null)
        {
            _teams.QueueFree();
            _teamsLeave?.QueueFree();
            _teams = null;
            _teamsLeave = null;
            margin.Visible = true;
            _dirty = true;
        }
        if (_teams != null && !_shot && _client!.Lobby is { } lobby && lobby.Series.Pick(0) >= 0
            && System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } shots && _teams.TeamSelect != null)
        {
            _shot = true;                                                       // E20.l smoke: the net team select once side 0 picked
            System.IO.Directory.CreateDirectory(shots);
            _teams.Sync();
            _teams.Redraw();
            _teams.SavePng(System.IO.Path.Combine(shots, "e20l-net-team-select.png"));
        }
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
        var grid = new GridContainer { Columns = 4 };
        for (int number = 1; number <= LobbyState.Humans; number++)
        {
            LobbySlot slot = lobby.Slots[number - 1];
            grid.AddChild(new Label { Text = _text.Format("net.slot", number, NetSession.SideOf(number) + 1) });
            string who = slot.PlayerId == 0 ? _text["net.ai"] : NameOf(c, slot.PlayerId);
            grid.AddChild(new Label { Text = who, CustomMinimumSize = new Vector2(200, 0) });
            grid.AddChild(new Label { Text = (slot.Ready ? _text["net.ready_mark"] : "") + (slot.Captain ? " " + _text["net.captain_mark"] : "") });
            var take = new Button { Text = _text["net.take"], Disabled = slot.PlayerId != 0 || !c.SameGameplay || lobby.Phase != LobbyPhase.Room };
            int n = number;
            take.Pressed += () => c.Request(LobbyAction.TakeHumanNumber, n);
            grid.AddChild(take);
        }
        _column.AddChild(grid);

        var actions = new HBoxContainer();
        if (own != 0 && lobby.Phase != LobbyPhase.Match && lobby.Phase != LobbyPhase.Result)
        {
            bool ready = lobby.Slots[own - 1].Ready;
            var toggle = new Button { Text = ready ? _text["net.not_ready"] : _text["net.ready"] };
            toggle.Pressed += () => c.Request(ready ? LobbyAction.NotReady : LobbyAction.Ready);
            actions.AddChild(toggle);
            if (lobby.Phase == LobbyPhase.Room)
            {
                var leave = new Button { Text = _text["net.leave_slot"] };
                leave.Pressed += () => c.Request(LobbyAction.LeaveHumanNumber, own);
                actions.AddChild(leave);
            }
        }
        if (lobby.Phase is LobbyPhase.TeamSelect or LobbyPhase.Tactics or LobbyPhase.Match)
        {
            // E20.k: both config teams' kit picks (field / keeper kit bytes) and the clash that holds the lobby.
            int left = lobby.Config.HostTeam;
            _column.AddChild(new Label { Text = _text.Format("net.kits", lobby.Pick(left), lobby.Pick(left ^ 1)) });
            if (lobby.KitClash) _column.AddChild(new Label { Text = _text["teams.kit_clash"], Modulate = Colors.Red });
        }
        if (lobby.Phase == LobbyPhase.Tactics && own != 0 && lobby.Slots[own - 1].Captain)
        {
            // E20.k: the captain steps the field shirt and shorts (NETPLAY.md §5 MenuEdit 3), saved for the team; team select is the
            // game's screen (E20.l), the locker room comes with E20.m.
            int side = NetSession.SideOf(own), team = lobby.Config.Team(side);
            KitPick now = lobby.Pick(side);
            void Step(int shirt, int shorts)
            {
                var next = new KitPick(KitPick.Of(KitPick.Shirt(now.Field) + shirt, KitPick.Shorts(now.Field) + shorts), now.Keeper);
                MatchKitChoice.Remember(team, next);
                c.Edit(MenuEditKind.Kit, MatchKitChoice.NetPayload(side, next));
            }
            actions.AddChild(new Label { Text = _text["net.kit"] });
            foreach ((string label, int shirt, int shorts) in new[] { ("◀" + _text["kit.shirt"], -1, 0), (_text["kit.shirt"] + "▶", 1, 0),
                         ("◀" + _text["kit.shorts"], 0, -1), (_text["kit.shorts"] + "▶", 0, 1) })
            {
                var b = new Button { Text = label };
                b.Pressed += () => Step(shirt, shorts);
                actions.AddChild(b);
            }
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
