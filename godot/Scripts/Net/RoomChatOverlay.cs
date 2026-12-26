using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>One overlay for the life of a room, including scene changes during a conversation.</summary>
public partial class RoomChatOverlay : CanvasLayer
{
    internal static RoomChatOverlay? Instance { get; private set; }
    private NetClient _client = null!;
    private Strings _text = null!;
    private readonly Control _cover = new() { Visible = false };
    private readonly RichTextLabel _history = new() { ScrollFollowing = true, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
    private readonly LineEdit _entry = new() { MaxLength = RoomChat.MaxCharacters };
    private readonly Label _title = new();
    private readonly Label _toast = new() { MouseFilter = Control.MouseFilterEnum.Ignore, ClipText = true };
    // This physical key label is rendered by Godot, outside the pixel font.
    private string Shortcut => _text.Format("net.chat.key", "~");
    private long _until;
    private readonly System.Collections.Generic.Queue<long> _sent = new();
    internal string HistoryText => _history.GetParsedText();
    internal static bool Active => Instance?._cover.Visible == true;

    public static void Install(SceneTree tree, NetClient client, Strings text)
    {
        if (Instance?._client == client) return;
        Remove();
        Instance = new RoomChatOverlay { _client = client, _text = text, Layer = 110, Name = "RoomChat" };
        tree.Root.CallDeferred(Node.MethodName.AddChild, Instance);
    }

    public static void Remove()
    {
        if (Instance is not { } chat) return;
        Instance = null;
        chat.Close();
        chat.QueueFree();
    }

    public override void _Ready()
    {
        AddChild(_toast);
        _toast.AnchorLeft = .02f;
        _toast.AnchorRight = .76f;
        _toast.AnchorTop = _toast.AnchorBottom = .91f;
        _toast.AddThemeFontSizeOverride("font_size", 18);
        _toast.AddThemeColorOverride("font_outline_color", Colors.Black);
        _toast.AddThemeConstantOverride("outline_size", 6);
        _toast.Text = Shortcut;
        _until = NetSession.Now + 7000;
        AddChild(_cover);
        _cover.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer { AnchorLeft = .06f, AnchorRight = .94f, AnchorTop = .41f, AnchorBottom = .93f };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("091327ed"), BorderColor = new Color("4a84b5"),
            BorderWidthTop = 2, ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 10, ContentMarginBottom = 12,
        });
        _cover.AddChild(panel);
        var column = new VBoxContainer();
        panel.AddChild(column);
        _title.AddThemeColorOverride("font_color", new Color("ffdb83"));
        _title.ClipText = true;
        column.AddChild(_title);
        _history.AddThemeFontSizeOverride("normal_font_size", 18);
        _history.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(_history);
        _entry.AddThemeFontSizeOverride("font_size", 19);
        column.AddChild(_entry);
        _client.ChatReceived += Receive;
    }

    public override void _ExitTree()
    {
        _client.ChatReceived -= Receive;
        if (Instance == this) { Instance = null; Close(); }
    }

    public override void _Process(double delta)
    {
        if (Instance != this) return;
        _toast.Visible = !Active && _client.Lobby != null && !PadReader.Blocked && NetSession.Now < _until;
        if (Active && !_entry.HasFocus()) _entry.GrabFocus();
    }

    private void Receive(RoomChat line)
    {
        if (Active) { Refresh(); return; }
        _toast.Text = $"{Shortcut}   {line.Sender}   {line.Text}";
        _until = NetSession.Now + 5000;
    }

    private void Refresh()
    {
        _history.Clear();
        foreach (var line in _client.Chat)
        {
            _history.PushColor(new Color("7edafa"));
            _history.AddText(line.Sender + "  ");
            _history.Pop();
            _history.AddText(line.Text + "\n");
        }
    }

    private void Open()
    {
        _toast.Visible = false;
        PadReader.Block(true);
        _until = 0;
        _title.Text = _text["net.chat.title"];
        _cover.Visible = true;
        Refresh();
        _entry.GrabFocus();
    }

    private void Close()
    {
        if (!_cover.Visible) return;
        _entry.ReleaseFocus();
        _cover.Visible = false;
        PadReader.Block(false);
    }

    private void Submit()
    {
        string line = _entry.Text.Trim();
        if (line.Length == 0) { Close(); return; }
        if (line.Length > RoomChat.MaxCharacters || !RoomChat.SingleLine(line))
        {
            _title.Text = _text["net.chat.invalid"];
            return;
        }
        long now = NetSession.Now;
        while (_sent.Count > 0 && now - _sent.Peek() >= 3000) _sent.Dequeue();
        if (_sent.Count >= 5) { _title.Text = _text["net.chat.slow"]; return; }
        _sent.Enqueue(now);
        _client.Send(new RoomChat(line));
        _entry.Clear();
        Close();
    }

    public override void _Input(InputEvent e)
    {
        if (Instance != this || _client.Lobby == null || _client.Stage == NetClientStage.Closed ||
            e is not InputEventKey { Pressed: true } key) return;
        // Godot physical keys use the US layout. The backquote key is Ё on a Russian keyboard.
        if (key.PhysicalKeycode == (Key)0x60 || key.Keycode is (Key)0x60 or (Key)0x7e)
        {
            if (!Active && (PadReader.Blocked || ResetKey.Instance?.Asking == true)) return;
            GetViewport().SetInputAsHandled();
            if (key.Echo) return;
            if (Active) Close(); else Open();
            return;
        }
        if (!Active) return;
        if (key.Keycode is Key.Escape or Key.Enter or Key.KpEnter)
        {
            GetViewport().SetInputAsHandled();
            if (key.Echo) return;
            if (key.Keycode == Key.Escape) Close(); else Submit();
        }
        else if (key.Keycode is Key.Tab or Key.F1 or Key.F6 || ResetKey.IsReset(e)) GetViewport().SetInputAsHandled();
    }
}
