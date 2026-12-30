using System;
using System.Linq;
using Godot;
using Kunio.Client.Loop;
using Kunio.Client.Settings;
using Kunio.Game.Content;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Ppu;
using Screens = Kunio.Client.Ui.Screens;

namespace Kunio.Client.Boot;

internal sealed partial class ClientSmoke
{
    private readonly RomPicker _host;

    internal ClientSmoke(RomPicker host) => _host = host;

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

    internal void Run(string? packPath, string? romPath, string? capture)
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
            var local = new NesClock();
            if (local.Advance(NesClock.FirstLocalInterval(141077, 1200, false)) != 1 || local.Dropped != 0 ||
                local.Advance(141077) != 4 || local.Dropped != 4 ||
                NesClock.FirstLocalInterval(8333, 100, false) != 8333 ||
                NesClock.FirstLocalInterval(16666, 300, false) != 16666 ||
                NesClock.FirstLocalInterval(133333, 50000, false) != 50000 ||
                NesClock.FirstLocalInterval(66666, 1200, true) != 66666)
                throw new InvalidOperationException("The initial local interval included setup or changed a later or fixed-rate update.");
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
                _host.GetTree().Root.CallDeferred(Node.MethodName.AddChild, new Kunio.Client.Debug.FlowPilot { Name = "FlowPilot", ProcessMode = Node.ProcessModeEnum.Always });   // E22.f: also while paused
                _host.GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, OptionsScreen.BootScene);
                return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-netdebug") >= 0)
            {
                // E31.e: the debug room with lagging bots; NetDebugSmoke prints KUNIO SMOKE NETDEBUG and quits.
                int debugSeconds = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-seconds");
                double debugLength = debugSeconds >= 0 && debugSeconds + 1 < OS.GetCmdlineUserArgs().Length
                    && double.TryParse(OS.GetCmdlineUserArgs()[debugSeconds + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ds) && ds > 0 ? ds : 10;
                Kunio.Client.Net.NetDebugSmoke.Start(_host.GetTree(), debugLength);
                return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-netplay") >= 0)
            {
                // E5.m: host and join two in-process clients over loopback; NetSmoke prints KUNIO SMOKE NETPLAY and quits.
                int netSeconds = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-seconds");
                double length = netSeconds >= 0 && netSeconds + 1 < OS.GetCmdlineUserArgs().Length
                    && double.TryParse(OS.GetCmdlineUserArgs()[netSeconds + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ns) && ns > 0 ? ns : 10;
                Kunio.Client.Net.NetSmoke.Start(_host.GetTree(), length);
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
                else { KunioSession.StartState = RomPicker.ReadCapture(capture!); KunioSession.StartTeams = null; }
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
                _host.GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://Scenes/Match.tscn");
                return;
            }
            code = 0;
        }
        catch (Exception e)
        {
            GD.PrintErr("KUNIO SMOKE FAILED: " + e);
        }

        _host.GetTree().Quit(code);
    }
}
