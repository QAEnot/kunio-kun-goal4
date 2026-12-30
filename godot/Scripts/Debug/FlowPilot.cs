using System.Collections.Generic;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using BotSpeed = Kunio.Game.Core.Flow.BotSpeed;

namespace Kunio.Client.Debug;

/// <summary>
/// E14.g smoke (<c>--smoke-flow</c>): drives the new menus through a whole game with synthetic presses, as a player would: the main menu
/// (1 against CPU), team select, settings, weather, the versus screen, the locker room before each half (В игру), the match (random pads,
/// <see cref="AutoPads"/>), the results. It lives on the scene tree's root, so it survives the scene changes; it prints the screens it saw
/// and quits with 0 when the results screen shows, 1 on a timeout.
/// E18.b (<c>--smoke-shots</c> with <c>KUNIO_SCREENSHOTS</c>): saves every screen it visits (<c>flow-NN-Scene[-pK].png</c>, the first
/// visit of a scene before each of its first presses, every locker room once) and opens the locker room's sub-screens on the first visit.
/// E22.g (<c>--smoke-reset</c>): Ctrl+R (a real key event) on the first team select and 3 s into the first match; each must open the
/// boot menu (the pilot chooses Game and Minibattle) with the menus' state cleared, and the game goes on from there;
/// the result line gets <c>resets=menu,match</c>.
/// </summary>
public partial class FlowPilot : Node
{
    private const int Every = 8;                                                // Godot frames between presses
    private const double TimeoutSeconds = 900;                                  // real time

    private readonly List<string> _seen = new();
    private readonly byte[] _pads = new byte[PadBindings.Pads];
    private ulong _start;
    private long _frame;
    private int _press;
    private int _shots;
    private readonly HashSet<string> _shot = new();
    private readonly Queue<LockerRoomScreen.Item> _tour = new();

    /// <summary>E22.g: Ctrl+R from a menu and from a match on the way.</summary>
    public static bool Resets { get; set; }

    /// <summary>E22.f: Esc on the main menu and 2 s into the first match: the settings open over them (the menu and the offline match
    /// paused, the match's runner not processed), Esc again closes them and the game goes on.</summary>
    public static bool Escapes { get; set; }

    // E22.f: 0 menu Esc to do, 1 open wait, 2 close wait, 3 match Esc to do, 4 open wait, 5 close wait, 6 done.
    private int _esc, _escFrames;
    private long _escTicks;
    private readonly List<string> _escs = new();

    // E22.g: 0 menu reset to do, 1 waiting for the boot menu, 2 match reset to do, 3 waiting for the boot menu, 4 done.
    private int _reset;
    private long _matchFrames;
    private readonly bool _checkReturn = System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_RETURN") == "1";
    private readonly bool _rematch = System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_REMATCH") == "1";
    private Game.Core.Flow.MatchConfig? _original;
    private int _returns;
    private readonly bool _endSeries = System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_END_SERIES") == "1";
    private (string Series, string Match)? _finished;
    private bool _expectSelection;

    // Run once during play and once with the match held in the half-time locker room.
    private bool CheckReturn(Node scene)
    {
        if (_expectSelection)
        {
            if (_rematch)
            {
                if (scene is not Kunio.Client.Loop.MatchRunner || TeamSelectView.Series?.Games != 0 ||
                    !ReferenceEquals(_original, KunioSession.Config) || KunioSession.HeldMatch != null || GetTree().Paused)
                {
                    GD.PrintErr($"KUNIO SMOKE FLOW FAILED restart {_returns}, scene {scene.Name}");
                    GetTree().Quit(1);
                }
                else GD.Print($"KUNIO SMOKE MATCH RETURN restart {_returns} ok");
                _expectSelection = false;
                return true;
            }
            if (scene is not TeamSelectView { Screen: TeamSelectScreen { Autoban: false } } ||
                TeamSelectView.Series is not { Games: 0 } series || series.Pick(0) >= 0 || series.Pick(1) >= 0 ||
                KunioSession.HeldMatch != null || GetTree().Paused)
            {
                GD.PrintErr($"KUNIO SMOKE FLOW FAILED: return {_returns}, scene {scene.Name}");
                GetTree().Quit(1);
            }
            else GD.Print($"KUNIO SMOKE MATCH RETURN {_returns} ok");
            _expectSelection = false;
            return true;
        }
        if (_returns == 0 && scene is Kunio.Client.Loop.MatchRunner { CanReturn: true, Ticks: > 32 } ||
            _returns == 1 && scene is LockerRoomView && KunioSession.HeldMatch != null)
        {
            var overlay = SettingsOverlay.Instance!;
            overlay.Open();
            var view = overlay.View!;
            view.Live = false;
            _original ??= KunioSession.OpeningConfig;
            if (!view.Menu.Rows.TryGetValue(_rematch ? "rematch" : "return", out var action) || !action.Activate() ||
                !view.Menu.Rows["confirm"].Activate())
            {
                GD.PrintErr("KUNIO SMOKE FLOW FAILED: cannot cancel");
                GetTree().Quit(1);
            }
            _expectSelection = true;
            _returns++;
            return true;
        }
        return false;
    }
    private int _transitionFrames;
    private readonly List<string> _resets = new();
    private Game.Core.Flow.MatchConfig? _flowConfig;
    // KUNIO_FLOW_CPU=1 or 2 selects the Prime team for a spectator match against R5.
    private readonly string? _cpu = System.Environment.GetEnvironmentVariable("KUNIO_FLOW_CPU");
    private bool Duel => _cpu is "1" or "2";
    private BotSpeed First => _cpu == "1" ? BotSpeed.Prime : BotSpeed.R5;
    private BotSpeed Second => _cpu == "1" ? BotSpeed.R5 : BotSpeed.Prime;
    private readonly Game.Core.Flow.BotSpeed? _botLevel =
        System.Environment.GetEnvironmentVariable("KUNIO_FLOW_R5") == "1" ? Game.Core.Flow.BotSpeed.R5 :
        System.Environment.GetEnvironmentVariable("KUNIO_FLOW_PRIME") == "1" ? Game.Core.Flow.BotSpeed.Prime : null;

    /// <summary>E18.b: shots of every screen and a tour of the locker room's sub-screens.</summary>
    public static bool Shots { get; set; }

    private static string? ShotDir => System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
    internal static string? ReportDirectory { get; private set; }

    // The locker room's left column: Тактика, Игроки, В игру and E20.d's Форма (the first locker room only: the tour starts with it).
    private static bool LeftColumn(int item) => item < 3 || item == (int)LockerRoomScreen.Item.Kit;

    public override void _Ready()
    {
        if (ShotDir is { } dir) ReportDirectory = System.IO.Path.Combine(dir, "referee");
        _start = Time.GetTicksMsec();
        if (_endSeries) MainMenuView.WinTarget = 5;
        _flowConfig = MainMenuView.Chosen;
        if (Shots) foreach (var item in new[] { LockerRoomScreen.Item.Kit, LockerRoomScreen.Item.Tactics, LockerRoomScreen.Item.Weather, LockerRoomScreen.Item.Info, LockerRoomScreen.Item.Music }) _tour.Enqueue(item);
    }

    public override void _Process(double delta)
    {
        Node? scene = GetTree().CurrentScene;
        if (scene == null) return;
        if (scene is RomPicker { Intro: { } introView }) scene = introView;
        string name = scene.Name;
        if (_seen.Count == 0 || _seen[^1] != name)
        {
            _seen.Add(name); _press = 0; _windowShotAt = _godotFrames + 20; GD.Print($"KUNIO FLOW screen {name}");
            if (Resets && _reset is 1 or 3)
            {
                // E22.g: the reset's next screen is the boot menu (E25.y), and the menus start afresh.
                bool clean = Kunio.Client.Boot.KunioSession.Config == null && MainMenuView.Chosen == null && TeamSelectView.Series == null;
                if (scene is not RomPicker || !clean)
                {
                    GD.PrintErr($"KUNIO SMOKE FLOW FAILED: reset {_reset / 2} opened {name}, state cleared {clean}; screens {string.Join(" > ", _seen)}");
                    GetTree().Quit(1);
                    return;
                }
                _resets.Add(_reset == 1 ? "menu" : "match");
                MainMenuView.Chosen = _flowConfig;                              // the run's own menu choice (1 against CPU) again
                _reset++;
            }
        }
        if ((_checkReturn || _rematch) && CheckReturn(scene)) return;
        if (Resets && ResetNow(scene)) return;
        if (Escapes && EscapeNow(scene)) return;
        if (GetTree().Paused) return;                                           // E22.f: the pilot runs while paused for the checks only
        if (Video.SceneTransition.Showing) _transitionFrames++;
        WindowShot(name);
        int rooms = 0;
        for (int i = 1; i < _seen.Count; i++) if (_seen[i] == "LockerRoom" && _seen[i - 1] != "LockerRoom") rooms++;
        if (rooms > 8)
        {
            GD.PrintErr($"KUNIO SMOKE FLOW FAILED: {rooms} locker rooms (a loop); screens {string.Join(" > ", _seen)}");
            GetTree().Quit(1);
            return;
        }
        if ((Time.GetTicksMsec() - _start) / 1000.0 > TimeoutSeconds)
        {
            GD.PrintErr($"KUNIO SMOKE FLOW FAILED: timeout; screens {string.Join(" > ", _seen)}");
            GetTree().Quit(1);
            return;
        }
        if (_endSeries && _finished != null && scene is Kunio.Client.Loop.MatchRunner { CanReturn: true, Ticks: > 32 })
        {
            var overlay = SettingsOverlay.Instance!;
            overlay.Open();
            var options = overlay.View!;
            options.Live = false;
            void Shot(string file)
            {
                if (ShotDir == null) return;
                options.Redraw();
                options.SavePng(System.IO.Path.Combine(ShotDir, file));
            }
            Shot("e47u-menu.png");
            bool opened = options.Menu.Rows.TryGetValue("endSeries", out var action) && action.Activate() &&
                options.Menu.Focused == options.Menu.Rows["keep"];
            Shot("e47u-confirm.png");
            if (!opened || !options.Menu.Rows["confirm"].Activate())
            {
                GD.PrintErr("KUNIO SMOKE FLOW FAILED: missing early finish confirmation");
                GetTree().Quit(1);
            }
            return;
        }
        if (scene is ResultsView results)
        {
            var screen = (ResultsScreen)results.Screen;
            if (_endSeries && _finished == null)
            {
                _finished = ResultsView.Recording;
                if (_finished == null || screen.Leaders != null)
                {
                    GD.PrintErr("KUNIO SMOKE FLOW FAILED: missing first result");
                    GetTree().Quit(1);
                }
                else
                {
                    if (ShotDir != null)
                    {
                        results.Redraw();
                        results.SavePng(System.IO.Path.Combine(ShotDir, "e47u-result.png"));
                    }
                    screen.Update([PadBits.B, 0, 0, 0]);
                    var overlay = SettingsOverlay.Instance?.View;
                    if (overlay != null) overlay.Live = false;
                    var choice = overlay?.Menu;
                    if (choice == null || choice.Rows.ContainsKey("rematch") || !choice.Rows["keep"].Activate() ||
                        SettingsOverlay.IsOpen || ResultsView.EndedEarly)
                    {
                        GD.PrintErr("KUNIO SMOKE FLOW FAILED: cannot decline early finish");
                        GetTree().Quit(1);
                    }
                    else screen.Update([PadBits.A, 0, 0, 0]);
                }
                return;
            }
            (Game.Core.Flow.MatchConfig config, int[] goals, int winner) = ResultsView.Last!.Value;
            bool opening = KunioSession.Content?.IntroImage != null
                ? _seen is ["Intro", "Boot", "MainMenu", ..] && _seen.LastIndexOf("Intro") == 0
                : _seen is ["Boot", "MainMenu", ..] && !_seen.Contains("Intro");
            bool flow = opening && _seen.Contains("TeamSelect") && _seen.Contains("MatchSettings") && _seen.Contains("Weather") && _seen.Contains("MatchRunner");
            int lockers = 0;
            for (int i = 1; i < _seen.Count; i++) if (_seen[i] == "LockerRoom" && _seen[i - 1] != "LockerRoom") lockers++;
            bool transitions = _transitionFrames > 0 && !Video.SceneTransition.Showing;
            GD.Print($"KUNIO SMOKE TRANSITIONS frames={_transitionFrames} cleared={!Video.SceneTransition.Showing}");
            bool ok = flow && transitions && (Duel ? lockers == 0 : lockers >= 2) && screen.Winner == winner && (!Resets || _reset == 4) && (!Escapes || _esc == 6);
            if (_checkReturn || _rematch) ok &= _returns == 2 && TeamSelectView.Series?.Games == 1;
            if (_endSeries)
            {
                ok &= screen.EndedEarly && TeamSelectView.Series?.Games == 1 && screen.Leaders is { Games: 1 } &&
                    _finished is { } last && ResultsView.Recording == last && !GetTree().Paused && KunioSession.HeldMatch == null &&
                    StatisticsView.Archive(last.Series) is [var entry] && entry.Report.MatchId == last.Match;
                GD.Print($"KUNIO SMOKE END SERIES local games={screen.Leaders?.Games} ok={ok}");
            }
            if (Duel)
            {
                ok &= config.CpuDuel && config.BotSpeed == First && config.BotSpeed1 == Second;
                GD.Print($"KUNIO SMOKE CPU vs CPU {config.BotSpeed} vs {config.BotSpeed1}");
            }
            else if (_botLevel.HasValue)
            {
                ok &= config.BotSpeed == _botLevel.Value;
                GD.Print($"KUNIO SMOKE bot level {config.BotSpeed}");
            }
            if (winner >= 0 && MainMenuView.WinTarget == 1)
            {
                ok &= screen.Leaders is { Games: 1 };
                if (System.Environment.GetEnvironmentVariable("KUNIO_REPLAY_TEST") == "1")
                {
                    int recorded = Video.HighlightSession.Local.Available?.Count ?? 0;
                    int expected = results.Settings.SeriesHighlights ? goals[0] + goals[1] : 0;
                    ok &= recorded == expected;
                    GD.Print($"KUNIO SMOKE REPLAY highlights in final results {recorded}/{expected}");
                }
                GD.Print($"KUNIO SMOKE MINIBATTLE games={screen.Leaders?.Games}");
            }
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } shots)
            {
                System.IO.Directory.CreateDirectory(shots);
                results.Redraw();
                results.SavePng(System.IO.Path.Combine(shots, "e14g-results.png"));
                screen.Update([PadBits.Select, 0, 0, 0]);
                if (results.GetChild(-1) is StatisticsView stats && stats.Screen is StatisticsScreen { Current: StatisticsScreen.Page.Match })
                {
                    stats.Redraw();
                    stats.SavePng(System.IO.Path.Combine(shots, "e33-results.png"));
                    GD.Print("KUNIO SMOKE MATCH ARCHIVE ok");
                }
                else { GD.PrintErr("Missing match archive"); ok = false; }
                if (Shots) results.SavePng(System.IO.Path.Combine(shots, $"flow-{_shots++:D2}-{name}.png"));
            }
            string resets = (Resets ? $" resets={string.Join(",", _resets)}" : "") + (Escapes ? $" esc={string.Join(",", _escs)}" : "");
            GD.Print($"KUNIO SMOKE FLOW {(ok ? "ok" : "FAILED")}: {goals[0]}-{goals[1]}, winner {winner + 1}, locker rooms {lockers}{resets}; screens {string.Join(" > ", _seen)}");
            GetTree().Quit(ok ? 0 : 1);
            return;
        }
        UiScreenView? shown = scene as UiScreenView ?? (scene as RomPicker)?.BootMenu;
        if (shown is not { } view || ++_frame % Every != 0) return;
        if (view.Screen is IntroScreen intro)                                   // E18.q: the logo on white, then the story page with the monk
        {
            if (intro.Frame is >= 100 and < 140 && _shot.Add("IntroLogo") && Shots && ShotDir is { } logoDir)
            {
                System.IO.Directory.CreateDirectory(logoDir);
                view.Redraw();
                view.SavePng(System.IO.Path.Combine(logoDir, $"flow-{_shots++:D2}-IntroLogo.png"));
            }
            if (intro.Frame < 400 || intro.PressedAt >= 0) return;
        }
        Shot(view, name);
        if (Duel && view.Screen is MainMenuScreen menu)
        {
            Press(view, menu.Team1 == MainMenuScreen.Cpu ? PadBits.Start : PadBits.Left);
            _press++;
            return;
        }
        if (Duel && view.Screen is MatchSettingsScreen duel)
        {
            var cfg = duel.ToConfig();
            Press(view, duel.Focused == duel.Team1Bots ? (cfg.BotSpeed == First ? PadBits.Down : PadBits.Left) :
                duel.Focused == duel.Team2Bots ? (cfg.BotSpeed1 == Second ? PadBits.Start : PadBits.Left) : PadBits.Down);
            _press++;
            return;
        }
        if (_botLevel.HasValue && view.Screen is MatchSettingsScreen settings)
        {
            Press(view, settings.Focused != settings.BotRow ? PadBits.Down :
                settings.ToConfig().BotSpeed == _botLevel.Value ? PadBits.Start : PadBits.Right);
            return;
        }
        if (view is LockerRoomView && _tour.Count > 0 && view.Screen is LockerRoomScreen locker)
        {
            // E18.b: walk the cursor to the next sub-screen (Down within a column, Right across) and open it.
            int target = (int)_tour.Peek();
            if (locker.Cursor == target) { _tour.Dequeue(); Press(view, PadBits.A); }
            else Press(view, LeftColumn(locker.Cursor) == LeftColumn(target) ? PadBits.Down : PadBits.Right);
            _press++;
            return;
        }
        if (view is TeamSelectView && view.Screen is TeamSelectScreen { Autoban: false } select && Teams() is { } teams && TeamSelectView.Series is { } series)
        {
            // KUNIO_FLOW_TEAMS="a,b": pick these teams (T358 ids) for sides 0 and 1 (E16.c screenshots), then start.
            // E20.i: a side choosing its kit takes it as it is (A).
            if (select.StageOf(0) is TeamSelectScreen.KitStage.Field or TeamSelectScreen.KitStage.Keeper
                || select.StageOf(1) is TeamSelectScreen.KitStage.Field or TeamSelectScreen.KitStage.Keeper) { Press(view, PadBits.A); return; }
            int side = series.Pick(0) < 0 ? 0 : series.Pick(1) < 0 ? 1 : -1;
            Press(view, side < 0 ? PadBits.Start : select.Under(side) != teams[side] ? PadBits.Down : PadBits.A);
            return;
        }
        // The press of this screen: the locker room B (the cursor on В игру) then A; elsewhere A then Start (team select picks with A,
        // the settings advance with A and end with Start).
        byte bits = view is LockerRoomView ? (_press % 2 == 0 ? PadBits.B : PadBits.A)
            : view is TacticsView or ForecastView or InformationView or MusicView or KitView ? PadBits.B
            : _press % 2 == 0 ? PadBits.A : PadBits.Start;
        _press++;
        Press(view, bits);
    }

    // A press and its release (the release keeps the key from staying held for the pads that poll it).
    private static void Escape(Key key = Key.Escape)
    {
        Godot.Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        Godot.Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
    }

    // E22.f: Esc (a real key event, SettingsOverlay) on the main menu and in the first match; true while the pilot leaves the game alone.
    // E25.aa: on the main menu F1 opens the settings (Esc is B in the menus); Esc closes them.
    private bool EscapeNow(Node scene)
    {
        var overlay = Kunio.Client.Boot.SettingsOverlay.Instance;
        bool open = Kunio.Client.Boot.SettingsOverlay.IsOpen, paused = GetTree().Paused;
        long ticks = scene is Kunio.Client.Loop.MatchRunner runner ? runner.Ticks : -1;
        void Fail(string why)
        {
            GD.PrintErr($"KUNIO SMOKE FLOW FAILED: esc {_esc}: {why} on {scene.Name}");
            GetTree().Quit(1);
        }
        switch (_esc)
        {
            case 0 or 3:
                if (_esc == 0 ? scene is not MainMenuView || _press < 1 : scene.Name != "MatchRunner" || ++_escFrames < 120) return false;
                GD.Print($"KUNIO FLOW Esc on {scene.Name}");
                _esc++; _escFrames = 0;
                Escape(_esc == 1 ? Key.F1 : Key.Escape);
                return true;
            case 1 or 4:
                if (!open) { if (++_escFrames > 10) Fail("the settings did not open"); return true; }
                if (_escFrames >= 0) { _escFrames = -1; _escTicks = ticks; return true; }
                if (--_escFrames > -20) return true;                            // 20 frames with the settings open
                if (!paused) { Fail("not paused"); return true; }
                if (ticks != _escTicks) { Fail($"the match ran {ticks - _escTicks} frames"); return true; }
                if (ShotDir is { } dir && overlay?.View is { } view)
                {
                    System.IO.Directory.CreateDirectory(dir);
                    view.Redraw();
                    view.SavePng(System.IO.Path.Combine(dir, $"e22f-esc-{(_esc == 1 ? "menu" : "match")}.png"));
                }
                _esc++; _escFrames = 0;
                Escape();
                return true;
            case 2 or 5:
                if (open || paused) { if (++_escFrames > 10) Fail("the settings did not close"); return true; }
                _escs.Add(_esc == 2 ? "menu" : "match");
                _esc++; _escFrames = 0;
                return false;
            default:
                return false;
        }
    }

    // E22.g: Ctrl+R as a key event (ResetKey's _Input) after two presses on the first team select, and 3 s into the first match.
    private bool ResetNow(Node scene)
    {
        if (scene.Name == "MatchRunner") _matchFrames++; else _matchFrames = 0;
        bool due = _reset == 0 && scene is TeamSelectView && _press >= 2 || _reset == 2 && _matchFrames >= 180;
        if (!due) return false;
        _reset++;
        GD.Print($"KUNIO FLOW Ctrl+R on {scene.Name}");
        Godot.Input.ParseInputEvent(new InputEventKey { Keycode = Key.R, PhysicalKeycode = Key.R, CtrlPressed = true, Pressed = true });
        return true;
    }

    // E22.a (KUNIO_WINDOW_SHOTS=<dir>, a real window): the whole window, 20 frames after each new scene and every 4 s of a match,
    // to check what fills the window around the picture.
    private long _godotFrames, _windowShotAt = -1;
    private int _windowShots;

    private void WindowShot(string name)
    {
        _godotFrames++;
        if (System.Environment.GetEnvironmentVariable("KUNIO_WINDOW_SHOTS") is not { } dir || DisplayServer.GetName() == "headless") return;
        if (name == "MatchRunner" && _godotFrames % 240 == 0) _windowShotAt = _godotFrames;
        if (_godotFrames != _windowShotAt && !(Video.SceneTransition.Showing && _shot.Add("Transition-" + name))) return;
        System.IO.Directory.CreateDirectory(dir);
        GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"window-{_windowShots++:D2}-{name}.png"));
    }

    private void Shot(UiScreenView view, string name)
    {
        if (!Shots || ShotDir is not { } dir) return;
        bool first = _seen.IndexOf(name) == _seen.Count - 1;                    // the first visit of this scene
        string key = name == "LockerRoom" ? $"{name}{_seen.Count}" : name;
        if (!(first && _press < 6) && !(name == "LockerRoom" && _shot.Add(key))) return;
        System.IO.Directory.CreateDirectory(dir);
        view.Redraw();
        view.SavePng(System.IO.Path.Combine(dir, $"flow-{_shots++:D2}-{name}-p{_press}.png"));
    }

    private void Press(UiScreenView view, byte bits)
    {
        _pads[0] = bits;
        view.Screen.Update(_pads);
        _pads[0] = 0;
        view.Screen.Update(_pads);
    }

    private static int[]? Teams() =>
        System.Environment.GetEnvironmentVariable("KUNIO_FLOW_TEAMS") is { } v && v.Split(',') is { Length: 2 } p
            && int.TryParse(p[0], out int a) && int.TryParse(p[1], out int b) ? new[] { a, b } : null;
}
