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
/// locker room (read-only, automatically made ready by <see cref="NetWishes"/>). Created and removed by <see cref="LobbyScreen"/>.
/// <para>E25.q: the held half break of a running match shows it too (<see cref="InBreak"/>, created by <see cref="NetMatchRunner"/>): the
/// half before which it stands, only Тактика and В игру (one kit per match), В игру is CommandRequest EndBreak and has no way back
/// (Тактика closes then).</para>
/// </summary>
public partial class NetLockerView : UiScreenView
{
    private LockerRoomScreen _screen = null!;
    private NetClient _client = null!;
    private bool _captain;
    private LobbyState? _shown;
    private double _time;

    /// <summary>The lobby's wishes for this phase (set before the view enters the tree).</summary>
    public NetWishes Wishes { get; set; } = null!;

    /// <summary>Тактика or Форма chosen.</summary>
    public event Action<LockerRoomScreen.Item>? Open;

    public LockerRoomScreen Locker => _screen;

    protected override string MusicKey => Audio.Soundtrack.Assigned(InBreak ? "break" : "locker");

    /// <summary>E25.q: the half the locker room stands before (1-4).</summary>
    public int Half { get; set; } = 1;

    /// <summary>E25.q: a held half break of the running match, not the lobby's Tactics phase.</summary>
    public bool InBreak { get; set; }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        _client = Wishes.Client;
        LobbyState lobby = _client.Lobby!;
        int own = _client.HumanNumber;
        _captain = own != 0 && lobby.Slots[own - 1].Captain;
        _screen = new LockerRoomScreen(ClientText.For(settings), Math.Clamp(Half, 1, 4), 0);
        if (lobby.Career == null) _screen.Enabled.Add(LockerRoomScreen.Item.Tactics);
        _screen.Enabled.Add(LockerRoomScreen.Item.Music);
        if (!InBreak && lobby.Career == null && lobby.Config.Mode == MatchMode.Minibattle)
            _screen.Enabled.Add(LockerRoomScreen.Item.Players);
        if (KunioSession.SpriteImage != null && !InBreak) _screen.Enabled.Add(LockerRoomScreen.Item.Kit);
        if (!InBreak) _screen.PlayBlocked = () => _client.Lobby is { KitClash: true };
        if (!_captain) ReadPads = false;
        _screen.PlayRefused += () => NetSession.AddLog("locker room: kits clash, В игру refused");
        _screen.Chosen += item =>
        {
            if (!_captain) return;
            if (item == LockerRoomScreen.Item.Play) { Wishes.Ready = true; return; }
            if (item is not (LockerRoomScreen.Item.Tactics or LockerRoomScreen.Item.Kit or LockerRoomScreen.Item.Music or LockerRoomScreen.Item.Players)) return;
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
        if (!ReferenceEquals(lobby, _shown))
        {
            _shown = lobby;
            MatchConfig config = lobby.Config;
            int side = own != 0 ? NetSession.SideOf(own) : config.HostTeam;
            TeamChoice.SetNet(config, lobby.ModTeams);
            _screen.TeamFigures = WaitingView.Figures(config, side, lobby.Pick(side));
        }
        bool ready = own != 0 && lobby.Slots[own - 1].Ready;
        _screen.Status = !_captain ? _screen.Text["net.locker_watch"] : ready ? _screen.Text["net.locker_ready"] : null;
        if (InBreak && ready) _screen.Enabled.Remove(LockerRoomScreen.Item.Tactics);   // E25.q: ready ends the editing
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (_screen != null) _screen.Frame = 1 + (long)(_time * 60);
        Refresh();
        base._Process(delta);
    }
}
