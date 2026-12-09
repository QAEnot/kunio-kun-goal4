using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Settings;

/// <summary>
/// Options screen (E4.7.c): tabs Video / Audio / Controls built in code over <see cref="ClientSettings"/> and
/// <see cref="PadBindings"/>. Video changes take effect at once (<see cref="VideoApplier.ApplyWindow"/>); everything is
/// saved on Back (or Escape) and the boot screen comes back. The master volume and the match-only video options
/// (layout, filter, sprite limit, tap buffer) apply when the next match starts. Plain Godot theme.
/// All text comes from <see cref="ClientText"/> (E15.a); the Language row rebuilds the screen in the new language at once.
/// </summary>
public partial class OptionsScreen : Control
{
    public const string ScenePath = "res://Scenes/Options.tscn";
    public const string BootScene = "res://Scenes/Boot.tscn";

    // Values and their text ids.
    private static readonly (WindowMode Mode, string Text)[] WindowModes =
    {
        (WindowMode.Windowed, "options.window_mode.windowed"), (WindowMode.Fullscreen, "options.window_mode.fullscreen"),
        (WindowMode.Borderless, "options.window_mode.borderless"),
    };
    private static readonly (AspectMode Mode, string Text)[] Aspects = { (AspectMode.Nes8x7, "options.aspect.nes"), (AspectMode.SquarePixels, "options.aspect.square") };
    private static readonly (ScreenFormat Mode, string Text)[] Screens = { (ScreenFormat.Wide, "options.screen.wide"), (ScreenFormat.Classic, "options.screen.classic"), (ScreenFormat.Fill, "options.screen.fill") };
    private static readonly (Kunio.Game.Core.Flow.ShotRule Rule, string Text)[] ShotRules =
        { (Kunio.Game.Core.Flow.ShotRule.Hack, "options.super_shots.hack"), (Kunio.Game.Core.Flow.ShotRule.Original, "options.super_shots.original") };
    private static readonly (ScreenFilter Mode, string Text)[] Filters = { (ScreenFilter.Nearest, "options.filter.nearest"), (ScreenFilter.Linear, "options.filter.linear") };
    private static readonly string[] ButtonNames = { "button.a", "button.b", "button.select", "button.start", "button.up", "button.down", "button.left", "button.right" };

    private readonly Dictionary<(int Pad, int Button), Button> _keyCells = new();
    private readonly Button[] _joypadCells = new Button[PadBindings.Pads];
    private RebindDialog _rebind = null!;
    private (int Pad, int Button) _target;                                     // Button = -1: the pad's joypad
    private Control? _page;
    private TabContainer? _tabs;
    private (string Code, string Text)[] _languages = Array.Empty<(string, string)>();

    public ClientSettings Settings { get; private set; } = new();
    public PadBindings Bindings { get; private set; } = PadBindings.Defaults();

    /// <summary>The text in the language of <see cref="Settings"/>.</summary>
    public Strings Text => ClientText.For(Settings);

    // Controls kept for the smoke test.
    public OptionButton LanguageBox { get; private set; } = null!;
    public Label TitleLabel { get; private set; } = null!;
    public OptionButton WindowModeBox { get; private set; } = null!;
    public SpinBox WidthBox { get; private set; } = null!;
    public SpinBox HeightBox { get; private set; } = null!;
    public CheckBox IntegerBox { get; private set; } = null!;
    public CheckBox VSyncBox { get; private set; } = null!;
    public CheckBox SpriteLimitBox { get; private set; } = null!;
    public CheckBox TapBufferBox { get; private set; } = null!;
    public OptionButton ShotRuleBox { get; private set; } = null!;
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
        _rebind = new RebindDialog();
        _rebind.Assigned += OnAssigned;
        _rebind.Cancelled += () => { };
        Build();
        AddChild(_rebind);
    }

    /// <summary>Builds the page in the current language (again after a language change, on the same tab).</summary>
    private void Build()
    {
        int tab = _tabs?.CurrentTab ?? 0;
        if (_page != null) { RemoveChild(_page); _page.QueueFree(); }
        _keyCells.Clear();
        Strings t = Text;

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        foreach (string side in new[] { "left", "top", "right", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 24);
        AddChild(margin);
        MoveChild(margin, 0);                                                   // under the rebind prompt
        _page = margin;
        var column = new VBoxContainer();
        margin.AddChild(column);
        TitleLabel = new Label { Text = t["options.title"] };
        column.AddChild(TitleLabel);

        var language = new HBoxContainer();
        language.AddChild(new Label { Text = t["options.language"] });
        _languages = new[] { ("", t.Format("options.language.system", ClientText.SystemLanguage)) }
            .Concat(t.Languages.Select(l => (l.Code, l.Name))).ToArray();
        LanguageBox = Options(_languages, i =>
        {
            Settings.Language = _languages[i].Code;
            CallDeferred(MethodName.Rebuild);                                   // not inside the signal of a control being replaced
        });
        language.AddChild(LanguageBox);
        column.AddChild(language);

        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(_tabs);
        _tabs.AddChild(VideoTab());
        _tabs.AddChild(AudioTab());
        _tabs.AddChild(ControlsTab());
        _tabs.SetTabTitle(0, t["options.tab.video"]);
        _tabs.SetTabTitle(1, t["options.tab.audio"]);
        _tabs.SetTabTitle(2, t["options.tab.controls"]);
        _tabs.CurrentTab = Math.Clamp(tab, 0, 2);
        var back = new Button { Text = t["common.back"], SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        back.Pressed += Back;
        column.AddChild(back);
        RefreshControls();
    }

    /// <summary>The page again in the language of <see cref="Settings"/> (called after the Language row changed).</summary>
    public void Rebuild() => Build();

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
        Strings t = Text;
        var grid = Grid("Video");
        WindowModeBox = Options(Texts(WindowModes), i => { Settings.WindowMode = WindowModes[i].Mode; Changed(true); });
        Row(grid, t["options.window_mode"], WindowModeBox);
        WidthBox = Spin(ClientSettings.MinWidth, 7680, v => { Settings.WindowWidth = v; Changed(true); });
        HeightBox = Spin(ClientSettings.MinHeight, 4320, v => { Settings.WindowHeight = v; Changed(true); });
        var size = new HBoxContainer();
        size.AddChild(WidthBox); size.AddChild(new Label { Text = "×" }); size.AddChild(HeightBox);
        Row(grid, t["options.window_size"], size);
        IntegerBox = Check(t["options.integer_scaling.on"], v => { Settings.IntegerScaling = v; Changed(false); });
        Row(grid, t["options.integer_scaling"], IntegerBox);
        ScreenBox = Options(Texts(Screens), i => { Settings.Screen = Screens[i].Mode; Changed(false); });
        Row(grid, t["options.screen"], ScreenBox);
        AspectBox = Options(Texts(Aspects), i => { Settings.Aspect = Aspects[i].Mode; Changed(false); });
        Row(grid, t["options.aspect"], AspectBox);
        FilterBox = Options(Texts(Filters), i => { Settings.Filter = Filters[i].Mode; Changed(false); });
        Row(grid, t["options.filter"], FilterBox);
        VSyncBox = Check(t["common.on"], v => { Settings.VSync = v; Changed(true); });
        Row(grid, t["options.vsync"], VSyncBox);
        var caps = new (int Cap, string Text)[ClientSettings.FpsCaps.Length];
        for (int i = 0; i < caps.Length; i++)
            caps[i] = (ClientSettings.FpsCaps[i], ClientSettings.FpsCaps[i] == 0 ? t["options.fps_cap.none"] : t.Format("options.fps_cap.value", ClientSettings.FpsCaps[i]));
        FpsBox = Options(caps, i => { Settings.FpsCap = ClientSettings.FpsCaps[i]; Changed(true); });
        Row(grid, t["options.fps_cap"], FpsBox);
        SpriteLimitBox = Check(t["options.sprite_limit.on"], v => { Settings.SpriteLimit = v; Changed(false); });
        Row(grid, t["options.sprite_limit"], SpriteLimitBox);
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
        Row(grid, Text["options.volume"], row);
        VolumeSlider.SetMeta("label", value);
        return grid.GetParent<Control>();
    }

    private Control ControlsTab()
    {
        Strings t = Text;
        var box = new VBoxContainer { Name = "Controls" };
        var grid = new GridContainer { Columns = 10 };
        grid.AddChild(new Label { Text = "" });
        foreach (string name in ButtonNames) grid.AddChild(new Label { Text = t[name] });
        grid.AddChild(new Label { Text = t["options.controls.gamepad"] });
        for (int pad = 0; pad < PadBindings.Pads; pad++)
        {
            grid.AddChild(new Label { Text = t.Format("options.controls.pad", pad + 1) });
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
        box.AddChild(new Label { Text = t["options.controls.help"], AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var row = new HBoxContainer();
        var defaults = new Button { Text = t["options.controls.defaults"] };
        defaults.Pressed += () => { Bindings = PadBindings.Defaults(); RefreshControls(); };
        row.AddChild(defaults);
        TapBufferBox = Check(t["options.tap_buffer"], v => Settings.TapBuffer = v);
        row.AddChild(TapBufferBox);
        box.AddChild(row);
        var shots = new HBoxContainer();                                         // E23: the super shot rules
        shots.AddChild(new Label { Text = t["options.super_shots"] });
        ShotRuleBox = Options(Texts(ShotRules), i => Settings.ShotRule = ShotRules[i].Rule);
        shots.AddChild(ShotRuleBox);
        box.AddChild(shots);
        return box;
    }

    /// <summary>Opens the rebind prompt for pad <paramref name="pad"/>, button index <paramref name="button"/> (−1 = joypad).</summary>
    public void BeginRebind(int pad, int button)
    {
        _target = (pad, button);
        Strings t = Text;
        string what = button < 0 ? t.Format("options.controls.rebind_gamepad", pad + 1) : t.Format("options.controls.rebind_key", pad + 1, t[ButtonNames[button]]);
        _rebind.Open(t.Format("options.controls.rebind_prompt", what));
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
        Strings t = Text;
        Select(LanguageBox, Array.FindIndex(_languages, l => l.Code == Settings.Language));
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
        Select(ShotRuleBox, Array.FindIndex(ShotRules, r => r.Rule == Settings.ShotRule));
        foreach (var ((pad, b), cell) in _keyCells)
            cell.Text = Bindings.Keys[pad, b] == Key.None ? "—" : OS.GetKeycodeString(Bindings.Keys[pad, b]);
        for (int pad = 0; pad < PadBindings.Pads; pad++)
            _joypadCells[pad].Text = Bindings.Joypad[pad] < 0 ? t["common.none"] : t.Format("options.controls.gamepad_n", Bindings.Joypad[pad] + 1);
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

    private (T, string)[] Texts<T>((T Value, string Id)[] items)
    {
        Strings t = Text;
        return Array.ConvertAll(items, i => (i.Value, t[i.Id]));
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
