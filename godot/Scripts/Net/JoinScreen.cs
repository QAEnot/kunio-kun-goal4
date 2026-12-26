using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>
/// Direct and Mednafen rooms share the same menu and profiles. The room key is visible
/// and protected with Windows DPAPI in user://netplay.cfg. The optional Mednafen server password is masked and transient.
/// E22.l: drawn by <see cref="JoinMenuScreen"/> in the game's UI kit; while a field is typed into the keyboard goes to it (the pads
/// are not read).
/// <para>E30.d: Роль Играть / Смотреть is the Hello role wish (remembered too); the server may grant the other role when the wished one
/// is full.</para>
/// <para>E31.a: the file holds several configs (<see cref="NetConfigs"/>): Сохранить stores the screen into the shown one (the new
/// one is appended), Удалить asks and removes it; Создать/Подключиться update a stored config with the values used, a new one is
/// stored only by Сохранить.</para>
/// </summary>
public partial class JoinScreen : UiScreenView
{
    public const string ScenePath = "res://Scenes/Join.tscn";
    private const string ConfigPath = "user://netplay.cfg";

    private Strings _text = null!;
    private JoinMenuScreen _menu = null!;

    /// <summary>A message for the next time the screen opens (why the last connection ended).</summary>
    public static string? Notice { get; set; }

    /// <summary>E30.i: <c>--join &lt;address:port&gt;</c> of a restart in another version: the next opening fills the address and the
    /// port in, asks for the room key (never stored) and joins on Enter.</summary>
    public static string? Prefill { get; set; }

    private bool _joinOnEnter;
    private bool _smokeJoin;                                                    // E30.p: Test-UpdateRelease.ps1 types the key

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        _text = ClientText.For(settings);
        string? reconnect = NetSession.LastRoom is { } last && NetSession.Host == null
            ? "F5 " + _text.Format("net.reconnect", last.Address, last.Port)
            : null;
        // Smoke pictures must never contain a saved address or key.
        var configs = IsSmoke ? new NetConfigs() : LoadConfigs();
        // The isolated release smoke never loads the script's on-disk profile.
        if (UpdateReleaseSmoke.Mode is "accept" or "decline")
            configs.Save(new NetConfig { PlayerName = "e30p-" + UpdateReleaseSmoke.Mode });
        _menu = new JoinMenuScreen(_text, configs, reconnect);
        if (!IsSmoke && _menu.Shown.PlayerName.Length == 0 && InviteHub.Instance?.Nick("") is { Length: > 0 } nickname)
            _menu.Paste(FieldPaste.PlayerName, new PastedText(nickname));
        if (configs.NeedsMigration) SaveConfigs();
        if (configs.HasLockedKey) _menu.Message = _text["net.no_key"];
        if (Missing() is { } missing) _menu.Message = missing;
        if (Notice != null) { _menu.Message = Notice; Notice = null; }
        _menu.EditChanged += editing =>
        {
            ReadPads = !editing;
            if (editing && !IsSmoke) OfferPaste();
        };
        _menu.Chosen += Choose;
        _menu.FinishField += FinishField;
        _menu.Switched += () => SaveConfigs();                                          // E31.a: the config shown is remembered
        if (Prefill is { } join && Kunio.Game.Update.VersionStart.TrySplitAddress(join, out string host, out int port))
        {
            _menu.Fill(host, port.ToString(CultureInfo.InvariantCulture), key: "");
            _menu.Watch = false;
            _menu.Edit(JoinMenuScreen.Row.Key);
            _menu.Message = _text.Format("net.join_key", Kunio.Game.Net.Messages.Hello.CurrentGameVersion, join);
            _joinOnEnter = true;
            _smokeJoin = UpdateReleaseSmoke.On;                                  // E30.p: test-only (KUNIO_SMOKE_UPDATE)
            if (UpdateReleaseSmoke.Mode == "decline") _menu.Watch = true;
        }
        Prefill = null;
        return _menu;
    }

    private GameButton? _inviteOptions;

    protected override void AddExtraCommands(HBoxContainer bar)
    {
        _inviteOptions = new GameButton { Caption = _text["net.invite"] + " F6", TooltipText = _text["net.invite.shortcut"] };
        _inviteOptions.Pressed += () => InviteHub.Instance?.Preferences(_menu.Shown.PlayerName);
        bar.AddChild(_inviteOptions);
    }

    private void FinishField(bool confirm)
    {
        bool join = _joinOnEnter && confirm && _menu.Editing == (int)JoinMenuScreen.Row.Key
            && _menu.Value(JoinMenuScreen.Row.Key).Trim().Length > 0;
        _menu.EndEdit();
        if (join) { _joinOnEnter = false; Go(hosting: false); }
    }

    public override void _Process(double delta)
    {
        if (_inviteOptions != null)
            _inviteOptions.Disabled = _menu.Prompt != null || _menu.Editing >= 0 || InviteHub.Instance == null;
        _menu.Frame++;
        if (_menu.Frame == 2 && !IsSmoke && !_joinOnEnter && _menu.Editing < 0 && _menu.Prompt == null && _menu.Message == null)
            InviteHub.Instance?.OfferRegistration();
        base._Process(delta);
        if (IsSmoke && _menu.Frame == 2 && System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } shots)
        {
            System.IO.Directory.CreateDirectory(shots);                          // E22.l: development screenshot
            SavePng(System.IO.Path.Combine(shots, "e22l-join.png"));
            if (NetSession.SmokeSeconds > 0) _menu.Ask(_text["net.paste_offer_1"], _text["net.paste_offer_2"], () => { });
        }
        else if (_menu.Frame == 4 && NetSession.SmokeSeconds > 0 && System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } more)
        {
            SavePng(System.IO.Path.Combine(more, "e31b-paste-offer.png"));     // E31.b: the paste offer's box
            _menu.Answer(false);
            _menu.Configs.Save(new NetConfig { Name = "6x6", Address = "127.0.0.1", Key = "Team-1", PlayerName = "Kunio" });
            _menu.Load();
            _menu.Update(new byte[] { Kunio.Client.Input.PadBits.Down, 0, 0, 0 });
            _menu.Update(new byte[] { Kunio.Client.Input.PadBits.Right, 0, 0, 0 });
        }
        else if (_menu.Frame == 6 && NetSession.SmokeSeconds > 0 && System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } relay)
        {
            SavePng(System.IO.Path.Combine(relay, "e34a-mednafen.png"));
            InviteSmoke(relay);
            QueueFree();                                                        // the netplay smoke's pictures only
        }
        if (_smokeJoin && _menu.Frame == 3)                                     // E30.p: the picture of --join, then the key and Enter
        {
            _smokeJoin = false;
            _menu.Answer(yes: false);                                           // E31.b: the developer's clipboard offered: Esc
            UpdateReleaseSmoke.JoinShown(this);
            foreach (char c in UpdateReleaseSmoke.Key) _menu.Type(c);
            _menu.EndEdit();
            _joinOnEnter = false;
            Go(hosting: false);
        }
    }

    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key) return;
        if (key.Keycode == Key.F6 && !key.Echo && _menu.Prompt == null && _menu.Editing < 0 && !Kunio.Client.Input.PadReader.Blocked)
        {
            GetViewport().SetInputAsHandled();
            InviteHub.Instance?.Preferences(_menu.Shown.PlayerName);
            return;
        }
        if (key.Keycode == Key.F5 && !key.Echo && _menu.Prompt == null && _menu.Editing < 0 &&
            _menu.ReconnectText != null && !Kunio.Client.Input.PadReader.Blocked)
        {
            GetViewport().SetInputAsHandled();
            Choose(JoinMenuScreen.Row.Reconnect);
            return;
        }
        if (IsPaste(key) && _menu.Prompt == null)
        {
            GetViewport().SetInputAsHandled();
            if (key.Echo) return;
            string value = Clipboard();
            if (InviteHub.IsExternal(value) || RoomInvite.LooksLike(value) || _menu.FieldAtCursor < 0 ||
                (_menu.Editing < 0 && value.Length == 11 && InviteCode.Normalize(value) != null))
            {
                PreviewInvite(value);
                IgnoreHeldPads();
            }
            else PasteInto(_menu.FieldAtCursor, value);
            return;
        }
        if (_menu.Editing < 0) return;
        GetViewport().SetInputAsHandled();
        if (_menu.Prompt != null)                                               // E31.b: the paste offer over the field
        {
            if (key.Echo) return;
            if (key.Keycode is Key.Enter or Key.KpEnter || IsPaste(key)) _menu.Answer(yes: true);
            else if (key.Keycode == Key.Escape) _menu.Answer(yes: false);
            return;
        }
        switch (key.Keycode)
        {
            case Key.Enter or Key.KpEnter or Key.Escape:
                FinishField(key.Keycode != Key.Escape);
                break;
            case Key.Backspace:
                _menu.Erase();
                break;
            default:
                if (key.Unicode > 0) _menu.Type((char)key.Unicode);
                break;
        }
    }

    // E31.b: Ctrl+V (also Cmd+V, Shift+Insert), by the key's place too (a Cyrillic layout).
    private static bool IsPaste(InputEventKey key) =>
        ((key.CtrlPressed || key.MetaPressed) && (key.Keycode == Key.V || key.PhysicalKeycode == Key.V))
        || (key.ShiftPressed && key.Keycode == Key.Insert);

    private static string Clipboard() => DisplayServer.ClipboardGet();

    private void PasteInto(int field, string clipboard)
    {
        if (FieldPaste.Clean(field, clipboard) is { } text) _menu.Paste(field, text);
        else _menu.Message = _text["net.paste_bad"];
    }

    /// <summary>E31.b (developer 2026-12-17): when typing starts and the clipboard holds a valid text for the field (and the field does
    /// not already hold it), the box «Enter — вставить из буфера / Esc — ввести вручную»; Enter pastes, Esc leaves manual typing.</summary>
    private void OfferPaste()
    {
        int field = _menu.Editing;
        string value = Clipboard();
        if (field < 0 || InviteHub.IsExternal(value) || RoomInvite.LooksLike(value) || FieldPaste.Clean(field, value) is not { } text ||
            text.Value == _menu.Value((JoinMenuScreen.Row)field)) return;
        _menu.Ask(_text["net.paste_offer_1"], _text["net.paste_offer_2"], () => _menu.Paste(field, text));
    }

    private void CopyInvite()
    {
        var invite = RoomInvite.From(_menu.Shown);
        if (invite == null) { _menu.Message = _text["net.invite.need"]; return; }
        _menu.Ask(_text["net.invite.private"], _text["net.invite.copy_confirm"], () =>
        {
            string value = invite.Encode();
            DisplayServer.ClipboardSet(value);
            _menu.Message = _text[Clipboard() == value ? "net.invite.copied" : "net.invite.copy_failed"];
        });
    }

    // Headless smoke uses isolated profiles and no OS clipboard. Neither screenshot
    // contains a real invitation, room key or saved endpoint.
    private void InviteSmoke(string shots)
    {
        var host = new NetConfig { Address = "example.org", Port = "7777", Key = "smoke" };
        string code = RoomInvite.From(host)!.Encode();
        _menu.Fill("other.example", "4046", "");
        _menu.Watch = true;
        var before = _menu.Shown;
        PreviewInvite(code);
        if (_menu.Prompt == null) throw new InvalidOperationException("No invitation preview");
        Redraw();
        SavePng(System.IO.Path.Combine(shots, "e42e-preview.png"));
        _menu.Answer(false);
        PreviewInvite(code + "|bad");
        if (_menu.Prompt != null || !before.SameAs(_menu.Shown) || _menu.Configs.IsNew)
            throw new InvalidOperationException("Invitation changed a profile");
        _menu.Paste(FieldPaste.PlayerName, new PastedText(""));
        PreviewInvite(code);
        _menu.Answer(true);
        if (!_menu.Configs.IsNew || !_menu.Watch || _menu.Shown.Address != host.Address || _menu.Shown.Key != host.Key ||
            _menu.Editing != FieldPaste.PlayerName || _menu.Configs[0].PlayerName != "Kunio")
            throw new InvalidOperationException("Invitation form did not preserve the local role");
        GD.Print("KUNIO SMOKE INVITATION ok");
    }

    private void PreviewInvite(string value)
    {
        if (!IsSmoke && InviteHub.Instance is { } hub &&
            (InviteHub.IsExternal(value) || RoomInvite.LooksLike(value) || InviteCode.Normalize(value) != null))
        {
            _menu.EndEdit();
            hub.Open(value, _menu.Shown, _menu.Value(JoinMenuScreen.Row.Password));
            return;
        }
        if (!RoomInvite.TryParse(value, out var invite) || invite == null)
        { _menu.Message = _text["net.invite.invalid"]; return; }
        _menu.EndEdit();
        _joinOnEnter = false;
        string name = _menu.Value(JoinMenuScreen.Row.Name).Trim();
        string link = invite.Mednafen ? "Mednafen" : _text["net.direct"];
        string role = _text[_menu.Watch ? "net.role.watch" : "net.role.play"];
        string host = invite.Address.Contains(':') ? "[" + invite.Address + "]" : invite.Address;
        string action = name.Length == 0 ? "net.invite.set_name" : "net.invite.join_confirm";
        _menu.Ask($"{link}\n{host}:{invite.Port}\n{role}\n{name}", _text[action], () =>
        {
            _menu.Accept(invite);
            if (name.Length == 0) _menu.Edit(JoinMenuScreen.Row.Name);
            else Go(hosting: false);
        });
    }

    private void Choose(JoinMenuScreen.Row row)
    {
        switch (row)
        {
            case JoinMenuScreen.Row.Invite:
                if (_menu.CopyInvite) CopyInvite();
                else PreviewInvite(Clipboard());
                break;
            case JoinMenuScreen.Row.Host: Go(hosting: true); break;
            case JoinMenuScreen.Row.Join: Go(hosting: false); break;
            case JoinMenuScreen.Row.Reconnect when Missing() is { } missing:
                _menu.Message = missing;
                break;
            case JoinMenuScreen.Row.Reconnect when NetSession.LastRoom is { } last:
                // E5.k: the connection dropped; within 5 minutes the server gives the slot back to the same token.
                try
                {
                    NetSession.Join(last.Address, last.Port, last.Key, last.Name, last.Token, last.Role, last.Mednafen, last.Password, resume: true, ticket: last.Ticket);
                }
                catch (Exception e) when (ConnectionError(e))
                {
                    _menu.Message = _text.Format("net.failed", e.Message);
                    NetSession.Leave();
                    break;
                }
                GetTree().ChangeSceneToFile(LobbyScreen.ScenePath);
                break;
            case JoinMenuScreen.Row.Back:
                NetSession.Leave();
                GetTree().ChangeSceneToFile("res://Scenes/Boot.tscn");
                break;
            case JoinMenuScreen.Row.Save:
                if (SaveShown()) _menu.Message = _text.Format("net.config_saved", _menu.Configs.Current + 1);
                break;
            case JoinMenuScreen.Row.Delete when _menu.Configs.IsNew:
                _menu.Message = _text["net.delete_new"];
                break;
            case JoinMenuScreen.Row.Delete:
                string label = ConfigLabel(_menu.Configs.Values, _menu.Configs.Current);
                _menu.Ask(_text.Format("net.delete_confirm", label), _text["net.confirm_keys"], () =>
                {
                    _menu.Configs.Delete();
                    _menu.Load();
                    if (SaveConfigs()) _menu.Message = _text.Format("net.config_deleted", label);
                });
                break;
            case JoinMenuScreen.Row.Debug when Missing() is { } missing:
                _menu.Message = missing;
                break;
            case JoinMenuScreen.Row.Debug:                                      // E31.e: the debug mode's screen
                NetDebugScreen.PlayerName = _menu.Value(JoinMenuScreen.Row.Name);
                GetTree().ChangeSceneToFile(NetDebugScreen.ScenePath);
                break;
        }
    }

    // E31.a: user://netplay.cfg holds the configs as sections of strings (NetConfigs); the old single section "net" is migrated.
    internal static NetConfigs LoadConfigs()
    {
        var file = new ConfigFile();
        file.Load(ConfigPath);
        var sections = new Dictionary<string, IReadOnlyDictionary<string, string>>();
        foreach (string section in file.GetSections())
        {
            var keys = new Dictionary<string, string>();
            foreach (string key in file.GetSectionKeys(section)) keys[key] = file.GetValue(section, key).ToString();
            sections[section] = keys;
        }
        return NetConfigs.FromSections(sections, RoomKeyStore.Unprotect);
    }

    private static bool IsSmoke => NetSession.SmokeSeconds > 0 || UpdateReleaseSmoke.On;

    private bool SaveConfigs()
    {
        if (IsSmoke) return true;
        bool failed = false;
        string? Protect(string key)
        {
            string? encoded = RoomKeyStore.Protect(key);
            failed |= encoded == null;
            return encoded;
        }

        var file = new ConfigFile();
        foreach (var section in _menu.Configs.ToSections(Protect))
            foreach (var key in section.Value) file.SetValue(section.Key, key.Key, key.Value);
        // Keep the previous file intact if migration or the atomic replacement failed.
        if (!failed)
        {
            string path = ProjectSettings.GlobalizePath(ConfigPath);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                if (file.Save(temp) == Error.Ok)
                {
                    System.IO.File.Move(temp, path, overwrite: true);
                    return true;
                }
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { }
            finally
            {
                try { System.IO.File.Delete(temp); }
                catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { }
            }
        }
        _menu.Message = _text.Format("editor.save_failed", "netplay.cfg");
        return false;
    }

    /// <summary>E31.a: stores the screen's values into the current config (the new one is appended); an empty config name becomes
    /// the address.</summary>
    private bool SaveShown()
    {
        NetConfig shown = _menu.Shown;
        if (shown.Name.Trim().Length == 0) shown.Name = shown.Address.Trim();
        _menu.Configs.Save(shown);
        _menu.Load(keepPassword: true);
        return SaveConfigs();
    }

    private string ConfigLabel(NetConfig config, int index) =>
        config.Name.Trim().Length > 0 ? config.Name.Trim() : _text.Format("net.config_no", index + 1);

    // E25.v: a network game needs a content pack: a game booted from the ROM has no gameplay hash to show the room.
    private string? Missing() =>
        KunioSession.Prg is null ? _text["match.no_data"] : KunioSession.Content is null ? _text["net.needs_pack"] : null;

    private static bool ConnectionError(Exception e) => e is InvalidOperationException or System.Net.Sockets.SocketException
        or FormatException or ArgumentException or System.Security.Cryptography.CryptographicException or PlatformNotSupportedException;

    private void Go(bool hosting)
    {
        if (Missing() is { } missing) { _menu.Message = missing; return; }
        string key = _menu.Value(JoinMenuScreen.Row.Key).Trim(), name = _menu.Value(JoinMenuScreen.Row.Name).Trim();
        string address = _menu.Value(JoinMenuScreen.Row.Address).Trim();
        bool relay = _menu.Mednafen;
        string password = relay ? _menu.Value(JoinMenuScreen.Row.Password) : "";
        if (relay && address.Length == 0) { _menu.Message = _text["net.med.address"]; return; }
        if (!int.TryParse(_menu.Value(JoinMenuScreen.Row.Port).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int port)
            || port < 1 || port > 65535)
        { _menu.Message = _text["net.bad_port"]; return; }
        if (key.Length == 0) { _menu.Message = _text["net.no_key"]; return; }
        if (name.Length == 0 || System.Text.Encoding.UTF8.GetByteCount(name) > 32) { _menu.Message = _text["net.bad_name"]; return; }
        if (_menu.Configs.IsNew) SaveConfigs();                                 // E31.a: a new config is stored by Сохранить only
        else SaveShown();                                                       // as before E31.a: the values used are kept
        HelloRole role = _menu.Watch ? HelloRole.Watch : HelloRole.Play;
        try
        {
            string destination = address;
            if (hosting)
            {
                NetSession.Leave();
                string room = name + "'s room";
                if (System.Text.Encoding.UTF8.GetByteCount(room) > 32) room = name;
                NetSession.StartHost(port, key, room);
                address = "127.0.0.1";
            }
            NetSession.Join(address, port, key, name, role: role, mednafen: relay, password: password, publicAddress: destination);
        }
        catch (Exception e) when (ConnectionError(e))
        {
            _menu.Message = _text.Format("net.failed", e.Message);
            NetSession.Leave();
            return;
        }
        GetTree().ChangeSceneToFile(LobbyScreen.ScenePath);
    }
}
