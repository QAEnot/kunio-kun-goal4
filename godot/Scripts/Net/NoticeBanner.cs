using Godot;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server.Health;

namespace Kunio.Client.Net;

/// <summary>
/// E29.i (docs/ADMIN.md §9): the server's notice as a banner at the bottom of the screen, over the lobby and the match (below the
/// score): the operator's text for 8 s, a shutdown or restart countdown until it ends (counted on the client from the notice's
/// receipt), "cancelled" for 3 s. Added by <see cref="LobbyScreen"/> and <see cref="NetMatchRunner"/>.
/// </summary>
public partial class NoticeBanner : CanvasLayer
{
    private const long InfoMs = 8000, CancelledMs = 3000;
    private NetClient _client = null!;
    private Strings _text = null!;
    private PanelContainer _panel = null!;
    private Label _label = null!;

    private PauseHold? _hold;
    public static NoticeBanner For(NetClient client, Strings text, PauseHold? hold = null) =>
        new() { _client = client, _text = text, _hold = hold, Layer = 100 };

    public override void _Ready()
    {
        if (NetSession.SmokeSeconds > 0) CheckRecoveryHints();
        _panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _panel.AnchorLeft = 0.1f;
        _panel.AnchorRight = 0.9f;
        _panel.AnchorTop = _panel.AnchorBottom = 0.86f;
        _panel.GrowVertical = Control.GrowDirection.Both;
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.75f), ContentMarginLeft = 12,
            ContentMarginRight = 12, ContentMarginTop = 6, ContentMarginBottom = 6 });
        _label = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _label.AddThemeFontSizeOverride("font_size", 22);
        _label.AddThemeColorOverride("font_color", new Color(1, 0.95f, 0.6f));
        _panel.AddChild(_label);
        AddChild(_panel);
    }

    // A prompt never takes over the controls while the ball is in play.
    private LobbyState? _seenRequest;
    private string? _returnHint;
    private long _hintUntil;

    private bool _invited;
    private long _joinedUntil;

    private string? Invitation()
    {
        int id = _client.PlayerId;
        if (_client.Lobby?.Invitation is { } seat && (id == seat.Captain || id == seat.Guest))
        {
            _invited = id == seat.Guest;
            if (seat.Accepted) return _text["seat.accepted"];
            return _text[_invited ? "seat.incoming" : "seat.pending"];
        }
        if (_invited && _client.HumanNumber > 0) _joinedUntil = NetSession.Now + CancelledMs;
        _invited = false;
        return NetSession.Now < _joinedUntil ? _text.Format("seat.joined", _client.HumanNumber) : null;
    }

    private string? Cancellation()
    {
        var lobby = _client.Lobby;
        if (!ReferenceEquals(lobby, _seenRequest))
        {
            bool waiting = _returnHint == "net.cancel.pending";
            _seenRequest = lobby;
            if (lobby == null || !lobby.CanRequestReturn(_client.PlayerId) && !lobby.CanEndSeries(_client.PlayerId)) _returnHint = null;
            else if (lobby.ReturnAskedBy != 0)
                _returnHint = lobby.ReturnAskedBy == _client.PlayerId ? "net.cancel.pending" :
                    lobby.RequestedAction == ReturnAction.EndSeries ? "net.end.incoming" :
                    lobby.RematchRequested ? "net.rematch.incoming" : "net.cancel.incoming";
            else if (waiting)
            {
                _returnHint = "net.cancel.declined";
                _hintUntil = NetSession.Now + CancelledMs;
            }
            else if (_returnHint is "net.cancel.incoming" or "net.rematch.incoming" or "net.end.incoming") _returnHint = null;
        }
        if (_returnHint == "net.cancel.declined" && NetSession.Now >= _hintUntil) _returnHint = null;
        return _returnHint == null ? null : _text[_returnHint];
    }

    public override void _Process(double delta)
    {
        string? line = Cancellation() ?? Invitation() ?? Line() ?? Recovery();
        _panel.Visible = line != null;
        if (line != null && _label.Text != line) _label.Text = line;
    }

    // Keep an operator's notification above these local hints. Derive the
    // current role from the live roster, never from the role originally requested.
    private string? Recovery()
    {
        if (NetSession.ReturnDeniedAt is { } at && NetSession.Now - at < InfoMs)
            return _text["net.return.unavailable"];
        if (_client.Match is not { } match) return null;
        var session = match.Session;
        if (session.Stuck) return _text["net.return.sync"];
        if (session.Human == 0 || _client.Players == null || session.InHeldBreak) return null;
        foreach (var player in _client.Players.Entries)
        {
            if (player.PlayerId != _client.PlayerId) continue;
            bool extended = session.Match.HumanAt(0) >= 0;
            bool reserve = extended && session.Match.PositionOf(session.Human) < 0 && !session.Match.Changeable;
            string? hint = RecoveryKey(player, reserve);
            if (hint != null) return _text[hint];
            if (_hold is not { Available: true } hold) return null;
            return hold.RemainingSeconds > 0 ? _text.Format("net.cover.wait", hold.RemainingSeconds) : _text["net.cover.hold"];
        }
        return null;
    }

    private static string? RecoveryKey(PlayerEntry player, bool reserve)
    {
        if (player.Waiting) return "net.return.pause";
        return (HealthState)player.Health switch
        {
            HealthState.Away => "net.return.away",
            HealthState.Stalled => "net.return.sync",
            HealthState.Disconnected => "net.return.disconnected",
            _ => reserve ? "net.return.reserve" : null,
        };
    }

    private static void CheckRecoveryHints()
    {
        var active = new PlayerEntry(1, "test", 0);
        var waiting = new PlayerEntry(1, "test", PlayerEntry.WaitingFlag);
        var away = new PlayerEntry(1, "test", (int)HealthState.Away << PlayerEntry.HealthShift);
        if (RecoveryKey(active, false) != null || RecoveryKey(active, true) != "net.return.reserve" ||
            RecoveryKey(waiting, true) != "net.return.pause" || RecoveryKey(away, true) != "net.return.away")
            throw new System.InvalidOperationException("Incorrect recovery hint");
    }

    private string? Line()
    {
        if (_client.Notice is not ServerNotice notice) return null;
        long age = _client.NowMs - _client.NoticeAtMs;
        switch (notice.Kind)
        {
            case NoticeKind.Info:
                return age < InfoMs ? notice.Text : null;
            case NoticeKind.Cancelled:
                return age < CancelledMs ? _text.Get("net.notice.cancelled") : null;
            default:
                long left = (notice.Seconds * 1000L - age + 999) / 1000;
                if (left <= 0) return null;
                return _text.Format(notice.Kind == NoticeKind.Shutdown ? "net.notice.shutdown" : "net.notice.restart", left);
        }
    }
}
