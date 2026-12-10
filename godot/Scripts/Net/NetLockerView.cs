using System;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>
/// E20.m: the lobby's Tactics phase on the game's locker room (<see cref="LockerRoomScreen"/>, NETPLAY.md §5). A captain steers it with
/// pad 0: Тактика and Форма open <see cref="NetTacticsView"/> / <see cref="NetKitView"/> (<see cref="Open"/>; a captain who was ready
/// is no longer), В игру wishes ready (<see cref="NetWishes"/>) and is refused with the red line and the cursor on Форма while the
/// LobbyState reports a kit clash (E20.g). A ready captain reads "ready, waiting"; a player who is not a captain watches the own side's
/// locker room ("waiting for the captains", made ready by <see cref="NetWishes"/>). Created and removed by <see cref="LobbyScreen"/>.
/// </summary>
public partial class NetLockerView : UiScreenView
{
    private LockerRoomScreen _screen = null!;
    private NetClient _client = null!;
    private bool _captain;
    private double _time;

    /// <summary>The lobby's wishes for this phase (set before the view enters the tree).</summary>
    public NetWishes Wishes { get; set; } = null!;

    /// <summary>Тактика or Форма chosen.</summary>
    public event Action<LockerRoomScreen.Item>? Open;

    public LockerRoomScreen Locker => _screen;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        _client = NetSession.Client!;
        LobbyState lobby = _client.Lobby!;
        MatchConfig config = lobby.Config;
        int own = _client.HumanNumber;
        _captain = own != 0 && lobby.Slots[own - 1].Captain;
        int side = own != 0 ? NetSession.SideOf(own) : config.HostTeam;
        TeamLineup lineup = config.Lineup(side);
        TeamChoice.SetNet(config, lobby.ModTeams);                                // E7.x: a mod team's own art
        var figures = new LockerFigures(TeamChoice.ImageTeam(config, side), side == config.HostTeam ? 0 : 1, lineup.Characters[0], lineup.Characters[TeamLineup.Goalkeeper]);
        _screen = new LockerRoomScreen(ClientText.For(settings), 1, 0, figures);
        if (_captain)
        {
            _screen.Enabled.Add(LockerRoomScreen.Item.Tactics);
            if (KunioSession.SpriteImage != null) _screen.Enabled.Add(LockerRoomScreen.Item.Kit);
            _screen.PlayBlocked = () => _client.Lobby is { KitClash: true };
        }
        else
        {
            _screen.Enabled.Clear();
            ReadPads = false;                                                   // nothing to choose: the others decide
        }
        _screen.PlayRefused += () => NetSession.AddLog("locker room: kits clash, В игру refused");
        _screen.Chosen += item =>
        {
            if (item == LockerRoomScreen.Item.Play) { Wishes.Ready = true; return; }
            if (item is not (LockerRoomScreen.Item.Tactics or LockerRoomScreen.Item.Kit)) return;
            Wishes.Ready = false;
            Open?.Invoke(item);
        };
        Refresh();
        return _screen;
    }

    /// <summary>The status line from the newest LobbyState (each frame; the lobby calls it before a screenshot).</summary>
    public void Refresh()
    {
        if (_screen == null || _client.Lobby is not { } lobby) return;
        int own = _client.HumanNumber;
        bool ready = own != 0 && lobby.Slots[own - 1].Ready;
        _screen.Status = !_captain ? _screen.Text["net.locker_watch"] : ready ? _screen.Text["net.locker_ready"] : null;
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (_screen != null) _screen.Frame = 1 + (long)(_time * 60);
        Refresh();
        base._Process(delta);
    }
}
