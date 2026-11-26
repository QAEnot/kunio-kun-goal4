using System;
using System.Collections.Generic;
using Godot;
using Kunio.Client.Input;

namespace Kunio.Client.Settings;

/// <summary>
/// Options screen (E4.7.c): tabs Video / Audio / Controls built in code over <see cref="ClientSettings"/> and
/// <see cref="PadBindings"/>. Video changes take effect at once (<see cref="VideoApplier.ApplyWindow"/>); everything is
/// saved on Back (or Escape) and the boot screen comes back. The master volume and the match-only video options
/// (layout, filter, sprite limit, tap buffer) apply when the next match starts. Plain Godot theme.
/// </summary>
public partial class OptionsScreen : Control
{
    public const string ScenePath = "res://Scenes/Options.tscn";
    public const string BootScene = "res://Scenes/Boot.tscn";

    private static readonly (WindowMode Mode, string Text)[] WindowModes =
        { (WindowMode.Windowed, "Windowed"), (WindowMode.Fullscreen, "Fullscreen (exclusive)"), (WindowMode.Borderless, "Borderless fullscreen") };
    private static readonly (AspectMode Mode, string Text)[] Aspects = { (AspectMode.Nes8x7, "8:7 (NES pixels)"), (AspectMode.SquarePixels, "Square pixels") };
    private static readonly (ScreenFormat Mode, string Text)[] Screens = { (ScreenFormat.Wide, "16:9 (wide field)"), (ScreenFormat.Classic, "4:3 (original window)") };
    private static readonly (ScreenFilter Mode, string Text)[] Filters = { (ScreenFilter.Nearest, "Sharp (nearest)"), (ScreenFilter.Linear, "Smooth (linear)") };
    private static readonly string[] ButtonNames = { "A", "B", "Select", "Start", "Up", "Down", "Left", "Right" };

    private readonly Dictionary<(int Pad, int Button), Button> _keyCells = new();
    private readonly Button[] _joypadCells = new Button[PadBindings.Pads];
    private RebindDialog _rebind = null!;
    private (int Pad, int Button) _target;                                     // Button = -1: the pad's joypad

    public ClientSettings Settings { get; private set; } = new();
    public PadBindings Bindings { get; private set; } = PadBindings.Defaults();

    // Controls kept for the smoke test.
    public OptionButton WindowModeBox { get; private set; } = null!;
    public SpinBox WidthBox { get; private set; } = null!;
    public SpinBox HeightBox { get; private set; } = null!;
    public CheckBox IntegerBox { get; private set; } = null!;
    public CheckBox VSyncBox { get; private set; } = null!;
    public CheckBox SpriteLimitBox { get; private set; } = null!;
    public CheckBox TapBufferBox { get; private set; } = null!;
    public OptionButton AspectBox { get; private set; } = null!;
    public OptionButton ScreenBox { get; private set; } = null!;
    public OptionButton FilterBox { get; private set; } = null!;
    public OptionButton FpsBox { get; private set; } = null!;
    public HSlider VolumeSlider { get; private set; } = null!;
    public RebindDialog Rebind => _rebind;

    /// <summary>False in the smoke test: changes stay in memory, the window is left alone and nothing is saved.</summary>
    public bool Live { get; set; } = true;

    public override void _Ready()
    {
        Settings = new SettingsStore().Load();
        Bindings = PadBindings.Load();
        SetAnchorsPreset(LayoutPreset.FullRect);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        foreach (string side in new[] { "left", "top", "right", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 24);
        AddChild(margin);
        var column = new VBoxContainer();
        margin.AddChild(column);
        column.AddChild(new Label { Text = "Options" });
        var tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(tabs);
        tabs.AddChild(VideoTab());
        tabs.AddChild(AudioTab());
        tabs.AddChild(ControlsTab());
        var back = new Button { Text = "Back", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        back.Pressed += Back;
        column.AddChild(back);

        _rebind = new RebindDialog();
        AddChild(_rebind);
        _rebind.Assigned += OnAssigned;
        _rebind.Cancelled += () => { };
        RefreshControls();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } && !_rebind.Visible)
        {
            GetViewport().SetInputAsHandled();
            Back();
        }
    }

    private Control VideoTab()
    {
        var grid = Grid("Video");
        WindowModeBox = Options(WindowModes, i => { Settings.WindowMode = WindowModes[i].Mode; Changed(true); });
        Row(grid, "Window mode", WindowModeBox);
        WidthBox = Spin(ClientSettings.MinWidth, 7680, v => { Settings.WindowWidth = v; Changed(true); });
        HeightBox = Spin(ClientSettings.MinHeight, 4320, v => { Settings.WindowHeight = v; Changed(true); });
        var size = new HBoxContainer();
        size.AddChild(WidthBox); size.AddChild(new Label { Text = "×" }); size.AddChild(HeightBox);
        Row(grid, "Window size", size);
        IntegerBox = Check("Whole multiples only", v => { Settings.IntegerScaling = v; Changed(false); });
        Row(grid, "Integer scaling", IntegerBox);
        ScreenBox = Options(Screens, i => { Settings.Screen = Screens[i].Mode; Changed(false); });
        Row(grid, "Screen", ScreenBox);
        AspectBox = Options(Aspects, i => { Settings.Aspect = Aspects[i].Mode; Changed(false); });
        Row(grid, "Pixel shape (4:3)", AspectBox);
        FilterBox = Options(Filters, i => { Settings.Filter = Filters[i].Mode; Changed(false); });
        Row(grid, "Filter", FilterBox);
        VSyncBox = Check("On", v => { Settings.VSync = v; Changed(true); });
        Row(grid, "VSync", VSyncBox);
        var caps = new (int Cap, string Text)[ClientSettings.FpsCaps.Length];
        for (int i = 0; i < caps.Length; i++) caps[i] = (ClientSettings.FpsCaps[i], ClientSettings.FpsCaps[i] == 0 ? "No cap" : $"{ClientSettings.FpsCaps[i]} FPS");
        FpsBox = Options(caps, i => { Settings.FpsCap = ClientSettings.FpsCaps[i]; Changed(true); });
        Row(grid, "FPS cap", FpsBox);
        SpriteLimitBox = Check("8 per line like the NES (menus; the field never flickers)", v => { Settings.SpriteLimit = v; Changed(false); });
        Row(grid, "Sprite limit", SpriteLimitBox);
        return grid.GetParent<Control>();
    }

    private Control AudioTab()
    {
        var grid = Grid("Audio");
        var value = new Label { CustomMinimumSize = new Vector2(48, 0) };
        VolumeSlider = new HSlider { MinValue = 0, MaxValue = 100, Step = 1, CustomMinimumSize = new Vector2(240, 0) };
        VolumeSlider.ValueChanged += v => { Settings.MasterVolume = (int)v; value.Text = $"{(int)v}"; };
        var row = new HBoxContainer();
        row.AddChild(VolumeSlider); row.AddChild(value);
        Row(grid, "Master volume", row);
        VolumeSlider.SetMeta("label", value);
        return grid.GetParent<Control>();
    }

    private Control ControlsTab()
    {
        var box = new VBoxContainer { Name = "Controls" };
        var grid = new GridContainer { Columns = 10 };
        grid.AddChild(new Label { Text = "" });
        foreach (string name in ButtonNames) grid.AddChild(new Label { Text = name });
        grid.AddChild(new Label { Text = "Gamepad" });
        for (int pad = 0; pad < PadBindings.Pads; pad++)
        {
            grid.AddChild(new Label { Text = $"Pad {pad + 1}" });
            for (int b = 0; b < 8; b++)
            {
                int p = pad, bt = b;
                var cell = new Button { CustomMinimumSize = new Vector2(84, 0) };
                cell.Pressed += () => BeginRebind(p, bt);
                _keyCells[(pad, b)] = cell;
                grid.AddChild(cell);
            }
            int pj = pad;
            var joy = new Button { CustomMinimumSize = new Vector2(96, 0) };
            joy.Pressed += () => BeginRebind(pj, -1);
            _joypadCells[pad] = joy;
            grid.AddChild(joy);
        }
        box.AddChild(grid);
        box.AddChild(new Label { Text = "Click a cell, then press a key. A gamepad button assigns that gamepad to the pad (its buttons: A, B/X, Back = Select, Start, D-pad or left stick)." , AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var row = new HBoxContainer();
        var defaults = new Button { Text = "Default controls" };
        defaults.Pressed += () => { Bindings = PadBindings.Defaults(); RefreshControls(); };
        row.AddChild(defaults);
        TapBufferBox = Check("Count presses shorter than one game step (off = like the NES)", v => Settings.TapBuffer = v);
        row.AddChild(TapBufferBox);
        box.AddChild(row);
        return box;
    }

    /// <summary>Opens the rebind prompt for pad <paramref name="pad"/>, button index <paramref name="button"/> (−1 = joypad).</summary>
    public void BeginRebind(int pad, int button)
    {
        _target = (pad, button);
        _rebind.Open(button < 0 ? $"Pad {pad + 1} · gamepad" : $"Pad {pad + 1} · {ButtonNames[button]}");
    }

    private void OnAssigned(Key? key, int? slot)
    {
        (int pad, int button) = _target;
        if (key is Key k)
        {
            if (button < 0) return;                                             // the joypad cell takes joypad buttons only
            for (int p = 0; p < PadBindings.Pads; p++)                          // a key drives one button only
                for (int b = 0; b < 8; b++)
                    if (Bindings.Keys[p, b] == k) Bindings.Keys[p, b] = Key.None;
            Bindings.Keys[pad, button] = k;
        }
        else if (slot is int s)
        {
            for (int p = 0; p < PadBindings.Pads; p++) if (Bindings.Joypad[p] == s) Bindings.Joypad[p] = -1;   // one pad per joypad
            Bindings.Joypad[pad] = s;
        }
        RefreshControls();
    }

    private void Changed(bool window)
    {
        if (Live && window) VideoApplier.ApplyWindow(Settings);
    }

    private void Back()
    {
        if (Live)
        {
            new SettingsStore().Save(Settings);
            Bindings.Save();
        }
        GetTree().ChangeSceneToFile(BootScene);
    }

    /// <summary>Shows <see cref="Settings"/> and <see cref="Bindings"/> in the controls (without raising their signals).</summary>
    public void RefreshControls()
    {
        Select(WindowModeBox, Array.FindIndex(WindowModes, m => m.Mode == Settings.WindowMode));
        WidthBox.SetValueNoSignal(Settings.WindowWidth);
        HeightBox.SetValueNoSignal(Settings.WindowHeight);
        IntegerBox.SetPressedNoSignal(Settings.IntegerScaling);
        Select(AspectBox, Array.FindIndex(Aspects, m => m.Mode == Settings.Aspect));
        Select(ScreenBox, Array.FindIndex(Screens, m => m.Mode == Settings.Screen));
        Select(FilterBox, Array.FindIndex(Filters, m => m.Mode == Settings.Filter));
        VSyncBox.SetPressedNoSignal(Settings.VSync);
        Select(FpsBox, Array.IndexOf(ClientSettings.FpsCaps, Settings.FpsCap));
        SpriteLimitBox.SetPressedNoSignal(Settings.SpriteLimit);
        VolumeSlider.SetValueNoSignal(Settings.MasterVolume);
        ((Label)VolumeSlider.GetMeta("label")).Text = $"{Settings.MasterVolume}";
        TapBufferBox.SetPressedNoSignal(Settings.TapBuffer);
        foreach (var ((pad, b), cell) in _keyCells)
            cell.Text = Bindings.Keys[pad, b] == Key.None ? "—" : OS.GetKeycodeString(Bindings.Keys[pad, b]);
        for (int pad = 0; pad < PadBindings.Pads; pad++)
            _joypadCells[pad].Text = Bindings.Joypad[pad] < 0 ? "None" : $"Gamepad {Bindings.Joypad[pad] + 1}";
    }

    private static void Select(OptionButton box, int index) => box.Select(Math.Max(0, index));

    private static GridContainer Grid(string name)
    {
        var tab = new MarginContainer { Name = name };
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 8);
        tab.AddChild(grid);
        return grid;
    }

    private static void Row(GridContainer grid, string label, Control control)
    {
        grid.AddChild(new Label { Text = label });
        grid.AddChild(control);
    }

    private static OptionButton Options<T>((T, string Text)[] items, Action<int> changed)
    {
        var box = new OptionButton();
        foreach (var item in items) box.AddItem(item.Text);
        box.ItemSelected += i => changed((int)i);
        return box;
    }

    private static CheckBox Check(string text, Action<bool> changed)
    {
        var box = new CheckBox { Text = text };
        box.Toggled += v => changed(v);
        return box;
    }

    private static SpinBox Spin(int min, int max, Action<int> changed)
    {
        var box = new SpinBox { MinValue = min, MaxValue = max, Step = 1 };
        box.ValueChanged += v => changed((int)v);
        return box;
    }
}
