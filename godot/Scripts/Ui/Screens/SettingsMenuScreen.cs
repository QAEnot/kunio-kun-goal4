using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E22.e: the settings in the game's style (replaces E4.7.c's Godot controls), over <see cref="ClientSettings"/> and
/// <see cref="PadBindings"/>, saved as before. Three pages:
/// <list type="bullet">
/// <item>Main: language, display, volume, input, match rules and commentary. Управление opens the controls page.
/// Назад (or B on the first row, or Escape) is <see cref="Done"/>.</item>
/// <item>Controls: the pad (1-4), its eight buttons' keys, its gamepad, the reset, Назад. E25.aa (developer 2026-12-16): a key pressed on a
/// button's row is its new key at once (<see cref="Press"/>; Up/Down arrows move, Esc goes back, F1 opens the settings); a gamepad button
/// pressed on the gamepad row picks that gamepad (<see cref="PressJoypad"/>), A there clears it.</item>
/// <item>E30.i: Версии: the installed versions of the release (<see cref="Versions"/>), the one started at boot (Новейшая or a
/// version, <see cref="StartVersionChanged"/>) and each one's start (<see cref="RunVersion"/>), Назад.</item>
/// </list>
/// E25.aa: the mouse: a row under it takes the focus, a click chooses it (a value row steps to the next value).
/// Misako points to the hints. Older packs keep the music screen's cheerleader.
/// </summary>
public sealed partial class SettingsMenuScreen : UiScreen
{
    public enum Page { Main, Controls, Versions, ConfirmReturn, Seats }
    public enum ReturnKind { None, Local, Ask, Answer }
    public ReturnKind ReturnMode { get; private set; }
    public event Action<bool>? ReturnChosen;

    public ReturnAction Choice { get; private set; }
    public bool Rematch => Choice == ReturnAction.Rematch;
    private bool _inFixture;
    private bool _canFinish;
    private int _games;

    public void ShowReturn(ReturnKind mode, ReturnAction incoming = ReturnAction.Request,
        bool inFixture = true, bool canFinish = true, int games = 0)
    {
        if (mode == ReturnMode && (mode != ReturnKind.Answer || incoming == Choice) &&
            _inFixture == inFixture && _canFinish == canFinish && _games == games) return;
        _inFixture = inFixture;
        _canFinish = canFinish;
        _games = games;
        Choice = incoming;
        ReturnMode = mode;
        if (mode == ReturnKind.Answer && Shown is Page.Main or Page.ConfirmReturn) Open(Page.ConfirmReturn);
        else if (Shown == Page.ConfirmReturn) Open(Page.Main);
        else if (Shown == Page.Main) Relabel(Text);
    }

    private int _section;
    public const int RowStep = 12, MainRowStep = 12, FirstRow = 24, CheerX = 224, CheerY = 168, HintY = 172;
    internal const int MainHintY = 204;

    public static readonly (int Width, int Height)[] Sizes =
        { (1024, 720), (1280, 720), (1280, 960), (1600, 900), (1920, 1080), (2560, 1440), (3840, 2160) };
    public static readonly WindowMode[] WindowModes = { WindowMode.Windowed, WindowMode.Fullscreen, WindowMode.Borderless };
    public static readonly ScreenFormat[] Screens = { ScreenFormat.Wide, ScreenFormat.Classic, ScreenFormat.Fill };
    public static readonly AspectMode[] Aspects = { AspectMode.Nes8x7, AspectMode.SquarePixels };
    public static readonly ScreenFilter[] Filters = { ScreenFilter.Nearest, ScreenFilter.Linear };
    public static readonly ShotRule[] ShotRules = { ShotRule.Hack, ShotRule.Original };
    // A server can still send a legacy rate. Show its current value only
    // while it is active, so editing other settings preserves the match.
    internal static (string[] Labels, int Selected) SpeedChoices(Strings text, int fps)
    {
        string[] labels = { "×1", text["settings.speed.fast"] };
        int index = Array.IndexOf(ClientSettings.PlayerRates, fps);
        return index >= 0 ? (labels, index) : ([.. labels, text["settings.speed.legacy"]], labels.Length);
    }
    public static readonly SkillRule[] SkillRules = { SkillRule.Hack, SkillRule.Original };
    public static readonly string[] ButtonNames = { "button.a", "button.b", "button.select", "button.start", "button.up", "button.down", "button.left", "button.right" };

    private readonly IReadOnlyList<(string Code, string Name)> _languages;
    internal const int GuideX = 209, GuideY = 179, GuideColour = 0x50;
    private readonly byte[]? _idle, _speaking;

    public SettingsMenuScreen(Strings text, ClientSettings settings, PadBindings bindings, IReadOnlyList<(string Code, string Name)> languages,
        T358SpriteImage? image) : base(text)
    {
        Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        Bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
        _languages = languages;
        if (image?.HasMisako == true)
        {
            _idle = image.MisakoPose(false);
            _speaking = image.MisakoPose(true);
        }
        Init();
    }

    public ClientSettings Settings { get; }
    public PadBindings Bindings { get; private set; }
    public Page Shown { get; private set; }

    /// <summary>The pad shown on the controls page (0-3).</summary>
    public int Pad { get; private set; }

    /// <summary>E25.aa: the focused button row (0-7) or the gamepad row (-1) of <see cref="Pad"/> on the controls page; null: another row.</summary>
    public int? FocusedButton
    {
        get
        {
            if (Shown != Page.Controls || Focused is not UiElement row) return null;
            if (Rows.TryGetValue("gamepad", out UiElement? pad) && pad == row) return -1;
            for (int b = 0; b < 8; b++)
                if (Rows.TryGetValue($"key{b}", out UiElement? key) && key == row) return b;
            return null;
        }
    }

    /// <summary>E25.aa: the keys a button row does not take: they steer the page (Up/Down move, Esc back) or open the settings (F1).</summary>
    public static readonly Key[] Reserved = { Key.Up, Key.Down, Key.Escape, Key.F1 };

    /// <summary>E25.aa: a key or the gamepad changed (or the reset): the view saves and reads the pads again.</summary>
    public event Action? BindingsChanged;

    /// <summary>Frames since the screen opened, at 60 Hz.</summary>
    public long Frame { get; set; } = 1;

    /// <summary>A window setting changed (the view applies it at once).</summary>
    public event Action? WindowChanged;

    /// <summary>The language changed (the view relabels the screen).</summary>
    public event Action? LanguageChanged;

    /// <summary>Назад on the main page: save and leave.</summary>
    public event Action? Done;

    /// <summary>E22.f: the overlay over a network game: the main page has "Покинуть комнату" (<see cref="LeaveRoom"/>).</summary>
    public bool InRoom { get; set; }

    /// <summary>E22.f: "Покинуть комнату" chosen.</summary>
    public event Action? LeaveRoom;

    /// <summary>E30.i: the installed clients (the version, whether it is the running one); null: not a release install.</summary>
    public IReadOnlyList<(string Version, bool Running)>? Versions { get; set; }

    /// <summary>E30.i: the version started at boot: 0 the newest, i + 1 <see cref="Versions"/>[i].</summary>
    public int StartVersion { get; set; }

    /// <summary>E30.i: the start choice changed (the view saves it).</summary>
    public event Action<int>? StartVersionChanged;

    /// <summary>E30.i: start <see cref="Versions"/>[i] (the view starts it and quits).</summary>
    public event Action<int>? RunVersion;

    /// <summary>E30.i: at most this many versions are listed (the rows end above the cheerleader).</summary>
    public const int MaxVersions = 9;

    /// <summary>The rows by name (the smoke steers them).</summary>
    public Dictionary<string, UiElement> Rows { get; } = new();

    private int _y;

    /// <summary>The distance of the shown page's rows.</summary>
    public int Step => Shown == Page.Main && (HasSeats || _canFinish && ReturnMode != ReturnKind.None)
        ? 10 : Shown == Page.Main ? MainRowStep : RowStep;

    private int NextY() { int y = _y; _y += Step; return y; }

    protected override void Build()
    {
        Rows.Clear();
        _y = Shown == Page.Main ? 20 : FirstRow;
        Strings t = Text;
        if (Shown == Page.Seats) { BuildSeats(t); return; }
        if (Shown == Page.ConfirmReturn)
        {
            bool end = Choice == ReturnAction.EndSeries;
            string prefix = end ? "settings.end" : Rematch ? "settings.rematch" : "settings.return";
            string suffix = ReturnMode switch { ReturnKind.Ask => ".ask", ReturnKind.Answer => ".answer", _ => ".title" };
            Elements.Add(new UiHeader(t[prefix + suffix]) { Y = 40 });
            if (end)
            {
                Elements.Add(new UiLabel(t["settings.end.keep"], UiColors.Text) { Y = 65 });
                Elements.Add(new UiLabel(t.Format("settings.end.count", _games), UiColors.Tab) { Y = 81 });
                if (_inFixture) Elements.Add(new UiLabel(t["settings.end.void"], UiColors.Tab) { Y = 95 });
            }
            else
            {
                Elements.Add(new UiLabel(t[prefix + ".teams"], UiColors.Text) { Y = 69 });
                Elements.Add(new UiLabel(t["settings.return.void"], UiColors.Tab) { Y = 85 });
                Elements.Add(new UiLabel(t["settings.return.series"], UiColors.Tab) { Y = 97 });
            }
            if (ReturnMode == ReturnKind.Ask)
                Elements.Add(new UiLabel(t["settings.return.timer"], UiColors.Tab) { Y = 109 });
            _y = 140;
            AddAction("keep", t[end ? "settings.end.no" : "settings.return.no"], () => ReturnChosen?.Invoke(false));
            _y += 6;
            AddAction("confirm", t[ReturnMode == ReturnKind.Ask ? "settings.return.send" : prefix + ".yes"],
                () => ReturnChosen?.Invoke(true));
            return;
        }
        string title = Shown switch { Page.Main => "options.title", Page.Controls => "options.tab.controls", _ => "settings.versions" };
        Elements.Add(new UiHeader(t[title]) { Y = Shown == Page.Main ? 5 : 8, X = 16 });
        if (Shown == Page.Main) BuildMain(t); else if (Shown == Page.Controls) BuildControls(t); else BuildVersions(t);
        Elements.Add(new Hint(this));
    }

    internal static readonly int[] ReplayWindows = Enumerable.Range(GoalReplay.MinSeconds, GoalReplay.MaxSeconds - GoalReplay.MinSeconds + 1)
        .Append(GoalReplay.LastShot).ToArray();
    internal static string[] ReplayTimes(Strings t) => ReplayWindows.Select(n =>
        n == GoalReplay.LastShot ? t["settings.last_shot"] : t.Format("settings.replay_time", n)).ToArray();
    internal static readonly string[] ReplaySpeeds =
        Enumerable.Range(GoalReplay.MinSlowdown, GoalReplay.MaxSlowdown - GoalReplay.MinSlowdown + 1)
            .Select(n => $"×{n}").ToArray();

    private void BuildMain(Strings t)
    {
        var sections = new UiOptionRow([t["ui.video"], t["ui.play"], t["ui.rules"]], _section) { Y = 22 };
        sections.Changed += i => { _section = i; Relabel(Text); };
        Rows["section"] = sections;
        Elements.Add(sections);
        _y = 41;
        if (_section == 0)
        {
            string[] languages = _languages.Select(l => l.Code.Length == 0 ? t["settings.language.system"] : l.Name).ToArray();
            AddValue("language", t["options.language"], languages, Math.Max(0, IndexOf(_languages.Select(l => l.Code), Settings.Language)), i =>
            {
                Settings.Language = _languages[i].Code;
                LanguageChanged?.Invoke();
            });
            AddValue("window", t["settings.window"], new[] { t["options.window_mode.windowed"], t["settings.window.fullscreen"], t["settings.window.borderless"] },
                Array.IndexOf(WindowModes, Settings.WindowMode), i => { Settings.WindowMode = WindowModes[i]; WindowChanged?.Invoke(); });
            AddValue("screen", t["options.screen"], new[] { "16:9", "4:3", t["settings.screen.fill"] }, Array.IndexOf(Screens, Settings.Screen),
                i => { Settings.Screen = Screens[i]; Relabel(Text); WindowChanged?.Invoke(); });
            var size = VideoApplier.WindowSize(Settings.Screen, Settings.WindowWidth, Settings.WindowHeight);
            var sizes = SizesWith(Settings.WindowWidth, Settings.WindowHeight)
                .Select(s => VideoApplier.WindowSize(Settings.Screen, s.W, s.H)).Distinct().OrderBy(s => s.W * s.H).ToList();
            AddValue("size", t["options.window_size"], sizes.Select(s => $"{s.W}x{s.H}"), sizes.IndexOf(size), i =>
            {
                (Settings.WindowWidth, Settings.WindowHeight) = sizes[i];
                WindowChanged?.Invoke();
            });
            AddValue("integer", t["settings.scaling"], new[] { t["settings.scaling.integer"], t["settings.scaling.any"] }, Settings.IntegerScaling ? 0 : 1,
                i => Settings.IntegerScaling = i == 0);
            AddValue("aspect", t["settings.aspect"], new[] { "8:7", "1:1" }, Array.IndexOf(Aspects, Settings.Aspect), i => Settings.Aspect = Aspects[i]);
            AddValue("filter", t["options.filter"], new[] { t["settings.filter.nearest"], t["settings.filter.linear"] }, Array.IndexOf(Filters, Settings.Filter),
                i => Settings.Filter = Filters[i]);
            AddValue("vsync", "V-Sync", OnOff(t), Settings.VSync ? 0 : 1, i => { Settings.VSync = i == 0; WindowChanged?.Invoke(); });
        }
        else if (_section == 1)
        {
            AddValue("camera", t["settings.camera"], OnOff(t), Settings.SmoothCamera ? 0 : 1, i => Settings.SmoothCamera = i == 0);
            AddValue("motion", t["settings.motion"], new[] { t["settings.motion.current"], t["settings.motion.smooth"] },
                Settings.SmoothMotion ? 1 : 0, i => { Settings.SmoothMotion = i == 1; Relabel(Text); });
            AddValue("volume", t["settings.volume"], Enumerable.Range(0, 21).Select(v => (v * 5).ToString()), (Settings.MasterVolume + 2) / 5,
                i => Settings.MasterVolume = i * 5);
            AddValue("tap", t["settings.tap_buffer"], OnOff(t), Settings.SmoothMotion || Settings.TapBuffer ? 0 : 1, i => Settings.TapBuffer = i == 0);
            ((UiValueRow)Rows["tap"]).Enabled = !Settings.SmoothMotion;
            AddValue("series_highlights", t["settings.series_highlights"], OnOff(t), Settings.SeriesHighlights ? 0 : 1,
                i => Settings.SeriesHighlights = i == 0);
            AddValue("commentator", t["settings.commentator"], OnOff(t), Settings.Commentator ? 0 : 1, i => Settings.Commentator = i == 0);
        }
        else
        {
            Elements.Add(new UiLabel(t[InRoom ? "ui.room" : "ui.defaults"], UiColors.Tab) { Y = NextY() });
            var room = InRoom ? Net.NetSession.Client?.Lobby?.Config : null;
            var speed = SpeedChoices(t, room?.SimulationFps ?? Settings.SimulationFps);
            AddValue("simulation_fps", t["settings.simulation_fps"], speed.Labels,
                speed.Selected, i => Settings.SimulationFps = ClientSettings.PlayerRates[i]);
            AddValue("shots", t["settings.shots"], new[] { t["settings.shots.hack"], t["settings.shots.original"] }, Array.IndexOf(ShotRules, room?.ShotRule ?? Settings.ShotRule),
                i => Settings.ShotRule = ShotRules[i]);
            AddValue("skills", t["settings.skills"], new[] { t["settings.shots.hack"], t["settings.shots.original"] }, Array.IndexOf(SkillRules, room?.SkillRule ?? Settings.SkillRule),
                i => Settings.SkillRule = SkillRules[i]);   // E32.f
            AddValue("goal_replays", t["settings.goal_replays"], OnOff(t), (room?.GoalReplays ?? Settings.GoalReplays) ? 0 : 1,
                i => { Settings.GoalReplays = i == 0; EnableTiming(Settings.GoalReplays); });
            AddValue("replay_seconds", t["settings.replay_seconds"], ReplayTimes(t),
                Array.IndexOf(ReplayWindows, room?.ReplaySeconds ?? Settings.ReplaySeconds), i => Settings.ReplaySeconds = ReplayWindows[i]);
            AddValue("replay_slowdown", t["settings.replay_slowdown"], ReplaySpeeds,
                (room?.ReplaySlowdown ?? Settings.ReplaySlowdown) - GoalReplay.MinSlowdown, i => Settings.ReplaySlowdown = i + GoalReplay.MinSlowdown);
            void EnableTiming(bool enabled)
            {
                ((UiValueRow)Rows["replay_seconds"]).Enabled = ((UiValueRow)Rows["replay_slowdown"]).Enabled = enabled;
            }
            EnableTiming(room?.GoalReplays ?? Settings.GoalReplays);
            if (InRoom)
                foreach (var row in Rows.Values.OfType<UiValueRow>()) row.Enabled = false;
        }
        _y += ReturnMode != ReturnKind.None ? 2 : 8;
        AddAction("controls", t["options.tab.controls"], () => Open(Page.Controls));
        AddAction("versions", t["settings.versions"], () => Open(Page.Versions));      // E30.i
        if (HasSeats) AddAction("seat", t[_invite == null ? "seat.invite" : "seat.title"], () => Open(Page.Seats));
        void Confirm(ReturnAction action) { Choice = action; Open(Page.ConfirmReturn); }
        if (ReturnMode is ReturnKind.Ask or ReturnKind.Local)
        {
            if (_inFixture)
            {
                AddAction("rematch", t["settings.rematch"], () => Confirm(ReturnAction.Rematch));
                AddAction("return", t["settings.return"], () => Confirm(ReturnAction.Request));
            }
            if (_canFinish) AddAction("endSeries", t["settings.end"], () => Confirm(ReturnAction.EndSeries));
        }
        else if (ReturnMode == ReturnKind.Answer)
            AddAction("return", t["settings.return.reply"], () => Open(Page.ConfirmReturn));
        if (InRoom) AddAction("leave", t["settings.leave_room"], () => LeaveRoom?.Invoke());   // E22.f
        AddAction("back", t["common.back"], () => Done?.Invoke());
    }

    internal override bool CanDrop(Slot from, Slot to) =>
        Shown == Page.Controls && from.Area == Area.Binding && from.Id != (int)Key.None &&
        (to.Area == Area.Clear || from.Index < 8 && to.Area == Area.Binding && to.Index < 8 && to.Index != from.Index);

    internal override void Drop(Slot from, Slot to)
    {
        if (from.Index == 8) ClearJoypad();
        else
        {
            var keys = Bindings.Keys;
            if (to.Area == Area.Clear) keys[Pad, from.Index] = Key.None;
            else
            {
                (keys[Pad, from.Index], keys[Pad, to.Index]) = (keys[Pad, to.Index], keys[Pad, from.Index]);
                _picked.Add($"key{Pad}.{to.Index}");
            }
            _picked.Add($"key{Pad}.{from.Index}");
            Rebuilt();
        }
        PlaySound(ChooseSound);
    }

    private void BuildControls(Strings t)
    {
        AddValue("pad", t["settings.pad"], Enumerable.Range(1, PadBindings.Pads).Select(p => p.ToString()), Pad, i => { Pad = i; Relabel(Text); });
        for (int b = 0; b < 8; b++)
        {
            int button = b;
            AddAction($"key{b}", t[ButtonNames[b]], () => { });                // E25.aa: the key pressed on the row (Press)
            ((UiActionRow)Rows[$"key{b}"]).Value = KeyName(Bindings.Keys[Pad, b]);
            ((UiActionRow)Rows[$"key{b}"]).Picked = _picked.Contains($"key{Pad}.{b}");
        }
        AddAction("gamepad", t["options.controls.gamepad"], ClearJoypad);
        ((UiActionRow)Rows["gamepad"]).Value = Bindings.Joypad[Pad] < 0 ? t["common.none"] : (Bindings.Joypad[Pad] + 1).ToString();
        ((UiActionRow)Rows["gamepad"]).Picked = _picked.Contains($"key{Pad}.gamepad");
        AddAction("defaults", t["settings.defaults"], ResetControls);
        AddAction("back", t["common.back"], () => Open(Page.Main));
    }

    // E30.i: the start choice, one row per installed version (A starts it; the running one is marked), Назад.
    private void BuildVersions(Strings t)
    {
        if (Versions is not { } versions)
        {
            Elements.Add(new Note(t["settings.versions.none"]) { Y = NextY() });
            _y += Step;
        }
        else
        {
            var shown = versions.Take(MaxVersions).ToList();
            AddValue("start", t["settings.versions.start"], new[] { t["settings.versions.newest"] }.Concat(shown.Select(v => v.Version)),
                StartVersion <= shown.Count ? StartVersion : 0, i => { StartVersion = i; StartVersionChanged?.Invoke(i); });
            for (int i = 0; i < shown.Count; i++)
            {
                int at = i;
                AddAction($"run{i}", shown[i].Version, () => { if (!shown[at].Running) RunVersion?.Invoke(at); });
                ((UiActionRow)Rows[$"run{i}"]).Value = t[shown[i].Running ? "settings.versions.this" : "settings.versions.run"];
            }
        }
        AddAction("back", t["common.back"], () => Open(Page.Main));
    }

    /// <summary>E30.i: a line of text (no row).</summary>
    private sealed class Note : UiElement
    {
        private readonly string _text;
        public Note(string text) => _text = text;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            int y = Y;
            foreach (string line in JoinMenuScreen.Wrap(_text, 28)) { canvas.Text(16, y, line, UiColors.Dim); y += 10; }
        }
    }

    private static string KeyName(Key key)
    {
        if (key == Key.None) return "-";
        string name = OS.GetKeycodeString(key);
        return name.Length > 12 ? name[..12] : name;
    }

    private void Open(Page page)
    {
        Page from = Shown;
        Shown = page;
        Relabel(Text);
        if (page == Page.Seats) Focus = Elements.FindIndex(row => row.Focusable);
        else if (page == Page.ConfirmReturn) Focus = Elements.IndexOf(Rows["keep"]);
        else if (page == Page.Controls) Focus = Elements.IndexOf(Rows["pad"]);
        else if (page == Page.Versions) Focus = Elements.IndexOf(Rows[Rows.ContainsKey("start") ? "start" : "back"]);
        else if (from == Page.ConfirmReturn && Rows.TryGetValue(ReturnMode == ReturnKind.Answer
            ? "return" : Choice == ReturnAction.EndSeries ? "endSeries" : Rematch ? "rematch" : "return", out var row)) Focus = Elements.IndexOf(row);
        else Focus = Elements.IndexOf(Rows[from == Page.Versions ? "versions" : "controls"]);
    }

    /// <summary>B on the first row: the main page from the controls or the versions; Done from the main page.</summary>
    protected override void OnBack(int pad)
    {
        if (Shown != Page.Main) Open(Page.Main); else Done?.Invoke();
    }

    /// <summary>Escape (the view): as B on the first row (the main page from the controls; Done from the main page).</summary>
    public void Escape() => OnBack(0);

    internal override void Command(byte button)
    {
        if (button != PadBits.B) { base.Command(button); return; }
        PlaySound(CancelSound);
        Escape();
    }

    /// <summary>E25.aa: a key pressed on the controls page (physical code): on a button's row it is that button's new key (it leaves any
    /// other button it drove); true when it was taken. <see cref="Reserved"/> keys and other rows: false.</summary>
    public bool Press(Key key) => key != Key.None && Array.IndexOf(Reserved, key) < 0 && FocusedButton is >= 0 && Assign(key, null);

    /// <summary>E25.aa: a gamepad button pressed on the gamepad row: that gamepad (slot among the connected ones) is the pad's.</summary>
    public bool PressJoypad(int slot) => slot >= 0 && FocusedButton == -1 && Assign(null, slot);

    /// <summary>E25.aa: the controls of every pad back to the defaults (the reset row, also by the mouse).</summary>
    public void ResetControls()
    {
        Bindings = PadBindings.Defaults();
        _picked.RemoveWhere(k => k.StartsWith("key"));
        Rebuilt();
    }

    // A on the gamepad row: the pad has no gamepad.
    private void ClearJoypad()
    {
        if (Bindings.Joypad[Pad] < 0) return;
        Bindings.Joypad[Pad] = -1;
        _picked.Add($"key{Pad}.gamepad");
        Rebuilt();
    }

    private void Rebuilt()
    {
        int focus = Focus;
        Relabel(Text);
        Focus = focus;
        BindingsChanged?.Invoke();
    }

    // A key for the focused button (it leaves any other button it drove) or a gamepad slot for the pad (it leaves any other pad).
    private bool Assign(Key? key, int? slot)
    {
        if (FocusedButton is not int button) return false;
        if (key is Key k)
        {
            if (button < 0) return false;
            for (int p = 0; p < PadBindings.Pads; p++)
                for (int b = 0; b < 8; b++)
                    if (Bindings.Keys[p, b] == k) Bindings.Keys[p, b] = Key.None;
            Bindings.Keys[Pad, button] = k;
            _picked.Add($"key{Pad}.{button}");
        }
        else if (slot is int s)
        {
            for (int p = 0; p < PadBindings.Pads; p++) if (Bindings.Joypad[p] == s) Bindings.Joypad[p] = -1;
            Bindings.Joypad[Pad] = s;
            _picked.Add($"key{Pad}.gamepad");
        }
        else return false;
        Rebuilt();
        return true;
    }

    private static string[] OnOff(Strings t) => new[] { t["settings.on"], t["settings.off"] };

    private static int IndexOf(IEnumerable<string> items, string item)
    {
        int i = 0;
        foreach (string s in items) { if (s == item) return i; i++; }
        return -1;
    }

    /// <summary>The window sizes offered: the presets and the current size (a hand-set one) in order of area.</summary>
    public static List<(int W, int H)> SizesWith(int width, int height)
    {
        var sizes = Sizes.ToList();
        if (!sizes.Contains((width, height))) sizes.Add((width, height));
        return sizes.OrderBy(s => s.Width * s.Height).ThenBy(s => s.Width).ToList();
    }

    private void AddValue(string name, string label, IEnumerable<string> values, int selected, Action<int> changed)
    {
        string key = name == "pad" ? name : $"{Shown}.{name}";
        var row = new UiValueRow(label, values, Math.Max(0, selected)) { Y = NextY(), Picked = _picked.Contains(key) };
        // Leave space for both arrows around the 14-character Russian last-shot option.
        if (Shown == Page.Main) row.ValueX = _section == 2 ? 132 : 168;
        row.Changed += i => _picked.Add(key);
        row.Changed += changed;
        Rows[name] = row;
        Elements.Add(row);
    }

    /// <summary>E22.o: the rows the player changed while the screen is open (kept over rebuilds; keys per pad).</summary>
    private readonly HashSet<string> _picked = new();

    private void AddAction(string name, string text, System.Action chosen)
    {
        var row = new UiActionRow(text) { Y = NextY() };
        row.Chosen += chosen;
        Rows[name] = row;
        Elements.Add(row);
    }

    private void DrawGuide(UiCanvas canvas, bool explaining)
    {
        // E22.u preview coordinates and palette. Only the mouth moves during a hint.
        byte[]? pose = explaining && (Frame - 1) / 8 % 2 == 0 ? _speaking : _idle;
        if (pose == null)
        {
            canvas.Objects.Add(new UiObject(T358SpriteImage.VictoryType, MusicScreen.CheerFrame(Frame), Shown == Page.Main ? 232 : CheerX,
                Shown == Page.Main ? 216 : CheerY - 7,
                Kit: T358SpriteImage.MenuKits[0], Block: T358SpriteImage.CheerleaderBlock));
            return;
        }
        for (int y = 0; y < T358SpriteImage.MisakoHeight; y++)
            for (int x = 0; x < T358SpriteImage.MisakoWidth; x++)
            {
                byte ink = pose[y * T358SpriteImage.MisakoWidth + x];
                if (ink != 0) canvas.Pixels[(GuideY + y) * canvas.Width + GuideX + x] = (byte)(GuideColour + ink);
            }
    }

    private string? MainHint()
    {
        if (Focused == Rows.GetValueOrDefault("integer"))
            return Text[Settings.Screen == ScreenFormat.Fill ? "settings.help.fill"
                : Settings.IntegerScaling ? "settings.help.integer" : "settings.help.fit"];
        if (Focused == Rows.GetValueOrDefault("aspect")) return Text["settings.help.aspect"];
        if (Focused == Rows.GetValueOrDefault("camera")) return Text["settings.help.camera"];
        if (Focused == Rows.GetValueOrDefault("motion")) return Text["settings.help.motion"];
        if (Focused == Rows.GetValueOrDefault("tap")) return Text[Settings.TapBuffer ? "settings.help.tap_on" : "settings.help.tap_off"];
        if (Focused == Rows.GetValueOrDefault("series_highlights")) return Text["settings.help.series_highlights"];
        if (Focused == Rows.GetValueOrDefault("replay_seconds") || Focused == Rows.GetValueOrDefault("replay_slowdown"))
            return Settings.ReplaySeconds == GoalReplay.LastShot ? Text["settings.help.last_shot"] :
                Text.Format("settings.replay_duration", Settings.ReplaySeconds * Settings.ReplaySlowdown);
        if (Focused == Rows.GetValueOrDefault("goal_replays")) return Text["settings.help.goal_replays"];
        if (Focused == Rows.GetValueOrDefault("simulation_fps")) return Text["settings.help.rate"];
        if (Focused == Rows.GetValueOrDefault("commentator")) return Text["settings.help.commentator"];
        return null;
    }

    /// <summary>Contextual help for the focused setting or control.</summary>
    private sealed class Hint : UiElement
    {
        private readonly SettingsMenuScreen _s;
        public Hint(SettingsMenuScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            string? hint = _s.Shown == Page.Main ? _s.MainHint() : null;
            int? binding = _s.FocusedButton;
            _s.DrawGuide(canvas, hint != null || binding != null);
            if (hint != null) canvas.Text(16, MainHintY, hint, UiColors.Tab);
            if (_s.Shown == Page.Controls)
            {
                for (int i = 0; i <= 8; i++)
                {
                    var row = (UiActionRow)_s.Rows[i == 8 ? "gamepad" : $"key{i}"];
                    int key = i == 8 ? _s.Bindings.Joypad[_s.Pad] + 1 : (int)_s.Bindings.Keys[_s.Pad, i];
                    _s.SlotAt(Area.Binding, i, key, row.Value ?? "", 12, row.Y - 2, 231, RowStep);
                }
                _s.SlotAt(Area.Clear, 0, 0, "", 12, HintY - 4, 176, 21);
                if (_s.Dragging)
                {
                    canvas.Text(20, HintY + 2, _s.Text["drag.remove"], UiColors.Text);
                    return;
                }
            }
            if (binding is not int button) return;
            Strings t = _s.Text;
            canvas.Text(16, HintY, t[button < 0 ? "settings.rebind_pad" : "settings.rebind_key"], UiColors.Other);
            canvas.Text(16, HintY + 10, t[button < 0 ? "settings.rebind_pad_clear" : "settings.rebind_keys"], UiColors.Dim);
        }
    }
}
