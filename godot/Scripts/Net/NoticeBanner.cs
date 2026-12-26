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

    public static NoticeBanner For(NetClient client, Strings text) => new() { _client = client, _text = text, Layer = 100 };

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

    public override void _Process(double delta)
    {
        string? line = Line() ?? Recovery();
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
            return hint == null ? null : _text[hint];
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
