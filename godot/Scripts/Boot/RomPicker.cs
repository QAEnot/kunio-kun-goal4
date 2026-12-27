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
using Kunio.Game.Core.Flow;
using IntroView = Kunio.Client.Ui.Screens.IntroView;
using Screens = Kunio.Client.Ui.Screens;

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
            bool tape = !s_booted && (args.Contains("--coach-replay") ||
                args.Contains("--coach") && args.Contains("--coach-record"));
            var prepareMusic = Audio.Soundtrack.PrepareLibrary(mods);
            string[] order = settings.Mods;
            _pending = Task.Run(() =>
            {
                var content = ModSet.Load(pack, tape ? null : mods, order, out var skipped);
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
            new ClientSmoke(this).Run(Arg("--smoke-pack"), Arg("--smoke-rom"), Arg("--smoke-capture"));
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
        if (args.Contains("--smoke-menu-audio")) new ClientSmoke(this).CheckMenuAudio(_menu);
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
            string[] args = OS.GetCmdlineUserArgs();
            int replay = Array.IndexOf(args, "--coach-replay");
            int record = Array.IndexOf(args, "--coach-record");
            if (EditorTest.Start(args))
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
            else if (_firstBoot && (replay >= 0 || record >= 0 || args.Contains("--coach")))
            {
                bool autoplay = args.Contains("--smoke-autoplay");
                try
                {
                    if (record >= 0 && !args.Contains("--coach"))
                        throw new FormatException("--coach-record requires --coach.");
                    string? PathArg(int index) => index < 0 ? null : args.ElementAtOrDefault(index + 1) ?? "";
                    CoachMatch.Start(_text, autoplay, PathArg(replay), PathArg(record));
                    GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, Screens.WeatherView.MatchScene);
                }
                catch (Exception e) when ((replay >= 0 || record >= 0) && e is IOException or UnauthorizedAccessException or ArgumentException
                    or FormatException or System.Text.Json.JsonException or NotSupportedException)
                {
                    GD.PrintErr((record >= 0 ? "KUNIO COACH record failed: " : "KUNIO COACH replay failed: ") + e.Message);
                    if (autoplay) GetTree().Quit(1);
                    else Show(e.Message, ok: false);
                }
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

    internal static byte[] ReadCapture(string path)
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

    private void SetLoaded(bool loaded, bool network = false)
    {
        if (loaded && _boot?.IsInsideTree() == true) _boot.ReloadContent();              // E22.o: the pack's font (Cyrillic) once it is loaded
        EnableActions(_menu, loaded, network);
    }

    internal static void EnableActions(BootMenuScreen menu, bool loaded, bool network = false)
    {
        menu.Enable(BootMenuScreen.Item.Play, loaded);
        menu.Enable(BootMenuScreen.Item.Career, loaded);
        menu.Enable(BootMenuScreen.Item.Classic, loaded);
        menu.Enable(BootMenuScreen.Item.Capture, loaded);
        menu.Enable(BootMenuScreen.Item.Network, network || menu.IsEnabled(BootMenuScreen.Item.Network));
    }

    private void Show(string text, bool ok) => _menu.Show(text, ok);
}
