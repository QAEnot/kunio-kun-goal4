using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kunio.Client.Input;
using Kunio.Client.Loop;
using Kunio.Client.Settings;
using Kunio.Game.Content;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Statistics;
using Screens = Kunio.Client.Ui.Screens;
using StatsScreen = Kunio.Client.Ui.Screens.StatisticsScreen;
using BootItem = Kunio.Client.Boot.BootMenuScreen.Item;
using IntroView = Kunio.Client.Ui.Screens.IntroView;
using MovePreset = Kunio.Client.TeamEditor.SkillsView.Preset;
using ArtTool = Kunio.Client.TeamEditor.ArtEditorView.Tool;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Client.Boot;

/// <summary>
/// First screen. It loads the classic content pack (E8; <c>packs/classic</c> next to the executable, in the editor
/// <c>../artifacts/packs/classic</c>, or the path in <c>user://settings.cfg</c> [pack] path) through the pack loader and
/// needs no ROM. Developer option (debug builds): use the player's ROM instead, validated with
/// <see cref="ClassicRomImage"/> and kept in memory only (<see cref="KunioSession"/>).
///
/// Headless smoke test: <c>godot --headless --path godot -- --smoke-pack &lt;dir&gt;</c> (or <c>--smoke-rom &lt;path&gt;</c>)
/// loads the game data, renders one frame with the software PPU, checks <see cref="NesClock"/> and the settings store
/// and quits with exit code 0 (1 on failure). With <c>--smoke-capture &lt;file.start.txt&gt;</c> it then runs the match
/// scene for 3 seconds (or <c>--smoke-seconds &lt;n&gt;</c>); with Godot's <c>--write-movie</c> that run is recorded.
/// </summary>
public partial class RomPicker : Control
{
    private const string SettingsPath = "user://settings.cfg";

    private Kunio.Game.Content.Text.Strings _text = null!;
    private FileDialog? _romDialog, _captureDialog;
    private BootMenuScreen _menu = null!;                                       // E22.m: the boot screen in the UI kit
    private BootView? _boot;
    private Task<(ResolvedContent Content, IReadOnlyList<string> Skipped)>? _pending;
    private string? _loadingPath;
    private ulong _entered, _menuBuilt;
    private bool _checkingVersion;
    internal bool Loading => _checkingVersion || _pending != null;

    private static bool s_booted;
    private bool _firstBoot;
    internal IntroView? Intro { get; private set; }

    /// <summary>The title view (the flow smoke chooses Game, then Minibattle).</summary>
    internal BootView? BootMenu => _boot;
    private static bool s_smoked;                                               // E25.y: the smoke ran (a reset back here keeps its data)
    private static bool s_versionChecked;                                       // E30.i: once per run

    private static ScreenFormat? SmokeFormat()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int i = Array.IndexOf(args, "--smoke-screen");
        if (i < 0 || i + 1 >= args.Length) return null;
        return args[i + 1] switch { "classic" => ScreenFormat.Classic, "fill" => ScreenFormat.Fill, _ => ScreenFormat.Wide };
    }

    private static void TransitionSmoke()
    {
        var wide = new byte[416 * 234 * 3];
        Video.Backdrop.FillPillarbox(wide, 416, 234);
        if (!Video.SceneTransition.IsBlank(wide, 416)) throw new InvalidOperationException("Margins hid a blank frame.");
        wide[80 * 3] = 255;
        Video.Backdrop.FillPillarbox(wide, 416, 234);
        if (wide[80 * 3] != 255 || !wide.AsSpan(0, 3).SequenceEqual(Ui.UiColors.BackgroundRgb)
            || !wide.AsSpan(wide.Length - 3).SequenceEqual(Ui.UiColors.BackgroundRgb))
            throw new InvalidOperationException("Wide picture margins");
        foreach (var (w, h) in new[] { (256, 240), (416, 234), (640, 306) })
        {
            var rgb = new byte[3 * w * h];
            if (!Video.SceneTransition.IsBlank(rgb, w)) throw new InvalidOperationException("Missing transition on a black screen.");
            rgb[^1] = 255;
            if (Video.SceneTransition.IsBlank(rgb, w) || !Video.SceneTransition.IsBlank(rgb, w, field: true))
                throw new InvalidOperationException("Transition must ignore the HUD only on the pitch.");
            rgb[(h - (w == 256 ? 56 : 50)) * w * 3 - 1] = 1;
            if (Video.SceneTransition.IsBlank(rgb, w, field: true)) throw new InvalidOperationException("Transition hid a visible frame.");
        }
        GD.Print("KUNIO SMOKE TRANSITION ok");
    }

    public override async void _Ready()
    {
        _entered = Time.GetTicksUsec();
        SetProcess(false);
        Kunio.Client.Video.SceneTransition.Install(GetTree());
        if (!s_versionChecked)                                                  // E30.i: the root's game/ starts the newest installed version
        {
            s_versionChecked = true;
            if (!Kunio.Client.Net.InviteHub.ValidArguments()) { GetTree().Quit(1); return; }
            _checkingVersion = true;
            if (await VersionLauncher.TryRedirect(this) || !IsInstanceValid(this) || !IsInsideTree()) return;
            _checkingVersion = false;
            if (Kunio.Client.Net.InviteHub.ForwardOrStart(GetTree())) return;
            if (Kunio.Client.Net.UpdateReleaseSmoke.Boot(GetTree())) return;   // E30.p: test-only (KUNIO_SMOKE_UPDATE=boot)
        }
        ClientSettings settings = new SettingsStore().Load(out var config);
        string[] args = OS.GetCmdlineUserArgs();
        bool smoke = !s_smoked && (Array.IndexOf(args, "--smoke-rom") >= 0 || Array.IndexOf(args, "--smoke-pack") >= 0);
        bool reuse = s_smoked && KunioSession.Prg != null;
        if (!smoke && !reuse && FindPack((string)config.GetValue("pack", "path", "")) is { } pack)
        {
            // Overlap disk reads and validation with constructing the menu. Resolve all Godot paths here.
            _loadingPath = pack;
            string mods = ModsFolder();
            var prepareMusic = Audio.Soundtrack.PrepareLibrary(mods);
            string[] order = settings.Mods;
            _pending = Task.Run(() =>
            {
                var content = ModSet.Load(pack, mods, order, out var skipped);
                prepareMusic();
                return (content, skipped);
            });
        }
        VideoApplier.ApplyWindow(settings);
        ResetKey.Install(GetTree());                                            // E22.g: Ctrl+R from anywhere
        SettingsOverlay.Install(GetTree());                                     // E22.f: Esc opens the settings from anywhere
        if (smoke)
        {
            string? Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            s_smoked = true;
            RunSmokeTest(Arg("--smoke-pack"), Arg("--smoke-rom"), Arg("--smoke-capture"));
            return;
        }
        _firstBoot = !s_booted;
        s_booted = true;
        _text = ClientText.For(settings);
        string romPath = (string)config.GetValue("rom", "path", "");
        // E22.m: the items in the game's UI kit; the developer's ones (the original game, a ROM, a capture) in debug builds only.
        var view = new BootView
        {
            InitialSettings = (settings, PadBindings.FromConfig(config)),
            Create = s => new BootMenuScreen(ClientText.For(s), OS.IsDebugBuild())
        };
        AddChild(view);
        _menu = view.Menu;
        _boot = view;
        if (args.Contains("--smoke-menu-audio")) CheckMenuAudio();
        _menu.Chosen += item =>
        {
            switch (item)
            {
                case BootMenuScreen.Item.Play: GetTree().ChangeSceneToFile(Kunio.Client.Ui.Screens.MainMenuView.ScenePath); break;
                case BootMenuScreen.Item.Career:
                    KunioSession.ResetGame();
                    GetTree().ChangeSceneToFile(Kunio.Client.Ui.Screens.CareerView.ScenePath);
                    break;
                case BootMenuScreen.Item.Network: GetTree().ChangeSceneToFile(Kunio.Client.Net.JoinScreen.ScenePath); break;     // E5.m
                case BootMenuScreen.Item.Options: GetTree().ChangeSceneToFile(OptionsScreen.ScenePath); break;                  // E4.7.c
                case BootMenuScreen.Item.Exit: GetTree().Quit(); break;
                case BootMenuScreen.Item.Stats: Kunio.Client.Ui.Screens.StatisticsView.Open(view); break;
                case BootMenuScreen.Item.Classic: Play(); break;                                                                 // E4.8
                case BootMenuScreen.Item.Rom: ShowPicker(ref _romDialog, "boot.dialog.rom", "*.nes ; NES ROM", Load, romPath); break;
                case BootMenuScreen.Item.Capture: ShowPicker(ref _captureDialog, "boot.dialog.capture", "*.start.txt ; Mesen capture start", StartFromCapture); break;
            }
        };
        SetLoaded(false);

        _menuBuilt = Time.GetTicksUsec();
        if (_pending != null)
        {
            if (_pending.IsCompleted) FinishPack(_pending);
            else
            {
                view.Visible = false;
                view.SetProcess(false);
                SetProcess(true);
            }
            return;
        }
        if (reuse)                                                              // The flow smoke keeps its loaded data through boot and resets.
        {
            Show(_text.Format("boot.pack_loaded", KunioSession.Content?.PackList ?? "rom", (KunioSession.Content?.GameplayHash ?? "0000000000000000")[..16]), ok: true);
            SetLoaded(true, network: true);
            ShowIntro();
        }
        else if (OS.IsDebugBuild() && romPath.Length != 0 && File.Exists(romPath)) Load(romPath);
        else Show(_text["boot.pack_missing"], ok: false);
        LogStartup();
    }

    public override void _Process(double delta)
    {
        if (_pending is { IsCompleted: true } task) FinishPack(task);
    }

    // Keep the loaded title in the tree so ending the intro needs no second pack load.
    private void ShowIntro()
    {
        var title = _boot!;
        if (!_firstBoot || KunioSession.Content?.IntroImage == null)
        {
            title.StartMusic();
            return;
        }
        title.Visible = false;
        title.SetProcess(false);
        var intro = GD.Load<PackedScene>(IntroView.ScenePath).Instantiate<IntroView>();
        Intro = intro;
        intro.Completed += () =>
        {
            Intro = null;
            intro.QueueFree();
            title.Visible = true;
            title.SetProcess(true);
            title.StartMusic();
        };
        AddChild(intro);
    }

    private void LogStartup()
    {
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--startup-log") >= 0)
            GD.Print($"KUNIO STARTUP sceneMs={_entered / 1000} setupMs={(_menuBuilt - _entered) / 1000} finishMs={(Time.GetTicksUsec() - _menuBuilt) / 1000} play={_menu.IsEnabled(BootMenuScreen.Item.Play)}");
    }

    // FileDialog initializes filesystem access even when hidden. Only developer builds offer these actions.
    private void ShowPicker(ref FileDialog? dialog, string title, string filter, FileDialog.FileSelectedEventHandler select, string path = "")
    {
        if (dialog == null)
        {
            dialog = new FileDialog
            {
                Title = _text[title], FileMode = FileDialog.FileModeEnum.OpenFile,
                Access = FileDialog.AccessEnum.Filesystem, Filters = [filter]
            };
            dialog.FileSelected += select;
            AddChild(dialog);
            if (path.Length > 0) dialog.CurrentPath = path;
        }
        if (!dialog.Visible) dialog.PopupCentered(new Vector2I(900, 600));
    }

    /// <summary>The pack folder to use: the settings path, then packs/classic next to the executable, then (editor) ../artifacts/packs/classic.</summary>
    private static string? FindPack(string configured)
    {
        var candidates = new System.Collections.Generic.List<string>();
        string[] args = OS.GetCmdlineUserArgs();                                // E7.k: --pack <folder> first
        int at = Array.IndexOf(args, "--pack");
        if (at >= 0 && at + 1 < args.Length) candidates.Add(args[at + 1]);
        if (configured.Length != 0) candidates.Add(configured);
        candidates.Add(Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "packs", "classic"));
        if (OS.HasFeature("editor")) candidates.Add(Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "artifacts", "packs", "classic")));
        foreach (string c in candidates)
            if (File.Exists(Path.Combine(c, "manifest.json")) || (File.Exists(c) && c.EndsWith(".kpack", StringComparison.OrdinalIgnoreCase))) return c;
        return null;
    }

    /// <summary>E7.k: the content pack and mods as the boot loads them, for a scene started on its own (the team editor run from the
    /// Godot editor); false when no pack is found or it cannot be loaded.</summary>
    internal static bool LoadContentOnce()
    {
        if (KunioSession.Content != null) return true;
        var config = new ConfigFile();
        config.Load(SettingsPath);
        if (FindPack((string)config.GetValue("pack", "path", "")) is not { } pack) return false;
        try { KunioSession.UsePack(ModSet.Load(pack, ModsFolder(), new SettingsStore().Load().Mods, out _)); s_packPath = pack; return true; }
        catch (Exception e) when (e is PackValidationException or IOException or UnauthorizedAccessException) { GD.PrintErr(e.Message); return false; }
    }

    private static string? s_packPath;

    /// <summary>E7.l: the content pack loaded last (the team editor loads it again with its mods after a save or a delete).</summary>
    internal static string? PackPath { get => s_packPath; set => s_packPath = value; }

    /// <summary>E7.k: mods/ next to the executable; in the Godot editor ../artifacts/mods; <c>--mods &lt;folder&gt;</c> before both.</summary>
    public static string ModsFolder()
    {
        string[] args = OS.GetCmdlineUserArgs();                                // E7.l: --mods <folder> first
        int at = Array.IndexOf(args, "--mods");
        if (at >= 0 && at + 1 < args.Length) return Path.GetFullPath(args[at + 1]);
        return OS.HasFeature("editor")
            ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "artifacts", "mods"))
            : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "mods");
    }

    private void FinishPack(Task<(ResolvedContent Content, IReadOnlyList<string> Skipped)> task)
    {
        SetProcess(false);
        _pending = null;
        string path = _loadingPath!;
        try
        {
            // E7.k: with the mods of the mods folder; a mod that fails is skipped and named.
            var (content, skipped) = task.GetAwaiter().GetResult();
            KunioSession.UsePack(content);
            s_packPath = path;
            string loaded = _text.Format("boot.pack_loaded", KunioSession.Content!.PackList, KunioSession.Content.GameplayHash[..16]);
            foreach (string s in skipped) loaded += "\n" + _text.Format("boot.mod_skipped", s);
            _menu.Show(loaded, ok: true, skippedMods: skipped.Count > 0);
            SetLoaded(true, network: true);
            if (EditorTest.Start(OS.GetCmdlineUserArgs()))
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, Kunio.Client.Ui.Screens.WeatherView.MatchScene);
            else if (Kunio.Client.TeamEditor.TeamEditorView.Requested())                   // E7.k: the team editor's executable
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, Kunio.Client.TeamEditor.TeamEditorView.ScenePath);
            else if (Kunio.Client.Net.InviteHub.Instance?.StartPending() == true)
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, Kunio.Client.Net.JoinScreen.ScenePath);
            else if (VersionLauncher.TakeJoin() is { } join)                    // E30.i: started to join a room (the updater, a version start)
            {
                Kunio.Client.Net.JoinScreen.Prefill = join;
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, Kunio.Client.Net.JoinScreen.ScenePath);
            }
            else ShowIntro();
        }
        catch (Exception e) when (e is PackValidationException or IOException or UnauthorizedAccessException)
        {
            Show(_text.Format("boot.pack_invalid", path, e.Message), ok: false);
        }
        _boot!.Redraw();
        _boot.Visible = Intro == null;
        _boot.SetProcess(Intro == null);
        LogStartup();
    }

    private void Load(string path)
    {
        SetLoaded(KunioSession.Prg != null);
        try
        {
            ClassicRomImage rom = ClassicRomImage.Load(path);
            KunioSession.UseRom(rom, path);
            var config = new ConfigFile();
            config.Load(SettingsPath);
            config.SetValue("rom", "path", path);
            config.Save(SettingsPath);
            Show(_text.Format("boot.rom_loaded", rom.Sha256[..16]), ok: true);
            SetLoaded(true);
            _boot?.StartMusic();
        }
        catch (ClassicRomException e)
        {
            Show(_text.Format("boot.rom_unsupported", e.Error, e.Message), ok: false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Show(_text.Format("boot.read_failed", e.Message), ok: false);
        }
    }

    /// <summary>E4.8: the game from power-on (title, demo, menus, match) on the loaded pack or ROM. E14.g: a developer option.</summary>
    private void Play()
    {
        if (KunioSession.Prg is null) return;
        KunioSession.PowerOn = true;
        KunioSession.StartState = null;
        KunioSession.VersusState = null;
        KunioSession.Config = null;
        GetTree().ChangeSceneToFile("res://Scenes/Match.tscn");
    }

    /// <summary>Reads the <c>ram=</c> line (exactly 4096 hex digits) of a capture start file and opens the match.</summary>
    private void StartFromCapture(string path)
    {
        if (!OS.IsDebugBuild() || KunioSession.Prg is null) return;
        try
        {
            KunioSession.StartState = ReadCapture(path);
            KunioSession.StartTeams = null;
            KunioSession.VersusState = null;
            KunioSession.PowerOn = false;
            KunioSession.Config = null;
            GetTree().ChangeSceneToFile("res://Scenes/Match.tscn");
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException)
        {
            Show(_text.Format("boot.capture_failed", e.Message), ok: false);
        }
    }

    /// <summary>Settings round trip through a temporary file that also holds a foreign section, which must survive.</summary>
    private static void SettingsSmoke()
    {
        if (OS.GetCmdlineUserArgs().Contains("--smoke-window-restore"))
        {
            if (DisplayServer.GetName() == "headless") throw new InvalidOperationException("Window test needs a display.");
            var original = new SettingsStore().Load();
            var options = new ClientSettings { Screen = ScreenFormat.Fill, WindowWidth = 912, WindowHeight = 620 };
            VideoApplier.ApplyWindow(options);
            DisplayServer.WindowSetSize(new Vector2I(886, 589));
            DisplayServer.WindowSetPosition(new Vector2I(72, 81));
            var before = (DisplayServer.WindowGetSize(), DisplayServer.WindowGetPosition());
            options.VSync = !options.VSync;
            VideoApplier.ApplyWindow(options.Clone());
            var after = (DisplayServer.WindowGetSize(), DisplayServer.WindowGetPosition());
            if (before != after || before.Item1 != new Vector2I(886, 589))
                throw new InvalidOperationException($"Window moved or resized from {before} to {after}");
            options.Screen = ScreenFormat.Classic;
            VideoApplier.ApplyWindow(options);
            if (DisplayServer.WindowGetSize() != new Vector2I(827, 620))
                throw new InvalidOperationException("Explicit aspect change did not resize the window.");
            VideoApplier.ApplyWindow(original);
            GD.Print($"KUNIO SMOKE WINDOW RESTORE ok {after}");
        }
        // A file per process: parallel smokes (E8.g) would read each other's or find it deleted.
        string path = $"user://smoke-settings-{OS.GetProcessId()}.cfg";
        var other = new ConfigFile();
        other.SetValue("rom", "path", "C:/keep/me.nes");
        other.SetValue("video", "unknown_key", 7);
        other.SetValue("video", "fps_cap", 60);
        other.SetValue("video", "sprite_limit", true);
        other.SetValue("network", "referee", false);
        other.Save(path);
        var store = new SettingsStore(path);
        if (!store.Load().SeriesHighlights) throw new InvalidOperationException("Highlights missing on upgrade.");
        if (!store.Load().Commentator) throw new InvalidOperationException("Commentator missing on upgrade.");
        if (!store.Load().SmoothCamera) throw new InvalidOperationException("Camera smoothing missing on upgrade.");
        if (store.Load().SmoothMotion) throw new InvalidOperationException("Upgrade changed motion mode.");
        var changed = new ClientSettings
        {
            WindowMode = WindowMode.Borderless, WindowWidth = 1280, WindowHeight = 960, IntegerScaling = false,
            Aspect = AspectMode.SquarePixels, Screen = ScreenFormat.Classic, Filter = ScreenFilter.Linear, VSync = false, SimulationFps = 60,
            MasterVolume = 35, TapBuffer = true, Language = "ru", Commentator = false, SmoothCamera = false, SmoothMotion = true, SeriesHighlights = false,
        };
        store.Save(changed);
        ClientSettings back = store.Load();
        foreach (var mode in System.Enum.GetValues<WindowMode>())
        {
            var live = changed.Clone();
            live.WindowMode = mode;
            live.Screen = ScreenFormat.Fill;
            live.WindowWidth = 913;
            live.MasterVolume = 90;
            store.SaveWindow(live);
            live.MasterVolume = changed.MasterVolume;
            if (!new SettingsStore(path).Load().Equals(live))
                throw new InvalidOperationException($"Window-only save failed for {mode}");
        }
        var check = new ConfigFile();
        check.Load(path);
        bool kept = (string)check.GetValue("rom", "path", "") == "C:/keep/me.nes" && (int)check.GetValue("video", "unknown_key", 0) == 7;
        var bad = new ClientSettings { WindowWidth = 10, SimulationFps = 45, MasterVolume = 300 };
        bool clamped = bad.Validate() && bad.WindowWidth == ClientSettings.MinWidth && bad.SimulationFps == 20 && bad.MasterVolume == 100;
        bool defaults = new SettingsStore("user://does-not-exist.cfg").Load().Equals(new ClientSettings());
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
        if (!back.Equals(changed) || !kept || !clamped || !defaults)
            throw new InvalidOperationException($"settings round trip: equal={back.Equals(changed)} kept={kept} clamped={clamped} defaults={defaults}");
        var reader = new PadReader(PadBindings.Defaults()) { TapBuffer = back.TapBuffer };
        reader.Buffer(0, PadBits.A);
        if (reader.Buffer(0, 0) != PadBits.A || reader.Buffer(0, PadBits.Right) != (PadBits.A | PadBits.Right))
            throw new InvalidOperationException("Tap missed between simulation steps.");
        reader.ClearTaps();
        if (reader.Buffer(0, 0) != 0) throw new InvalidOperationException("Tap repeated on the next step.");
        void CheckTaps(byte expected, params byte[] history)
        {
            reader.ClearTaps();
            byte actual = 0;
            foreach (byte value in history) actual = reader.Buffer(0, value);
            if (actual != expected) throw new InvalidOperationException($"Tap group {actual:X2}, expected {expected:X2}");
        }
        CheckTaps(PadBits.B, PadBits.A, 0, PadBits.B, 0);
        CheckTaps(PadBits.Left, PadBits.Right, 0, PadBits.Left, 0);
        CheckTaps(PadBits.A | PadBits.B, PadBits.A, PadBits.A | PadBits.B, PadBits.B, 0);
        CheckTaps(PadBits.Right | PadBits.Left, PadBits.Right | PadBits.Left, 0);
        CheckTaps(PadBits.A | PadBits.Down, PadBits.Down, 0, PadBits.A, 0);
        CheckTaps(PadBits.A, PadBits.A | PadBits.B, PadBits.A);
        void Edge(Key key, bool pressed)
        {
            using var e = new InputEventKey { PhysicalKeycode = key, Pressed = pressed };
            reader.OnMatchInput(e, 1);
        }
        reader.ClearTaps();
        Edge(Key.X, true); Edge(Key.X, false); Edge(Key.Z, true); Edge(Key.Z, false);
        if (reader.Buffer(0, 0) != PadBits.B) throw new InvalidOperationException("Successive tap events combined");
        reader.ClearTaps();
        Edge(Key.X, true); Edge(Key.Z, true); Edge(Key.X, false); Edge(Key.Z, false);
        if (reader.Buffer(0, 0) != (PadBits.A | PadBits.B)) throw new InvalidOperationException("Chord events lost");
        reader.ClearTaps();
        reader.TapBuffer = false;
        reader.Buffer(0, PadBits.A);
        if (reader.Buffer(0, 0) != 0) throw new InvalidOperationException("Tap buffered while disabled.");
        reader.ConfigureMatch(false, true);
        Edge(Key.X, true); Edge(Key.X, false);
        if (reader.Consume(0, 0, false) != PadBits.A || reader.Consume(0, 0, false) != 0)
            throw new InvalidOperationException("Smooth motion missed or repeated a short action.");
        reader.Buffer(0, PadBits.A | PadBits.Start);
        if (reader.Consume(0, 0, true) != PadBits.Start || reader.Consume(0, 0, false) != 0)
            throw new InvalidOperationException("Unwanted action at resume.");
        reader.Buffer(0, PadBits.A);
        reader.ConfigureMatch(true, false);
        if (!reader.TapBuffer || reader.Consume(0, 0, false) != 0)
            throw new InvalidOperationException("Stale motion tap or lost independent preference.");
        reader.ConfigureMatch(false, false);
        if (reader.TapBuffer) throw new InvalidOperationException("Current mode forced the tap buffer.");
        GD.Print("KUNIO SMOKE SETTINGS ok");
    }

    /// <summary>E4.7.c, E22.e: the settings screen (the game's style) builds; the pads change every setting, the language relabels it at
    /// once, and on the controls page (E25.aa) a key pressed on a button's row is taken at once and leaves the button it drove; arrows,
    /// Ctrl+R and releases are not taken; A clears the gamepad; a mouse click on the reset row restores the defaults; Esc goes back. In memory only (<c>Live</c> off): nothing is saved, the window is left alone.</summary>
    private void OptionsSmoke()
    {
        var options = GD.Load<PackedScene>(OptionsScreen.ScenePath).Instantiate<OptionsScreen>();
        options.Live = false;
        options.ReadPads = false;
        AddChild(options);
        try
        {
            Kunio.Client.Ui.Screens.SettingsMenuScreen menu = options.Menu;
            ClientSettings s = options.Settings;
            var pads = new byte[4];
            void Tap(byte bits) { pads[0] = bits; menu.Update(pads); pads[0] = 0; menu.Update(pads); }
            void Focus(string row)
            {
                for (int i = 0; i < 40 && menu.Focused != menu.Rows[row]; i++) Tap(PadBits.Down);
                if (menu.Focused != menu.Rows[row]) throw new InvalidOperationException($"options: no focus on {row}");
            }
            void Set(string row, int value)
            {
                Focus(row);
                int Selected() => menu.Rows[row] is Ui.UiOptionRow tabs ? tabs.Selected : ((Ui.UiValueRow)menu.Rows[row]).Selected;
                for (int i = 0; i < 40 && Selected() != value; i++)
                    Tap(Selected() < value ? PadBits.Right : PadBits.Left);
                if (Selected() != value) throw new InvalidOperationException($"options: {row} stays {Selected()}, not {value}");
            }
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");

            // E15.a: the language row relabels the screen at once.
            var language = (Kunio.Client.Ui.UiValueRow)menu.Rows["language"];
            int ru = language.Values.ToList().IndexOf("Русский");
            Set("language", ru);
            menu.Relabel(ClientText.For(s));                                     // the view does it deferred
            string title = ((Kunio.Client.Ui.UiHeader)menu.Elements[0]).Text;
            bool relabelled = ru > 0 && s.Language == "ru" && title == "Настройки" && ((Kunio.Client.Ui.UiValueRow)menu.Rows["window"]).Values[0] == "В окне";
            if (!relabelled) throw new InvalidOperationException($"options language: index {ru}, setting '{s.Language}', title '{title}'");

            // E22.v: the idle pose stays still. A hint alternates the two mouth frames.
            if (KunioSession.SpriteImage?.HasMisako == true)
            {
                byte[] Guide(string row, long frame)
                {
                    Focus(row);
                    menu.Frame = frame;
                    options.Redraw();
                    var c = options.Canvas;
                    return Enumerable.Range(Ui.Screens.SettingsMenuScreen.GuideY, 37)
                        .SelectMany(y => c.Pixels.AsSpan(y * c.Width + Ui.Screens.SettingsMenuScreen.GuideX, 26).ToArray()).ToArray();
                }
                var idle = Guide("language", 1);
                var speaking = Guide("aspect", 1);
                if (!idle.SequenceEqual(Guide("language", 9)) || !idle.SequenceEqual(Guide("aspect", 9))
                    || idle.Zip(speaking).Count(p => p.First != p.Second) != 2)
                    throw new InvalidOperationException("Settings guide did not follow the hint.");
                if (shots != null)
                {
                    Directory.CreateDirectory(shots);
                    menu.Frame = 1;
                    options.Redraw();
                    options.SavePng(Path.Combine(shots, "e22v-misako.png"));
                }
            }
            else if (!options.Canvas.Objects.Any(o => o.Type == Kunio.Game.Core.Sprites.T358SpriteImage.VictoryType))
                throw new InvalidOperationException("Missing fallback for settings without Misako.");

            if (menu.Rows.ContainsKey("fps") || menu.Rows.ContainsKey("sprites") || menu.Rows.ContainsKey("referee")
                || menu.Rows["screen"].Y >= menu.Rows["size"].Y || menu.Rows["size"].Y >= menu.Rows["integer"].Y)
                throw new InvalidOperationException("Unexpected settings rows or order.");
            bool integer = !s.IntegerScaling, vsync = !s.VSync, tap = !s.TapBuffer;
            Set("window", 2);
            Set("screen", 2);
            Set("size", Kunio.Client.Ui.Screens.SettingsMenuScreen.SizesWith(s.WindowWidth, s.WindowHeight).IndexOf((1280, 960)));
            int changes = 0;
            menu.WindowChanged += () => changes++;
            Set("screen", 0);
            var wideSizes = (Kunio.Client.Ui.UiValueRow)menu.Rows["size"];
            if (wideSizes.Values[wideSizes.Selected] != "1707x960" || wideSizes.Values.Distinct().Count() != wideSizes.Values.Count)
                throw new InvalidOperationException("Wide size list does not reflect the window.");
            Set("integer", integer ? 0 : 1);
            Set("screen", 1);
            var classicSizes = (Kunio.Client.Ui.UiValueRow)menu.Rows["size"];
            if (changes != 3 || classicSizes.Values[classicSizes.Selected] != "1280x960")
                throw new InvalidOperationException("Changing format did not resize the window.");
            Set("aspect", 1);
            Set("filter", 1);
            Set("vsync", vsync ? 0 : 1);
            Set("section", 1);
            Set("camera", 1);
            if (s.SmoothCamera) throw new InvalidOperationException("Camera smoothing still on.");
            Set("camera", 0);
            if (!s.SmoothCamera) throw new InvalidOperationException("Camera smoothing still off.");
            bool savedTaps = s.TapBuffer;
            Set("motion", 1);
            if (!s.SmoothMotion || !s.SmoothCamera || s.TapBuffer != savedTaps)
                throw new InvalidOperationException("Smooth motion changed the camera or saved tap setting.");
            if (menu.Rows["tap"] is not Ui.UiValueRow { Enabled: false, Selected: 0 })
                throw new InvalidOperationException("Smooth mode must show its active tap buffer.");
            if (shots != null) { Directory.CreateDirectory(shots); options.Redraw(); options.SavePng(Path.Combine(shots, "e42-smooth.png")); }
            Set("motion", 0);
            if (s.SmoothMotion || menu.Rows["tap"] is not Ui.UiValueRow { Enabled: true } restored ||
                restored.Selected != (savedTaps ? 0 : 1)) throw new InvalidOperationException("Motion mode did not restore the tap preference.");
            Set("section", 2);
            Set("simulation_fps", 1);
            Set("section", 1);
            Set("volume", 7);
            Set("tap", tap ? 0 : 1);
            Set("section", 2);
            Set("shots", 1);
            Set("goal_replays", 1);
            if (s.GoalReplays) throw new InvalidOperationException("Goal replays still enabled.");
            Set("skills", 1);                                                    // E32.f
            Set("section", 1);
            Set("series_highlights", 0);
            if (!s.SeriesHighlights || s.GoalReplays) throw new InvalidOperationException("Highlight recording linked to instant replays.");
            Set("series_highlights", 1);
            if (s.SeriesHighlights) throw new InvalidOperationException("Highlight recording still on.");
            Set("commentator", 1);
            if (ClientText.CreateHud(s).ShowCommentator) throw new InvalidOperationException("Commentator still on.");
            Set("commentator", 0);
            if (!ClientText.CreateHud(s).ShowCommentator) throw new InvalidOperationException("Commentator still off.");
            bool video = s.WindowMode == WindowMode.Borderless && s.WindowWidth == 1280 && s.WindowHeight == 960 && s.IntegerScaling == integer
                && s.Aspect == AspectMode.SquarePixels && s.Screen == ScreenFormat.Classic && s.Filter == ScreenFilter.Linear && s.VSync == vsync && s.SimulationFps == 30
                && s.MasterVolume == 35 && s.TapBuffer == tap && s.ShotRule == Kunio.Game.Core.Flow.ShotRule.Original
                && s.SkillRule == Kunio.Game.Core.Flow.SkillRule.Original;
            if (shots != null) { Directory.CreateDirectory(shots); options.Redraw(); options.SavePng(Path.Combine(shots, "e22e-settings.png")); }

            menu.InRoom = true;
            menu.Relabel(menu.Text);
            const int helpY = Ui.Screens.SettingsMenuScreen.MainHintY;
            if (!menu.Rows.ContainsKey("leave") || !menu.Rows.ContainsKey("commentator") || menu.Rows["back"].Y + 8 >= helpY)
                throw new InvalidOperationException("Room settings overlap the help text.");
            foreach (string row in new[] { "integer", "aspect", "tap", "camera", "motion", "series_highlights" })
            {
                Set("section", row is "integer" or "aspect" ? 0 : 1);
                options.Redraw();
                menu.Pointer(40, menu.Rows[row].Y, click: false);
                options.Redraw();
                if (!options.Canvas.Pixels.AsSpan(helpY * options.Canvas.Width).Contains(Ui.UiColors.Tab))
                    throw new InvalidOperationException($"Missing settings hint for {row}.");
                if (shots != null) options.SavePng(Path.Combine(shots, $"e22u-{row}.png"));
            }
            menu.InRoom = false;
            menu.Relabel(menu.Text);

            Focus("controls");
            Tap(PadBits.A);
            bool page = menu.Shown == Kunio.Client.Ui.Screens.SettingsMenuScreen.Page.Controls;
            // E25.aa: a key pressed on a button's row is its new key at once (it leaves the button it drove).
            static InputEventKey KeyDown(Key key, bool pressed = true, bool ctrl = false) =>
                new() { PhysicalKeycode = key, Keycode = key, Pressed = pressed, CtrlPressed = ctrl };
            menu.Bindings.Keys[0, 0] = Key.X;                                    // pad 1 A = X, then X moved to pad 2 B
            Set("pad", 1);
            Focus("key1");
            if (shots != null) { options.Redraw(); options.SavePng(Path.Combine(shots, "e22e-settings-rebind.png")); }
            bool consumed = options.Feed(KeyDown(Key.X));
            bool moved = consumed && menu.Bindings.Keys[1, 1] == Key.X && menu.Bindings.Keys[0, 0] == Key.None;
            // Up/Down arrows move, Ctrl+R is the reset, a release is nothing: none of them is taken.
            Set("pad", 2);
            Focus("key4");
            Key before = menu.Bindings.Keys[2, 4];
            bool reserved = !options.Feed(KeyDown(Key.Up)) && !options.Feed(KeyDown(Key.R, ctrl: true)) && !options.Feed(KeyDown(Key.K, pressed: false))
                && menu.Bindings.Keys[2, 4] == before && menu.Focused == menu.Rows["key4"];
            Set("pad", 3);
            Focus("key7");
            options.Feed(KeyDown(Key.K));
            bool assigned = menu.Bindings.Keys[3, 7] == Key.K;
            DragSmoke(options, 140, menu.Rows["key7"].Y, 140, menu.Rows["key6"].Y);
            if (menu.Bindings.Keys[3, 6] != Key.K) throw new InvalidOperationException("Binding drag");
            DragSmoke(options, 140, menu.Rows["key6"].Y, 40, Screens.SettingsMenuScreen.HintY);
            if (menu.Bindings.Keys[3, 6] != Key.None) throw new InvalidOperationException("Binding clear");
            if (shots != null) { options.Redraw(); options.SavePng(Path.Combine(shots, "e22e-settings-controls.png")); }
            // A on the gamepad row: no gamepad.
            menu.Bindings.Joypad[3] = 0;
            Focus("gamepad");
            Tap(PadBits.A);
            bool cleared = menu.Bindings.Joypad[3] == -1;
            // The reset row by a mouse click: every pad's defaults.
            var reset = menu.Rows["defaults"];
            menu.Pointer(40, reset.Y + 2, click: false);
            bool hover = menu.Focused == reset;
            menu.Pointer(40, reset.Y + 2, click: true);
            PadBindings defaults = PadBindings.Defaults();
            bool resetByMouse = hover && menu.Bindings.Keys[3, 7] == defaults.Keys[3, 7] && menu.Bindings.Keys[0, 0] == defaults.Keys[0, 0]
                && menu.Bindings.Keys[1, 1] == defaults.Keys[1, 1];
            Focus("key0");
            options.Feed(KeyDown(Key.Escape));                                   // Esc: the main page
            bool main = menu.Shown == Kunio.Client.Ui.Screens.SettingsMenuScreen.Page.Main && menu.Focused == menu.Rows["controls"];
            Focus("versions");                                                  // E30.i: Версии (outside a release install: the note, Назад)
            Tap(PadBits.A);
            bool versions = menu.Shown == Kunio.Client.Ui.Screens.SettingsMenuScreen.Page.Versions && menu.Focused == menu.Rows[menu.Versions != null ? "start" : "back"]
                && (menu.Versions != null) == (VersionLauncher.Layout != null);
            options.Feed(KeyDown(Key.Escape));
            versions &= menu.Shown == Kunio.Client.Ui.Screens.SettingsMenuScreen.Page.Main && menu.Focused == menu.Rows["versions"];
            menu.Escape();                                                      // Escape on the main page: leave (saved when live)
            if (!video || !page || !moved || !reserved || !assigned || !cleared || !resetByMouse || !main || !versions || !options.Left)
                throw new InvalidOperationException($"options: video={video} page={page} moved={moved} reserved={reserved} assigned={assigned} cleared={cleared} reset={resetByMouse} main={main} versions={versions} left={options.Left}");
            GD.Print("KUNIO SMOKE OPTIONS ok");
        }
        finally { RemoveChild(options); options.QueueFree(); }
    }

    private static void MenuRepeatSmoke(Kunio.Game.Content.Text.Strings text)
    {
        var pads = new byte[PadBindings.Pads];
        foreach (int fps in new[] { 30, 60, 120, 144, 240, 500 })
        {
            var menu = new Kunio.Client.Ui.UiDemoScreen(text);
            int moves = 0;
            menu.Sound += _ => moves++;
            void Sample(byte direction, double seconds)
            {
                pads[0] = direction;
                menu.Update(pads, seconds);
            }

            double dt = 1.0 / fps;
            for (int i = 0; i < fps / 5; i++) Sample(PadBits.Down, dt);
            Sample(0, dt);
            if (moves != 1 || menu.Focused != menu.BotSpeedRow)
                throw new InvalidOperationException($"Menu tap at {fps} FPS moved {moves} times.");

            // Press again immediately. Repeats fall at 1/3 s, 1/3 + 0.1 s, ... relative to this press.
            for (int i = 0; i <= fps; i++)
            {
                Sample(PadBits.Down, dt);
                int expected = 2 + (3 * i < fps ? 0 : 1 + (3 * i - fps) * 10 / (3 * fps));
                if (moves != expected)
                    throw new InvalidOperationException($"Menu hold at {fps} FPS frame {i} moved {moves} times, expected {expected}.");
            }
            Sample(PadBits.Up, dt);
            Sample(PadBits.Up, 0.2);
            if (moves != 10) throw new InvalidOperationException("Menu direction change did not restart the delay.");
            Sample(PadBits.Up, 1.0);
            Sample(PadBits.Up, dt);
            if (moves != 11) throw new InvalidOperationException("Menu repeated missed steps after a stall.");

            var list = new Kunio.Client.Ui.UiDemoScreen(text) { Owners = 2 };
            list.Elements.Clear();
            for (int i = 0; i < 32; i++) list.Elements.Add(new Kunio.Client.Ui.UiOptionRow(new[] { "a", "b" }, 0));
            list.Focus = 0;
            pads[0] = PadBits.Up; // only the second pad owns this list
            pads[1] = PadBits.Down;
            for (int i = 0; i <= fps; i++) list.Update(pads, dt);
            if (list.Focus != 8) throw new InvalidOperationException($"Long list at {fps} FPS reached row {list.Focus}");
            Array.Clear(pads);
            list.Update(pads, dt);
            pads[1] = PadBits.Up;
            list.Update(pads, dt);
            if (list.Focus != 7) throw new InvalidOperationException("Fresh press did not reverse.");
            Array.Clear(pads);
        }
        if (DisplayServer.GetName() == "headless")
        {
            // Exercise the real key polling path, including a held key across a view transition.
            var bindings = PadBindings.Defaults();
            bindings.Keys[0, 5] = Key.J;
            var reader = new PadReader(bindings) { MenuKeys = true };
            foreach (Key key in new[] { Key.Down, Key.J })
            {
                void Send(bool down, bool echo = false)
                {
                    Godot.Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down, Echo = echo });
                    Godot.Input.FlushBufferedEvents();
                }
                Send(true);
                try
                {
                    if (reader.Current(0) != PadBits.Down) throw new InvalidOperationException($"Missing menu key {key}");
                    reader.IgnoreHeld();
                    Send(true, true);
                    if (reader.Current(0) != 0) throw new InvalidOperationException("Held direction crossed screens");
                }
                finally { Send(false); }
                if (reader.Current(0) != 0) throw new InvalidOperationException("Menu direction stuck");
            }
        }
        GD.Print("KUNIO SMOKE MENU REPEAT ok");
    }

    /// <summary>E14.a: the UI kit's test screen builds, draws in the pack font and navigates with synthetic pad input (only the owner's pad).</summary>
    private void UiSmoke()
    {
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.UiDemoView.ScenePath).Instantiate<Kunio.Client.Ui.UiDemoView>();
        view.ReadPads = false;
        AddChild(view);
        try
        {
            var screen = (Kunio.Client.Ui.UiDemoScreen)view.Screen;
            MenuRepeatSmoke(screen.Text);
            var pads = new byte[4];
            void Frame(byte pad0, byte pad1 = 0) { pads[0] = pad0; pads[1] = pad1; screen.Update(pads); }
            void Tap(byte bits) { Frame(bits); Frame(0); }
            bool drawn = view.Canvas.Pixels.Contains(Kunio.Client.Ui.UiColors.Text) && view.Canvas.Pixels.Contains(Kunio.Client.Ui.UiColors.Other);
            bool focus = screen.Focused == screen.HalfTimeRow;
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14a-ui-demo.png")); }
            var sounds = new System.Collections.Generic.List<byte>();         // E22.h: a sound per press, by button
            screen.Sound += sounds.Add;
            Tap(PadBits.Right);
            bool half = screen.HalfTime == 1;
            Frame(0, PadBits.Down); Frame(0, 0);                                 // pad 2 does not steer player 1's screen
            bool owner = screen.Focused == screen.HalfTimeRow;
            Tap(PadBits.Down); Tap(PadBits.Right); Tap(PadBits.Right); Tap(PadBits.Right);
            bool cycle = screen.Focused == screen.BotSpeedRow && screen.BotSpeed == 0;
            Tap(PadBits.Down);
            for (int f = 0; f <= 32; f++) Frame(PadBits.Right);                 // press + repeats at 20, 26, 32
            Frame(0);
            bool repeat = screen.Humidity == 4;
            Tap(PadBits.Down);
            bool wrap = screen.Focused == screen.HalfTimeRow;
            int confirmed = -1, back = -1;
            screen.Confirmed += p => confirmed = p;
            screen.Back += p => back = p;
            int started = -1;
            screen.Started += p => started = p;
            Tap(PadBits.A);                                                     // A moves on to the next row
            bool advance = screen.Focused == screen.BotSpeedRow && started < 0;
            Tap(PadBits.B);                                                     // B: back to the previous row, the screen stays
            advance &= screen.Focused == screen.HalfTimeRow && back < 0;
            Tap(PadBits.B);                                                     // B on the first row: leave the screen
            screen.Relabel(Kunio.Game.Content.Text.Strings.Create("en", KunioSession.Content?.Text));
            bool relabel = screen.Focused == screen.HalfTimeRow && screen.HalfTimeRow.Values[0] == "2 MIN" && screen.HalfTime == 1;
            Tap(PadBits.A); Tap(PadBits.A); Tap(PadBits.A);                     // A on the last row: the screen is done
            advance &= started == 0;
            string heard = string.Join(",", sounds.Select(s => s.ToString("X2")));
            bool sound = heard == string.Join(",", Enumerable.Repeat("32", 11).Concat(new[] { "33", "34", "34", "33", "33", "33" }));
            if (!sound) throw new InvalidOperationException($"ui: menu sounds {heard}");
            string probes = string.Join(",", new byte[] { 0x32, 0x33, 0x34 }.Select(s => $"{s:X2}:{Kunio.Client.Audio.MenuMusic.Probe(s)}"));
            if (probes.Contains(":0")) throw new InvalidOperationException($"ui: a menu sound is silent {probes}");
            view.Redraw();
            if (shots != null) view.SavePng(Path.Combine(shots, "e14a-ui-demo-en.png"));
            if (!drawn || !focus || !half || !owner || !cycle || !repeat || !wrap || confirmed != 0 || back != 0 || !relabel || !advance)
                throw new InvalidOperationException($"ui: drawn={drawn} focus={focus} half={half} owner={owner} cycle={cycle} repeat={repeat} wrap={wrap} confirmed={confirmed} back={back} relabel={relabel} advance={advance}");
            GD.Print($"KUNIO SMOKE UI ok (sounds {sounds.Count}, APU writes {probes})");
        }
        finally { RemoveChild(view); view.QueueFree(); }
    }

    /// <summary>E14.b: every row of the main menu with synthetic input, then the config it gives.</summary>
    private void MainMenuSmoke()
    {
        using var state = new Kunio.Client.Ui.Screens.MenuState();
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.MainMenuView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.MainMenuView>();
        view.ReadPads = false;
        AddChild(view);
        try
        {
            var screen = (Kunio.Client.Ui.Screens.MainMenuScreen)view.Screen;
            var pads = new byte[4];
            void Tap(byte bits) { pads[0] = bits; screen.Update(pads); pads[0] = 0; screen.Update(pads); }
            void Taps(byte bits, int n) { for (int i = 0; i < n; i++) Tap(bits); }
            var defaults = screen.ToConfig();
            bool start = defaults.Humans(0) == 1 && defaults.Humans(1) == 1 && defaults.Mode == Kunio.Game.Core.Flow.MatchMode.Minibattle
                && defaults.Overtime && defaults.Penalties && defaults.HostTeam == 0 && !defaults.SelectSwitch;
            Tap(PadBits.A);
            bool advance = screen.Focused == screen.Team2Row && screen.Team1Row.Picked;  // A moves on; E25.a: the default "1" is picked
            Tap(PadBits.Left);
            if (screen.ToConfig().Humans(1) != 0 || screen.WinTarget != 5)
                throw new InvalidOperationException("Minibattle: expected 1 vs CPU and five wins");
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } folder)
            {
                view.Redraw();
                view.SavePng(Path.Combine(folder, "minibattle-setup.png"));
            }
            Tap(PadBits.Right);
            if (screen.ToConfig().Humans(1) != 1) throw new InvalidOperationException("CPU must cycle to 1");
            Tap(PadBits.Up);
            Tap(PadBits.Left);                                                  // team 1: CPU
            Tap(PadBits.Down); Taps(PadBits.Right, 2);                           // team 2: 3 players
            Tap(PadBits.Down);                                                  // mode: minibattle
            Tap(PadBits.Down); Tap(PadBits.Right);                              // +penalties off
            Tap(PadBits.Down); Tap(PadBits.Right);                              // +overtime off
            Tap(PadBits.Down); Tap(PadBits.Right);                              // SELECT: yes
            Tap(PadBits.Down); Tap(PadBits.Right);                              // host 2P
            var c = screen.ToConfig();
            bool rows = c.Humans(0) == 0 && c.Humans(1) == 3 && !c.Penalties && !c.Overtime && c.SelectSwitch && c.HostTeam == 1;
            Tap(PadBits.Down);
            Taps(PadBits.Left, 5);
            if (screen.WinTarget != Series.MaxWins) throw new InvalidOperationException("Win target lower boundary");
            Tap(PadBits.Right);
            if (screen.WinTarget != 1) throw new InvalidOperationException("Win target upper boundary");
            Taps(PadBits.Up, 5); Taps(PadBits.Right, 2);                         // mode: PK training; the toggles are skipped now
            bool pk = screen.Mode == 2 && !screen.PenaltiesToggle.Focusable && !screen.TargetRow.Focusable;
            Tap(PadBits.Down);
            bool skip = screen.Focused == screen.SelectRow;
            Kunio.Game.Core.Flow.MatchConfig? chosen = null;
            screen.Started += _ => chosen = screen.ToConfig();
            Tap(PadBits.Start);
            bool done = chosen?.Mode == Kunio.Game.Core.Flow.MatchMode.PenaltyTraining && Kunio.Client.Ui.Screens.MainMenuView.Chosen?.Mode == chosen.Mode;
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            view.Redraw();
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14b-main-menu.png")); }
            if (!start || !rows || !pk || !skip || !done || !advance)
                throw new InvalidOperationException($"main menu: start={start} rows={rows} pk={pk} skip={skip} done={done} advance={advance}");
            var resumed = new Kunio.Client.Ui.Screens.MainMenuScreen(screen.Text, defaults, [2, 4], 6);
            resumed.TargetRow.Step(-1);
            if (resumed.WinTarget != 5) throw new InvalidOperationException("Cannot reduce target with a lead");
            resumed.TargetRow.Step(-1);
            if (resumed.WinTarget != Series.MaxWins) throw new InvalidOperationException("Target below current wins");
            PointerSmoke(screen.Text, defaults);
            CheckMinibattleEnd(defaults);
            GD.Print("KUNIO SMOKE MAIN MENU ok");
        }
        finally { RemoveChild(view); view.QueueFree(); }
    }

    internal static void DragSmoke(Ui.UiScreenView view, int x, int y, int tx, int ty, string? shot = null)
    {
        view.Redraw();
        var menu = view.Screen.GestureOwner;
        menu.BeginGesture(x, y);
        bool valid = menu.MoveGesture(tx, ty);
        view.Redraw(); // The actual release usually arrives after a redraw.
        if (shot != null && System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } folder)
            view.SavePng(Path.Combine(folder, "drag-" + shot + ".png"));
        menu.EndGesture(tx, ty);
        if (!valid || menu.Holding || menu.DragHint != null)
            throw new InvalidOperationException($"Drag {menu.GetType().Name} ({x},{y}) to ({tx},{ty})");
    }

    private static void PointerSmoke(Kunio.Game.Content.Text.Strings text, MatchConfig config)
    {
        var canvas = new Ui.UiCanvas(ClientText.Font());
        bool Point(Ui.UiScreen screen, int x, int y, bool click = true)
        {
            screen.Render(canvas);
            return screen.Pointer(x, y, click);
        }

        var local = new Screens.MainMenuScreen(text, config);
        var cpu = local.Team2Row.Values[^1];
        if (!Point(local, cpu.X, cpu.Y, false) || local.ToConfig().Humans(1) != 1 ||
            !Point(local, cpu.X, cpu.Y) || local.ToConfig().Humans(1) != 0 ||
            !Point(local, 143, 98) || local.Mode != 2 || Point(local, 200, 210) || Point(local, 42, 89))
            throw new InvalidOperationException("Pointer: hover, player counts or PK locks");

        var host = new Screens.RoomSettingsScreen(text, config);
        var guest = new Screens.RoomSettingsScreen(text, config, readOnly: true);
        if (!Point(host, 194, 89) || host.WinTarget != 6 || Point(guest, 194, 89) ||
            !Point(host, 150, 26) || !Point(guest, 150, 26) || !Point(host, 164, 52) || Point(guest, 164, 52) ||
            !Point(host, 164, 198) || Point(guest, 164, 198) || host.GoalReplays || !guest.GoalReplays ||
            host.ToConfig().Rain == config.Rain || guest.ToConfig().Rain != config.Rain)
            throw new InvalidOperationException("Pointer: room settings or host-only rules");
        guest.Show(host.ToConfig());
        if (guest.GoalReplays || guest.WinTarget != 6 || guest.ToConfig().Rain != host.ToConfig().Rain)
            throw new InvalidOperationException("Pointer: guest did not receive updated rules");
        var ongoing = new Screens.RoomSettingsScreen(text, config, hasGames: true);
        if (!Point(ongoing, 150, 26) || Point(ongoing, 160, 146))
            throw new InvalidOperationException("Pointer: cannot redraw bans after a draw");
        var career = new Screens.RoomSettingsScreen(text, config, career: true);
        if (Point(career, 194, 89) || Point(career, 140, 58) || !Point(career, 194, 104))
            throw new InvalidOperationException("Pointer: career rules");
        var room = new Screens.RoomInfoScreen(text);
        string? chosen = null;
        room.Chosen += id => chosen = id;
        room.Set([], [("one", "1"), ("two", "2")]);
        if (!Point(room, 30, 57, false) || chosen != null || !Point(room, 30, 57) || chosen != "two")
            throw new InvalidOperationException("Pointer: room actions");
        var teams = new Screens.TeamSelectScreen(text, new MatchConfig(1, 1), new Series(19));
        teams.Command(PadBits.A);
        canvas.Sprites = true;
        teams.Render(canvas);
        teams.BeginGesture(62, 107);
        teams.EndGesture(92, 185);
        if (teams.Series.Pick(0) < 0) throw new InvalidOperationException("Team drop");
        teams.Render(canvas);
        teams.BeginGesture(92, 185);
        teams.EndGesture(62, 107);
        if (teams.Series.Pick(0) >= 0) throw new InvalidOperationException("Return team");
        var draft = new Screens.DraftScreen(text) { PlayerId = 1 };
        int[,] slots = new int[2, 6];
        slots[0, 0] = 1;
        slots[1, 0] = 2;
        void Sync(int turn, int selected)
        {
            draft.Draft = new([3], slots, 1, 2, turn, 0, 0, selected, 0, false, false, -1);
            draft.ConfirmSelection();
            draft.Render(canvas);
        }
        int requests = 0;
        draft.Request += (_, _, _) => requests++;
        Sync(1, 0);
        draft.BeginGesture(110, 50);
        draft.EndGesture(30, 66);
        if (requests != 0 || draft.DragHint != text["drag.blocked"]) throw new InvalidOperationException("Out of turn");
        draft.BeginGesture(195, 50);
        draft.EndGesture(30, 66);
        if (requests != 0 || draft.DragHint != text["drag.blocked"]) throw new InvalidOperationException("Opponent drag");
        Sync(0, 0);
        draft.BeginGesture(110, 50);
        draft.EndGesture(30, 50);
        if (requests != 0 || draft.DragHint != text["drag.invalid"]) throw new InvalidOperationException("Occupied drop");
        draft.BeginGesture(110, 50);
        draft.EndGesture(-1, -1);
        if (requests != 0 || draft.Holding) throw new InvalidOperationException("Outside drop");
        draft.BeginGesture(110, 50);
        draft.EndGesture(30, 66);
        if (requests != 1 || !draft.AwaitingSelection) throw new InvalidOperationException("Selection request");
        slots[0, 1] = 4;
        Sync(0, 3);
        if (requests != 1 || draft.AwaitingSelection) throw new InvalidOperationException("Stale draft drop");
        draft.BeginGesture(30, 50);
        draft.EndGesture(111, 130);
        if (requests != 1) throw new InvalidOperationException("Cannot return the captain");
        local.BeginGesture(cpu.X, cpu.Y);
        local.EndGesture(cpu.X + 1, cpu.Y + 1);
        if (local.Focused != local.Team2Row) throw new InvalidOperationException("Click jitter");
        GD.Print("KUNIO SMOKE DRAG locks and cancellation ok");
        GD.Print("KUNIO SMOKE POINTER ok");
    }

    private void CheckMinibattleEnd(MatchConfig config)
    {
        var series = Screens.TeamSelectView.Series = new Series(7);
        Screens.MainMenuView.WinTarget = 5;
        var last = Screens.ResultsView.Last;
        try
        {
            foreach (int winner in new[] { 0, 0, 1, 0, 0, -1, 0 })
            {
                series.SetPick(0, 0);
                series.SetPick(1, 1);
                series.FinishGame(winner);
                Screens.ResultsView.Last = (config, [winner == 0 ? 1 : 0, winner == 1 ? 1 : 0], winner);
                var view = new Screens.ResultsView { ReadPads = false };
                AddChild(view);
                bool final = ((Screens.ResultsScreen)view.Screen).Leaders != null;
                RemoveChild(view);
                view.QueueFree();
                if (final != (series.Games == 7)) throw new InvalidOperationException($"Unexpected series end at game {series.Games}");
            }
        }
        finally { Screens.ResultsView.Last = last; }
    }

    /// <summary>E14.c: team select with synthetic input: autoban, both lists (player 1 chooses for a CPU side), take back, used mark, the config.</summary>
    private void TeamSelectSmoke()
    {
        using var _ = new Kunio.Client.Ui.Screens.MenuState();
        Kunio.Client.Ui.Screens.MainMenuView.Chosen = new Kunio.Game.Core.Flow.MatchConfig(1, 0);
        Kunio.Client.Ui.Screens.TeamSelectView.Series = new Kunio.Game.Core.Flow.Series(7);
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.TeamSelectView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.TeamSelectView>();
        view.ReadPads = false;
        AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.TeamSelectScreen)view.Screen;
            var series = s.Series;
            var pads = new byte[4];
            void Tap(int pad, byte bits) { pads[pad] = bits; s.Update(pads); pads[pad] = 0; s.Update(pads); }
            bool ask = s.Autoban;
            Tap(1, PadBits.Right);                                              // only player 1 answers the autoban question
            Tap(0, PadBits.Left);
            if (s.BanCount != MatchConfig.MaxAutoban) throw new InvalidOperationException("Autoban lower boundary");
            Tap(0, PadBits.Right);
            for (int i = 0; i < 3; i++) Tap(0, PadBits.Right);
            Tap(0, PadBits.A);
            int banned = Kunio.Client.Ui.Screens.TeamSelectScreen.Order.Count(series.IsBanned);
            bool bans = !s.Autoban && banned == 3 && s.Visible().Count == 11 && s.Visible().All(t => !series.IsBanned(t));
            int statsTeam = s.Under(0);                                            // E22.i: the stats tab keeps the team
            Tap(0, PadBits.Right); Tap(0, PadBits.Down); Tap(0, PadBits.A);
            bool stats = s.Tab == 1 && s.Under(0) == statsTeam && series.Pick(0) < 0;
            Tap(0, PadBits.Left);
            stats &= s.Tab == 0;
            if (!stats) GD.Print($"team select stats tab: tab={s.Tab} under {statsTeam}->{s.Under(0)} pick={series.Pick(0)}");
            Tap(0, PadBits.Down); Tap(0, PadBits.Down);
            int left = s.Under(0);
            Tap(0, PadBits.A);
            bool kits = true;
            if (s.Kits != null)
            {
                // E20.i: the field player's kit (Right: next shirt, Down: next shorts), then the keeper's (Left), each live on the figure.
                byte field = s.KitOf(0).Field, keeper = s.KitOf(0).Keeper;
                bool fieldStage = s.StageOf(0) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Field;
                Tap(0, PadBits.Right); Tap(0, PadBits.Down);
                byte changed = Kunio.Game.Presentation.Modern.KitPick.Of(Kunio.Game.Presentation.Modern.KitPick.Shirt(field) + 1, Kunio.Game.Presentation.Modern.KitPick.Shorts(field) + 1);
                bool tab = s.Tab == 0;                                          // Left/Right dress the player, not the tabs
                view.Redraw();
                string? kitShots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
                if (kitShots != null) { Directory.CreateDirectory(kitShots); view.SavePng(Path.Combine(kitShots, "e20i-team-select-kit.png")); }
                Tap(0, PadBits.A);
                bool keeperStage = s.StageOf(0) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Keeper;
                Tap(0, PadBits.B); bool backToField = s.StageOf(0) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Field;
                Tap(0, PadBits.A); Tap(0, PadBits.Left); Tap(0, PadBits.A);
                byte keeperChanged = Kunio.Game.Presentation.Modern.KitPick.Of(Kunio.Game.Presentation.Modern.KitPick.Shirt(keeper) - 1, Kunio.Game.Presentation.Modern.KitPick.Shorts(keeper));
                kits = fieldStage && tab && keeperStage && backToField && s.KitOf(0).Field == changed && s.KitOf(0).Keeper == keeperChanged
                    && s.StageOf(0) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done;
                if (!kits) GD.Print($"team select kits: field={fieldStage} tab={tab} keeper={keeperStage} back={backToField} {s.KitOf(0)} {changed:X2} {keeperChanged:X2}");
            }
            bool cpuTurn = series.Pick(0) == left && s.SideOf(0) == 1;
            Tap(0, PadBits.Down);
            bool same = !series.CanPick(1, s.Under(1)) && s.Under(1) == left;   // the same team twice is not allowed here
            Tap(0, PadBits.A);
            bool refused = series.Pick(1) < 0;
            Tap(0, PadBits.Down); Tap(0, PadBits.A);
            int right = series.Pick(1);
            bool cpuKit = s.Kits == null || s.StageOf(1) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done && !s.Clash;   // E20.i
            Tap(0, PadBits.B);                                                  // take the CPU's pick back, then pick again
            bool back = series.Pick(1) < 0;
            Tap(0, PadBits.A);
            series.SetUsed(0, left, true);
            view.Redraw();
            bool red = view.Canvas.Pixels.Contains(Kunio.Client.Ui.UiColors.Used);
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14c-team-select.png")); }
            Kunio.Game.Core.Flow.MatchConfig? done = null;
            s.Done += c => done = c;
            Tap(0, PadBits.A);
            bool config = same && refused && done != null && done.Team(0) == left && done.Team(1) == right && done.AutobanCount == 3 && done.Autoban && left != right;

            // Two humans: team 2's captain (pad 1) has a cursor of their own; player 1 cannot move it.
            var two = new Kunio.Client.Ui.Screens.TeamSelectScreen(Kunio.Game.Content.Text.Strings.Create("ru"), new Kunio.Game.Core.Flow.MatchConfig(1, 1),
                new Kunio.Game.Core.Flow.Series(9));
            void Tap2(int pad, byte bits) { pads[pad] = bits; two.Update(pads); pads[pad] = 0; two.Update(pads); }
            Tap2(0, PadBits.A);                                                 // no bans
            int before = two.Under(1);
            Tap2(1, PadBits.Down);
            bool own = two.Under(1) != before && two.SideOf(0) == 0;
            Tap2(1, PadBits.A); Tap2(0, PadBits.A);
            bool both = two.Series.Pick(0) >= 0 && two.Series.Pick(1) >= 0;

            // E20.i: two humans in the same kit: the screen says so; another shirt ends it.
            bool clash = true;
            if (s.Kits != null)
            {
                var three = new Kunio.Client.Ui.Screens.TeamSelectScreen(Kunio.Game.Content.Text.Strings.Create("ru"), new Kunio.Game.Core.Flow.MatchConfig(1, 1),
                    new Kunio.Game.Core.Flow.Series(11), s.Kits);
                void Tap3(int pad, byte bits) { pads[pad] = bits; three.Update(pads); pads[pad] = 0; three.Update(pads); }
                Tap3(0, PadBits.A); Tap3(0, PadBits.A); Tap3(1, PadBits.A);
                for (int i = 0; i < 16 && Kunio.Game.Presentation.Modern.KitPick.Shirt(three.KitOf(1).Field) != Kunio.Game.Presentation.Modern.KitPick.Shirt(three.KitOf(0).Field); i++)
                    Tap3(1, PadBits.Right);
                bool shown = three.Clash;
                // E20.g: both sides done in clashing kits: player 1's A does not start; side 1 steps back, changes its shirt, starts.
                int starts = 0;
                three.Done += _ => starts++;
                Tap3(1, PadBits.A); Tap3(1, PadBits.A); Tap3(0, PadBits.A); Tap3(0, PadBits.A);
                bool done3 = three.StageOf(0) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done
                    && three.StageOf(1) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done;
                Tap3(0, PadBits.A); Tap3(0, PadBits.Start);
                bool blocked = done3 && three.Clash && starts == 0;
                Tap3(1, PadBits.B); Tap3(1, PadBits.B);
                Tap3(1, PadBits.Right);
                bool changed = !three.Clash;
                Tap3(1, PadBits.A); Tap3(1, PadBits.A); Tap3(0, PadBits.A);
                clash = shown && blocked && changed && starts == 1;
                if (!clash) throw new InvalidOperationException($"team select clash: shown={shown} done={done3} blocked={blocked} changed={changed} starts={starts} stages {three.StageOf(0)}/{three.StageOf(1)}");
            }
            // E20.l: the lobby's team select: pad 0 steers only the own side (here side 1), which waits for side 0; the choices are raised,
            // nothing starts here.
            var net = new Kunio.Client.Ui.Screens.TeamSelectScreen(Kunio.Game.Content.Text.Strings.Create("ru"), new Kunio.Game.Core.Flow.MatchConfig(1, 1),
                new Kunio.Game.Core.Flow.Series(13), s.Kits);
            net.UseNet(1, host: false);
            var raised = new System.Collections.Generic.List<string>();
            net.NetPicked += (sd, _) => raised.Add($"pick{sd}");
            net.NetKit += (sd, _) => raised.Add($"kit{sd}");
            net.NetReady += (sd, r) => raised.Add($"ready{sd}{r}");
            int netStarts = 0;
            net.Done += _ => netStarts++;
            void TapN(int pad, byte bits) { pads[pad] = bits; net.Update(pads); pads[pad] = 0; net.Update(pads); }
            TapN(1, PadBits.Down); TapN(0, PadBits.A);
            bool waits = net.Series.Pick(1) < 0 && raised.Count == 0;
            net.ShowSide(0, net.Visible()[0], Kunio.Game.Presentation.Modern.KitPick.Default(0), Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done);
            TapN(0, PadBits.Down); TapN(0, PadBits.A);
            if (net.Kits != null) { TapN(0, PadBits.Right); TapN(0, PadBits.A); TapN(0, PadBits.A); }
            TapN(0, PadBits.A); TapN(0, PadBits.Start);
            bool readied = raised.Contains("ready1True") && net.StageOf(1) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done;
            TapN(0, PadBits.B);
            bool netOk = waits && net.Series.Pick(1) >= 0 && raised.Contains("pick1") && readied && raised.Contains("ready1False") && netStarts == 0
                && (net.Kits == null || raised.Contains("kit1")) && !raised.Any(r => r.EndsWith("0") || r.Contains("ready0") || r == "pick0" || r == "kit0");
            if (!netOk) GD.Print($"net team select: waits={waits} raised={string.Join(",", raised)} starts={netStarts} stage1={net.StageOf(1)}");
            if (!ask || !bans || !stats || !cpuTurn || !back || !red || !config || !own || !both || !kits || !cpuKit || !clash || !netOk)
                throw new InvalidOperationException($"team select: ask={ask} bans={bans} stats={stats} cpuTurn={cpuTurn} back={back} red={red} config={config} ({done?.Team(0)}/{left} {done?.Team(1)}/{right} {done?.AutobanCount}) own={own} both={both} kits={kits} cpuKit={cpuKit} clash={clash} net={netOk}");
            GD.Print($"KUNIO SMOKE TEAM SELECT ok{(s.Kits != null ? $": kits {s.KitOf(0)} / cpu {s.KitOf(1)}" : "")}");
        }
        finally { RemoveChild(view); view.QueueFree(); }
    }

    /// <summary>E14.d: half time (fixed and own value with its editor), bot speed, humidity, back.</summary>
    /// <summary>E7.o: a mod pack with one team (template Brazil, HP $77): offered after the classic teams, hidden by the setting, picked
    /// on team select, named on the screens and played with its record.</summary>
    private static void ModTeamSmoke(string packPath)
    {
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kunio-smoke-mod-" + System.Guid.NewGuid().ToString("N"));
        ResolvedContent? saved = KunioSession.Content;
        try
        {
            WriteSmokeMod(dir);
            KunioSession.Content = ContentPack.LoadSet(packPath, dir);
            var settings = new ClientSettings();
            var rows = Kunio.Client.Ui.Screens.TeamSelectView.Rows(settings)!;
            bool offered = rows.Count == 15 && rows[^1].StableId == "smoke/wolves" && rows[^1].Look == 5;
            settings.HiddenTeams = new[] { "smoke/wolves", "classic/korea" };
            bool hidden = Kunio.Client.Ui.Screens.TeamSelectView.Rows(settings)!.Count == 13;

            var text = ClientText.For(new ClientSettings());
            var s = new Kunio.Client.Ui.Screens.TeamSelectScreen(text, new Kunio.Game.Core.Flow.MatchConfig(1, 0), new Kunio.Game.Core.Flow.Series(9), null, rows);
            Kunio.Game.Core.Flow.MatchConfig? done = null;
            s.Done += c => done = c;
            var pads = new byte[4];
            void Tap(byte bits) { pads[0] = bits; s.Update(pads); pads[0] = 0; s.Update(pads); }
            Tap(PadBits.A);                                                     // the autoban question: no bans
            Tap(PadBits.Up);                                                    // from Japan 1 up to the last row: the mod team
            bool under = s.UnderRow(0).StableId == "smoke/wolves";
            Tap(PadBits.A);                                                     // side 0 picks it, then player 1 picks side 1's team
            Tap(PadBits.A);
            Tap(PadBits.A);
            bool picked = done != null && s.PickedId(0) == "smoke/wolves" && s.PickedId(1) == null && done.Team(0) == 5;
            if (done == null) throw new InvalidOperationException($"mod team: offered={offered} hidden={hidden} under={under}: team select did not end");
            TeamChoice.Set(done, s.PickedId(0), s.PickedId(1));
            var records = TeamChoice.Records(done!, KunioSession.Prg!);
            var match = records != null ? Kunio.Game.Core.Flow.MatchStarter.Start(done!, KunioSession.Prg!, 0x1357, records) : null;
            bool played = match != null && Enumerable.Range(0, 6).All(i => match.Ram[0x4E4 + 2 * i] == 0x77) && match.Ram[0x4E5] != 0x77;
            bool named = TeamChoice.Name(text, done!, 0) == KunioSession.Content.Teams.Find("smoke/wolves")!.Name(text)
                && TeamChoice.Name(text, done!, 1) == text[$"team.{done!.Team(1)}"];
            if (!offered || !hidden || !under || !picked || !played || !named)
                throw new InvalidOperationException($"mod team: offered={offered} hidden={hidden} under={under} picked={picked} played={played} named={named}");
            GD.Print($"KUNIO SMOKE MOD TEAM ok: {TeamChoice.Name(text, done, 0)} vs {TeamChoice.Name(text, done, 1)}, gameplay hash {KunioSession.Content.GameplayHash[..12]}");
        }
        finally
        {
            TeamChoice.Clear();
            KunioSession.Content = saved;
            try { System.IO.Directory.Delete(dir, true); } catch (System.IO.IOException) { }
        }
    }

    /// <summary>E7.o: a mod pack "smoke" in <paramref name="dir"/> with one team, "wolves" (template Brazil, HP $77).</summary>
    internal static void WriteSmokeMod(string dir) => WriteSmokeMod(dir, false);

    /// <summary>E27.i: with <paramref name="ownSuper"/> the mod also holds custom super "smoke/comet" (<see cref="SmokeSuper"/>, with
    /// art: two looks of a 3 x 3 block in own colours) and the wolves' first player shoots it.</summary>
    internal static void WriteSmokeMod(string dir, bool ownSuper)
    {
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dir, "teams"));
        string hp = string.Join(",", Enumerable.Repeat("{\"hp\":119}", 6));
        if (ownSuper) hp = "{\"hp\":119,\"super\":{\"ref\":\"" + SmokeSuper + "\"}}" + hp.Substring(hp.IndexOf(','));
        byte[] team = System.Text.Encoding.UTF8.GetBytes(
            "{\"id\":\"wolves\",\"template\":\"classic/brazil\",\"names\":{\"ru\":\"Волки\",\"en\":\"Wolves\"},\"characters\":[" + hp + "]}");
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "teams", "wolves.team.json"), team);
        string sha = System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(team)).ToLowerInvariant();
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "manifest.json"),
            "{\"format\":1,\"id\":\"smoke\",\"name\":\"smoke\",\"version\":\"1.0.0\",\"kind\":\"mod\",\"requires\":[{\"id\":\"classic\",\"version\":\">=1.0.0 <2.0.0\"}]," +
            $"\"files\":[{{\"path\":\"teams/wolves.team.json\",\"kind\":\"team\",\"sha256\":\"{sha}\",\"size\":{team.Length}}}]}}");
        if (!ownSuper) return;
        var phase = new Kunio.Game.Core.Shots.SuperPhase { Speed = 10, Lift = 2 };
        phase.Steps.Add(new Kunio.Game.Core.Shots.SuperStep(2, 0));
        phase.Steps.Add(new Kunio.Game.Core.Shots.SuperStep(2, 1));
        var super = new Kunio.Game.Core.Shots.CustomSuper(SmokeSuper) { OwnArt = true };
        super.Phases.Add(phase);
        var layout = new Kunio.Game.Content.TeamFiles.SuperArtLayout(8, 8, 4, 7, 2);
        var pixels = new byte[layout.Width * layout.Height];
        for (int look = 0; look < 2; look++)
            for (int y = 3; y <= 5; y++)
                for (int x = 3; x <= 5; x++) pixels[y * layout.Width + look * layout.CellWidth + x] = (byte)(1 + look);
        byte[] palette = { 0, 0, 0, 0xF0, 0x40, 0x10, 0x30, 0xC0, 0xF8 };   // two colours outside the NES palette's
        byte[] png = Kunio.Game.Content.Packs.IndexedPng.Encode(layout.Width, layout.Height, pixels, palette);
        ModWriter.SaveSuper(System.IO.Path.GetDirectoryName(dir)!, "smoke", "smoke", "classic", "1.0.0", "comet", "Комета", "Comet", super, png, layout);
    }

    /// <summary>E27.i: the smoke mod's custom super.</summary>
    internal const string SmokeSuper = "smoke/comet";

    /// <summary>E7.k: the team editor over the base pack and a mods folder holding the smoke mod: every team listed, the mod team's sheet.</summary>
    private void TeamEditorSmoke(string packPath)
    {
        string mods = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kunio-smoke-mods-" + System.Guid.NewGuid().ToString("N"));
        ResolvedContent? saved = KunioSession.Content;
        var (savedPrg, savedRom, savedRomPath, savedSource) = (KunioSession.Prg, KunioSession.Rom, KunioSession.RomPath, KunioSession.SourceName);
        Kunio.Client.TeamEditor.TeamEditorView? view = null;
        try
        {
            WriteSmokeMod(System.IO.Path.Combine(mods, "smoke"));
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(mods, "broken"));
            System.IO.File.WriteAllText(System.IO.Path.Combine(mods, "broken", "manifest.json"), "{");
            KunioSession.Content = ModSet.Load(packPath, mods, null, out var skipped);
            Kunio.Client.TeamEditor.TeamEditorView.ModsDir = mods;
            RomPicker.PackPath = packPath;
            view = GD.Load<PackedScene>(Kunio.Client.TeamEditor.TeamEditorView.ScenePath).Instantiate<Kunio.Client.TeamEditor.TeamEditorView>();
            AddChild(view);
            view.Stadiums.Smoke();
            Audio.StadiumSoundSmoke.Check();
            if (System.Environment.GetEnvironmentVariable("KUNIO_TEST_NSF") is { Length: > 0 } path)
                NsfSmoke(view.LibraryView, path);
            int last = view.Teams.Count - 1;
            view.Select(last);
            var wolves = view.Draft;
            bool ok = view.Teams.Count == 15 && skipped.Count == 1 && view.Entry?.StableId == "smoke/wolves"
                && wolves != null && wolves.Characters.All(c => c.Hp == 0x77);
            view.Select(5);
            if (view.Skills.NewSkill()) throw new InvalidOperationException("Classic team skills must be read only");
            if (view.ArtView.BeginColour()) throw new InvalidOperationException("Classic palette must be read only");
            ok &= view.Entry?.StableId == "classic/brazil" && !view.Save();                 // a classic team is read-only
            var shot = view.Preview;                                                // E7.q: Brazil's bouncing super, run by Core
            ok &= shot != null && shot.Super == 0x1D && shot.Chain.Count > 1 && shot.End == Kunio.Game.Core.Shots.ShotEnd.Goal;
            int looks = view.Supers.BallLooks;                                     // E27.c: the supers tab plays the ball's own frames
            ok &= view.Supers.Super == 0x1D && looks > 1;
            string superPng = System.IO.Path.Combine(mods, "brazil-super.png");        // E27.d: the export writes the sheet and the JSON
            bool exported = view.Supers.Export(superPng) && System.IO.File.Exists(System.IO.Path.ChangeExtension(superPng, ".json"))
                && System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.ChangeExtension(superPng, ".json")), Kunio.Game.Content.TeamFiles.JsonNotes.ReadOptions).RootElement.GetProperty("path").GetArrayLength() == shot!.Frames.Count;
            ok &= exported;
            int roster = view.Roster.Frame;                                         // E27.a: the roster stands in movement $01's frame
            ok &= KunioSession.SpriteImage == null || roster >= 0;

            view.NewTeam();                                                         // E7.l: a new team from Brazil, saved, then deleted
            view.Draft!.NameEn = "Smoke"; view.Draft.NameRu = "Дым"; view.Draft.Characters[0].Hp = 0x42;
            var artView = view.ArtView;                                             // E7.v: the template round trip, then one head pixel
            bool art = KunioSession.SpriteImage is not { } image || artView.Art is { } a0
                && artView.Import(Kunio.Game.Content.TeamFiles.TeamArtSheet.Export(image, a0, 5))
                && a0.ToBytes().AsSpan().SequenceEqual(Kunio.Game.Core.Sprites.TeamArt.FromImage(image, 5).ToBytes());
            artView.Art?.SetHeadPixel(0, 0, 0, 0, artView.Art.HeadPixel(0, 0, 0, 0) ^ 1);
            if (artView.Art != null) { PaletteSmoke(artView); LayerSmoke(artView); }
            int states = artView.Animations.States.Count;                           // E7.r: the match states with their frames
            art &= KunioSession.SpriteImage == null || states >= 20 && artView.Animations.States.All(s => s.Frames.Count > 0);
            if (!view.Skills.NewSkill()) throw new InvalidOperationException("New custom skill");
            view.Skills.Assign(0, true);
            view.Skills.Assign(2, true);
            view.Skills.SelectPhase(1);
            view.Skills.DuplicatePhase();
            view.Skills.RemovePhase();
            view.Skills.SelectPhase(1);
            view.Skills.StepPreview();
            if (KunioSession.SpriteImage != null)
            {
                byte[] png = view.Skills.ExportPng();
                if (!view.Skills.ImportPng(png) || view.Skills.ImportPng([0, 1]))
                    throw new InvalidOperationException("Skill PNG round trip");
                if (!view.Skills.PreparePainter() || view.Skills.Painter is not { } paint)
                    throw new InvalidOperationException("Open skill frame painter");
                var previous = view.Draft!.CustomSkills[0].Phases[1].Pixels!.ToArray();
                paint.ClearFrame();
                if (view.Skills.ApplyPainting() || !paint.Undo() || !paint.FramePixels!.SequenceEqual(previous))
                    throw new InvalidOperationException("Empty frame or undo");
                DrawingSmoke(paint);
                if (!view.Skills.PreparePainter() || !paint.FramePixels!.SequenceEqual(previous))
                    throw new InvalidOperationException("Cancelled drawing leaked into phase");
                paint.AddLayer();
                paint.RenameLayer("Stripe");
                paint.Choose(11);
                paint.Paint(0);
                paint.Paint(1);
                paint.FinishStroke();
                if (!paint.BeginColour()) throw new InvalidOperationException("Frame palette");
                paint.PreviewHex("318AF7");
                paint.EndColour(true);
                artView.SelectTarget(6); // Graphics may still be showing the emblem while editing a skill.
                if (!previous.SequenceEqual(view.Draft.CustomSkills[0].Phases[1].Pixels!) ||
                    !view.Skills.ApplyPainting() || view.Draft.CustomSkills[0].Phases[1].Pixels![0] != 11)
                    throw new InvalidOperationException("Frame working copy");
                if (!artView.Undo() || artView.Character != paint.Character || !artView.Redo())
                    throw new InvalidOperationException("Skill palette undo target");
                if (!view.Skills.PreparePainter() || paint.FrameLayers == null || paint.FramePixels![1] != 11)
                    throw new InvalidOperationException("Reopening painted layers");
                paint.SelectLayer(0);
                paint.SetLayerVisibility(false);
                if (!paint.FramePixels.SequenceEqual(previous) || !paint.Undo() || paint.FramePixels[0] != 11)
                    throw new InvalidOperationException("Original skill frame underneath layer");
                if (!view.Skills.CopyFrame()) throw new InvalidOperationException("Copy skill frame");
            }
            if (!view.Skills.NewSkill(Kunio.Client.TeamEditor.SkillsView.Preset.Jump)) throw new InvalidOperationException("New jump");
            view.Skills.Assign(0, true);
            view.Skills.SelectPhase(1);
            if (view.Skills.PreviewHeight != 4) throw new InvalidOperationException("Jump takeoff preview");
            view.Skills.DuplicatePhase();
            if (view.Draft!.CustomSkills[1].Phases[2].Jump != Kunio.Game.Core.Flow.SkillJump.Normal)
                throw new InvalidOperationException("Duplicate takeoff phase");
            view.Skills.RemovePhase();
            if (KunioSession.SpriteImage != null)
            {
                var phases = view.Draft.CustomSkills[1].Phases;
                var jump = phases[1];
                byte[] original = view.Draft.CustomSkills[0].Phases[1].Pixels!;
                int duration = jump.Steps, speed = jump.Speed;
                if (!view.Skills.MovePhase(1, 0) || phases[0] != jump || !view.Skills.PasteFrame() ||
                    jump.Steps != duration || jump.Speed != speed || jump.Jump != SkillJump.Normal ||
                    jump.Pixels == null || jump.Pixels == original || !jump.Pixels.SequenceEqual(original) ||
                    !view.Skills.MovePhase(0, 1) || phases[1] != jump || view.Skills.MovePhase(1, 3))
                    throw new InvalidOperationException("Timeline move or frame-only transfer");
            }
            if (!view.Skills.NewSkill(Kunio.Client.TeamEditor.SkillsView.Preset.Air)) throw new InvalidOperationException("New air skill");
            view.Skills.Assign(0, true);
            if (view.Skills.PreviewHeight <= 4) throw new InvalidOperationException("Air preview");
            foreach (var preset in new[] { MovePreset.Strike, MovePreset.Slide, MovePreset.Knee })
            {
                if (!view.Skills.NewSkill(preset)) throw new InvalidOperationException($"New attack {preset}");
                view.Skills.Assign(0, true);
                view.Skills.SelectPhase(1);
                view.Skills.DuplicatePhase();
                var phases = view.Draft!.CustomSkills[^1].Phases;
                if (phases[1].Attack != phases[2].Attack || phases[1].Effect != phases[2].Effect)
                    throw new InvalidOperationException("Duplicate attack phase");
                view.Skills.RemovePhase();
            }
            bool stored = view.Save();
            var made = view.Entry;
            if (made?.Record.CustomSkills is not [{ Characters: 5, Phases.Count: 3 } move, { Phases.Count: 3 } leap, { InAir: true },
                    var strike, var slide, var knee] || leap.Phases[1].Jump != SkillJump.Normal ||
                strike.Phases[0].Sound != SkillSound.Swing || strike.Phases[1].Attack != SkillAttack.Power ||
                slide.Phases[1] is not { Attack: SkillAttack.Slide, Effect: SkillEffect.Speed } ||
                knee.Phases[1] is not { Attack: SkillAttack.Strike, Jump: SkillJump.Normal, Effect: SkillEffect.Spark } ||
                KunioSession.SpriteImage != null && move.Phases[1].Pixels.IsEmpty || view.Draft!.CustomSkills.Count != 6)
                throw new InvalidOperationException("Skill was not reloaded: " + view.Status);
            if (KunioSession.SpriteImage != null)
            {
                if (move.Phases[1].Pixels[0] != 11 || move.Phases[1].Pixels[1] != 11 ||
                    !leap.Phases[1].Pixels.SequenceEqual(move.Phases[1].Pixels) ||
                    artView.Colour(2 * 16 + 11) != new Color("318af7") ||
                    artView.Colour(7) != new Color("3c8dd7") || artView.Colour(16 + 7) != new Color("3c8dd7") ||
                    artView.Colour(Kunio.Game.Content.TeamFiles.TeamArtSheet.EmblemIndex + 3) != new Color("ec813d"))
                    throw new InvalidOperationException("Saved art or frame changed after reload");
                GD.Print("KUNIO SMOKE PALETTE ok, preview, HEX, cancel, undo, picker, copy, emblem and skill frame reloaded");
                GD.Print("KUNIO SMOKE DRAWING ok, shapes, replace, selection, flip, move, paste, phase order and frame transfer");
                var registered = KunioSession.ArtTeam(made);
                var cell = KunioSession.SpriteImage.PaintedFrame(registered, 0, 0, false).Span;
                if (cell.IsEmpty || cell[0] != 5 || cell[1] != 4 ||
                    !KunioSession.SpriteImage.PaintedFrame(registered, 0, 0, true).IsEmpty ||
                    artView.Art!.Drawing(0, 0, false)?.Layers.Single().Name != "Stripe" ||
                    artView.Art.BadgeLayers.Layers.Single().Pixels[0] != 10 ||
                    move.Phases[1].Layers.IsEmpty || !leap.Phases[1].Layers.SequenceEqual(move.Phases[1].Layers) ||
                    view.Draft.CustomSkills[1].Phases[1].Layers == null)
                    throw new InvalidOperationException("Layered team lost its editable art");
                GD.Print("KUNIO SMOKE LAYERS ok, body, keeper, emblem, skill layers and registered match art reloaded");
                if (Kunio.Client.Ui.MenuSprites.Create(KunioSession.SpriteImage) is { } menu)
                {
                    var rgb = new byte[SkillPhase.Width * SkillPhase.Height * 3];
                    var player = new Kunio.Client.Ui.UiObject(0, 0, SkillPhase.AnchorX, SkillPhase.AnchorY, registered, Facing: true);
                    menu.Draw(rgb, SkillPhase.Width, SkillPhase.Height, new[] { player });
                    if (!rgb.AsSpan(6, 3).SequenceEqual(artView.Art.Colours[0].AsSpan(0, 3)))
                        throw new InvalidOperationException("Layered menu sprite did not use the player's palette");
                }
            }
            CustomSkillSmoke(made.Record);
            ok &= stored && view.Teams.Count == 16 && made?.StableId == "my-teams/team-1" && made.ClassicIndex == 5
                && made.Record.Roster(Kunio.Game.Core.Flow.Teams.FirstCharacter(5), 0) == 0x42 && KunioSession.Content!.Teams.Find("my-teams/team-1") != null
                && art && (KunioSession.SpriteImage == null || made.ArtData != null && KunioSession.ArtTeam(made) >= Kunio.Game.Core.Sprites.T358SpriteImage.Teams);
            string superSteps = OwnSuperSmoke(view, mods, shot!, out bool superOk);       // E27.h: a custom super made, saved, given, refused deletion
            ok &= superOk;
            ok &= view.Entry?.Record.CustomSkills.Count == 6;
            bool deleted = view.Delete();
            ok &= deleted && view.Teams.Count == 15;
            bool superGone = view.Supers.SelectCustom("my-teams/super-1") && view.Supers.DeleteCustom() && KunioSession.Content!.Teams.Supers.Count == 0;
            ok &= superGone && !System.IO.Directory.Exists(System.IO.Path.Combine(mods, "my-teams"));
            if (!ok) throw new InvalidOperationException($"team editor: teams={view.Teams.Count} skipped={skipped.Count} entry={view.Entry?.StableId} shot={shot?.Super}/{shot?.End} looks={looks} exported={exported} roster={roster} saved={stored} art={art} states={states} super=[{superSteps}] deleted={deleted} superGone={superGone} status='{view.Status}'");
            GD.Print($"KUNIO SMOKE TEAM EDITOR ok: {view.Teams.Count} teams, skipped '{skipped[0].Split(':')[0]}', Brazil's super ${shot!.Super:X2} {shot.Frames.Count} frames {shot.End} {looks} ball looks (exported), {states} animation states, roster frame ${roster:X2}, new team with own art saved and deleted; own super: {superSteps}");
        }
        finally
        {
            if (view != null) { RemoveChild(view); view.QueueFree(); }
            Kunio.Client.TeamEditor.TeamEditorView.ModsDir = "";
            Audio.Soundtrack.Reload(ModsFolder());
            KunioSession.Content = saved;                                       // E7.t: the editor's reload replaced the whole session
            (KunioSession.Prg, KunioSession.Rom, KunioSession.RomPath, KunioSession.SourceName) = (savedPrg, savedRom, savedRomPath, savedSource);
            try { System.IO.Directory.Delete(mods, true); } catch (System.IO.IOException) { }
        }
    }

    // Optional integration fixture, a developer-supplied NSF with at least two audible tracks.
    private void NsfSmoke(TeamEditor.MusicEditor editor, string path)
    {
        editor.Import(path);
        editor.CheckTrack(1);
        editor.CheckTrack(2);
        editor.Preview();
        var player = Audio.MenuMusic.Get(this);
        for (int i = 0; i < 10; i++) player._Process(1 / 60.0);
        if (!player.PlayingNsf) throw new InvalidOperationException("NSF preview did not start");
        editor.SaveRows();
        var songs = Audio.Soundtrack.Library.Tracks.Values.ToArray();
        if (songs.Length != 2 || songs[0].Hash != songs[1].Hash) throw new InvalidOperationException("NSF import");
        var track = songs[1];
        var browser = new Ui.Screens.MusicScreen(ClientText.For(new ClientSettings()), false, 0, remember: false);
        Audio.Song? picked = null;
        browser.Chosen += song => picked = song;
        void Tap(byte bits) { browser.Update(new byte[] { bits, 0, 0, 0 }); browser.Update(new byte[4]); }
        Tap(PadBits.Right);
        Tap(PadBits.Right); // Custom
        browser.Render(new Ui.UiCanvas(ClientText.Font()));
        browser.BeginGesture(115, 86); // second track onto the star
        browser.EndGesture(35, 162);
        Tap(PadBits.Right); // Favorites
        Tap(PadBits.A);
        if (picked?.Track?.Id != track.Id) throw new InvalidOperationException("NSF favorite or selection");
        Tap(PadBits.Select);
        using var mix = new Audio.SoundMix(KunioSession.Prg!, KunioSession.SoundImage, _ => 0) { MatchKey = () => track.Id };
        var config = new MatchConfig(1, 0);
        var start = MatchStarter.Start(config, KunioSession.Prg!, 0x2468);
        var state = start.Ram.ToArray();
        state[0x55A] = 4;
        using var field = new Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!, state)
            { Rules = MatchRules.ForNetplay(config) };
        field.ObserveAudio();
        var commands = new List<int>();
        for (int step = 0; step < 100 && !mix.Playing; step++)
        {
            field.Step(new byte[4]);
            commands.Clear();
            field.DropQueued(commands);
            foreach (int command in commands) if (command < 0) mix.Apply(command);
        }
        var samples = new float[800];
        mix.Render(samples);
        if (!mix.Playing || !samples.Any(s => Math.Abs(s) > 0.001f)) throw new InvalidOperationException("Silent NSF");
        mix.Replace(track.Id, track with { Volume = 0 });
        mix.Render(samples);
        if (samples.Any(s => Math.Abs(s) > 0.001f)) throw new InvalidOperationException("Music leaked");
        mix.UseStadium(new StadiumAmbience());
        mix.Render(samples);
        if (!mix.Playing || !samples.Any(s => Math.Abs(s) > 0.001f))
            throw new InvalidOperationException("Muted NSF also muted the stadium");
        mix.UseStadium(null);
        mix.Apply(Audio.SoundMix.Request(0x32, false, 4));
        bool heard = false;
        for (int i = 0; i < 15; i++) { mix.Render(samples); heard |= samples.Any(s => Math.Abs(s) > 0.001f); }
        if (!heard) throw new InvalidOperationException("Missing effect");
        mix.Apply(Audio.SoundMix.Request(0x09, true, 4));
        if (mix.Playing) throw new InvalidOperationException("NSF continued through break");
        mix.Apply(Audio.SoundMix.Request(4, true, 4));
        if (!mix.Playing) throw new InvalidOperationException("NSF did not resume after break");
        mix.MatchKey = () => "absent";
        mix.Apply(Audio.SoundMix.Request(4, true, 4));
        if (mix.Playing) throw new InvalidOperationException("Missing NSF fallback");
        GD.Print("KUNIO SMOKE NSF ok: two tracks, preview, kickoff PCM, mute, effect, break, resume and fallback");
    }

    private static void LayerSmoke(Kunio.Client.TeamEditor.ArtEditorView art)
    {
        art.SelectTarget(0);
        if (!art.ShowFrame(0)) throw new InvalidOperationException("Player pose 0");
        art.EditBody();
        art.Choose(5);
        art.Paint(0);
        art.FinishStroke();
        art.ResetBody();
        if (art.IndexAt(0) != 0 || !art.Undo() || (art.IndexAt(0) & 15) != 5)
            throw new InvalidOperationException("Body reset or undo");
        art.SelectRole(true);
        if (art.IndexAt(0) != 0) throw new InvalidOperationException("Body changed goalkeeper");
        art.SelectRole(false);
        art.AddLayer();
        art.RenameLayer("Stripe");
        art.Choose(4);
        art.Paint(1);
        art.FinishStroke();
        art.Choose(7);
        art.Paint(2);
        art.FinishStroke();
        art.AddLayer(true);
        art.Choose(9);
        art.Paint(1);
        art.FinishStroke();
        art.MoveLayer(-1);
        if (art.IndexAt(1) != 4) throw new InvalidOperationException("Layer order");
        art.MoveLayer(1);
        art.MergeLayer();
        if (art.IndexAt(1) != 9 || !art.Undo()) throw new InvalidOperationException("Merge layers");
        art.DeleteLayer();
        if (art.IndexAt(1) != 4 || art.Art!.Drawing(0, 0, false)?.Layers.Count != 1)
            throw new InvalidOperationException("Delete layer");
        art.SelectTarget(6);
        art.AddLayer();
        art.Choose(10);
        art.Paint(0);
        art.FinishStroke();
        if ((art.IndexAt(0) & 15) != 10) throw new InvalidOperationException("Emblem overlay");
        art.SelectTarget(0);
    }

    private static void DrawingSmoke(Kunio.Client.TeamEditor.ArtEditorView paint)
    {
        paint.ClearFrame();
        int w = paint.PictureWidth;
        var pixels = paint.FramePixels!;
        paint.Choose(9);
        paint.SelectTool(ArtTool.Line);
        paint.DrawShape(new Vector2I(1, 1), new Vector2I(3, 3), false);
        if (pixels.Count(p => p == 9) != 3 || pixels[2 * w + 2] != 9) throw new InvalidOperationException("Line");
        paint.SelectTool(ArtTool.Select);
        paint.SelectArea(new Rect2I(1, 1, 3, 3));
        paint.CopyArea();
        paint.Flip(true);
        if (pixels[w + 1] != 0 || pixels[w + 3] != 9) throw new InvalidOperationException("Horizontal flip");
        paint.Flip(false);
        if (pixels[w + 1] != 9 || !paint.Place(new Vector2I(2, 1)) || pixels[w + 1] != 0 || pixels[w + 2] != 9 ||
            paint.Place(new Vector2I(w - 1, 1)) || pixels[3 * w + 4] != 9)
            throw new InvalidOperationException("Move and clipping");
        paint.BeginPaste();
        if (!paint.Place(new Vector2I(20, 1)) || pixels.Count(p => p == 9) != 6 ||
            !paint.Undo() || pixels.Count(p => p == 9) != 3 || !paint.Redo())
            throw new InvalidOperationException("Paste and history");
        paint.SelectTool(ArtTool.Replace);
        paint.Choose(10);
        paint.Paint(w + 2);
        paint.FinishStroke();
        if (pixels.Count(p => p == 10) != 6 || !paint.Undo() || pixels.Count(p => p == 9) != 6)
            throw new InvalidOperationException("Replace disconnected pixels");
        paint.SelectTool(ArtTool.Rectangle);
        paint.DrawShape(new Vector2I(4, 10), new Vector2I(10, 14), true);
        if (pixels.Count(p => p == 10) != 16 || pixels[12 * w + 6] != 0)
            throw new InvalidOperationException("Square");
        paint.SelectTool(ArtTool.Ellipse);
        paint.DrawShape(new Vector2I(10, 10), new Vector2I(18, 14), false);
        if (pixels[12 * w + 10] != 10 || pixels[10 * w + 14] != 10 || pixels[12 * w + 14] != 0)
            throw new InvalidOperationException("Ellipse");
        paint.SelectTool(ArtTool.Pencil);
    }

    private static void PaletteSmoke(Kunio.Client.TeamEditor.ArtEditorView art)
    {
        art.SelectTarget(0);
        art.Choose(2);
        if (art.BeginColour()) throw new InvalidOperationException("Shared palette is editable");
        art.Choose(7, secondary: true);
        art.Swap();
        if (art.Slot != 7 || art.Secondary != 2 || !art.BeginColour())
            throw new InvalidOperationException("Swap palette colours");
        var saved = art.Art!.ToBytes();
        art.PreviewHex("#3C8DD7");
        if (art.Colour(7) != new Color("3c8dd7") || !saved.SequenceEqual(art.Art.ToBytes()))
            throw new InvalidOperationException("Colour preview changed the draft");
        art.EndColour(false);
        if (!art.BeginColour()) throw new InvalidOperationException("Cancel palette preview");
        art.PreviewHex("broken");
        art.EndColour(true);
        if (!art.EditingColour) throw new InvalidOperationException("Invalid HEX accepted");
        art.PreviewHex("3c8dd7");
        art.EndColour(true);
        if (!art.Undo() || !saved.SequenceEqual(art.Art.ToBytes()) || !art.Redo())
            throw new InvalidOperationException("Undo colour edit");
        art.CopyPalette();
        art.SelectTarget(1);
        if (!art.PastePalette() || !art.Art.Colours[0].SequenceEqual(art.Art.Colours[1]) || art.PastePalette() ||
            !art.Undo() || !art.Redo()) throw new InvalidOperationException("Copy palette");
        art.SelectTarget(6);
        art.Choose(3);
        if (!art.BeginColour()) throw new InvalidOperationException("Edit emblem colour");
        art.PreviewHex("ec813d");
        art.EndColour(true);
        var before = art.Art.Emblem.ToArray();
        art.Choose(before[0] == 3 ? 5 : 3);
        int brush = art.Slot;
        art.Paint(0);
        art.Paint(1);
        art.FinishStroke();
        art.Choose(1);
        art.Pick(0);
        if (art.Slot != brush || !art.Undo() || !art.Art.Emblem.SequenceEqual(before))
            throw new InvalidOperationException("Sample colour or undo whole stroke");
        art.SelectTarget(0);
        if (art.Slot != 7 || art.Secondary != 2) throw new InvalidOperationException("Independent palettes");
        int k = Array.FindIndex(art.Cell!.Head, h => h >= 0);
        var initial = art.Art.ToBytes();
        art.Choose((art.IndexAt(k) & 15) == 7 ? 8 : 7);
        int chosen = art.Slot;
        art.Paint(k);
        art.FinishStroke();
        if ((art.IndexAt(k) & 15) != chosen || !art.Undo() || !initial.SequenceEqual(art.Art.ToBytes()))
            throw new InvalidOperationException("Head paint undo");
        art.Paint(0); // locked background cannot discard redo
        art.FinishStroke();
        if (!art.Redo() || !art.Undo()) throw new InvalidOperationException("Locked pixel consumed history");
    }

    // Use the reloaded team and the pack ROM for kickoff and all three phases, including the imported frame.
    private static void CustomSkillSmoke(Kunio.Game.Core.TeamRecord team)
    {
        var rom = KunioSession.Prg!;
        var config = new Kunio.Game.Core.Flow.MatchConfig(1, 0, team0: 5, team1: 3);
        var teams = Kunio.Game.Core.Flow.MatchStarter.Records(config, rom);
        teams[0] = team;
        var start = Kunio.Game.Core.Flow.MatchStarter.Start(config, rom, 0x2468, teams);
        var match = start.Match(rom, new Kunio.Game.Core.Flow.MatchRules(config));
        var pads = new byte[4];
        for (int step = 0; step < 190; step++)
        {
            pads[0] = (byte)(step >= 120 && step < 125 ? 128 : 0);
            match.Step(pads);
        }
        var skill = team.CustomSkills[0];
        var state = new Kunio.Game.Core.ClassicStepState { Teams = teams };
        var ram = new byte[Kunio.Game.Core.ClassicMatch.StateSize];
        byte forward = match.Ram[0x4A3] >= 128 ? (byte)2 : (byte)1;
        var holding = match.SaveState();
        for (int step = 0; step <= skill.Duration; step++)
        {
            pads[0] = step == 0 ? (byte)(192 | forward) : forward;
            match.Step(pads);
            Kunio.Game.Core.ClassicMatch.LoadSnapshot(match.SaveState(), ram, state);
            if (state.Moves.Frame(teams, 0) != skill.At(step))
                throw new InvalidOperationException($"Custom skill step {step}, owner {ram[0x4D6]}, character {ram[0x532]}, action {ram[0x459]:X2}");
        }
        if ((ram[0x459] & 127) != 0x21 || ram[0x4D6] != 0) throw new InvalidOperationException("Run after custom skill");
        GD.Print($"KUNIO SMOKE CUSTOM SKILLS ok, {skill.Duration} steps, PNG={!skill.Phases[1].Pixels.IsEmpty}, run with ball");
        match.LoadState(holding);
        for (int step = 0; step < 13; step++)
        {
            pads[0] = (byte)(forward | (step == 0 ? 0xC8 : step == 6 ? 0x40 : 0));
            match.Step(pads);
            Kunio.Game.Core.ClassicMatch.LoadSnapshot(match.SaveState(), ram, state);
            var expected = step < 6 ? team.CustomSkills[1].At(step) : team.CustomSkills[2].At(step - 6);
            if (state.Moves.Frame(teams, 0) != expected || (step >= 3 && ram[0x386] == 0))
                throw new InvalidOperationException($"Jump and air skill at step {step}, action {ram[0x459]:X2}, height {ram[0x386]}");
        }
        GD.Print("KUNIO SMOKE AIR SKILLS ok, run-up, jump, midair redirect and free flight");
        holding[0x4D6] = 2;
        holding[0x486] &= 0xBF;
        holding[0x488] |= 0x40;
        foreach (var attack in team.CustomSkills.Skip(3))
        {
            match.LoadState(holding);
            for (int step = 0; step < 3; step++)
            {
                pads[0] = (byte)(forward | (attack.Direction & 8) | (step == 0 ? attack.Buttons : 0));
                match.Step(pads);
            }
            Kunio.Game.Core.ClassicMatch.LoadSnapshot(match.SaveState(), ram, state);
            if (state.Moves.Frame(teams, 0) != attack.Phases[1] || attack.Jumps != (ram[0x386] > 0))
                throw new InvalidOperationException($"Attack {attack.Name} did not reach its active phase");
        }
        GD.Print("KUNIO SMOKE ATTACK SKILLS ok, power, slide and jumping strike");
    }

    // E27.h: "+ Новый" from Brazil's $1D (same flight as the original), a phase changed, exported and imported back with own art, saved
    // into my-teams, given to the shown team's kicker, the team saved with the ref; deleting the super is refused while the team uses it.
    private static string OwnSuperSmoke(Kunio.Client.TeamEditor.TeamEditorView view, string mods, Kunio.Game.Core.Shots.ShotPath brazil, out bool ok)
    {
        var supers = view.Supers;
        var steps = new System.Collections.Generic.List<string>();
        supers.SelectSuper(0x1D);
        ok = supers.NewSuper() && supers.Custom is { } draft && supers.Path is { } same && same.Frames.Count == brazil.Frames.Count
            && same.Frames.Zip(brazil.Frames).All(f => f.First.X == f.Second.X && f.First.Y == f.Second.Y && f.First.Z == f.Second.Z);
        steps.Add($"new {(ok ? "same flight" : "differs")}");
        if (!ok) return string.Join(", ", steps);
        supers.Custom!.Phases[0].AimY = -0x40;
        supers.Changed(now: true);
        ok &= supers.Path is { } bent && bent.Frames.Count > 0 && bent.Frames.Zip(brazil.Frames).Any(f => f.First.Y != f.Second.Y);
        steps.Add("phase bent");
        string png = System.IO.Path.Combine(mods, "own-super.png");
        ok &= supers.Export(png) && supers.ImportArt(png) && supers.Custom is { OwnArt: true } && supers.CustomDirty;
        steps.Add($"art {(ok ? "imported" : "failed")}");
        string key = supers.CustomKey ?? "";
        ok &= key == "my-teams/super-1" && supers.SaveCustom() && KunioSession.Content!.Teams.FindSuper(key) is { ArtPng: not null };
        steps.Add($"saved {key}");
        ok &= supers.SelectCustom(key) && supers.Path is { } own && own.Frames.Count > 0 && own.Frames[0].Super == Kunio.Game.Core.Shots.SuperTable.FirstId;
        ok &= supers.AssignToKicker() && view.Draft?.Characters[0].SuperRef == key && view.Save();
        var team = KunioSession.Content!.Teams.Find("my-teams/team-1");
        ok &= team?.Record.CustomSuper(Kunio.Game.Core.Flow.Teams.FirstCharacter(team.ClassicIndex))?.Key == key;
        steps.Add($"given to {team?.StableId}");
        ok &= supers.SelectCustom(key) && !supers.DeleteCustom() && KunioSession.Content.Teams.FindSuper(key) != null;
        steps.Add("delete refused while used");
        return string.Join(", ", steps);
    }

    private void MatchSettingsSmoke()
    {
        using var _ = new Kunio.Client.Ui.Screens.MenuState();
        Kunio.Client.Ui.Screens.TeamSelectView.NextMatch = new Kunio.Game.Core.Flow.MatchConfig(1, 1);
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.MatchSettingsView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.MatchSettingsView>();
        view.ReadPads = false;
        AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.MatchSettingsScreen)view.Screen;
            var pads = new byte[4];
            void Tap(byte bits) { pads[0] = bits; s.Update(pads); pads[0] = 0; s.Update(pads); }
            void Taps(byte bits, int n) { for (int i = 0; i < n; i++) Tap(bits); }
            bool start = s.Minutes == 2 && s.BotSpeed == 0 && s.Humidity == 0;
            Tap(PadBits.Left);                                                  // E22.k: 1 min, left of the default 2
            bool one = s.Minutes == 1;
            Tap(PadBits.Left);                                                  // wrap to the own value (5 min)
            bool Fits() { var (l, r) = s.HalfRow.Bounds(); return l >= 0 && r <= Kunio.Client.Ui.UiCanvas.DefaultWidth; }
            Tap(PadBits.A);                                                     // edit: 5 -> 10 -> 1 -> 10 -> 9
            bool fits = Fits();
            for (int i = 0; i < 6; i++) { Tap(PadBits.Right); fits &= Fits(); }  // E22.q: the row and its cursor stay on the screen
            Tap(PadBits.Left);
            bool editing = s.HalfRow.Editing && s.Minutes == 10;
            Tap(PadBits.Left);
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14d-match-settings.png")); }
            Tap(PadBits.A);                                                     // ends the editor and moves on to bot speed
            bool own = !s.HalfRow.Editing && s.Minutes == 9 && s.Focused == s.BotRow;
            Tap(PadBits.Right);
            Tap(PadBits.Down); Taps(PadBits.Right, 2);
            Tap(PadBits.Start);
            var c = Kunio.Client.Ui.Screens.MatchSettingsView.NextMatch;
            bool config = c != null && c.HalfSeconds == 540 && c.BotSpeed == Kunio.Game.Core.Flow.BotSpeed.Medium && c.Humidity == 40 && c.Humans(1) == 1;
            bool back = false;
            s.GoBack += () => back = true;
            Tap(PadBits.B);                                                     // humidity -> bot speed -> half time, then team select
            bool rowBack = !back && s.Focused == s.BotRow;
            Tap(PadBits.B); Tap(PadBits.B);
            back &= rowBack;
            if (!start || !one || !fits || !editing || !own || !config || !back)
                throw new InvalidOperationException($"match settings: start={start} one={one} fits={fits} editing={editing} own={own} config={config} back={back}");
            GD.Print("KUNIO SMOKE MATCH SETTINGS ok");
        }
        finally { RemoveChild(view); view.QueueFree(); }
    }

    /// <summary>E14.e: the weather rows, a refused start, and a match of the new menus started through MatchStarter that reaches play.</summary>
    private void WeatherSmoke()
    {
        using var _ = new Kunio.Client.Ui.Screens.MenuState();
        Kunio.Client.Ui.Screens.MatchSettingsView.NextMatch = new Kunio.Game.Core.Flow.MatchConfig(1, 0, lineup1: new Kunio.Game.Core.Flow.TeamLineup(
            Kunio.Game.Core.Flow.Formation.F221, new byte[] { 0, 1, 2, 3, 4, 5 }, new byte[6], 0));    // a computer team in its own formation: refused
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.WeatherView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.WeatherView>();
        view.ReadPads = false;
        AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.WeatherScreen)view.Screen;
            var pads = new byte[4];
            void Tap(byte bits) { pads[0] = bits; s.Update(pads); pads[0] = 0; s.Update(pads); }
            void Taps(byte bits, int n) { for (int i = 0; i < n; i++) Tap(bits); }
            bool start = s.Rain == 0 && s.Wind == 0 && s.Surface == 1 && s.Lightning == 0 && s.Tornado == 0;
            Taps(PadBits.Right, 4);                                             // rain: downpour
            Tap(PadBits.Down); Taps(PadBits.Right, 2);                           // wind: medium
            Tap(PadBits.Down); Tap(PadBits.Left);                               // grass
            Tap(PadBits.Down); Taps(PadBits.Right, 3);                          // lightning: often
            Tap(PadBits.Down); Tap(PadBits.Right);                              // tornado: rare
            var c = s.ToConfig();
            bool rows = c.Rain == 4 && c.Wind == 2 && c.Surface == Kunio.Game.Core.Flow.FieldSurface.Grass && c.Lightning == 3 && c.Tornado == 1;
            Tap(PadBits.A);                                                     // A on the last row starts; a computer team's formation: the engine refuses
            bool refused = s.Message != null;
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14e-weather.png")); }

            // A supported config (E28.a: with the Hard bots): MatchStarter's first step with the rules reaches play in the frame source (HUD, pause flow included).
            var config = Kunio.Client.Ui.Screens.MatchConfigs.With(c, humans1: 1, botSpeed: Kunio.Game.Core.Flow.BotSpeed.Hard);
            var first = Kunio.Client.Ui.Screens.WeatherView.TryStart(config, out string? error);
            bool play = false;
            string reached = "";
            if (first != null)
            {
                using var match = new Kunio.Client.Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!, first.Ram,
                    Kunio.Game.Core.ClassicViewRule.Wide) { Rules = new Kunio.Game.Core.Flow.MatchRules(config) };
                if (KunioSession.Palette is { } system)
                {
                    match.UseClassicArt(KunioSession.SpriteImage, system, KunioSession.Stadium);
                    match.Hud = ClientText.Hud(new SettingsStore().Load());
                    first.PadHumans.Slice(0, 4).CopyTo(match.Hud.PadHumans);
                }
                var press = new byte[4];
                for (int i = 0; i < 1500 && !play; i++)
                {
                    press[0] = press[1] = (byte)(i % 40 == 0 ? PadBits.A : 0);
                    match.Step(press);
                    match.DropQueued();
                    play = match.Ram[0x58] == 0 && match.Ram[0x59] == 2;
                    reached = $"{match.Ram[0x58]:X2}/{match.Ram[0x59]:X2}";
                }
                for (int i = 0; i < 200 && play; i++)
                {
                    match.DropQueued();
                    press[0] = press[1] = 0;
                    match.Step(press);
                }
                reached += $" ground {match.Ram[0x5FB]:X2}/{match.Ram[0x5F2]:X2}";
                GD.Print($"KUNIO SMOKE WEATHER match {reached}, config surface {config.Surface}");
                if (shots != null && KunioSession.Palette is { } pal)
                {
                    var indices = new byte[match.Width * match.Height];
                    var colours = new byte[Video.PpuFrameSource.ExtraColours];
                    while (match.TryTake(indices, null, colours)) { }               // the newest frame
                    var rgb = new byte[indices.Length * 3];
                    new Video.NesPalette(pal).ToRgb(indices, rgb, colours);
                    using var picture = Image.CreateFromData(match.Width, match.Height, false, Image.Format.Rgb8, rgb);
                    picture.SavePng(Path.Combine(shots, "e14e-weather-match.png"));
                }
            }
            // E14.m: the versus screen for the same config runs to its end; Start ends it early; a picture of it is saved.
            bool versus = false;
            int versusSteps = 0;
            if (first != null)
            {
                using var vs = new Kunio.Client.Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!,
                    Kunio.Game.Core.Flow.MatchStarter.Versus(config, KunioSession.Prg!, 0x1234), Kunio.Game.Core.ClassicViewRule.Wide);
                var press = new byte[4];
                for (; versusSteps < 2000 && !Kunio.Game.Core.Flow.MatchStarter.VersusOver(vs.Ram); versusSteps++)
                {
                    press[0] = (byte)(versusSteps == 150 ? PadBits.Start : 0);
                    vs.Step(press);
                    if (versusSteps == 120 && shots != null && KunioSession.Palette is { } pal)
                    {
                        var indices = new byte[vs.Width * vs.Height];
                        var newest = new byte[indices.Length];
                        while (vs.TryTake(newest)) newest.CopyTo(indices, 0);
                        var rgb = new byte[indices.Length * 3];
                        new Kunio.Client.Video.NesPalette(pal).ToRgb(indices, rgb);
                        // E14.q, E18.o: the hack's presentation screen, as the match runner draws it.
                        var art = Kunio.Client.Ui.VersusArt.Create(KunioSession.SpriteImage, config,
                            Kunio.Client.Settings.ClientText.For(new Kunio.Client.Settings.SettingsStore().Load()), Kunio.Client.Settings.ClientText.Font());
                        art?.Draw(rgb, vs.Width, vs.Height, versusSteps, vehicle: false);
                        Video.Backdrop.FillPillarbox(rgb, vs.Width, vs.Height, presentation: art != null);
                        art?.DrawVehicle(rgb, vs.Width, vs.Height);
                        GD.Print($"KUNIO SMOKE VERSUS art {(art != null ? "T358 presentation" : "none (pack without the hack's presentation objects)")}");
                        Image.CreateFromData(vs.Width, vs.Height, false, Image.Format.Rgb8, rgb).SavePng(Path.Combine(shots, "e14m-versus.png"));
                    }
                    vs.DropQueued();
                }
                versus = Kunio.Game.Core.Flow.MatchStarter.VersusOver(vs.Ram) && versusSteps > 150 && versusSteps < 400;
            }
            if (!start || !rows || !refused || first == null || !play || !versus)
                throw new InvalidOperationException($"weather: start={start} rows={rows} refused={refused} first={first != null} ({error}) play={play} at {reached} versus={versus} ({versusSteps} steps)");
            GD.Print("KUNIO SMOKE WEATHER ok");
        }
        finally { RemoveChild(view); view.QueueFree(); }
    }

    /// <summary>E14.h.1: the locker room: the original's cursor moves, only the captain's pad steers, disabled items, B, В игру; the captains'
    /// order; a picture.</summary>
    private void LockerRoomSmoke()
    {
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.LockerRoomView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.LockerRoomView>();
        view.ReadPads = false;
        AddChild(view);
        try
        {
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14h1-locker-room.png")); }
            // E20.g: В игру in clashing kits is refused: the cursor goes to Форма (when offered) and the screen says why.
            var shown = (Kunio.Client.Ui.Screens.LockerRoomScreen)view.Screen;
            shown.PlayBlocked = () => true;
            var both = new byte[4];
            both[0] = both[1] = PadBits.A; shown.Update(both); both[0] = both[1] = 0; shown.Update(both);
            bool refused = shown.Refused && shown.Cursor == (shown.Enabled.Contains(Kunio.Client.Ui.Screens.LockerRoomScreen.Item.Kit) ? 7 : 2);
            view.Redraw();
            if (shots != null) view.SavePng(Path.Combine(shots, "e20g-locker-clash.png"));
            shown.PlayBlocked = null;
            var s = new Kunio.Client.Ui.Screens.LockerRoomScreen(Kunio.Game.Content.Text.Strings.Create("ru"), 2, 1);
            var pads = new byte[4];
            void Tap(int pad, byte bits) { pads[pad] = bits; s.Update(pads); pads[pad] = 0; s.Update(pads); }
            var chosen = new System.Collections.Generic.List<Kunio.Client.Ui.Screens.LockerRoomScreen.Item>();
            s.Chosen += chosen.Add;
            Tap(0, PadBits.Down);                                               // pad 0 is not this captain
            bool owner = s.Cursor == 2;                                         // E18.j: opens on В игру
            Tap(1, PadBits.Up); Tap(1, PadBits.Right);                           // 2 -> 1 (Игроки) -> 4 (Информация): 05:90D2
            bool moves = s.Cursor == 4;
            Tap(1, PadBits.Left); Tap(1, PadBits.A);                             // -> 1, disabled: nothing
            bool disabled = s.Cursor == 1 && chosen.Count == 0;
            Tap(1, PadBits.B);                                                  // back to В игру
            bool back = s.Cursor == 2;
            Tap(1, PadBits.A);
            bool play = chosen.Count == 1 && chosen[0] == Kunio.Client.Ui.Screens.LockerRoomScreen.Item.Play;
            var two = Kunio.Client.Ui.Screens.LockerRoomView.Captains(new Kunio.Game.Core.Flow.MatchConfig(1, 1, hostTeam: 1));
            bool captains = two.Count == 2 && two[0] == (1, 0) && two[1] == (0, 1)
                && Kunio.Client.Ui.Screens.LockerRoomView.Captains(new Kunio.Game.Core.Flow.MatchConfig(1, 0)).Count == 1
                && Kunio.Client.Ui.Screens.LockerRoomView.Captains(new Kunio.Game.Core.Flow.MatchConfig(0, 0)).Count == 0;
            if (!owner || !moves || !disabled || !back || !play || !captains || !refused)
                throw new InvalidOperationException($"locker room: owner={owner} moves={moves} disabled={disabled} back={back} play={play} captains={captains} refused={refused}");
            GD.Print("KUNIO SMOKE LOCKER ROOM ok");
        }
        finally { RemoveChild(view); view.QueueFree(); }
    }

    /// <summary>E14.h.2: the tactics screen: formation, one substitution, Start; the match start writes them ($0530, $0532+); a picture.</summary>
    private void TacticsSmoke()
    {
        Kunio.Client.Ui.Screens.TacticsView.Team = 0;
        Kunio.Client.Ui.Screens.TacticsView.Pad = 0;
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.TacticsView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.TacticsView>();
        view.ReadPads = false;
        AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.TacticsScreen)view.Screen;
            var pads = new byte[4];
            void Tap(int pad, byte bits) { pads[pad] = bits; s.Update(pads); pads[pad] = 0; s.Update(pads); }
            Kunio.Game.Core.Flow.TeamLineup? done = null;
            byte plan = 0;
            s.Done += (l, p) => { done = l; plan = p; };
            Tap(1, PadBits.Right);                                              // not the captain's pad
            bool owner = !s.Yes;
            var order = s.Characters.ToArray();
            // Exercise the scaled Godot input path as well as the canvas-level gestures.
            view.ReadPads = true;
            view.Redraw();
            var picture = view.GetChildren().OfType<TextureRect>().Single();
            Vector2 Pixel(int x, int y) => picture.Position + picture.Size * new Vector2((x + 0.5f) / view.Canvas.Width, (y + 0.5f) / view.Canvas.Height);
            void Mouse(MouseButton button, bool down, int x, int y) =>
                view._GuiInput(new InputEventMouseButton { ButtonIndex = button, Pressed = down, Position = Pixel(x, y) });
            void Carry()
            {
                Mouse(MouseButton.Left, true, 128, 72);
                view._GuiInput(new InputEventMouseMotion { Position = Pixel(56, 71), ButtonMask = MouseButtonMask.Left });
                if (!s.Dragging || view.MouseDefaultCursorShape != Control.CursorShape.CanDrop)
                    throw new InvalidOperationException("Pitch drag motion");
            }
            Carry();
            Mouse(MouseButton.Right, true, 56, 71);
            Mouse(MouseButton.Left, false, 56, 71);
            if (s.Holding || !s.Characters.SequenceEqual(order)) throw new InvalidOperationException("Pitch drag cancellation");
            Carry();
            view.Redraw();
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } fieldShots)
                view.SavePng(Path.Combine(fieldShots, "drag-field.png"));
            Mouse(MouseButton.Left, false, 56, 71);
            view.ReadPads = false;
            if (s.Characters[5] != order[0] || s.Characters[0] != order[5]) throw new InvalidOperationException("Pitch swap");
            DragSmoke(view, 40, 145, 56, 71, "card");
            if (!s.Characters.SequenceEqual(order)) throw new InvalidOperationException("Card to pitch");
            Tap(0, PadBits.Right); Tap(0, PadBits.A);                            // Да: the formation list
            Tap(0, PadBits.Down); Tap(0, PadBits.A);                             // 1-2-2
            bool formation = s.Formation == 1 && s.Current == Kunio.Client.Ui.Screens.TacticsScreen.Stage.SubstitutionQuestion;
            Tap(0, PadBits.Right); Tap(0, PadBits.A);                            // Да: the positions in turn
            // E14.r: position 0 gets character 2 (Down from card 0), then the cursor skips it: Up from 2 goes to 0.
            Tap(0, PadBits.Down); Tap(0, PadBits.A);
            bool skip = s.Position == 1 && s.Assigned(2);
            DragSmoke(view, 128, 48, 56, 71);
            if (s.Characters[5] != 2 || s.Characters.ToArray().Distinct().Count() != 6)
                throw new InvalidOperationException("Partial assignment to pitch");
            DragSmoke(view, 56, 71, 128, 48);
            DragSmoke(view, 128, 48, 168, 96); // return to the initial order
            Tap(0, PadBits.Right); Tap(0, PadBits.A);
            Tap(0, PadBits.Down); Tap(0, PadBits.A);
            skip &= s.Position == 1 && s.Assigned(2);
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } assignShots)
            {
                Directory.CreateDirectory(assignShots);
                view.Redraw();
                view.SavePng(Path.Combine(assignShots, "e14r-assign.png"));
            }
            Tap(0, PadBits.Up); Tap(0, PadBits.Up);
            bool skipped = !s.Assigned(s.Card);
            Tap(0, PadBits.B);                                                   // back: position 0 again, character 2 free
            bool back = s.Position == 0 && !s.Assigned(2);
            Tap(0, PadBits.A);                                                   // character 2 on position 0 again
            for (int i = 0; i < 5; i++) Tap(0, PadBits.A);                       // the others: the cursor stands on a free card
            bool assigned = s.Current == Kunio.Client.Ui.Screens.TacticsScreen.Stage.Plan && s.Characters[0] == 2
                && s.Characters.ToArray().Distinct().Count() == 6;
            Tap(0, PadBits.Right);                                               // attack: Вестись (2)
            Tap(0, PadBits.Down); Tap(0, PadBits.Left);                          // shooting: Всегда (0)
            bool planned = s.Plan == 0x52;
            bool swap = skip && skipped && back && assigned && planned;
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14h2-tactics.png")); }
            Tap(0, PadBits.A);                                                   // the plan's A ends
            bool start = false;
            if (done != null && plan == 0x52)
            {
                var config = Kunio.Client.Ui.Screens.MatchConfigs.With(new Kunio.Game.Core.Flow.MatchConfig(1, 1), lineup0: done);
                byte[] ram = Kunio.Game.Core.Flow.MatchStarter.Start(config, KunioSession.Prg!, 0x1234).Ram.ToArray();
                start = ram[0x530] == 1 && ram[0x532] == 2;                      // team 0 = left: position 0 at $0532
            }
            if (!owner || !formation || !swap || done == null || !start)
                throw new InvalidOperationException($"tactics: owner={owner} formation={formation} assign={swap} done={done != null} start={start}");
            GD.Print("KUNIO SMOKE TACTICS ok");
        }
        finally { RemoveChild(view); view.QueueFree(); }
    }

    /// <summary>E14.h.4: the locker room's weather: the set weather and the puddles; any of A, B, Start of the captain closes it.</summary>
    private void ForecastSmoke()
    {
        var config = new Kunio.Game.Core.Flow.MatchConfig(rain: 3, wind: 1, humidity: 60, surface: Kunio.Game.Core.Flow.FieldSurface.Grass, lightning: 2);
        Kunio.Game.Core.Flow.MatchConfig? saved = KunioSession.Config;
        int half = Kunio.Client.Ui.Screens.LockerRoomView.Half;
        KunioSession.Config = config;
        Kunio.Client.Ui.Screens.LockerRoomView.Half = 1;
        Kunio.Client.Ui.Screens.ForecastView.Pad = 0;
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.ForecastView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.ForecastView>();
        view.ReadPads = false;
        AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.ForecastScreen)view.Screen;
            var pads = new byte[4];
            int closed = 0;
            s.Closed += () => closed++;
            pads[1] = PadBits.A; s.Update(pads); pads[1] = 0; s.Update(pads);   // not the captain
            pads[0] = PadBits.B; s.Update(pads); pads[0] = 0; s.Update(pads);
            bool wetness = s.Wetness == 3
                && Kunio.Client.Ui.Screens.ForecastView.Wetness(Kunio.Client.Ui.Screens.MatchConfigs.With(config, surface: Kunio.Game.Core.Flow.FieldSurface.Sand)) == 0;
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null)
            {
                Directory.CreateDirectory(shots);
                view.Redraw();
                view.SavePng(Path.Combine(shots, "e14h4-forecast.png"));
            }
            if (closed != 1 || !wetness) throw new InvalidOperationException($"forecast: closed={closed} wetness={wetness}");
            GD.Print("KUNIO SMOKE FORECAST ok");
        }
        finally
        {
            RemoveChild(view);
            view.QueueFree();
            KunioSession.Config = saved;
            Kunio.Client.Ui.Screens.LockerRoomView.Half = half;
        }
    }

    /// <summary>E14.h.5: the locker room's music list: the cursor plays its row, A takes it as the match's tune; the T358 rows need the
    /// pack's sound image; the preview runs the driver with it.</summary>
    // Unlike --smoke-pack this exercises the real cold boot, including the asynchronous pack load.
    private async void CheckMenuAudio()
    {
        var tree = GetTree();
        try
        {
            async Task Wait(Func<bool> ready, string phase)
            {
                ulong end = Time.GetTicksMsec() + 30000;
                do
                {
                    await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                    if (Time.GetTicksMsec() > end) throw new InvalidOperationException($"timeout at {phase}");
                } while (!ready());
            }
            await Wait(() => !Loading, "pack");
            if (KunioSession.Prg == null) throw new InvalidOperationException("No pack loaded");
            if (Intro is { } intro)
            {
                if (tree.Root.GetNodeOrNull<Audio.MenuMusic>("MenuMusic") != null)
                    throw new InvalidOperationException("Menu audio started under the silent logo");
                await Wait(() => intro.Screen is Ui.Screens.IntroScreen { Frame: >= 210 }, "story");
            }
            var player = tree.Root.GetNodeOrNull<Audio.MenuMusic>("MenuMusic");
            if (player?.Mixer == null) throw new InvalidOperationException("Cold boot has no active menu mixer");
            await Wait(() => player.Frames >= 60, "title audio");
            if (player.ActiveTune != Audio.MenuMusic.Title || player.GetNode<Audio.ApuPlayer>("Audio").Peak <= 0.001f)
                throw new InvalidOperationException($"Silent or unexpected title cue {player.Current}");
            bool desktop = DisplayServer.GetName() != "headless";
            float PeakDb() => AudioServer.GetBusPeakVolumeLeftDb(0, 0);
            if (desktop) await Wait(() => PeakDb() > -70, "title output");
            float titleDb = desktop ? PeakDb() : -100;
            if (Intro is { } story)
            {
                story.Screen.Update([PadBits.Start, 0, 0, 0]);
                story.Screen.Update(new byte[4]);
                await Wait(() => Intro == null, "title");
            }
            void Tap(byte button, byte expected)
            {
                _menu.Update([button, 0, 0, 0]);
                _menu.Update(new byte[4]);
                if (player.Current != expected || player != Audio.MenuMusic.Get(this))
                    throw new InvalidOperationException($"Menu cue {player.Current}, expected {expected}");
            }
            if (player.Current != Audio.MenuMusic.Title) throw new InvalidOperationException("Title handoff");
            Tap(PadBits.A, Audio.MenuMusic.Menu);
            long start = player.Frames;
            await Wait(() => player.Frames >= start + 90, "game menu");
            if (player.ActiveTune != Audio.MenuMusic.Menu) throw new InvalidOperationException("Menu driver is silent");
            if (desktop) await Wait(() => PeakDb() > -70, "game menu output");
            if (desktop) GD.Print($"KUNIO SMOKE MENU BUS title={titleDb:F1} game={PeakDb():F1} dB");
            Tap(PadBits.B, Audio.MenuMusic.Title);
            Audio.MenuMusic.Want(this, Audio.MenuMusic.Results);
            await Wait(() => player.ActiveTune == 9, "scoreboard");
            GD.Print($"KUNIO SMOKE MENU AUDIO ok, title/game/title/score, frames={player.Frames}, peak={player.GetNode<Audio.ApuPlayer>("Audio").Peak}");
            tree.Quit();
        }
        catch (Exception ex) { GD.PrintErr($"KUNIO SMOKE MENU AUDIO FAILED {ex}"); tree.Quit(1); }
    }

    private void MusicSmoke()
    {
        NetworkFieldMusicSmoke();
        string track = Ui.Screens.LockerRoomView.Track;
        byte saved = Kunio.Client.Ui.Screens.LockerRoomView.Music;
        Kunio.Client.Ui.Screens.LockerRoomView.Music = 0;
        Kunio.Client.Ui.Screens.MusicView.Pad = 0;
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.MusicView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.MusicView>();
        view.ReadPads = false;
        AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.MusicScreen)view.Screen;
            var pads = new byte[4];
            var played = new System.Collections.Generic.List<byte>();
            s.Preview += song => played.Add(song?.Tune ?? 2);
            void Tap(int pad, byte bits) { pads[pad] = bits; s.Update(pads); pads[pad] = 0; s.Update(pads); }
            bool t358 = KunioSession.SoundImage != null;
            bool first = s.Row == 0;                                            // E18.n: Рандом, as the hack's $05CA
            Tap(1, PadBits.Down);                                               // not the captain
            Tap(0, PadBits.Right); // original category
            Tap(0, PadBits.Down);
            Tap(0, PadBits.Down);
            Tap(0, PadBits.Up);
            bool moves = played.SequenceEqual(new byte[] { 4, 6, 3, 6 });
            long before = view.Player.Frames;
            for (int i = 0; i < 30; i++) view.Player._Process(1 / 60.0);
            bool preview = view.Player.Frames - before >= 25 && view.Player.Current == played[^1];
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14h5-music.png")); }
            int chosen = -1;
            s.Chosen += song => chosen = song.Tune;
            Tap(0, PadBits.A);
            if (!first || !moves || !preview || chosen != 6)
                throw new InvalidOperationException($"music: first={first} moves={moves} ({string.Join(",", played)}) preview={preview} chosen={chosen}");
            GD.Print($"KUNIO SMOKE MUSIC ok (T358 tunes {(t358 ? "available" : "not in the pack")})");
        }
        finally
        {
            RemoveChild(view);
            view.QueueFree();
            Kunio.Client.Ui.Screens.LockerRoomView.Music = saved;
            Ui.Screens.LockerRoomView.Track = track;
        }
    }

    // E42.c.1: actually step through the online kickoff. A menu preview alone missed the crash.
    private static void NetworkFieldMusicSmoke()
    {
        var config = new MatchConfig(1, 0);
        var start = MatchStarter.Start(config, KunioSession.Prg!, 25376);
        var state = start.Ram.ToArray();
        foreach (byte tune in T358Music.List.Skip(1))
        {
            state[0x55A] = tune;
            CheckFieldTune(config, state, tune);
        }
        GD.Print("KUNIO SMOKE NET MUSIC all field tunes ok");
    }

    private static void CheckFieldTune(MatchConfig config, byte[] state, byte tune)
    {
        using var field = new Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!, state)
            { Rules = MatchRules.ForNetplay(config) };
        field.ObserveAudio();
        field.Step(new byte[4]);
        var commands = new List<int>();
        field.DropQueued(commands);
        int request = Audio.SoundMix.Request(tune > 0x50 ? (byte)4 : tune, true, tune);
        if (!commands.Contains(request)) throw new InvalidOperationException($"Missing network field music {tune}");
        using var fallback = new Audio.SoundMix(KunioSession.Prg!, null, _ => 0);
        fallback.Apply(request);
        if (tune <= 0x50 || KunioSession.SoundImage is not { } image) return;
        using var local = new Audio.SoundMix(KunioSession.Prg!, image, _ => 0);
        local.Apply(request);
        var samples = new float[800];
        for (int i = 0; i < 30; i++)
        {
            local.Render(samples);
            if (samples.Any(sample => Math.Abs(sample) > 0.001f)) return;
        }
        throw new InvalidOperationException($"Silent extended network field music {tune}");
    }

    /// <summary>E20.d: the locker room's Форма (before the first half: between Игроки and В игру), the kit screen (a choice), and the match's
    /// kits: one team against itself gets two kits (the guest's second or a darkened one), different teams in default kits keep the
    /// original's colours.</summary>
    private void KitSmoke()
    {
        Kunio.Game.Core.Flow.MatchConfig? saved = KunioSession.Config;
        string[] names = (string[])MatchKitChoice.Names.Clone();
        var picks = ((int, Kunio.Game.Presentation.Modern.KitPick)?[])MatchKitChoice.Picks.Clone();
        var config = new Kunio.Game.Core.Flow.MatchConfig(1, 0, team0: 0, team1: 0, allowSameTeam: true);
        KunioSession.Config = config;
        MatchKitChoice.Reset();
        MatchKitChoice.ClearPicks();
        Kunio.Client.Ui.Screens.KitView.Team = 0;
        Kunio.Client.Ui.Screens.KitView.Pad = 0;
        Kunio.Client.Ui.Screens.KitView.Save = false;                       // the smoke leaves the settings file alone
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.KitView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.KitView>();
        view.ReadPads = false;
        var humans = new Kunio.Game.Core.Flow.MatchConfig(1, 1, team0: 0, team1: 0, allowSameTeam: true);
        KunioSession.Config = humans;                                       // E20.g: two humans, so the opponent stays put
        AddChild(view);
        KunioSession.Config = config;
        try
        {
            var locker = new Kunio.Client.Ui.Screens.LockerRoomScreen(Kunio.Game.Content.Text.Strings.Create("ru"), 1, 0);
            locker.Enabled.Add(Kunio.Client.Ui.Screens.LockerRoomScreen.Item.Kit);
            var pads = new byte[4];
            var items = new System.Collections.Generic.List<Kunio.Client.Ui.Screens.LockerRoomScreen.Item>();
            locker.Chosen += items.Add;
            void TapLocker(byte bits) { pads[0] = bits; locker.Update(pads); pads[0] = 0; locker.Update(pads); }
            TapLocker(PadBits.Up); bool up = locker.Cursor == 7;                 // В игру -> Форма
            TapLocker(PadBits.Up); bool players = locker.Cursor == 1;            // -> Игроки
            TapLocker(PadBits.Down); TapLocker(PadBits.Right); bool stats = locker.Cursor == 5;   // -> Форма -> Характ—ки
            TapLocker(PadBits.Left); TapLocker(PadBits.A);
            bool chosen = locker.Cursor == 7 && items.Count == 1 && items[0] == Kunio.Client.Ui.Screens.LockerRoomScreen.Item.Kit;
            var plain = new Kunio.Client.Ui.Screens.LockerRoomScreen(Kunio.Game.Content.Text.Strings.Create("ru"), 2, 0);
            pads[0] = PadBits.Up; plain.Update(pads); pads[0] = 0; plain.Update(pads);
            bool original = plain.Cursor == 1;                                  // without Форма: 05:90D2, В игру -> Игроки

            // E20.j: Left/Right step the item's colour (with a wrap), Up/Down the items; each change is the match's pick at once.
            var s = (Kunio.Client.Ui.Screens.KitScreen)view.Screen;
            Kunio.Game.Presentation.Modern.KitPick before = s.Pick;
            Kunio.Game.Presentation.Modern.KitPick? changed = null;
            bool closed = false;
            s.Changed += k => changed = k;
            s.Closed += () => closed = true;
            DragSmoke(view, 190, 43, 190, 83);
            if (changed != s.Pick || s.Item != 2) throw new InvalidOperationException("Kit drag");
            DragSmoke(view, 190, 83, 190, 43);
            if (before != s.Pick || s.Item != 0) throw new InvalidOperationException("Kit drag back");
            void Tap(byte bits) { pads[0] = bits; s.Update(pads); pads[0] = 0; s.Update(pads); }
            static byte Step(byte kit, int shirt, int shorts) => Kunio.Game.Presentation.Modern.KitPick.Of(
                Kunio.Game.Presentation.Modern.KitPick.Shirt(kit) + shirt, Kunio.Game.Presentation.Modern.KitPick.Shorts(kit) + shorts);
            Tap(PadBits.Right);
            bool shirtStep = s.Pick.Field == Step(before.Field, 1, 0);
            Tap(PadBits.Up);
            bool wrap = s.Item == Kunio.Client.Ui.Screens.KitScreen.BackItem;
            Tap(PadBits.Down); Tap(PadBits.Down); Tap(PadBits.Left);            // Шорты, one back
            bool shortsStep = s.Pick.Field == Step(before.Field, 1, -1);
            Tap(PadBits.Down); Tap(PadBits.Down); Tap(PadBits.Right);           // Полоски вратаря
            bool keeperStep = s.Pick.Keeper == Step(before.Keeper, 0, 1);
            bool kit = changed == s.Pick && (KunioSession.SpriteImage == null || MatchKitChoice.Picks[0]?.Pick == s.Pick);
            bool clash = true;
            if (KunioSession.SpriteImage != null)
            {
                Tap(PadBits.Up); Tap(PadBits.Up); Tap(PadBits.Up);              // Футболка
                for (int i = 0; i < 16 && !s.Clash; i++) Tap(PadBits.Right);
                // E20.g: the clash refuses the start; a computer opponent would take another kit instead.
                clash = s.Clash && MatchKitChoice.Clash(humans) && MatchKitChoice.Avoid(config, 0, 7) && !MatchKitChoice.Clash(config);
            }
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e20j-kit.png")); }
            Tap(PadBits.A); bool stays = !closed;                                // A on an item changes nothing
            Tap(PadBits.B); closed = closed && stays;
            if (!shirtStep || !wrap || !shortsStep || !keeperStep || !kit || !clash || !closed)
                throw new InvalidOperationException($"kit menu: shirt={shirtStep} wrap={wrap} shorts={shortsStep} keeper={keeperStep} kit={kit} clash={clash} closed={closed} {before} -> {s.Pick}");
            string menu = $"{before} -> {s.Pick}";

            byte[] system = KunioSession.Palette!;
            MatchKitChoice.Reset();
            MatchKitChoice.ClearPicks();
            Kunio.Game.Presentation.Modern.MatchKits same = MatchKitChoice.Build(config, KunioSession.Content, KunioSession.Prg!, system);
            (byte, byte, byte) shirt0 = MatchKitChoice.Rgb(same.For(0, false), Kunio.Game.Presentation.Modern.KitRole.Shirt, 0, KunioSession.Prg!, system);
            (byte, byte, byte) shirt1 = MatchKitChoice.Rgb(same.For(1, false), Kunio.Game.Presentation.Modern.KitRole.Shirt, 0, KunioSession.Prg!, system);
            bool sides = !shirt0.Equals(shirt1);
            var other = new Kunio.Game.Core.Flow.MatchConfig(1, 0, team0: 0, team1: 3);
            bool kept;
            if (KunioSession.SpriteImage is { } image)
            {
                // E20.h: the human side wears its pick, the computer side a random one that does not clash.
                var pick = new Kunio.Game.Presentation.Modern.KitPick(0x5B, 0x11);
                MatchKitChoice.Picks[0] = (0, pick);
                MatchKitChoice.Picks[1] = null;
                Kunio.Game.Presentation.Modern.MatchKits apart = MatchKitChoice.Build(other, KunioSession.Content, KunioSession.Prg!, system);
                Kunio.Game.Presentation.Modern.KitPick? cpu = MatchKitChoice.Picks[1]?.Pick;
                kept = SameKit(apart.For(0, false), Kunio.Game.Presentation.Modern.KitPick.ToKit(image, 0x5B))
                    && SameKit(apart.For(0, true), Kunio.Game.Presentation.Modern.KitPick.ToKit(image, 0x11))
                    && cpu is { } c && !Kunio.Game.Presentation.Modern.KitPick.Clashes(image, c.Field, pick.Field)
                    && SameKit(apart.For(1, false), Kunio.Game.Presentation.Modern.KitPick.ToKit(image, c.Field));
            }
            else
            {
                Kunio.Game.Presentation.Modern.MatchKits apart = MatchKitChoice.Build(other, KunioSession.Content, KunioSession.Prg!, system);
                kept = apart.Name(1) == "" && SameKit(apart.For(1, false), MatchKitChoice.KitOf(KunioSession.Content, 3, false, ""));
            }
            if (!up || !players || !stats || !chosen || !original || !sides || !kept)
                throw new InvalidOperationException($"kit: up={up} players={players} stats={stats} chosen={chosen} original={original} sides={sides} kept={kept}");
            GD.Print($"KUNIO SMOKE KIT ok: menu {menu}; same team: {MatchKitChoice.Describe(same, config, KunioSession.Prg!, system)}");
        }
        finally
        {
            RemoveChild(view);
            view.QueueFree();
            KunioSession.Config = saved;
            names.CopyTo(MatchKitChoice.Names, 0);
            picks.CopyTo(MatchKitChoice.Picks, 0);
            Kunio.Client.Ui.Screens.KitView.Save = true;
        }
    }

    private static bool SameKit(Kunio.Game.Presentation.Modern.Kit a, Kunio.Game.Presentation.Modern.Kit b)
    {
        for (int r = 0; r < Kunio.Game.Presentation.Modern.Kit.Roles; r++)
            if (!a[(Kunio.Game.Presentation.Modern.KitRole)r].Equals(b[(Kunio.Game.Presentation.Modern.KitRole)r])) return false;
        return true;
    }

    /// <summary>E14.n: a match of the new menus with a human captain holds at half time; the locker room's line-ups go into it and the second
    /// half plays (the rendered frame source, as the match scene runs it).</summary>
    private static void HalfTimeSmoke()
    {
        var config = new Kunio.Game.Core.Flow.MatchConfig(0, 1, hostTeam: 1, team0: 0, team1: 3);
        var start = Kunio.Game.Core.Flow.MatchStarter.Start(config, KunioSession.Prg!, 0x2468);
        using var match = new Kunio.Client.Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!, start.Ram, Kunio.Game.Core.ClassicViewRule.Wide)
        {
            Rules = new Kunio.Game.Core.Flow.MatchRules(config, Kunio.Client.Ui.Screens.LockerRoomView.Captains(config).Count > 0),
        };
        var pads = new byte[4];
        int steps = 0;
        for (; !match.BreakHeld && steps < 20000; steps++)
        {
            pads[0] = pads[1] = (byte)(steps % 40 == 0 ? PadBits.A : 0);
            match.Step(pads);
            match.DropQueued();
        }
        bool held = match.BreakHeld && match.Ram[0x58] == 2 && match.Ram[0x59] == 4 && match.Ram[0x559] == 1;
        // Team 1, the host, plays on the left: its captain is on pad 0, side 0; team 0 is the computer's.
        var lineup = new Kunio.Game.Core.Flow.TeamLineup(Kunio.Game.Core.Flow.Formation.F122, new byte[] { 0, 1, 2, 3, 5, 4 },
            config.Lineup(1).Controllers, config.Lineup(1).Captain);
        config = Kunio.Client.Ui.Screens.MatchConfigs.With(config, lineup1: lineup);
        Kunio.Client.Ui.Screens.LockerRoomView.EndBreak(match, config);
        // Read at once: during play the original's team logic switches some teams' formation itself (03:A2xx, $0530 bits 0-1).
        bool formation = match.Ram[0x530] == (byte)Kunio.Game.Core.Flow.Formation.F122 && match.Ram[0x58] == 0 && !match.BreakHeld;
        for (int s = 0; s < 400; s++) { match.Step(pads); match.DropQueued(); }
        byte[] ram = match.Ram.ToArray();
        int first = Kunio.Game.Core.Flow.Teams.FirstCharacter(3);
        bool written = formation && ram[0x532 + 8] == first + 5 && ram[0x532 + 10] == first + 4;
        if (!held || !written) throw new InvalidOperationException($"half time: held={held} after {steps} steps, written={written}: " +
                $"{ram[0x530]:X2} {ram[0x531]:X2} {string.Join(" ", Enumerable.Range(0, 12).Select(i => ram[0x532 + i].ToString("X2")))}, {config.Lineup(1).Formation} {string.Join(",", config.Lineup(1).Characters.ToArray())}");
        GD.Print($"KUNIO SMOKE HALF TIME ok: held after {steps} steps, second half {ram[0x58]:X2}/{ram[0x59]:X2}");
    }

    // Only the smoke waits for preparation. Replaying a fixed kickoff alongside it must give the same RAM.
    private void KickoffSmoke()
    {
        var config = new MatchConfig(1, 0);
        var rom = KunioSession.Prg!;
        byte[] chr = KunioSession.Chr!;
        var start = MatchStarter.Start(config, rom, 0x2468);
        byte[] state = start.Ram.ToArray();
        const Kunio.Game.Core.ClassicViewRule view = Kunio.Game.Core.ClassicViewRule.Classic;
        using var match = new Video.PpuFrameSource(rom, chr, state, view) { Rules = new MatchRules(config, true) };
        var warmup = new KickoffWarmup();
        warmup.Start(rom, chr, state, view, config, null, null, new ClientSettings());
        var pads = new byte[4];
        for (int i = 0; i < KickoffWarmup.Steps; i++) { match.Step(pads); match.DropQueued(); }
        if (!System.Threading.SpinWait.SpinUntil(() => warmup.Finished, 15000) || !warmup.Succeeded)
            throw new InvalidOperationException($"Kickoff warm-up failed: {warmup.Result}");
        using var replay = new Video.PpuFrameSource(rom, chr, start.Ram, view) { Rules = new MatchRules(config, true) };
        for (int i = 0; i < KickoffWarmup.Steps; i++) { replay.Step(pads); replay.DropQueued(); }
        if (!start.Ram.SequenceEqual(state) || !match.Ram.SequenceEqual(replay.Ram))
            throw new InvalidOperationException("Warm-up changed kickoff RAM");
        var skipped = new KickoffWarmup();
        skipped.Cancel();
        skipped.Start(rom, chr, state, view, config, null, null, new ClientSettings());
        if (!System.Threading.SpinWait.SpinUntil(() => skipped.Finished, 5000) || skipped.Succeeded)
            throw new InvalidOperationException("Kickoff warm-up failed to cancel");
        GD.Print("KUNIO SMOKE KICKOFF ok");

        foreach (int fps in Ui.Screens.SettingsMenuScreen.SimulationRates)
        {
            var selected = Ui.Screens.MatchConfigs.With(config, simulationFps: fps);
            var room = new Ui.Screens.RoomSettingsScreen(ClientText.For(new ClientSettings()), selected);
            if (room.ToConfig().SimulationFps != fps) throw new InvalidOperationException("Room lost the simulation rate");
            using var field = new Video.PpuFrameSource(rom, chr, start.Ram, view) { Rules = new MatchRules(selected) };
            field.Step(pads); // Field setup includes extra PPU waits.
            field.DropQueued();
            field.Step(pads);
            if (field.Queued * fps != 60) throw new InvalidOperationException($"Unexpected frames per step at {fps} FPS: {field.Queued}");
        }
        GD.Print("KUNIO SMOKE MATCH FPS 20/30/60 ok");
        if (System.Environment.GetEnvironmentVariable("KUNIO_REPLAY_TEST") == "1") GoalReplaySmoke();
    }

    private void GoalReplaySmoke()
    {
        var rom = KunioSession.Prg!;
        var config = new MatchConfig(0, 0, halfSeconds: 600, simulationFps: 60, viewRule: Kunio.Game.Core.ClassicViewRule.Classic);
        var start = MatchStarter.Start(config, rom, 2);
        var game = start.Match(rom, MatchRules.ForNetplay(config));
        game.Facts = new();
        using var display = new Video.PpuFrameSource(rom, KunioSession.Chr!, start.Ram, config.ViewRule)
            { Rules = game.Rules, Teams = start.Teams };
        var pads = new byte[12];
        var history = new ulong[GoalReplay.Capacity];
        var rgbHistory = new ulong[history.Length];
        var palette = new Video.NesPalette(KunioSession.Palette!);
        var local = Video.HighlightSession.Local;
        if (local.Start(display, palette, 1, enabled: false) != null)
            throw new InvalidOperationException("Disabled highlights still recording");
        var clips = local.Start(display, palette, 1, enabled: true)!;
        byte[] pixels = [], rgb = new byte[display.Width * display.Height * 3];
        byte[] colours = new byte[Video.PpuFrameSource.ExtraColours];
        int frames = 0, played = 0, expected = 0;
        bool scored = false;
        for (int step = 0; step < 10000; step++)
        {
            bool pitch = !scored && game.Ram[0x59] is 1 or 2 or 6;
            bool playing = game.Replay.Playing && played < expected;
            display.LoadSnapshot(game.SaveState(), step);
            game.Step(pads);
            display.Step(pads);
            if (playing && !game.Ram.SequenceEqual(display.Ram)) throw new InvalidOperationException($"Replay RAM mismatch at {step}");
            while (display.TryTake(ref pixels, null, colours))
            {
                if (pitch)
                {
                    palette.ToRgb(pixels, rgb, display.HasExtraColours ? colours : null);
                    rgbHistory[frames % history.Length] = Kunio.Game.Core.ClassicMatch.Hash(rgb);
                    history[frames++ % history.Length] = Kunio.Game.Core.ClassicMatch.Hash(pixels);
                }
                else if (playing)
                {
                    int index = (frames - game.Replay.Length + played / GoalReplay.Slowdown) % history.Length;
                    if (Kunio.Game.Core.ClassicMatch.Hash(pixels) != history[index])
                        throw new InvalidOperationException($"Replay frame {played} differs from play at {index}");
                    played++;
                }
            }
            if (game.Facts.Any(f => f.Action == Kunio.Game.Core.MatchAction.Goal))
            {
                scored = true;
                expected = game.Replay.Length * GoalReplay.Slowdown;
            }
            if (played > 0 && !game.Replay.Playing && game.Ram[0x59] == 1) break;
        }
        if (played == 0 || played != expected || game.Ram[0x59] != 1)
            throw new InvalidOperationException($"Replay incomplete {played}/{expected}");
        GD.Print($"KUNIO SMOKE REPLAY {played} frames match play through goal, kickoff resumed");
        if (clips.Count != 1 || clips[0].Frames != expected / GoalReplay.Slowdown || clips[0].Shootout)
            throw new InvalidOperationException($"Missing regulation clip {clips.Error}");
        for (int i = 0; i < clips[0].Frames; i++)
        {
            var p = clips.Read(0, i, rgb);
            if (Kunio.Game.Core.ClassicMatch.Hash(p.Rgb) != rgbHistory[(frames - clips[0].Frames + i) % history.Length])
                throw new InvalidOperationException($"Highlight differs at frame {i}");
        }
        ShootoutHighlight(clips, palette);
        HighlightControls();
        GD.Print($"KUNIO SMOKE REPLAY highlights: {clips[0].Frames} RGB frames, corrected shootout {clips[1].Frames}, controls ok");
        local.Clear();
        if (local.Available != null) throw new InvalidOperationException("Goals survived series reset");
    }

    private static void ShootoutHighlight(SeriesHighlights clips, Video.NesPalette palette)
    {
        var rom = KunioSession.Prg!;
        var config = new MatchConfig(0, 0, overtime: false, halfSeconds: 60, goalReplays: false);
        byte[] pads = new byte[12];
        for (ushort seed = 1; seed <= 12; seed++)
        {
            var start = MatchStarter.Start(config, rom, seed);
            var game = start.Match(rom, MatchRules.ForNetplay(config));
            for (int i = 0; !game.Over && (game.Ram[0x57] & 0x20) == 0 && i < 20000; i++) game.Step(pads);
            if (game.Over || (game.Ram[0x57] & 0x20) == 0) continue;
            game.Facts = new();
            using var display = new Video.PpuFrameSource(rom, KunioSession.Chr!, game.Ram, config.ViewRule)
                { Rules = game.Rules, Teams = start.Teams };
            display.RecordGoals(clips, palette, 2, 36);
            int frames = 0;
            for (int i = 0; i < 5000 && !game.Over; i++)
            {
                byte[] before = game.SaveState();
                if (game.Ram[0x59] == 0) frames = 0;
                bool pitch = game.Ram[0x59] is 1 or 2 or 6;
                game.Step(pads);
                display.LoadSnapshot(before, i);
                display.Step(pads, i, 0);
                if (pitch) frames += display.Queued;
                display.DropQueued();
                if (!game.Facts.Any(f => f.Action == Kunio.Game.Core.MatchAction.Goal)) continue;
                display.ConfirmGoals(i);
                if (clips.Count != 1) throw new InvalidOperationException("Speculative shootout goal recorded");
                display.LoadSnapshot(before, i);
                display.StepQuietly(pads);
                display.ConfirmGoals(i + 1);
                if (clips.Count != 2 || !clips[1].Shootout || clips[1].Game != 2 ||
                    clips[1].Frames != Math.Min(frames, GoalReplay.Capacity) || display.Queued != 0)
                    throw new InvalidOperationException($"Incorrect shootout recording: {clips.Count} clips, {frames} source frames");
                return;
            }
        }
        throw new InvalidOperationException("No shootout goal reached");
    }

    private void HighlightControls()
    {
        var previous = Screens.TeamSelectView.Series;
        var last = Screens.ResultsView.Last;
        var series = Screens.TeamSelectView.Series = new Series(7);
        series.SetPick(0, 0);
        series.SetPick(1, 1);
        series.FinishGame(0);
        Screens.ResultsView.Last = (new MatchConfig(winTarget: 1), [1, 0], 0);
        var view = new Screens.ResultsView { ReadPads = false };
        AddChild(view);
        try
        {
            view.ReadPads = true;
            if (!view.Screen.Pointer(120, 185, click: true)) throw new InvalidOperationException("No highlights link");
            var player = view.GetChildren().OfType<Screens.HighlightView>().Single();
            player._Process(0);
            player.Screen.Command(PadBits.A);
            player._Process(20);
            if (view.ReadPads || !player.Screen.Pointer(72, 210, click: true))
                throw new InvalidOperationException("Highlight pause or navigation failed");
            player._Process(0);
            player.Screen.Command(PadBits.B);
            if (!view.ReadPads) throw new InvalidOperationException("Highlight did not return to results");
            view.Screen.Command(PadBits.B);
            var next = (Screens.HighlightView)view.GetChild(-1);
            next._Process(0);
            next._Process(21);
            if (!view.ReadPads) throw new InvalidOperationException("Highlight did not finish automatically");
        }
        finally
        {
            RemoveChild(view);
            view.QueueFree();
            Screens.TeamSelectView.Series = previous;
            Screens.ResultsView.Last = last;
        }
    }

    private static byte[] ReadCapture(string path)
    {
        foreach (string line in File.ReadLines(path))
            if (line.StartsWith("ram=", StringComparison.Ordinal))
            {
                string hex = line.Substring(4).Trim();
                if (hex.Length != 4096) throw new FormatException($"ram= has {hex.Length} hex digits, expected 4096.");
                return Convert.FromHexString(hex);
            }
        throw new FormatException("no ram= line.");
    }

    /// <summary>Exercise the title without quitting the smoke process, then check both builds' game lists.</summary>
    private void BootSmoke()
    {
        var view = new BootView { Create = settings => new BootMenuScreen(ClientText.For(settings), developer: true), ReadPads = false };
        AddChild(view);
        try
        {
            BootMenuScreen menu = view.Menu;
            BootItem[] game = [BootItem.Play, BootItem.Career, BootItem.Network, BootItem.Stats, BootItem.Return];
            var t = ClientText.For(new SettingsStore().Load());
            _menu = menu;
            SetLoaded(false);
            BootItem? chosen = null;
            menu.Chosen += item => chosen = item;
            var pads = new byte[4];
            void Tap(byte bits) { pads[0] = bits; menu.Update(pads); pads[0] = 0; menu.Update(pads); }
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            void Shot(string name)
            {
                view.Redraw();
                if (view.Canvas.Pixels[^1] != Ui.UiColors.Background) throw new InvalidOperationException($"Background on {name}");
                if (shots == null) return;
                Directory.CreateDirectory(shots);
                view.SavePng(Path.Combine(shots, name + ".png"));
            }
            if (!menu.Items.SequenceEqual([BootItem.Game, BootItem.Options, BootItem.Exit]) || menu.Current != BootItem.Game)
                throw new InvalidOperationException("Title actions");
            var backdrop = view.GetNode<ColorRect>("Backdrop");
            view.SetBusy(t["net.check_files"]);
            view.Redraw();
            if (backdrop.Color != Video.Backdrop.Colour.Darkened(0.5f)) throw new InvalidOperationException("Busy margins");
            view.SetBusy(null);
            view.Redraw();
            if (backdrop.Color != Video.Backdrop.Colour) throw new InvalidOperationException("Title margins");
            var fallback = BootFont.For(Kunio.Game.Content.Text.PixelFont.Create());
            foreach (var table in Kunio.Game.Content.Text.Strings.BuiltIn)
                foreach (string key in new[] { "boot.game", "boot.options", "boot.exit", "boot.warning", "boot.pack_missing",
                    "menu.minibattle", "career.title", "boot.network", "stats.title", "common.back", "boot.tools", "boot.open_tools" })
                    if (table.Strings[key].Any(c => !fallback.Covers(c.ToString())))
                        throw new InvalidOperationException($"Missing fallback glyph in {table.Language} {key}");
            menu.Show(t["boot.pack_missing"], false);
            Tap(PadBits.A);
            if (menu.IsEnabled(BootItem.Play) || menu.Current != BootItem.Stats || !menu.Items.SequenceEqual(game))
                throw new InvalidOperationException("Missing pack");
            Shot("e22w-missing");
            Tap(PadBits.Select);
            if (menu.Current != BootItem.Rom || !menu.Items.SequenceEqual([BootItem.Classic, BootItem.Rom, BootItem.Capture, BootItem.Return]))
                throw new InvalidOperationException("Developer tools");
            Shot("e22y-tools");
            Tap(PadBits.B);
            if (menu.Current != BootItem.Stats) throw new InvalidOperationException("Return from tools");
            Tap(PadBits.B);
            Tap(PadBits.Up); Tap(PadBits.Start);
            if (chosen != BootItem.Exit) throw new InvalidOperationException("Title exit");
            if (!menu.Pointer(128, 172, true) || chosen != BootItem.Options) throw new InvalidOperationException("Title settings");
            Tap(PadBits.Up);
            SetLoaded(true, network: true);
            menu.Show(t.Format("boot.pack_loaded", KunioSession.Content?.PackList ?? "rom", (KunioSession.Content?.GameplayHash ?? "0000000000000000")[..16]), ok: true);
            foreach (string language in new[] { "ru", "en" })
            {
                menu.Relabel(t.WithLanguage(language));
                Shot("e22w-title-" + language);
            }
            menu.Relabel(t);
            Shot("e22m-boot");
            var release = new BootMenuScreen(t, developer: false);
            release.Update([PadBits.Start, 0, 0, 0]);
            release.Update([PadBits.Select, 0, 0, 0]);
            if (!release.Items.SequenceEqual(game))
                throw new InvalidOperationException("Release actions");
            Tap(PadBits.Start);
            if (menu.Current != BootItem.Play || !menu.Items.SequenceEqual(game)) throw new InvalidOperationException("Game actions");
            foreach (string language in new[] { "ru", "en" })
            {
                menu.Relabel(t.WithLanguage(language));
                Shot("e22y-game-" + language);
            }
            menu.Relabel(t);
            Shot("e22w-game");
            if (menu.Pointer(128, 84, true)) throw new InvalidOperationException("Game row gap");
            for (int i = 0; i < game.Length; i++)
                if (!menu.Pointer(128, 68 + 30 * i, false) || menu.Current != game[i])
                    throw new InvalidOperationException($"Game pointer row {i}");
            if (!menu.Pointer(128, 188, true) || !menu.OnTitle) throw new InvalidOperationException("Game pointer return");
            Tap(PadBits.Start);
            Tap(PadBits.Up); Tap(PadBits.A);
            if (!menu.OnTitle || menu.Current != BootItem.Game) throw new InvalidOperationException("Title return");
            Tap(PadBits.A); Tap(PadBits.A);
            if (chosen != BootItem.Play) throw new InvalidOperationException("Title play");
            Tap(PadBits.Down); Tap(PadBits.A);
            if (chosen != BootItem.Career) throw new InvalidOperationException("No career on boot menu");
            Kunio.Client.Ui.Screens.CareerView.Smoke(this, shots);
            Tap(PadBits.Down); Tap(PadBits.A);
            if (chosen != BootItem.Network) throw new InvalidOperationException("No network game on boot menu");
            Tap(PadBits.Down); Tap(PadBits.A);
            if (chosen != BootItem.Stats) throw new InvalidOperationException("No archive on boot menu");
            StatisticsSmoke(view, shots);
            GD.Print("KUNIO SMOKE BOOT ok");
        }
        finally { view.QueueFree(); }
    }

    private static void StatisticsSmoke(BootView parent, string? shots)
    {
        var sides = new SideReport[] { new(0, 0, "a", "Метеор", 0, 2, new()), new(1, 1, "b", "Стрела", 1, 1, new()) };
        var rows = Enumerable.Range(0, 12).Select(i => new Row(new Participant(i + 1, i % 2, i + 1,
            "Игрок " + (i + 1), i / 2, i >= 10 ? "GK" : "MF", i / 2, i / 2 + 1, "Капитан"), true, new())).ToArray();
        var match = new MatchReport("s", 1, "minibattle", "id", "finished", 10, 2, 0, false, sides, rows);
        var entry = new ReviewEntry(new MatchReview(match, [new(4, 1, 74, "goal", 1, 3, "super", 0, false)]));
        var text = parent.Menu.Text;
        var archive = new StatsScreen(text, [entry], null);
        int exports = 0, seriesExports = 0;
        archive.OpenHtml += (selected, series) =>
        {
            if (selected != entry) throw new InvalidOperationException("Wrong HTML selection");
            if (series) seriesExports++; else exports++;
            return true;
        };
        archive.Update([PadBits.Select, 0, 0, 0]);
        archive.Update([0, 0, 0, 0]);
        archive.Update([PadBits.A, 0, 0, 0]);
        archive.Update([0, 0, 0, 0]);
        archive.Update([PadBits.Select, 0, 0, 0]);
        if (exports != 2) throw new InvalidOperationException("HTML from archive and match");
        if (archive.Current != StatsScreen.Page.Match) throw new InvalidOperationException("Archive");
        archive.Update([PadBits.Right, 0, 0, 0]);
        archive.Update([PadBits.Select, 0, 0, 0]);
        if (archive.Current != StatsScreen.Page.Series || seriesExports != 1 || exports != 2)
            throw new InvalidOperationException("Series HTML");
        parent.ReadPads = true;
        Kunio.Client.Ui.Screens.StatisticsView.Open(parent, [entry]);
        var view = parent.GetChild<Kunio.Client.Ui.Screens.StatisticsView>(-1);
        var screen = (StatsScreen)view.Screen;
        void Check(byte bit, StatsScreen.Page page)
        {
            screen.Update([bit, 0, 0, 0]);
            screen.Update([0, 0, 0, 0]);
            if (screen.Current != page || parent.ReadPads) throw new InvalidOperationException($"Statistics {page}");
            view.Redraw();
            if (shots != null) view.SavePng(Path.Combine(shots, $"e33-{page}.png"));
        }
        Check(0, StatsScreen.Page.Match);
        for (int i = 0; i < 5; i++) Check(PadBits.Down, StatsScreen.Page.Match);
        Check(PadBits.Right, StatsScreen.Page.Series);
        Check(PadBits.A, StatsScreen.Page.Players);
        Check(PadBits.Select, StatsScreen.Page.Players);
        Check(PadBits.A, StatsScreen.Page.Card);
        Check(PadBits.A, StatsScreen.Page.Pick);
        Check(PadBits.A, StatsScreen.Page.Compare);
        Check(PadBits.B, StatsScreen.Page.Pick);
        Check(PadBits.B, StatsScreen.Page.Card);
        Check(PadBits.B, StatsScreen.Page.Players);
        DragSmoke(view, 42, 52, 42, 68);
        Check(0, StatsScreen.Page.Compare);
        Check(PadBits.B, StatsScreen.Page.Pick);
        Check(PadBits.B, StatsScreen.Page.Card);
        Check(PadBits.B, StatsScreen.Page.Players);
        Check(PadBits.Right, StatsScreen.Page.Timeline);
        screen.Update([PadBits.B, 0, 0, 0]);
        if (!parent.ReadPads) throw new InvalidOperationException("Statistics did not release input");
        parent.ReadPads = false;
        GD.Print("KUNIO SMOKE STATISTICS ok");
    }

    private void SetLoaded(bool loaded, bool network = false)
    {
        if (loaded && _boot?.IsInsideTree() == true) _boot.ReloadContent();              // E22.o: the pack's font (Cyrillic) once it is loaded
        _menu.Enable(BootMenuScreen.Item.Play, loaded);
        _menu.Enable(BootMenuScreen.Item.Career, loaded);
        _menu.Enable(BootMenuScreen.Item.Classic, loaded);
        _menu.Enable(BootMenuScreen.Item.Capture, loaded);
        _menu.Enable(BootMenuScreen.Item.Network, network || _menu.IsEnabled(BootMenuScreen.Item.Network));
    }

    private void Show(string text, bool ok) => _menu.Show(text, ok);

    private void RunSmokeTest(string? packPath, string? romPath, string? capture)
    {
        int code = 1;
        try
        {
            byte[] chr;
            if (packPath != null)
            {
                KunioSession.UsePack(ContentPack.LoadSet(packPath));
                chr = KunioSession.Content!.PresentationChr;
            }
            else if (romPath != null)
            {
                ClassicRomImage rom = ClassicRomImage.Load(romPath);
                KunioSession.UseRom(rom, romPath);
                chr = rom.Prg.Chr.ToArray();
            }
            else throw new ArgumentException("Pass --smoke-pack <dir> or --smoke-rom <path>.");
            var frame = new PpuFrame();
            new ScanlineRenderer(new PpuState(chr) { Mask = 0x18 }).RenderFrame(frame, null);
            // NesClock self-check: 6010 calls of 16 640 µs (100 006 400 µs) are 6010 whole periods of 1e6/60.0988 µs.
            var clock = new NesClock();
            int frames = 0;
            for (int i = 0; i < 6010; i++) frames += clock.Advance(16640);
            GD.Print($"KUNIO SMOKE CLOCK frames={frames}");
            if (frames != 6010 || clock.Dropped != 0) throw new InvalidOperationException($"NesClock: {frames} frames, {clock.Dropped} dropped; expected 6010 and 0.");
            SettingsSmoke();
            VideoApplier.Smoke();
            TransitionSmoke();
            if (packPath != null) KickoffSmoke();
            OptionsSmoke();
            UiSmoke();
            MainMenuSmoke();
            TeamSelectSmoke();
            if (packPath != null) ModTeamSmoke(packPath);
            if (packPath != null) TeamEditorSmoke(packPath);
            MatchSettingsSmoke();
            WeatherSmoke();
            LockerRoomSmoke();
            TacticsSmoke();
            HalfTimeSmoke();
            ForecastSmoke();
            MusicSmoke();
            KitSmoke();
            BootSmoke();
            string source = KunioSession.Content != null
                ? $"{KunioSession.SourceName} gameplay hash {KunioSession.Content.GameplayHash}"
                : $"ROM {KunioSession.Rom!.Sha256}";
            GD.Print($"KUNIO SMOKE OK: {source}, frame {frame.Pixels.Length} pixels, .NET {System.Environment.Version}.");
            KunioSession.SmokeScreen = SmokeFormat();
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-flow") >= 0)
            {
                Kunio.Client.Debug.FlowPilot.Shots = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-shots") >= 0;   // E18.b
                Kunio.Client.Debug.FlowPilot.Resets = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-reset") >= 0;   // E22.g
                Kunio.Client.Debug.FlowPilot.Escapes = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-esc") >= 0;   // E22.f
                // E14.g: a whole game through the new menus (FlowPilot quits with the result).
                KunioSession.SmokeAutoplay = true;
                Kunio.Client.Ui.Screens.MainMenuView.Chosen = new Kunio.Game.Core.Flow.MatchConfig(1, 0, overtime: false, penalties: false);
                Kunio.Client.Ui.Screens.TeamSelectView.Series = null;
                Kunio.Client.Ui.Screens.MainMenuView.WinTarget = 1;
                GetTree().Root.CallDeferred(Node.MethodName.AddChild, new Kunio.Client.Debug.FlowPilot { Name = "FlowPilot", ProcessMode = ProcessModeEnum.Always });   // E22.f: also while paused
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, OptionsScreen.BootScene);
                return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-netdebug") >= 0)
            {
                // E31.e: the debug room with lagging bots; NetDebugSmoke prints KUNIO SMOKE NETDEBUG and quits.
                int debugSeconds = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-seconds");
                double debugLength = debugSeconds >= 0 && debugSeconds + 1 < OS.GetCmdlineUserArgs().Length
                    && double.TryParse(OS.GetCmdlineUserArgs()[debugSeconds + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ds) && ds > 0 ? ds : 10;
                Kunio.Client.Net.NetDebugSmoke.Start(GetTree(), debugLength);
                return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-netplay") >= 0)
            {
                // E5.m: host and join two in-process clients over loopback; NetSmoke prints KUNIO SMOKE NETPLAY and quits.
                int netSeconds = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-seconds");
                double length = netSeconds >= 0 && netSeconds + 1 < OS.GetCmdlineUserArgs().Length
                    && double.TryParse(OS.GetCmdlineUserArgs()[netSeconds + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ns) && ns > 0 ? ns : 10;
                Kunio.Client.Net.NetSmoke.Start(GetTree(), length);
                return;
            }
            bool play = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-play") >= 0;
            if (capture != null || play)
            {
                // Match scene from a capture for 3 s; MatchRunner prints KUNIO SMOKE MATCH and quits.
                if (play && Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-same-team") >= 0)
                {
                    // E20.d: a match of the new menus, team 0 against itself, both sides the computer's: the clash rule gives the guest
                    // another kit (KUNIO_MATCH_SHOTS for pictures).
                    var same = new Kunio.Game.Core.Flow.MatchConfig(0, 0, team0: 0, team1: 0, allowSameTeam: true, overtime: false, penalties: false);
                    Kunio.Game.Core.Flow.MatchStart start = Kunio.Client.Ui.Screens.WeatherView.TryStart(same, out string? error)
                        ?? throw new InvalidOperationException("same-team match: " + error);
                    Kunio.Client.Ui.Screens.WeatherView.Use(same, start);
                    KunioSession.VersusState = null;
                    MatchKitChoice.Reset();
                    MatchKitChoice.ClearPicks();
                }
                else if (play) KunioSession.PowerOn = true;                     // E4.8: from power-on (title)
                else { KunioSession.StartState = ReadCapture(capture!); KunioSession.StartTeams = null; }
                int seconds = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-seconds");
                KunioSession.SmokeInput = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-input") >= 0;
                KunioSession.SmokeAutoplay = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-autoplay") >= 0;
                KunioSession.SmokePerf = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-perf") >= 0;
                int windowArg = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-window");
                if (windowArg >= 0 && windowArg + 1 < OS.GetCmdlineUserArgs().Length)
                    KunioSession.SmokeWindows = OS.GetCmdlineUserArgs()[windowArg + 1].Split(',').Select(size => size.Split('x'))
                        .Select(wh => (int.Parse(wh[0], System.Globalization.CultureInfo.InvariantCulture), int.Parse(wh[1], System.Globalization.CultureInfo.InvariantCulture))).ToArray();
                int skip = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-skip");
                KunioSession.SmokeSkipSteps = skip >= 0 && skip + 1 < OS.GetCmdlineUserArgs().Length
                    && int.TryParse(OS.GetCmdlineUserArgs()[skip + 1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int k) && k > 0 ? k : 0;
                KunioSession.SmokeMatchSeconds = seconds >= 0 && seconds + 1 < OS.GetCmdlineUserArgs().Length
                    && double.TryParse(OS.GetCmdlineUserArgs()[seconds + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double s) && s > 0 ? s : 3;
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://Scenes/Match.tscn");
                return;
            }
            code = 0;
        }
        catch (Exception e)
        {
            GD.PrintErr("KUNIO SMOKE FAILED: " + e);
        }

        GetTree().Quit(code);
    }
}
