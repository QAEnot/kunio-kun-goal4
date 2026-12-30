using System;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Net.Client;

namespace Kunio.Client.Net;

/// <summary>
/// The room owner sets the series rules in the draft. The home captain can also open this screen
/// before picking a team to edit the next match's conditions. Others follow the lobby read-only.
/// </summary>
public partial class NetRoomSettingsView : UiScreenView
{
    private RoomSettingsScreen _screen = null!;
    private NetClient _client = null!;
    private int _revision;

    public RoomSettingsScreen Room => _screen;

    public event Action? Close;

    /// <summary>The new settings (the room's config with the screen's rows).</summary>
    public event Action<Kunio.Game.Core.Flow.MatchConfig, int>? Save;

    protected override byte Tune => 0;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        _client = NetSession.Acting!;
        var lobby = _client.Lobby!;
        _revision = lobby.Revision;
        var series = lobby.Series;
        int lead = lobby.Config.Mode == Kunio.Game.Core.Flow.MatchMode.Minibattle ? Math.Max(series.Wins(0), series.Wins(1)) : 0;
        bool conditions = lobby.Phase == Kunio.Game.Net.Messages.LobbyPhase.TeamSelect;
        bool edit = conditions ? lobby.CanEditConditions(_client.PlayerId) : _client.IsHost;
        _screen = new RoomSettingsScreen(ClientText.For(settings), lobby.Config, readOnly: !edit, lead: lead,
            hasGames: series.Games != 0 || lobby.Reselecting, career: lobby.Career != null, hostInterval: lobby.HostInterval, conditions: conditions);
        _screen.Started += _ =>
        {
            if (_screen.ReadOnly) return;
            NetSession.AddLog($"settings: half {_screen.Minutes} min, mode {_screen.Mode}, view {RoomSettingsScreen.Views[_screen.View]}");
            Save?.Invoke(_screen.ToConfig(), _screen.HostInterval);
            Close?.Invoke();
        };
        _screen.Leave += () => Close?.Invoke();
        return _screen;
    }

    public override void _Process(double delta)
    {
        if (_screen != null && _screen.ReadOnly && _client.Lobby is { } lobby && _revision != lobby.Revision)
        {
            _revision = lobby.Revision;
            _screen.Show(lobby.Config, lobby.HostInterval);
        }
        base._Process(delta);
    }
}
