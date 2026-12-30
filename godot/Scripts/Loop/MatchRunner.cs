using System;
using System.Linq;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Client.Debug;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Client.Video;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Simulation;
using Environment = System.Environment;

namespace Kunio.Client.Loop;

/// <summary>
/// Runs a match in real time. The NES clock (<see cref="NesClock"/>) decides how many console frames are due; each
/// console frame shows the next frame of the PPU (<see cref="PpuFrameSource"/>), and when the frames of the last logic
/// step are used up Core runs the next step (the original main loop 07:C478 waits for its NMIs the same way).
/// With a palette the screen shows the PPU frames; without one (ROM mode, or a pack without <c>palette/nes.pal</c>)
/// it shows the RAM debug view (<see cref="DebugFrameSource"/>). Each console frame's APU writes go to the
/// <see cref="ApuPlayer"/>. The client holds no game logic.
/// <para>E11.e: with a palette the frames are the modern view (<c>ModernView</c>): 416 × 234 for the 16:9 setting, which
/// is also the match's visibility rule, or 256 × 240 for 4:3; the texture takes that size.</para>
/// <para>MatchDisplay owns the picture, fill border and viewport layout across the introduction and match.</para>
/// </summary>
public partial class MatchRunner : Node
{
    private StepTrace? _trace;
    private CallbackProfile? _timing;
    private MatchDisplay _display = null!;

    private readonly NesClock _clock = new();
    private readonly byte[] _pads = new byte[4];
    private readonly byte[] _humanPads = new byte[HumanControl.Humans];       // E6.h: the steps' bytes by human number (extended line-ups)
    private readonly byte[] _classicPads = new byte[PadBindings.Pads];
    private byte[]? _localHumans;                                             // E6.h: the human of each local pad
    private BotPads? _botPads;
    private PadReader _reader = null!;
    private int _smokePlayer = -1, _smokeStartX, _smokeRightPolls;
    private PpuFrameSource? _match;
    private bool _versus;                                                     // E14.m: the versus screen runs before the match
    private Kunio.Client.Ui.VersusArt? _versusArt;                            // E18.o: the hack's presentation screen over it
    private long _versusFrames;                                               // E18.o: frames of the versus screen shown so far
    private KickoffWarmup? _warmup;
    private static bool s_fieldOpened;
    private bool _startupLog, _firstFrame;
    private ClassicViewRule? _view;
    private ClientSettings _settings = null!;
    private NesPalette? _palette;
    private AutoPads? _auto;
    private ApuPlayer? _audio;
    private readonly System.Collections.Generic.List<int> _writes = new();
    private bool _audioReported;
    private Label _status = null!;
    private long _elapsedUsec, _nextStatus;
    private ulong _readyAt;
    private bool _fixedRate;
    private string? _stopped;

    internal bool CanReturn => !_versus && _stopped == null && _match != null && !MatchRules.IsOver(_match.Ram);

    internal void StopForReturn()
    {
        _stopped = "cancelled";
        _warmup?.Cancel();
        _match?.Dispose();
        _match = null;
    }
    private MatchProfile? _profile;

    public override void _Input(InputEvent e)
    {
        _trace?.Event(e);
        _reader?.OnMatchInput(e, PadBindings.Pads);
        if (EditorTest.Active && e is InputEventKey { Pressed: true, Keycode: Key.F10 }) GetTree().Quit();
    }

    public override void _Ready()
    {
        ulong entered = Time.GetTicksUsec();
        _status = GetNode<Label>("%Status");
        Kunio.Client.Audio.MenuMusic.Stop();                                    // E14.o: the match plays its own (the kickoff starts $055A)
        var screen = GetNode<TextureRect>("%Screen");
        byte[]? chr = KunioSession.Chr;
        if (KunioSession.Prg is null || chr is null || (!KunioSession.PowerOn && KunioSession.StartState is null))
        {
            Stop(ClientText.For(new SettingsStore().Load())["match.no_data"]);
            return;
        }
        ClientSettings settings = new SettingsStore().Load(out var inputConfig);
        if (KunioSession.Coach != null)
        {
            // Use the same visibility rule as training without changing the saved options.
            _status.AddThemeConstantOverride("outline_size", 4);
            _status.AddThemeColorOverride("font_outline_color", Colors.Black);
            settings.Screen = ScreenFormat.Wide;
            settings.GoalReplays = false;
            if (KunioSession.Config is { } practice)
            {
                settings.SimulationFps = practice.SimulationFps;
                settings.ShotRule = practice.ShotRule;
                settings.SkillRule = practice.SkillRule;
            }
        }
        if (KunioSession.SmokeMatchSeconds > 0 && Environment.GetEnvironmentVariable("KUNIO_SMOKE_SMOOTH_MOTION") == "1")
            settings.SmoothMotion = true;
        if (KunioSession.SmokeMatchSeconds > 0 && int.TryParse(Environment.GetEnvironmentVariable("KUNIO_SMOKE_MATCH_FPS"), out int fps)
            && MatchRate.IsValid(fps)) settings.SimulationFps = fps;
        _trace = StepTrace.Open("offline", settings.SimulationFps);
        _timing = CallbackProfile.Open("offline", settings.SimulationFps);
        if (_trace != null && KunioSession.SmokeMatchSeconds > 0) StepTrace.CheckDisplay(KunioSession.Prg, chr);
        if (KunioSession.SmokeScreen is { } smokeScreen) settings.Screen = smokeScreen;
        // The input smoke presses the default Right key, so it must not depend on the player's own bindings (E4.9).
        _reader = new PadReader(KunioSession.SmokeInput ? PadBindings.Defaults() : PadBindings.FromConfig(inputConfig)) { FollowSaved = !KunioSession.SmokeInput };
        _reader.ConfigureMatch(settings.TapBuffer, settings.SmoothMotion);
        _reader.IgnoreHeld();                                                   // Start or A of the screen that started the match
        if (KunioSession.Palette is { } palette) _palette = new NesPalette(palette);
        // The screen format is the match's visibility rule (E11.g): it is fixed for the match. Without a palette the RAM
        // debug view is shown, at 256 × 240.
        ClassicViewRule? view = _palette == null ? null : settings.Screen switch
        {
            ScreenFormat.Wide => ClassicViewRule.Wide,
            ScreenFormat.Fill => ClassicViewRule.Fill,
            _ => ClassicViewRule.Classic,
        };
        _view = view;
        // E19.c: the match config carries the rule (netplay shares it); the setting decides it when the match starts.
        if (view is { } rule && KunioSession.Config is { } started && started.ViewRule != rule)
            KunioSession.Config = Kunio.Client.Ui.Screens.MatchConfigs.With(started, viewRule: rule);
        // E23: the super shot rule of the settings, also fixed when the match starts.
        if (KunioSession.Config is { } configured && configured.ShotRule != settings.ShotRule)
            KunioSession.Config = Kunio.Client.Ui.Screens.MatchConfigs.With(configured, shotRule: settings.ShotRule);
        // E32.f: the skill rule of the settings, the same way.
        if (KunioSession.Config is { } skilled && (skilled.SkillRule != settings.SkillRule || skilled.GoalReplays != settings.GoalReplays ||
            skilled.ReplaySeconds != settings.ReplaySeconds || skilled.ReplaySlowdown != settings.ReplaySlowdown))
            KunioSession.Config = Kunio.Client.Ui.Screens.MatchConfigs.With(skilled, skillRule: settings.SkillRule, goalReplays: settings.GoalReplays,
                replaySeconds: settings.ReplaySeconds, replaySlowdown: settings.ReplaySlowdown);
        if (KunioSession.HeldMatch == null && KunioSession.Config is { } match && match.SimulationFps != settings.SimulationFps)
            KunioSession.Config = Kunio.Client.Ui.Screens.MatchConfigs.With(match, simulationFps: settings.SimulationFps);
        if (KunioSession.Restarting && KunioSession.OpeningConfig is { } original)
        {
            KunioSession.Restarting = false;
            KunioSession.Config = original;
            _view = view = original.ViewRule;
        }
        _settings = settings;
        if (KunioSession.HeldMatch is { } held)
        {
            // E14.n: back from the locker room at half time: the same match, its break ended by the locker room.
            _match = held;
            _match.SmoothCamera = settings.SmoothCamera;
            _match.SmoothMotion = settings.SmoothMotion;
            if (held.Hud is { } hud) hud.ShowCommentator = settings.Commentator;
            KunioSession.HeldMatch = null;
        }
        else if (!KunioSession.PowerOn && KunioSession.VersusState is { } versus)
        {
            // E14.m: the original's versus screen first (its own RAM, the menu's sound and pads); the match follows from StartState.
            _versus = true;
            _match = new PpuFrameSource(KunioSession.Prg, chr, versus, view);
            if (_palette != null && KunioSession.Config is { } versusConfig)
                _versusArt = Kunio.Client.Ui.VersusArt.Create(KunioSession.SpriteImage, versusConfig, ClientText.For(settings), ClientText.Font());
        }
        else OpenMatch();
        _display = new MatchDisplay(screen, settings, _match, _palette, SmokeWindow());
        if (s_shotsDir != null) _display.TileChanged += SaveBorderPreview;
        if (_display.Fill && KunioSession.SmokeMatchSeconds > 0) LogCanvas();
        SettingsOverlay.Applied += ApplyLocalOptions;
        _audio = new ApuPlayer { Name = "Audio", Log = Array.IndexOf(OS.GetCmdlineUserArgs(), "--audio-log") >= 0 };
        // Headless smoke runs have no audio device: the synth runs and counts, nothing is played.
        _audio.Init(KunioSession.Prg, KunioSession.Content, settings.MasterVolume, DisplayServer.GetName() != "headless", _match.Sound);
        _match.ObserveAudio(_audio.Mix);
        _audio.Mix.MatchKey = () => Ui.Screens.LockerRoomView.TrackForMatch();
        AddChild(_audio);
        _startupLog = Array.IndexOf(OS.GetCmdlineUserArgs(), "--startup-log") >= 0;
        if (_startupLog) GD.Print($"KUNIO STARTUP versus={_versus} setupMs={(Time.GetTicksUsec() - entered) / 1000}");
        if (KunioSession.SmokePerf) _profile = new MatchProfile();
        if (KunioSession.SmokeSkipSteps > 0)
        {
            // Fast-forward with the test input generator, so the game itself reaches a kickoff setup (which draws the
            // field and fades the palette in): a capture state has the RAM but no VRAM or palette.
            var skipPads = new AutoPads(12345);
            try
            {
                long startBytes = _profile == null ? 0 : GC.GetAllocatedBytesForCurrentThread();
                int peak = 0;
                for (int i = 0; i < KunioSession.SmokeSkipSteps; i++)
                {
                    skipPads.Next(_pads);
                    peak = Math.Max(peak, _match.FastForwardStep(StepPads(), _writes));
                }
                _match.DropQueued(_writes);
                if (_profile != null)
                    GD.Print($"KUNIO SMOKE SKIP steps={KunioSession.SmokeSkipSteps} peak={peak} writes={_writes.Count} allocatedBytes={GC.GetAllocatedBytesForCurrentThread() - startBytes}");
                _audio.Apply(_writes);
                Array.Clear(_pads);
            }
            catch (NotSupportedException e) { Stop(CoreStopped(e)); return; }
        }
        if (KunioSession.PowerOn)
        {
            var warmPads = new AutoPads(12345);
            PpuFrameSource.WarmUp(KunioSession.Prg, chr, view, 2600, p => warmPads.Next(p), KunioSession.SmokePerf);
        }
        if (KunioSession.SmokeAutoplay || KunioSession.Coach is { Autoplay: true, Replay: null }) _auto = new AutoPads(54321);
        if (KunioSession.SmokeInput)
        {
            // Synthetic Right on pad 0's default key: the same path as a real key press (event -> PadReader -> Core).
            Godot.Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Right, Keycode = Key.Right, Pressed = true });
            var opening = _match.ReadState();
            _smokePlayer = opening.AssignedObject(0);
            if (_smokePlayer < 12) _smokeStartX = opening.Object(_smokePlayer).X;
        }
        _elapsedUsec = 0;
        // Godot consumes --fixed-fps before exposing OS.GetCmdlineArgs().
        _fixedRate = !string.IsNullOrEmpty(Engine.GetWriteMoviePath()) ||
            Environment.GetCommandLineArgs().TakeWhile(arg => arg != "--" && arg != "++").Contains("--fixed-fps");
        _readyAt = Time.GetTicksUsec();
    }

    /// <summary>E22.f: Godot frames this runner has processed (the smoke checks a pause stops them).</summary>
    public long Ticks { get; private set; }

    internal bool BlankFrame { get; private set; } = true;

    public override void _Process(double delta)
    {
        Ticks++;
        if (_match is null || _stopped is not null) return;
        // Godot's frame delta: the measured frame time when playing, exactly 1/fps in Movie Maker mode (--write-movie).
        long micros = (long)(delta * 1_000_000);
        _timing?.Begin(micros, _match.Steps, _match.BreakHeld);
        ulong t0 = Time.GetTicksUsec();
        if (Ticks == 1)
        {
            long sinceReady = (long)(t0 - _readyAt);
            long initial = NesClock.FirstLocalInterval(micros, sinceReady, _fixedRate);
            if (_startupLog) GD.Print($"KUNIO STARTUP deltaUs={micros} sinceReadyUs={sinceReady} firstIntervalUs={initial} fixed={_fixedRate}");
            micros = initial;
        }
        _elapsedUsec += micros;
        var profile = _elapsedUsec > 1_000_000 ? _profile : null;
        profile?.BeginFrame();
        // Let the first versus frames settle. A quick skip must never block on preparation.
        if (_versus && !s_fieldOpened && _warmup == null && _versusFrames >= 90 && _view is { } view
            && KunioSession.StartState is { } start && KunioSession.Config is { } kickoff)
        {
            _warmup = new KickoffWarmup();
            _warmup.Start(KunioSession.Prg!, KunioSession.Chr!, start, view, kickoff,
                KunioSession.StartTeams, KunioSession.StartHumans, _settings);
        }
        int previousDrops = _clock.Dropped;
        int frames = _clock.Advance(micros);
        if (_startupLog && previousDrops != _clock.Dropped)
            GD.Print($"KUNIO CLOCK atMs={_elapsedUsec / 1000} deltaUs={micros} dropped={_clock.Dropped - previousDrops}");
        if (_display.Fill && SmokeWindow() is { } size) _display.SetWindowOverride(size);
        _reader.Sample();
        long stepsBefore = _match.Steps;
        ulong wait = 0;                                                         // time blocked on the step's worker (E11.f)
        _timing?.Mark(CallbackProfile.Phase.Input);
        try
        {
            for (int i = 0; i < frames; i++)
            {
                ulong w0 = Time.GetTicksUsec();
                profile?.Wait.Start();
                while (!_match.WaitFrame())
                {
                    if (KunioSession.Career is { } career && career.LeaveField(_match.Ram))
                    {
                        KunioSession.HeldCareerObserver = _match.LeaveCareer(career.HalfTime);
                        _stopped = "career";
                        GetTree().ChangeSceneToFile(Kunio.Client.Ui.Screens.CareerView.ScenePath);
                        return;
                    }
                    if (_match.BreakHeld)
                    {
                        if (KunioSession.Coach is { } coach) coach.EndBreak(_match, KunioSession.Config!);
                        else
                        {
                            if (_botPads != null)
                            {
                                KunioSession.Config = _botPads.Break(KunioSession.Config!, _match.Ram);
                                _botPads = null;
                            }
                            if (_match.Rules?.LocalCpuVsCpu != true) { HoldBreak(); return; }
                            Kunio.Client.Ui.Screens.LockerRoomView.EndBreak(_match, KunioSession.Config!);
                        }
                    }
                    // E14.o: the versus screen is over: no further step of its state (it would run the original's 02/04 menu, whose
                    // data a pack may not hold); the frames already taken are shown and the locker room or the match follows.
                    if (_versus && MatchStarter.VersusOver(_match.Ram)) { EndVersus(); return; }
                    // E8.g: the match ended in the last step: the results now, before another step (several run in one host frame).
                    if (!_versus && KunioSession.Config is { } ended && MatchRules.IsOver(_match.Ram)) { Finish(ended); return; }
                    if (_auto != null) _auto.Next(_pads); else _reader.Read(_pads, _match.Paused);
                    if (_auto != null && s_shotsDir != null && _match.ReadState() is { Screen: 0, Subscreen: 0x08 or 0x0C or 0x0A }) Array.Clear(_pads);   // E18.r, E22.b
                    if ((_pads[0] & PadBits.Right) != 0) _smokeRightPolls++;
                    _match.Begin(StepPads(), _elapsedUsec, profile);
                    _trace?.BeginOfflineStep(_match.Steps - 1, _pads[0], stepsBefore);
                }
                profile?.Wait.Stop();
                wait += Time.GetTicksUsec() - w0;
                _timing?.Mark(CallbackProfile.Phase.Draw);
                _trace?.Queue(_match.Queued);
                if (_match.ConsumeFrame(_writes) && _versus) _versusFrames++;
                profile?.Audio.Start();
                _audio!.PushFrame(_writes);
                profile?.Audio.Stop();
                _timing?.Mark(CallbackProfile.Phase.Audio);
                if (KunioSession.SmokeMatchSeconds > 0 && !_audioReported && _audio.Frames == 60)
                {
                    _audioReported = true;
                    if (EditorTest.Active) GD.Print($"EDITOR TEST NSF playing={_audio.Mix.Playing} stands={_audio.Mix.Supporters != null}");
                    GD.Print($"KUNIO SMOKE AUDIO samples={_audio.Samples} frames={_audio.Frames} writes={_audio.Writes} " +
                        $"peak={_audio.Peak:F3} dmc_missing={_audio.DmcMissing}");
                    _timing?.Mark(CallbackProfile.Phase.Smoke);
                }
            }
        }
        catch (NotSupportedException e)
        {
            Stop(CoreStopped(e));
            return;
        }
        catch (System.IO.InvalidDataException e) when (KunioSession.Coach != null)
        {
            Stop(e.Message);
            return;
        }
        ulong u0 = Time.GetTicksUsec();
        var buffer = _display.Buffer;
        int previousWidth = buffer.CanvasWidth, previousHeight = buffer.CanvasHeight;
        bool presented = _display.Present(versus: _versus ? _versusArt : null, versusFrame: _versusFrames - 1, profile: profile);
        _timing?.Mark(CallbackProfile.Phase.Present);
        if (presented)
        {
            BlankFrame = _display.Blank;
            if (KunioSession.SmokeMatchSeconds > 0 && (previousWidth != buffer.CanvasWidth || previousHeight != buffer.CanvasHeight))
                LogCanvas();
            SmokeShot();
            ScoreboardShot();
            _trace?.Upload(_match, _elapsedUsec);
            _timing?.Mark(CallbackProfile.Phase.Smoke);
        }
        ulong upload = Time.GetTicksUsec() - u0;
        ulong work = Time.GetTicksUsec() - t0;
        if (_startupLog && !_firstFrame && frames > 0)
        {
            _firstFrame = true;
            GD.Print($"KUNIO STARTUP versus={_versus} firstUs={work} waitUs={wait} uploadUs={upload}");
        }
        profile?.EndFrame(_match, _elapsedUsec, frames, stepsBefore, work, wait, upload);
        // --audio-log also reports host frames that took long (work) or came late (delta): E4.11.
        if (_audio!.Log && (work > 8000 || micros > 25000))
        {
            var sample = _match.ReadState();
            GD.Print($"KUNIO HITCH t={_elapsedUsec / 1000} delta={micros / 1000.0:F1} work={work / 1000.0:F1} frames={frames} steps={_match.Steps - stepsBefore} queued={_match.Queued} screen={sample.Screen:X2}/{sample.Subscreen:X2} pause={sample.Flags >> 7}");
        }
        // The diagnostic label and OS window title do not need a native update on every video frame.
        if (_elapsedUsec >= _nextStatus)
        {
            _nextStatus = _elapsedUsec + 250_000;
            var sample = _match.ReadState();
            if (KunioSession.Coach is { } challenge)
            {
                _status.Text = challenge.Replay != null ? challenge.Title :
                    sample.Subscreen == 1 && (sample.Flags & 1) != 0 && sample.LastOwner == 0 ? challenge.KickoffHint : "";
                GetWindow().Title = "Kunio — " + challenge.Title;
            }
            else
            {
                string text = $"step {_match.Steps}  screen {sample.Screen}/{sample.Subscreen:X2}  dropped frames {_clock.Dropped}" +
                    $"  audio drops {_audio!.DroppedFrames}/{_audio.Underruns}" +
                    (_palette == null ? "  (debug view: no palette in the content pack)" : "");
                _status.Text = text;
                GetWindow().Title = "Kunio — " + text;
            }
        }
        _timing?.End(CallbackProfile.Phase.Ui);
        if (KunioSession.SmokeMatchSeconds > 0 && _elapsedUsec >= (long)(KunioSession.SmokeMatchSeconds * 1e6)) SmokeEnd();
        else if (_versus) { if (MatchStarter.VersusOver(_match.Ram)) EndVersus(); }
        else if (KunioSession.Config is { } config && MatchRules.IsOver(_match.Ram)) Finish(config);
    }

    private (int Width, int Height)? SmokeWindow() =>
        KunioSession.SmokeWindows is { Length: > 0 } windows
            ? windows[(int)Math.Min(_elapsedUsec / 1_000_000, windows.Length - 1)] : null;

    private void LogCanvas() =>
        GD.Print($"KUNIO SMOKE CANVAS {_display.Buffer.CanvasWidth}x{_display.Buffer.CanvasHeight}");

    private void SmokeEnd()
    {
        PpuFrameSource match = _match!;
        var buffer = _display.Buffer;
        var (_, _, width, height) = buffer.Content;
        byte[] rgb = buffer.Rgb;
        double seconds = _elapsedUsec / 1e6;
        long steps = match.Steps - KunioSession.SmokeSkipSteps;
        if (KunioSession.SmokeInput)
        {
            int x = _smokePlayer < 12 ? match.ReadState().Object(_smokePlayer).X : -1;
            bool ok = _smokePlayer < 12 && _smokeRightPolls == steps && x > _smokeStartX;
            GD.Print($"KUNIO SMOKE INPUT pad0 object {_smokePlayer} x {_smokeStartX} -> {x}, Right in {_smokeRightPolls}/{steps} polls: {(ok ? "OK" : "FAILED")}");
            if (!ok) { GetTree().Quit(1); return; }
        }
        if (_palette != null)
        {
            int nonBlack = 0;
            var colours = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < rgb.Length; i += 3)
            {
                if ((rgb[i] | rgb[i + 1] | rgb[i + 2]) != 0) nonBlack++;
                colours.Add(rgb[i] << 16 | rgb[i + 1] << 8 | rgb[i + 2]);
            }
            GD.Print($"KUNIO SMOKE PPU nonblack={nonBlack} colours={colours.Count} frames={match.Frames} size={(_display.Fill ? $"{buffer.CanvasWidth}x{buffer.CanvasHeight} picture={width}x{height}" : $"{width}x{height}")}");
        }
        GD.Print($"KUNIO SMOKE AUDIO END frames={_audio!.Frames} samples={_audio.Samples} dropped={_audio.DroppedFrames} refills={_audio.Refills} " +
            $"underruns={_audio.Underruns} dmc_missing={_audio.DmcMissing}");
        if (_profile != null)
        {
            match.FinishProfile();
            _profile.Report(width, height);
        }
        if (KunioSession.SmokePerf && KunioSession.PowerOn)
        {
            // After the measurement, so that it does not warm up the JIT for it.
            var checkPads = new AutoPads(54321);
            string? difference = PpuFrameSource.SelfCheck(KunioSession.Prg!, KunioSession.Chr!, _palette == null ? null : match.ViewRule, 2600, p => checkPads.Next(p), out int matchSteps);
            if (difference == null && matchSteps < 300) difference = $"only {matchSteps} match steps compared";
            GD.Print($"KUNIO SMOKE WORKER {(difference == null ? $"OK: 2600 steps equal, {matchSteps} in play" : "FAILED: " + difference)}");
            if (difference != null) { GetTree().Quit(1); return; }
        }
        var final = match.ReadState();
        GD.Print($"KUNIO SMOKE MATCH steps={steps} seconds={seconds:F2} rate={steps / seconds:F1}/s dropped={_clock.Dropped} screen={final.Screen:X2}/{final.Subscreen:X2}");
        GetTree().Quit(0);
    }

    private void ApplyLocalOptions(ClientSettings settings)
    {
        _reader.ConfigureMatch(settings.TapBuffer, settings.SmoothMotion);
        _settings.SmoothMotion = settings.SmoothMotion;
        if (_match != null) _match.SmoothMotion = settings.SmoothMotion;
        _settings.SmoothCamera = settings.SmoothCamera;
        if (_match != null) _match.SmoothCamera = settings.SmoothCamera;
        _settings.Commentator = settings.Commentator;
        if (_match?.Hud is { } hud) hud.ShowCommentator = settings.Commentator;
    }

    public override void _ExitTree()
    {
        if (_timing != null) GD.Print(_timing.Report());
        _trace?.Report(_clock.Dropped, _match == null ? 0 : _match.Queued + _match.WaitingForDisplay);
        SettingsOverlay.Applied -= ApplyLocalOptions;
        _warmup?.Cancel();
        _display?.Dispose();
        _match?.Dispose();
    }

    // E16.c: KUNIO_MATCH_SHOTS="steps,steps,..." with KUNIO_SCREENSHOTS saves the match frame after those steps (the first match only).
    private static readonly System.Collections.Generic.Queue<long> s_shots = new(
        (System.Environment.GetEnvironmentVariable("KUNIO_MATCH_SHOTS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).ToList());

    private void SaveBorderPreview()
    {
        if (s_shotsDir is not { } dir) return;
        System.IO.Directory.CreateDirectory(dir);
        var buffer = _display.Buffer;
        _display.SavePreview(System.IO.Path.Combine(dir, $"e19j-frame-{buffer.CanvasWidth}x{buffer.CanvasHeight}.png"));
    }

    private void SmokeShot()
    {
        if (s_shots.Count == 0 || _match == null || _match.Steps < s_shots.Peek()) return;
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is not { } dir) return;
        System.IO.Directory.CreateDirectory(dir);
        long shot = s_shots.Dequeue();
        _display.Picture.SavePng(System.IO.Path.Combine(dir, $"e16c-match-{shot}.png"));
        var buffer = _display.Buffer;
        _display.SavePreview(System.IO.Path.Combine(dir, $"e19h-fill-{shot}-{buffer.CanvasWidth}x{buffer.CanvasHeight}.png"));
    }

    // E18.r: with KUNIO_SCREENSHOTS the score screens 00/08 (half time), 00/0C (a tie), 00/05 (a goal) and 00/0A (the victory) are saved once each, 60 shown frames after they
    // open (faded in, the text drawn; they fade out before they end): flow-match-0008.png, flow-match-000C.png. The autoplay's A/B would
    // close them at once, so its pads stay empty there.
    private static readonly System.Collections.Generic.HashSet<int> s_scoreboards = new();
    private static readonly string? s_shotsDir = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
    private int _scoreboard = -1, _scoreboardFrames;

    private void ScoreboardShot()
    {
        if (_match == null || s_shotsDir is not { } dir) return;
        var sample = _match.ReadState();
        int screen = sample.Screen << 8 | sample.Subscreen;
        if (screen != _scoreboard) { _scoreboard = screen; _scoreboardFrames = 0; }
        // E22.b: also the goal screen 00/05 and the victory scene 00/0A (T358 draws both anew: E22.c, E22.d).
        ++_scoreboardFrames;
        if (screen == 0x000A && _scoreboardFrames % 40 == 0 && _scoreboardFrames <= 400)   // E22.b: the victory scene moves: a shot every 40 frames
        {
            System.IO.Directory.CreateDirectory(dir);
            _display.Picture.SavePng(System.IO.Path.Combine(dir, $"flow-match-000A-{_scoreboardFrames:D3}.png"));
            return;
        }
        if (screen == 0x0003 && (sample.Flags & 0x02) != 0 && _scoreboardFrames == 12 && s_scoreboards.Add(0x0103))   // 12 shown: sub-screen 3 is short
        {
            System.IO.Directory.CreateDirectory(dir);                       // E22.c: the GOAL! band after a goal
            _display.Picture.SavePng(System.IO.Path.Combine(dir, "flow-match-0003-goal.png"));
            return;
        }
        if (screen is not (0x0008 or 0x000C or 0x0005) || _scoreboardFrames != 60 || !s_scoreboards.Add(screen)) return;
        System.IO.Directory.CreateDirectory(dir);
        _display.Picture.SavePng(System.IO.Path.Combine(dir, $"flow-match-{screen:X4}.png"));
        GD.Print($"KUNIO FLOW shot scoreboard {screen >> 8:X2}/{screen & 0xFF:X2} at step {_match.Steps}");
    }

    // The match's frame source with its rules and HUD (E14.e, E14.f).
    // The local pads, or with an extended line-up the twelve bytes by human number (LocalHumans: the humans in number order).
    private byte[] StepPads()
    {
        if (_match?.Humans == null)
        {
            if (_versus || KunioSession.Career != null ||
                KunioSession.Config is not { Mode: MatchMode.Minibattle, HostTeam: 1 } swapped) return _pads;
            _localHumans ??= LocalHumans.Map(swapped) ?? new byte[PadBindings.Pads];
            LocalHumans.ClassicPads(_pads, _localHumans, KunioSession.PadHumans, _classicPads);
            return _classicPads;
        }
        if (KunioSession.Coach is { } coach)
        {
            coach.Play(_match, _humanPads, _pads[0]);
            return _humanPads;
        }
        if (_match.Rules is { UsesBotPads: true } rules)
        {
            var setup = KunioSession.Config!;
            _localHumans ??= LocalHumans.Map(setup) ?? new byte[4];
            LocalHumans.Spread(_pads, _localHumans, _humanPads);
            _botPads ??= new BotPads(setup, _match.Teams!, _match.Ram);
            _botPads.Play(rules, _match.Ram, _match.Humans, _humanPads, _match.Paused);
            // Only spectators may skip the goal sequence. Never pass their inputs to the field.
            if (rules.LocalCpuVsCpu && (_match.ReadState().Subscreen is 3 or 5 || _match.PlayingReplay))
                for (int pad = 0; pad < _pads.Length; pad++)
                    _humanPads[pad] = (byte)(_pads[pad] & (PadBits.A | PadBits.Start));
            return _humanPads;
        }
        if (_match.Rules?.LocalCpuVsCpu == true)
        {
            // No assigned players. Keep the four independent edges in the unused input records.
            for (int pad = 0; pad < _pads.Length; pad++)
                _humanPads[pad] = (byte)(_pads[pad] & (PadBits.A | PadBits.Start));
            return _humanPads;
        }
        _localHumans ??= KunioSession.Config is { } config ? LocalHumans.Map(config) ?? new byte[4] : new byte[4];
        LocalHumans.Spread(_pads, _localHumans, _humanPads);
        return _humanPads;
    }

    private static Series? s_recordedSeries;
    private static Guid s_seriesId;

    internal static void ObserveCareer(PpuFrameSource field, ClassicCareer career, ClientSettings settings,
        string directory, IMatchObserver? held)
    {
        if (held != null) { field.ObserveCareer(held); return; }
        try
        {
            var registry = KunioSession.Content?.Teams ?? Kunio.Game.Content.TeamFiles.TeamRegistry.Build(
                KunioSession.Prg!, "classic", []);
            var config = new MatchConfig(career.Humans, 0, team0: Teams.Japan1, team1: career.Team(career.Playing));
            var names = Enumerable.Range(0, 13).Select(i => $"P{i}").ToArray();
            field.ObserveCareer(new Kunio.Game.Content.Statistics.MatchReferee(directory, registry,
                ClientText.For(settings), config, [-1, -1], names, Guid.NewGuid(), career.Count + 1, career: true));
        }
        catch (Exception e) { GD.PrintErr($"Career referee unavailable: {e.Message}"); }
    }

    private void ObserveOffline(MatchConfig config)
    {
        if (KunioSession.Coach != null || EditorTest.Active || config.Mode == MatchMode.PenaltyTraining || KunioSession.SmokeMatchSeconds > 0) return;
        var series = Kunio.Client.Ui.Screens.TeamSelectView.Series;
        if (series == null || series != s_recordedSeries)
        {
            s_recordedSeries = series;
            s_seriesId = Guid.NewGuid();
        }
        try
        {
            var registry = KunioSession.Content?.Teams ?? Kunio.Game.Content.TeamFiles.TeamRegistry.Build(
                KunioSession.Prg!, "classic", []);
            var entries = registry.Entries.ToList();
            int Mod(int team) => TeamChoice.Entry(config, team) is { } entry ? entries.IndexOf(entry) : -1;
            var names = Enumerable.Range(0, 13).Select(i => $"P{i}").ToArray();
            var referee = new Kunio.Game.Content.Statistics.MatchReferee(FlowPilot.ReportDirectory ?? ProjectSettings.GlobalizePath("user://referee"),
                registry, ClientText.For(_settings), config, [Mod(0), Mod(1)], names, s_seriesId, (series?.Games ?? 0) + 1);
            _match!.Observe(referee, s_seriesId.ToString("N"), referee.MatchId);
        }
        catch (Exception e) { GD.PrintErr($"Referee unavailable: {e.Message}"); }
    }

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(_match))]
    private void OpenMatch()
    {
        if (KunioSession.Config != null) s_fieldOpened = true;
        KunioSession.OpeningConfig = KunioSession.Config;
        byte[] chr = KunioSession.Chr!;
        _match = KunioSession.PowerOn ? PpuFrameSource.PowerOn(KunioSession.Prg!, chr, _view) : new PpuFrameSource(KunioSession.Prg!, chr, KunioSession.StartState!, _view);
        _match.SmoothCamera = _settings.SmoothCamera;
        _match.SmoothMotion = _settings.SmoothMotion;
        if (KunioSession.SmokeMatchSeconds > 0)
            GD.Print($"KUNIO SMOKE MOTION offline smooth={_match.SmoothMotion} buffered={_reader.TapBuffer}");
        if (KunioSession.Career is { } career)
        {
            _match.ConfigureClassicCareer(_settings.SimulationFps, _settings.GoalReplays, _settings.ReplaySeconds, _settings.ReplaySlowdown);
            ObserveCareer(_match, career, _settings, FlowPilot.ReportDirectory ?? ProjectSettings.GlobalizePath("user://referee"),
                KunioSession.HeldCareerObserver);
            KunioSession.HeldCareerObserver = null;
            _match.Sound = KunioSession.SoundImage;
            if (_view != null && KunioSession.Palette is { } palette)
                _match.UseClassicArt(KunioSession.SpriteImage, palette, KunioSession.Stadium);
        }
        // E14.e: a match of the new menus. E14.n: its breaks wait for the human captains' half settings.
        if (KunioSession.Config is { } config)
        {
            _match.Rules = MatchRules.ForPlay(config, holdsBreaks: true);
            _match.Teams = KunioSession.StartTeams;                             // E7.j
            if (config.Mode == MatchMode.Minibattle && Kunio.Client.Ui.Screens.TeamSelectView.Series is { } series)
                HighlightSession.Local.Start(_match, _palette, series.Games + 1, _settings.SeriesHighlights);
            ObserveOffline(config);
            if (KunioSession.StartHumans is { } saved)
            {
                var humans = new HumanControl();                                // E6.h: an extended line-up steps 12 bytes by human number
                humans.Load(saved);
                _match.Humans = humans;
            }
            _match.Sound = KunioSession.SoundImage;                             // E14.h.5: T358's tunes ($055A $51-$56) can be chosen
            _match.UseDesign(StadiumChoice.Selected);
            _match.UseStadium(KunioSession.Stadium);                           // E22.c: T358's stadium screens and GOAL! band
            _match.UseBallArt(SuperBallArt.Build(KunioSession.Content?.Teams));   // E27.i: the custom supers' own ball art
            if (KunioSession.Palette is { } system && _view != null)
            {
                var matchKits = MatchKitChoice.Build(config, KunioSession.Content, KunioSession.Prg!, system);
                MatchPlayerArt.Apply(_match, config, matchKits, system);
                GD.Print($"Match kits: {MatchKitChoice.Describe(matchKits, config, KunioSession.Prg!, system)}");
            }
        }
        if (_view != null)
        {
            _match.Hud = ClientText.Hud(_settings, KunioSession.Config);        // E14.f
            if (KunioSession.Config is { } c)
            {
                KunioSession.PadHumans.AsSpan(0, 4).CopyTo(_match.Hud.PadHumans);
                _match.Hud.SetSeries(c, Kunio.Client.Ui.Screens.TeamSelectView.Series);
            }
        }
    }

    /// <summary>E14.m: the versus screen is over (its fade-out done). E14.h.1: the locker room for the human captains comes next (the match
    /// scene opens again afterwards, without the versus state); with no human team the match starts at once.</summary>
    private void EndVersus()
    {
        _warmup?.Cancel();
        if (_startupLog) GD.Print($"KUNIO STARTUP warmup={_warmup?.Result ?? "unused"}");
        _firstFrame = false;
        _match!.Dispose();
        _versus = false;
        KunioSession.VersusState = null;
        if (KunioSession.Config is { } config && Kunio.Client.Ui.Screens.LockerRoomView.Captains(config).Count > 0)
        {
            _match = null;
            _stopped = "locker room";
            Kunio.Client.Ui.Screens.LockerRoomView.Half = 1;
            Kunio.Client.Ui.Screens.LockerRoomView.Turn = 0;
            Kunio.Client.Ui.Screens.LockerRoomView.Music = 0;                   // a new match: the default tune until a captain chooses
            MatchKitChoice.Reset();                                             // E20.d: and the default kits
            Kunio.Client.Ui.Screens.TacticsView.Plans[0] = Kunio.Client.Ui.Screens.TacticsView.Plans[1] = Kunio.Client.Ui.Screens.TacticsScreen.DefaultPlan;
            GetTree().ChangeSceneToFile(Kunio.Client.Ui.Screens.LockerRoomView.ScenePath);
            return;
        }
        OpenMatch();
        _display.SwitchSource(_match);
        _reader.IgnoreHeld();                                                   // a Start that ended the screen early
        GD.Print("Versus screen over: the match starts");
    }

    /// <summary>E14.n: a break between halves is held: the locker room for the human captains, before the half <c>$0559</c> + 1; the match waits
    /// in the session (<see cref="KunioSession.HeldMatch"/>) and the locker room ends the break.</summary>
    private void HoldBreak()
    {
        PpuFrameSource match = _match!;
        match.ClearDisplay();
        _match = null;                                                          // not disposed with this scene
        _stopped = "half time";
        KunioSession.HeldMatch = match;
        Kunio.Client.Ui.Screens.LockerRoomView.Half = match.ReadState().HalfIndex + 1;
        Kunio.Client.Ui.Screens.LockerRoomView.Turn = 0;
        GD.Print($"Half time: the locker room before half {match.ReadState().HalfIndex + 1}");
        GetTree().ChangeSceneToFile(Kunio.Client.Ui.Screens.LockerRoomView.ScenePath);
    }

    /// <summary>E14.e: a match of the new menus is over: the series records the winner (the score of the left side is the host team's);
    /// E14.g: the results screen, then the team select.</summary>
    private void Finish(MatchConfig config)
    {
        if (EditorTest.Active) { GetTree().Quit(); return; }
        var board = _match!.ReadState().Scoreboard;
        int left = board.LeftBcd, right = board.RightBcd;                              // BCD: the order of the values is the order of the scores
        if (KunioSession.Coach is { } coach)
        {
            if (coach.Replay is { } replay && _match.Steps != replay.Steps)
            {
                Stop($"KUNIO COACH replay diverged at {left:X}-{right:X}, expected {replay.Steps} steps, played {_match.Steps}.");
                return;
            }
            try { coach.SaveChallenge(_match, config); }
            catch (Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException
                or InvalidOperationException or NotSupportedException or System.Text.Json.JsonException)
            {
                Stop("KUNIO COACH record failed: " + e.Message);
                return;
            }
            _stopped = "over";
            GD.Print($"KUNIO COACH final {left:X}-{right:X} {coach.Title} steps={_match.Steps}");
            if (coach.Autoplay) GetTree().Quit();
            else ResetKey.Instance!.Reset();
            return;
        }
        int engineWinner = left > right ? 0 : right > left ? 1 : -1;
        int winner = engineWinner < 0 ? -1 : engineWinner == 0 ? config.HostTeam : config.HostTeam ^ 1;
        var goals = new int[2];
        goals[config.HostTeam] = board.Goals(0);
        goals[config.HostTeam ^ 1] = board.Goals(1);
        Kunio.Client.Ui.Screens.TeamSelectView.Series?.FinishGame(winner);
        GD.Print($"Match over: {left:X}-{right:X}, winner team {winner + 1}");
        _stopped = "over";
        // E14.g: the results between games, then the next pick.
        Kunio.Client.Ui.Screens.ResultsView.Last = (config, goals, winner);
        Kunio.Client.Ui.Screens.ResultsView.Recording = _match.Recording;
        GetTree().ChangeSceneToFile(Kunio.Client.Ui.Screens.ResultsView.ScenePath);
    }

    private string CoreStopped(NotSupportedException e) =>
        ClientText.For(_settings ?? new SettingsStore().Load()).Format("match.core_stopped", _match!.Steps, e.Message);   // E15.c

    private void Stop(string message)
    {
        BlankFrame = false;
        _stopped = message;
        _status.Text = message;
        GD.PrintErr(message);
        if (KunioSession.SmokeMatchSeconds > 0 || KunioSession.Coach?.Autoplay == true) { GD.PrintErr("KUNIO SMOKE MATCH FAILED: " + message); GetTree().Quit(1); }
    }
}
