using System;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Statistics;
using Kunio.Game.Core.Flow;
using Screens = Kunio.Client.Ui.Screens;

namespace Kunio.Client.Boot;

internal sealed partial class ClientSmoke
{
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
        other.SetValue("gameplay", "simulation_fps", 60);
        other.Save(path);
        var store = new SettingsStore(path);
        if (store.Load().SimulationFps != 20) throw new InvalidOperationException("Old 3x preference did not fall back to normal speed.");
        if (store.Load() is not { ReplaySeconds: 5, ReplaySlowdown: 4 }) throw new InvalidOperationException("Replay timing changed on upgrade.");
        if (!store.Load().SeriesHighlights) throw new InvalidOperationException("Highlights missing on upgrade.");
        if (!store.Load().Commentator) throw new InvalidOperationException("Commentator missing on upgrade.");
        if (!store.Load().SmoothCamera) throw new InvalidOperationException("Camera smoothing missing on upgrade.");
        if (store.Load().SmoothMotion) throw new InvalidOperationException("Upgrade changed motion mode.");
        var changed = new ClientSettings
        {
            WindowMode = WindowMode.Borderless, WindowWidth = 1280, WindowHeight = 960, IntegerScaling = false,
            Aspect = AspectMode.SquarePixels, Screen = ScreenFormat.Classic, Filter = ScreenFilter.Linear, VSync = false, SimulationFps = 30,
            MasterVolume = 35, TapBuffer = true, Language = "ru", Commentator = false, SmoothCamera = false, SmoothMotion = true, SeriesHighlights = false, ReplaySeconds = GoalReplay.LastShot, ReplaySlowdown = 2,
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
        _host.AddChild(options);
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
            if (menu.Rows["simulation_fps"] is not Ui.UiValueRow { Values.Count: 2 } speed)
                throw new InvalidOperationException("Expected two playable speeds.");
            Set("simulation_fps", 1);
            speed.Step(1);
            if (s.SimulationFps != 20) throw new InvalidOperationException("Speed did not wrap to normal.");
            speed.Step(-1);
            if (s.SimulationFps != 30) throw new InvalidOperationException("Speed did not wrap to 1.5x.");
            Set("section", 1);
            Set("volume", 7);
            Set("tap", tap ? 0 : 1);
            Set("section", 2);
            Set("shots", 1);
            Set("goal_replays", 0);
            Set("replay_seconds", 1);
            if (s.ReplaySeconds != 3) throw new InvalidOperationException("Fixed replay timing lost.");
            Set("replay_seconds", 4);
            options.Redraw();
            if (shots != null) options.SavePng(Path.Combine(shots, "e44-last-shot.png"));
            Set("replay_slowdown", 0);
            Set("goal_replays", 1);
            if (s.GoalReplays || menu.Rows["replay_seconds"].Focusable || menu.Rows["replay_slowdown"].Focusable ||
                s.ReplaySeconds != GoalReplay.LastShot || s.ReplaySlowdown != 1) throw new InvalidOperationException("Replay timing lost or still active.");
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
            bool? returned = null;
            options.ReturnChosen += yes => returned = yes;
            menu.ShowReturn(Screens.SettingsMenuScreen.ReturnKind.Local);
            Focus("return");
            void Shot(string name)
            {
                if (shots == null) return;
                options.Redraw();
                options.SavePng(System.IO.Path.Combine(shots, name + ".png"));
            }
            Shot("e47q-local");
            Tap(PadBits.A);
            Shot("e47q-confirm");
            if (menu.Shown != Screens.SettingsMenuScreen.Page.ConfirmReturn || menu.Focused != menu.Rows["keep"])
                throw new InvalidOperationException("Return must require an explicit yes");
            Tap(PadBits.Start);
            if (returned != false) throw new InvalidOperationException("Default return answer");
            menu.Escape();
            menu.InRoom = true;
            menu.ShowReturn(Screens.SettingsMenuScreen.ReturnKind.Ask);
            Focus("return");
            Shot("e47q-room");
            Tap(PadBits.Start);
            Focus("confirm");
            Tap(PadBits.A);
            if (returned != true) throw new InvalidOperationException("Return request");
            menu.Escape();
            menu.ShowReturn(Screens.SettingsMenuScreen.ReturnKind.Answer);
            if (menu.Focused != menu.Rows["keep"]) throw new InvalidOperationException("Incoming return request");
            Shot("e47q-answer");
            menu.ShowReturn(Screens.SettingsMenuScreen.ReturnKind.None);
            if (menu.Rows.ContainsKey("return") || menu.Shown != Screens.SettingsMenuScreen.Page.Main)
                throw new InvalidOperationException("Expired return request");
            menu.Escape();                                                      // Escape on the main page: leave (saved when live)
            if (!video || !page || !moved || !reserved || !assigned || !cleared || !resetByMouse || !main || !versions || !options.Left)
                throw new InvalidOperationException($"options: video={video} page={page} moved={moved} reserved={reserved} assigned={assigned} cleared={cleared} reset={resetByMouse} main={main} versions={versions} left={options.Left}");
            GD.Print("KUNIO SMOKE OPTIONS ok");
        }
        finally { _host.RemoveChild(options); options.QueueFree(); }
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
}
