using System;
using System.IO;
using Godot;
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
/// ROM, renders one frame with the software PPU and quits with exit code 0 (1 on failure).
/// </summary>
public partial class RomPicker : Control
{
    private const string SettingsPath = "user://settings.cfg";

    private LineEdit _path = null!;
    private Label _message = null!;
    private FileDialog _dialog = null!;

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int smoke = Array.IndexOf(args, "--smoke-rom");
        if (smoke >= 0)
        {
            RunSmokeTest(smoke + 1 < args.Length ? args[smoke + 1] : null);
            return;
        }

        _path = GetNode<LineEdit>("%Path");
        _message = GetNode<Label>("%Message");
        _dialog = GetNode<FileDialog>("%Dialog");
        GetNode<Button>("%Browse").Pressed += () => _dialog.PopupCentered(new Vector2I(900, 600));
        GetNode<Button>("%Load").Pressed += () => Load(_path.Text);
        _dialog.FileSelected += file => { _path.Text = file; Load(file); };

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

    private void Show(string text, bool ok)
    {
        _message.Text = text;
        _message.Modulate = ok ? Colors.LightGreen : new Color(1f, 0.55f, 0.45f);
    }

    private void RunSmokeTest(string? path)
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
            GD.Print($"KUNIO SMOKE OK: ROM {rom.Sha256}, frame {frame.Pixels.Length} pixels, .NET {System.Environment.Version}.");
            code = 0;
        }
        catch (Exception e)
        {
            GD.PrintErr("KUNIO SMOKE FAILED: " + e);
        }

        GetTree().Quit(code);
    }
}
