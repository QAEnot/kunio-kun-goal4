using System;
using System.IO;
using Godot;
using Kunio.Client.Loop;
using Kunio.Client.Settings;
using Kunio.Game.Content;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Client.Boot;

/// <summary>
/// First screen (development stage): the player points the game at the ROM, which is validated
/// with <see cref="ClassicRomImage"/> (iNES layout, mapper 4, sizes, SHA-256) and kept in memory
/// (<see cref="KunioSession"/>). Only the path is remembered (user://settings.cfg). The ROM-free
/// build replaces this screen with resource-pack loading (epic E8).
///
/// Headless smoke test: <c>godot --headless --path godot -- --smoke-rom &lt;path&gt;</c> validates the
/// ROM, renders one frame with the software PPU, checks <see cref="NesClock"/> and quits with exit code 0 (1 on
/// failure). With <c>--smoke-capture &lt;file.start.txt&gt;</c> it then runs the match scene for 3 seconds (or
/// <c>--smoke-seconds &lt;n&gt;</c>); with Godot's <c>--write-movie</c> that run is recorded.
/// </summary>
public partial class RomPicker : Control
{
    private const string SettingsPath = "user://settings.cfg";

    private LineEdit _path = null!;
    private Label _message = null!;
    private FileDialog _dialog = null!;
    private Button _capture = null!;

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int smoke = Array.IndexOf(args, "--smoke-rom");
        if (smoke >= 0)
        {
            int capture = Array.IndexOf(args, "--smoke-capture");
            RunSmokeTest(smoke + 1 < args.Length ? args[smoke + 1] : null, capture >= 0 && capture + 1 < args.Length ? args[capture + 1] : null);
            return;
        }

        _path = GetNode<LineEdit>("%Path");
        _message = GetNode<Label>("%Message");
        _dialog = GetNode<FileDialog>("%Dialog");
        GetNode<Button>("%Browse").Pressed += () => _dialog.PopupCentered(new Vector2I(900, 600));
        GetNode<Button>("%Load").Pressed += () => Load(_path.Text);
        _dialog.FileSelected += file => { _path.Text = file; Load(file); };

        // Development only: start the match from a Mesen capture until the menus are ported (E3).
        _capture = GetNode<Button>("%Capture");
        _capture.Visible = OS.IsDebugBuild();
        var captureDialog = GetNode<FileDialog>("%CaptureDialog");
        _capture.Pressed += () => captureDialog.PopupCentered(new Vector2I(900, 600));
        captureDialog.FileSelected += StartFromCapture;

        var config = new ConfigFile();
        if (config.Load(SettingsPath) == Error.Ok)
        {
            _path.Text = (string)config.GetValue("rom", "path", "");
            if (_path.Text.Length != 0 && File.Exists(_path.Text)) Load(_path.Text);
        }
    }

    private void Load(string path)
    {
        KunioSession.Rom = null;
        _capture.Disabled = true;
        try
        {
            ClassicRomImage rom = ClassicRomImage.Load(path);
            KunioSession.Rom = rom;
            KunioSession.RomPath = path;
            var config = new ConfigFile();
            config.Load(SettingsPath);
            config.SetValue("rom", "path", path);
            config.Save(SettingsPath);
            Show($"ROM OK (SHA-256 {rom.Sha256[..16]}…).", ok: true);
            _capture.Disabled = false;
        }
        catch (ClassicRomException e)
        {
            Show($"Unsupported ROM ({e.Error}): {e.Message}", ok: false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Show($"Cannot read the file: {e.Message}", ok: false);
        }
    }

    /// <summary>Reads the <c>ram=</c> line (exactly 4096 hex digits) of a capture start file and opens the match.</summary>
    private void StartFromCapture(string path)
    {
        if (!OS.IsDebugBuild() || KunioSession.Rom is null) return;
        try
        {
            KunioSession.StartState = ReadCapture(path);
            GetTree().ChangeSceneToFile("res://Scenes/Match.tscn");
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException)
        {
            Show($"Cannot use the capture: {e.Message}", ok: false);
        }
    }

    /// <summary>Settings round trip through a temporary file that also holds a foreign section, which must survive.</summary>
    private static void SettingsSmoke()
    {
        const string path = "user://smoke-settings.cfg";
        var other = new ConfigFile();
        other.SetValue("rom", "path", "C:/keep/me.nes");
        other.SetValue("video", "unknown_key", 7);
        other.Save(path);
        var store = new SettingsStore(path);
        var changed = new ClientSettings
        {
            WindowMode = WindowMode.Borderless, WindowWidth = 1280, WindowHeight = 960, IntegerScaling = false,
            Aspect = AspectMode.SquarePixels, Filter = ScreenFilter.Linear, VSync = false, FpsCap = 144, SpriteLimit = false,
            MasterVolume = 35, TapBuffer = true,
        };
        store.Save(changed);
        ClientSettings back = store.Load();
        var check = new ConfigFile();
        check.Load(path);
        bool kept = (string)check.GetValue("rom", "path", "") == "C:/keep/me.nes" && (int)check.GetValue("video", "unknown_key", 0) == 7;
        var bad = new ClientSettings { WindowWidth = 10, FpsCap = 75, MasterVolume = 300 };
        bool clamped = bad.Validate() && bad.WindowWidth == ClientSettings.MinWidth && bad.FpsCap == 0 && bad.MasterVolume == 100;
        bool defaults = new SettingsStore("user://does-not-exist.cfg").Load().Equals(new ClientSettings());
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
        if (!back.Equals(changed) || !kept || !clamped || !defaults)
            throw new InvalidOperationException($"settings round trip: equal={back.Equals(changed)} kept={kept} clamped={clamped} defaults={defaults}");
        GD.Print("KUNIO SMOKE SETTINGS ok");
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

    private void Show(string text, bool ok)
    {
        _message.Text = text;
        _message.Modulate = ok ? Colors.LightGreen : new Color(1f, 0.55f, 0.45f);
    }

    private void RunSmokeTest(string? path, string? capture)
    {
        int code = 1;
        try
        {
            if (path is null) throw new ArgumentException("Pass --smoke-rom <path>.");
            ClassicRomImage rom = ClassicRomImage.Load(path);
            var chr = new byte[0x20000];
            for (int bank = 0; bank < 128; bank++)
                for (int offset = 0; offset < 0x400; offset++) chr[(bank << 10) | offset] = rom.Prg.ReadChr(bank, offset);
            var frame = new PpuFrame();
            new ScanlineRenderer(new PpuState(chr) { Mask = 0x18 }).RenderFrame(frame, null);
            // NesClock self-check: 6010 calls of 16 640 µs (100 006 400 µs) are 6010 whole periods of 1e6/60.0988 µs.
            var clock = new NesClock();
            int frames = 0;
            for (int i = 0; i < 6010; i++) frames += clock.Advance(16640);
            GD.Print($"KUNIO SMOKE CLOCK frames={frames}");
            if (frames != 6010 || clock.Dropped != 0) throw new InvalidOperationException($"NesClock: {frames} frames, {clock.Dropped} dropped; expected 6010 and 0.");
            SettingsSmoke();
            GD.Print($"KUNIO SMOKE OK: ROM {rom.Sha256}, frame {frame.Pixels.Length} pixels, .NET {System.Environment.Version}.");
            if (capture != null)
            {
                // Match scene from a capture for 3 s; MatchRunner prints KUNIO SMOKE MATCH and quits.
                KunioSession.Rom = rom;
                KunioSession.StartState = ReadCapture(capture);
                int seconds = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-seconds");
                KunioSession.SmokeInput = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-input") >= 0;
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
