using Godot;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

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
        string? line = Line();
        _panel.Visible = line != null;
        if (line != null && _label.Text != line) _label.Text = line;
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
