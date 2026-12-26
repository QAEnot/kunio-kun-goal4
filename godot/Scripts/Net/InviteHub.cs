using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

internal partial class InviteHub : Node
{
    internal static InviteHub? Instance { get; private set; }
    private const string Profile = "user://invitations.cfg";
    private readonly ConfigFile _profile = new();
    private readonly CancellationTokenSource _stop = new();
    private string? _pending;
    private bool _ready, _smoke;
    private ConfirmationDialog? _dialog;
    private Strings Texts => ClientText.For(new SettingsStore().Load());
    internal static bool IsExternal(string value) => value.StartsWith(RoomInvite.Scheme, StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("KUNIO|2|", StringComparison.OrdinalIgnoreCase);

    internal static bool ValidArguments()
    {
        string[] args = VersionLauncher.Args;
        int marker = Array.IndexOf(args, "--invite");
        return marker < 0 || marker == args.Length - 2 && !args[^1].StartsWith("-", StringComparison.Ordinal);
    }

    internal static bool ForwardOrStart(SceneTree tree)
    {
        if (TeamEditor.TeamEditorView.Requested() || VersionLauncher.Args.Any(a => a.StartsWith("--smoke", StringComparison.Ordinal))
            || UpdateReleaseSmoke.On || DisplayServer.GetName() == "headless") return false;
        string[] args = VersionLauncher.Args;
        int index = Array.IndexOf(args, "--invite");
        string? source = index >= 0 ? (index == args.Length - 2 ? args[index + 1] : "") :
            args.FirstOrDefault(a => a.EndsWith(".kunio", StringComparison.OrdinalIgnoreCase) || IsExternal(a));
        string? pending = null;
        if (source != null)
        {
            pending = RoomInvite.TryOpen(source, out var invite) ? invite!.Encode() : InviteActivation.ReadFile(source) ?? "";
            if (pending.Length > 0 && InviteActivation.Forward(pending))
            {
                tree.Quit();
                return true;
            }
        }
        Instance = new InviteHub { _pending = pending, ProcessMode = ProcessModeEnum.Always };
        tree.Root.CallDeferred(MethodName.AddChild, Instance);
        return false;
    }

    public override void _Ready()
    {
        if (_smoke) return;
        _profile.Load(Profile);
        InviteDirectory.CustomAddress = _profile.GetValue("user", "directory", "").AsString();
        GetWindow().FilesDropped += Drop;
        _ = Task.Run(() => InviteActivation.Listen(
            value => Interlocked.CompareExchange(ref _pending, value, null) == null, _stop.Token));
    }

    public override void _ExitTree()
    {
        if (_smoke) return;
        _stop.Cancel();
        GetWindow().FilesDropped -= Drop;
        Instance = null;
    }

    internal static void Smoke(Node parent)
    {
        var hub = new InviteHub { _smoke = true };
        parent.AddChild(hub);
        var room = RoomInvite.Temporary("example.org", "7777", new string('A', 32))!;
        hub.Open(room.Link(), new NetConfig(), "");
        if (hub._dialog is not { Visible: true } preview) throw new InvalidOperationException("No invitation dialog");
        preview.Hide();
        hub.Preferences("Local");
        if (hub._dialog is not { Visible: true } preferences) throw new InvalidOperationException("No invitation preferences");
        preferences.Hide();
        hub.QueueFree();
        GD.Print("KUNIO SMOKE INVITE dialogs ok");
    }

    private void Drop(string[] paths)
    {
        if (paths.Length == 1 && paths[0].EndsWith(".kunio", StringComparison.OrdinalIgnoreCase))
            Interlocked.CompareExchange(ref _pending, InviteActivation.ReadFile(paths[0]) ?? "", null);
    }

    internal bool StartPending()
    {
        _ready = true;
        return _pending != null;
    }

    public override void _Process(double delta)
    {
        if (!_ready || _pending == null || Kunio.Client.Input.PadReader.Blocked || _dialog != null || GetTree().CurrentScene == null ||
            GetTree().CurrentScene is RomPicker { Loading: true }) return;
        string? value = Interlocked.Exchange(ref _pending, null);
        if (value == null) return;
        if (GetWindow().Mode == Window.ModeEnum.Minimized) GetWindow().Mode = Window.ModeEnum.Windowed;
        GetWindow().GrabFocus();
        Open(value, JoinScreen.LoadConfigs().Values, "", external: true);
    }

    private (ConfirmationDialog Dialog, VBoxContainer Box) Form(string title, string ok)
    {
        var dialog = new ConfirmationDialog { Title = title, OkButtonText = ok, Exclusive = true,
            DialogHideOnOk = false, ProcessMode = ProcessModeEnum.Always };
        Ui.GameButton.StyleDialog(dialog);
        _dialog = dialog;
        Kunio.Client.Input.PadReader.Block(true);
        AddChild(dialog);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(390, 0) };
        dialog.AddChild(box);
        dialog.VisibilityChanged += () =>
        {
            if (dialog.Visible) return;
            if (_dialog == dialog)
            {
                _dialog = null;
                Kunio.Client.Input.PadReader.Block(false);
            }
            dialog.QueueFree();
        };
        return (dialog, box);
    }

    private static LineEdit Field(VBoxContainer box, string label, string value, int max)
    {
        box.AddChild(new Label { Text = label });
        var field = new LineEdit { Text = value, MaxLength = max };
        box.AddChild(field);
        return field;
    }

    internal string Nick(string fallback)
    {
        string saved = _profile.GetValue("user", "nickname", "").AsString();
        return saved.Length == 0 ? fallback : saved;
    }

    internal void OfferRegistration()
    {
        if (_dialog != null || _pending != null || !OperatingSystem.IsWindows() || OS.HasFeature("editor") ||
            _profile.GetValue("user", "offered", false).AsBool()) return;
        var t = Texts;
        var (dialog, box) = Form(t["net.invite"], t["invite.enable"]);
        box.AddChild(new Label { Text = t["invite.register"] + "?" });
        var result = new Label();
        box.AddChild(result);
        dialog.Confirmed += () =>
        {
            if (InviteActivation.Register(OS.GetExecutablePath())) dialog.Hide();
            else result.Text = t["invite.failed"];
        };
        _profile.SetValue("user", "offered", true);
        _profile.Save(Profile);
        dialog.PopupCentered();
    }

    internal void Preferences(string fallback)
    {
        if (_dialog != null) return;
        var t = Texts;
        var (dialog, box) = Form(t["net.invite"], t["invite.save"]);
        var nick = Field(box, t["net.name"], Nick(fallback), 32);
        var auto = new CheckBox { Text = t["invite.auto"], ButtonPressed = _profile.GetValue("user", "auto", false).AsBool() };
        box.AddChild(auto);
        var register = new Ui.GameButton { Caption = t["invite.register"], Visible = OperatingSystem.IsWindows() && !OS.HasFeature("editor") };
        box.AddChild(register);
        var directory = Field(box, t["invite.directory"], InviteDirectory.CustomAddress, 256);
        directory.PlaceholderText = InviteDirectory.Address?.AbsoluteUri ?? "https://…";
        var code = Field(box, t["invite.code"], "", 11);
        var resolve = new Ui.GameButton { Caption = t["net.join"], Disabled = InviteDirectory.Address == null };
        box.AddChild(resolve);
        var status = new Label { Text = resolve.Disabled ? t["invite.offline"] : "" };
        box.AddChild(status);
        register.Pressed += () => status.Text = t[InviteActivation.Register(OS.GetExecutablePath()) ? "invite.registered" : "invite.failed"];
        dialog.Confirmed += () =>
        {
            if (nick.Text.Trim().Length != 0 && FieldPaste.Clean(FieldPaste.PlayerName, nick.Text) == null)
            { status.Text = t["net.bad_name"]; return; }
            string url = directory.Text.Trim();
            if (url.Length > 0 && InviteDirectory.Parse(url) == null)
            { status.Text = t["invite.bad_url"]; return; }
            _profile.SetValue("user", "directory", url);
            InviteDirectory.CustomAddress = url;
            _profile.SetValue("user", "nickname", nick.Text.Trim());
            _profile.SetValue("user", "auto", auto.ButtonPressed);
            if (_profile.Save(Profile) == Error.Ok) dialog.Hide();
            else status.Text = t["invite.failed"];
        };
        resolve.Pressed += () =>
        {
            if (InviteCode.Normalize(code.Text) is not { } normalized) { status.Text = t["net.invite.invalid"]; return; }
            string name = nick.Text.Trim();
            dialog.Hide();
            Open(normalized, new NetConfig { PlayerName = name }, "");
        };
        dialog.PopupCentered();
    }

    internal async void Open(string value, NetConfig local, string password, bool external = false)
    {
        if (_dialog != null || KunioSession.Content == null) return;
        var t = Texts;
        if (InviteCode.Normalize(value) is { } code)
        {
            var scene = GetTree().CurrentScene;
            if (InviteDirectory.Address == null)
            {
                Preferences(local.PlayerName);
                return;
            }
            value = await InviteDirectory.Exchange(code, false) ?? "";
            if (!IsInstanceValid(this) || !IsInsideTree() || GetTree().CurrentScene != scene || _dialog != null) return;
        }
        if (!RoomInvite.TryOpen(value, out var parsed) || parsed == null)
        {
            var (error, area) = Form(t["net.invite"], "OK");
            area.AddChild(new Label { Text = t["net.invite.invalid"] });
            error.Confirmed += error.Hide;
            error.PopupCentered();
            return;
        }
        RoomInvite room = parsed;
        bool active = NetSession.Client != null || NetSession.Host != null;
        if (active && room.Address == NetSession.ShareAddress && room.Port == NetSession.SharePort.ToString() &&
            room.Mednafen == NetSession.Mednafen && (room.Key == NetSession.ShareKey || room.Ticket)) return;

        string initial = external || local.PlayerName.Length == 0 ? Nick(local.PlayerName) : local.PlayerName;
        var (dialog, box) = Form(t["invite.title"], t["net.join"]);
        string transport = room.Mednafen ? "Mednafen" : t["net.direct"];
        box.AddChild(new Label { Text = $"{transport}   {room.Address}   ·   {room.Port}" });
        if (active) box.AddChild(new Label { Text = t["invite.switch"] });
        else if (external && GetTree().CurrentScene is not (RomPicker or JoinScreen))
            box.AddChild(new Label { Text = t["invite.offline_leave"] });
        var nick = Field(box, t["net.name"], initial.Length == 0 ? "Player_" + Random.Shared.Next(1000, 10000) : initial, 32);
        var remember = new CheckBox { Text = t["invite.remember"], ButtonPressed = true };
        box.AddChild(remember);
        var watch = new CheckBox { Text = t["net.role.watch"], ButtonPressed = local.Watch };
        box.AddChild(watch);
        var pass = room.Mednafen ? Field(box, t["net.med.password"], local.Mednafen && local.Address == room.Address &&
            local.Port == room.Port ? password : "", 64) : null;
        if (pass != null) pass.Secret = true;
        var status = new Label();
        box.AddChild(status);
        void Join()
        {
            if (_dialog != dialog) return;
            if (FieldPaste.Clean(FieldPaste.PlayerName, nick.Text) is not { } name)
            { status.Text = t["net.bad_name"]; return; }
            if (remember.ButtonPressed)
            {
                _profile.SetValue("user", "nickname", name.Value);
                _profile.Save(Profile);
            }
            SettingsOverlay.Instance?.Close();
            NetSession.Leave();
            KunioSession.ResetGame();
            GetTree().Paused = false;
            try
            {
                NetSession.Join(room.Address, int.Parse(room.Port), room.Key, name.Value,
                    role: watch.ButtonPressed ? HelloRole.Watch : HelloRole.Play, mednafen: room.Mednafen,
                    password: pass?.Text ?? "", ticket: room.Ticket, invited: true);
                dialog.Hide();
                GetTree().ChangeSceneToFile(LobbyScreen.ScenePath);
            }
            catch (Exception e) when (e is InvalidOperationException or System.Net.Sockets.SocketException or ArgumentException
                or FormatException or System.Security.Cryptography.CryptographicException or PlatformNotSupportedException)
            {
                NetSession.Leave();
                dialog.Hide();
                JoinScreen.Notice = t["net.connect_failed"];
                GetTree().ChangeSceneToFile(JoinScreen.ScenePath);
            }
        }
        dialog.Confirmed += Join;
        nick.TextSubmitted += _ => Join();
        if (pass != null) pass.TextSubmitted += _ => Join();
        dialog.PopupCentered();
        nick.GrabFocus();
        nick.SelectAll();
        if (external && !active && GetTree().CurrentScene is JoinScreen && !room.Mednafen && !room.Ticket &&
            initial.Length > 0 && _profile.GetValue("user", "auto", false).AsBool() &&
            RoomInvite.From(local)?.Encode() == room.Encode()) Join();
    }
}
