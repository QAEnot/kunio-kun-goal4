using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>
/// E24.c: the lobby's Room phase on <see cref="DraftScreen"/>: each frame the newest LobbyState's draft, this client's player id and the
/// players' names go onto the screen; a captain's presses go to the server as LobbyRequests at once (the server answers with a new
/// LobbyState; a refused request changes nothing). Created and removed by <see cref="LobbyScreen"/>.
/// </summary>
public partial class NetDraftView : UiScreenView
{
    private DraftScreen _screen = null!;
    private NetClient _client = null!;

    public DraftScreen Draft => _screen;
    public event System.Action? OpenCareer;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        _client = NetSession.Acting!;                                          // E31.f
        _screen = new DraftScreen(ClientText.For(settings));
        _screen.OpenCareer += () => OpenCareer?.Invoke();
        _screen.NameOf = NameOf;
        _screen.PingOf = _client.PingMs;
        _screen.Playable = Playable;
        _screen.Request += (action, a, b) =>
        {
            if (action == LobbyAction.Ready && !NetSession.BotsPresent) return;   // E31.f: the debug room's bots are still joining
            NetSession.AddLog($"draft: {action} {a} {b}");
            _client.Request(action, a, b);
        };
        Sync();
        return _screen;
    }

    /// <summary>The newest LobbyState onto the screen (each frame; the lobby calls it before a screenshot).</summary>
    public void Sync()
    {
        if (_screen == null || _client.Lobby is not { } lobby) return;
        _screen.Draft = lobby.Draft;
        _screen.Career = lobby.Career;
        _screen.PlayerId = _client.PlayerId;
        _screen.WatchReason = WatchReason(_client, _screen.Text);
        _screen.OwnSpectator = _client.IsSpectator;
        _screen.Spectators = SpectatorLine(_client, _screen.Text);
        _screen.ConfirmSelection();
    }

    /// <summary>E30.d: «Зрители n/16: имя, имя» (the room's default limit, the server's own is not sent), empty when nobody watches.</summary>
    public static string SpectatorLine(NetClient client, Kunio.Game.Content.Text.Strings text)
    {
        if (client.Players is not { } players || client.SpectatorCount == 0) return "";
        var names = new System.Collections.Generic.List<string>();
        foreach (PlayerEntry p in players.Entries)
            if (client.IsSpectatorEntry(p)) names.Add(p.Name);
        return text.Format("draft.spectators", client.SpectatorCount, Kunio.Game.Net.Lobbies.Lobby.DefaultMaxSpectators, string.Join(", ", names));
    }

    /// <summary>E25.v: the own and the room's gameplay hash (8 hex digits each) when they differ, else empty.</summary>
    public static string WatchReason(NetClient client, Kunio.Game.Content.Text.Strings text)
    {
        if (client.Lobby is not { } lobby || client.SameGameplay) return "";
        string own = NetSession.GameplayHashText, room = System.Convert.ToHexString(lobby.GameplayHash);
        return text.Format("draft.pack_hashes", own.Length >= 8 ? own[..8] : "-", room[..8]);
    }

    public override void _Process(double delta)
    {
        Sync();
        base._Process(delta);
    }

    private string NameOf(int id)
    {
        if (_client.Players != null)
            foreach (PlayerEntry p in _client.Players.Entries)
                if (p.PlayerId == id) return p.Name;
        return "#" + id;
    }

    private bool Playable(int id)
    {
        if (_client.Players != null)
            foreach (PlayerEntry p in _client.Players.Entries)
                if (p.PlayerId == id) return p.Matches;
        return true;
    }
}
