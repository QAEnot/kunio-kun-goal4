using System;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Net.Client;

namespace Kunio.Client.Net;

/// <summary>
/// E5.s: the room's match settings over the lobby in the Room phase (<see cref="RoomSettingsScreen"/>), opened by Настройки матча. The host
/// edits them: Start raises <see cref="Save"/> with the new config (the lobby sends MenuEdit Settings until the room has it) and closes; B on the first row closes without a change. The others see the room's settings read-only, following each LobbyState.
/// </summary>
public partial class NetRoomSettingsView : UiScreenView
{
    private RoomSettingsScreen _screen = null!;
    private NetClient _client = null!;
    private int _revision;

    public RoomSettingsScreen Room => _screen;

    public event Action? Close;

    /// <summary>The host's new settings (the room's config with the screen's rows).</summary>
    public event Action<Kunio.Game.Core.Flow.MatchConfig>? Save;

    protected override byte Tune => 0;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        _client = NetSession.Client!;
        var lobby = _client.Lobby!;
        _revision = lobby.Revision;
        var series = lobby.Series;
        int lead = lobby.Config.Mode == Kunio.Game.Core.Flow.MatchMode.Minibattle ? Math.Max(series.Wins(0), series.Wins(1)) : 0;
        _screen = new RoomSettingsScreen(ClientText.For(settings), lobby.Config, readOnly: !_client.IsHost, lead: lead,
            hasGames: series.Games != 0, career: lobby.Career != null);
        _screen.Started += _ =>
        {
            if (_screen.ReadOnly) return;
            NetSession.AddLog($"settings: half {_screen.Minutes} min, mode {_screen.Mode}, view {RoomSettingsScreen.Views[_screen.View]}");
            Save?.Invoke(_screen.ToConfig());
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
            _screen.Show(lobby.Config);
        }
        base._Process(delta);
    }
}
