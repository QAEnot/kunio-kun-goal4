using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>
/// E5.m: the room before and between matches (NETPLAY.md §5), plain controls until the E14/E18 screens are driven by LobbyState: the
/// twelve human numbers (odd: side 1, even: side 2; empty = the AI) with their players, ready and captain marks and a Take button,
/// the players with their health (§10) and a warning when the gameplay hash differs, and the actions of the phase: ready, team pick
/// (captains), start (host), next game or end of series (host, after a match). It rebuilds itself on every LobbyState or Players.
/// </summary>
public partial class LobbyScreen : Control
{
    public const string ScenePath = "res://Scenes/Lobby.tscn";

    private VBoxContainer _column = null!;
    private Label _log = null!;
    private Strings _text = null!;
    private NetClient? _client;
    private bool _dirty = true, _leaving;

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
        if (_dirty) { _dirty = false; Rebuild(); }
        _log.Text = string.Join("\n", NetSession.Log.Skip(System.Math.Max(0, NetSession.Log.Count - 8)));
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
        if (lobby.Phase == LobbyPhase.TeamSelect && own != 0 && lobby.Slots[own - 1].Captain)
        {
            int side = NetSession.SideOf(own);
            var pick = new OptionButton();
            for (int t = 0; t < Kunio.Game.Core.Flow.MatchConfig.TeamCount; t++) pick.AddItem(_text[$"team.{t}"], t);
            pick.Selected = lobby.Config.Team(side);
            pick.ItemSelected += index => c.Edit(MenuEditKind.TeamPick, (byte)side, (byte)index);
            actions.AddChild(new Label { Text = _text["net.team"] });
            actions.AddChild(pick);
        }
        if (lobby.Phase is LobbyPhase.Tactics or LobbyPhase.Match)
        {
            // E20.f: both sides' kits as the server resolved them (screen side 0 = the host team, on the left).
            string KitName(int screen) => lobby.Kits.Name(screen) is { Length: > 0 } n ? n : _text["net.kit_default"];
            _column.AddChild(new Label { Text = _text.Format("net.kits", KitName(0), KitName(1)) });
        }
        if (lobby.Phase == LobbyPhase.Tactics && own != 0 && lobby.Slots[own - 1].Captain)
        {
            // E20.f: the captain's kit for their side (NETPLAY.md §5 MenuEdit 3): the team's kits from the packs, colours sent along.
            int side = NetSession.SideOf(own), team = lobby.Config.Team(side), screen = side == lobby.Config.HostTeam ? 0 : 1;
            IReadOnlyList<string> names = MatchKitChoice.KitNames(KunioSession.Content, team);
            var kit = new OptionButton();
            for (int i = 0; i < names.Count; i++) kit.AddItem(names[i].Length == 0 ? _text["net.kit_default"] : names[i], i);
            for (int i = 0; i < names.Count; i++) if (names[i] == lobby.Kits.Name(screen)) kit.Selected = i;
            kit.ItemSelected += index =>
            {
                string name = names[(int)index];
                c.Edit(MenuEditKind.Kit, MatchKitChoice.EditPayload(side, name, MatchKitChoice.KitOf(KunioSession.Content, team, false, name),
                    MatchKitChoice.KitOf(KunioSession.Content, team, true, name)));
            };
            actions.AddChild(new Label { Text = _text["net.kit"] });
            actions.AddChild(kit);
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
        leave.Pressed += () =>
        {
            _leaving = true;
            NetSession.Leave();
            GetTree().ChangeSceneToFile(JoinScreen.ScenePath);
        };
        _column.AddChild(leave);
    }
}
