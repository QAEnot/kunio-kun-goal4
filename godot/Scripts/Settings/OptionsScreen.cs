using System;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;
using Kunio.Game.Update;

namespace Kunio.Client.Settings;

/// <summary>
/// The settings scene: E22.e's <see cref="SettingsMenuScreen"/> in the game's style (it replaced E4.7.c's Godot controls). Window
/// settings take effect at once (<see cref="VideoApplier.ApplyWindow"/>); the language relabels the screen at once; everything is saved
/// when the screen is left (Назад, B on the first row, Escape) and the boot screen comes back. Layout, filter and volume apply
/// when the next match starts. E25.aa: on the controls page a key pressed on a button's row is its
/// new key, a gamepad button on the gamepad row picks that gamepad (<see cref="Feed"/>); each change is saved at once.
/// </summary>
public partial class OptionsScreen : UiScreenView
{
    public const string ScenePath = "res://Scenes/Options.tscn";
    public const string BootScene = "res://Scenes/Boot.tscn";

    private SettingsMenuScreen _menu = null!;
    private double _time;

    /// <summary>The screen (the smoke steers it).</summary>
    public SettingsMenuScreen Menu => _menu;

    /// <summary>False in the smoke test: changes stay in memory, the window is left alone and nothing is saved.</summary>
    public bool Live { get; set; } = true;

    /// <summary>Left (saved when <see cref="Live"/>); the smoke checks it.</summary>
    public bool Left { get; private set; }

    /// <summary>E22.f: over a network game (set before the view enters the tree): the main page has "Покинуть комнату".</summary>
    public bool InRoom { get; set; }

    /// <summary>E22.f: as the overlay (<see cref="UiScreenView.Overlay"/>), left: saved, no scene change (the overlay closes it).</summary>
    public event Action? Closed;

    /// <summary>E22.f: "Покинуть комнату" chosen (saved first).</summary>
    public event Action? LeaveRoom;
    internal event Action<bool>? ReturnChosen;

    protected override byte Tune => Overlay ? (byte)0 : Audio.MenuMusic.Menu;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        Strings t = ClientText.For(settings);
        (string, string)[] languages = new[] { ("", "") }.Concat(t.Languages.Select(l => (l.Code, l.Name))).ToArray();
        _menu = new SettingsMenuScreen(t, settings, PadBindings.Load(), languages, KunioSession.SpriteImage);
        _menu.WindowChanged += () =>
        {
            if (!Live) return;
            VideoApplier.ApplyWindow(settings);
            new SettingsStore().SaveWindow(settings);
        };
        _menu.LanguageChanged += () => CallDeferred(MethodName.Relabel);
        _menu.Done += Leave;
        _menu.BindingsChanged += AfterRebind;
        _menu.InRoom = InRoom;
        if (InRoom) _menu.Relabel(t);
        _menu.LeaveRoom += () => { Save(); LeaveRoom?.Invoke(); };
        _menu.ReturnChosen += yes => { Save(); ReturnChosen?.Invoke(yes); };
        ListVersions();
        return _menu;
    }

    // E30.i: Settings → Версии: the release's installed clients, the start choice (versions/start.txt) and each one's start.
    private void ListVersions()
    {
        if (Kunio.Client.Boot.VersionLauncher.Layout is not { } layout) return;
        System.Collections.Generic.IReadOnlyList<InstalledVersion> clients;
        try { clients = VersionStart.Clients(layout); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { GD.PrintErr("versions: " + e.Message); return; }
        string own = Kunio.Client.Boot.VersionLauncher.OwnDir;
        _menu.Versions = clients.Select(v => (v.Version, UpdateInstaller.SamePath(v.GameDir, System.IO.Path.GetFullPath(own)))).ToList();
        string? choice = VersionStart.ReadChoice(layout);
        int at = choice == null ? -1 : clients.ToList().FindIndex(v => v.Id == choice);
        _menu.StartVersion = at < 0 || at >= SettingsMenuScreen.MaxVersions ? 0 : at + 1;
        _menu.StartVersionChanged += i =>
        {
            if (!Live) return;
            try { VersionStart.WriteChoice(layout, i == 0 ? null : clients[i - 1].Id); }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { GD.PrintErr("versions: " + e.Message); }
        };
        _menu.RunVersion += async i =>
        {
            if (!Live) return;
            Save();
            await Kunio.Client.Boot.VersionLauncher.Launch(this, clients[i].EntryPath, null);
        };
    }

    private void Relabel() => _menu.Relabel(ClientText.For(Settings));

    // Local UI colours chosen for the E22.u preview. Slot zero is transparent.
    private static readonly byte[] GuideRgb =
    {
        0, 0, 0,         0, 0, 0,         255, 255, 255, 120, 0, 70,
        56, 16, 56,      0, 120, 168,     0, 0, 0,       255, 189, 136,
        255, 189, 136,   204, 108, 70,    0, 0, 0,       0, 0, 0,
        148, 255, 255,
    };

    protected override void Recolour(byte[] extra) =>
        GuideRgb.CopyTo(extra, (SettingsMenuScreen.GuideColour - 64) * 3);

    public override void _Process(double delta)
    {
        _time += delta;
        if (_menu != null) _menu.Frame = 1 + (long)(_time * 60);
        base._Process(delta);
    }

    public override void _Input(InputEvent e)
    {
        if (_menu != null && Feed(e)) GetViewport().SetInputAsHandled();
    }

    /// <summary>One input event (also from the smoke test); true when it was used. Esc leaves the page (the main page from the controls,
    /// the settings from the main page) as before E25.aa; on the controls page a key on a button's row or a gamepad button on the gamepad
    /// row is taken (<see cref="SettingsMenuScreen.Press"/>, <see cref="SettingsMenuScreen.PressJoypad"/>). Echoes and chords with Ctrl, Alt
    /// or Meta (Ctrl+R) are not taken.</summary>
    public bool Feed(InputEvent e)
    {
        if (Busy) return true;
        if (_menu.Holding && e is (InputEventKey { Pressed: true } or InputEventJoypadButton { Pressed: true }))
        {
            _menu.CancelGesture();
            IgnoreHeldPads();
            return true;
        }
        if (e is InputEventKey { Pressed: true } k)
        {
            Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
            if (k.Echo) return _menu.FocusedButton is >= 0 && Array.IndexOf(SettingsMenuScreen.Reserved, code) < 0;
            if (code == Key.Escape)
            {
                _menu.Escape();
                IgnoreHeldPads();                                               // Esc is B too: not once more on the page shown now
                return true;
            }
            bool chord = k.CtrlPressed && code != Key.Ctrl || k.AltPressed && code != Key.Alt || k.MetaPressed && code != Key.Meta;
            return !chord && _menu.Press(code);
        }
        if (e is InputEventJoypadButton { Pressed: true } j)
            return _menu.PressJoypad(Godot.Input.GetConnectedJoypads().IndexOf(j.Device));
        return false;
    }

    // Saved at once; the new key must not act as a pad press on this screen at once.
    private void AfterRebind()
    {
        if (Live) _menu.Bindings.Save();
        if (Live) ReloadPads();
        else IgnoreHeldPads();
    }

    private void Leave()
    {
        if (Left) return;
        Left = true;
        Save();
        if (Overlay) Closed?.Invoke();
        else if (Live) GetTree().ChangeSceneToFile(BootScene);
    }

    private void Save()
    {
        if (!Live) return;
        new SettingsStore().Save(Settings);
        _menu.Bindings.Save();
    }
}
