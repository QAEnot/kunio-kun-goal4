using System;
using System.Linq;
using Environment = System.Environment;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Client.Debug;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Client.Video;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Loop;

// E42.h. Optional aggregate runner diagnostics. An upload is not a physical display refresh.
internal sealed class StepTrace
{
    private readonly string _mode;
    private readonly int[] _age = new int[1001];
    private long _last = -1;
    private int _steps, _samples, _edges, _queuedPeak, _uploads, _unique, _drops, _events, _bursts, _replays, _holds;
    private int _lastQueue, _oldQueue, _oldDrops;
    private byte _previous;
    private (int Raw, int Shown)? _camera;
    private int _pans, _rawMoves, _shownMoves, _adjusted;
    private readonly bool _verbose = Environment.GetEnvironmentVariable("KUNIO_STEP_TRACE") == "verbose";

    private StepTrace(string mode, int fps) => _mode = $"{mode} fps={fps}";
    public static StepTrace? Open(string mode, int fps) =>
        Environment.GetEnvironmentVariable("KUNIO_STEP_TRACE") is "1" or "verbose" ? new StepTrace(mode, fps) : null;

    // Two newly computed steps in one callback, a spare callback, then overload.
    // Compare each NMI's sound writes and each uploaded picture with direct consumption.
    public static void CheckDisplay(ClassicPrgRom rom, byte[] chr)
    {
        foreach (int fps in new[] { 20, 30, 60 })
        {
            var config = new MatchConfig(1, 0, simulationFps: fps);
            var start = MatchStarter.Start(config, rom, 7);
            PpuFrameSource Source() => new(rom, chr, start.Ram, ClassicViewRule.Wide) { Rules = new MatchRules(config, false) };
            using var direct = Source();
            using var staged = Source();
            var pads = new byte[4];
            var a = new System.Collections.Generic.List<int>();
            var b = new System.Collections.Generic.List<int>();
            byte[] expected = [], actual = [], colours = new byte[PpuFrameSource.ExtraColours];
            byte[] Run(int step)
            {
                direct.Step(pads);
                staged.Begin(pads, step);
                while (direct.TryTake(ref expected, a, null))
                    if (!staged.WaitFrame() || !staged.ConsumeFrame(b) || !a.SequenceEqual(b))
                        throw new InvalidOperationException($"Step display audio mismatch at {fps}/{step}");
                if (staged.WaitFrame()) throw new InvalidOperationException("Extra console frame");
                return (byte[])expected.Clone();
            }
            void Show(int step, byte[] picture)
            {
                if (!staged.PresentFrame(ref actual, colours) || staged.PresentedStep != step || !actual.AsSpan().SequenceEqual(picture))
                    throw new InvalidOperationException($"Step display mismatch at {fps}/{step}");
            }
            int i = 0;
            do
            {
                Show(i, Run(i));
                if (++i > 120) throw new InvalidOperationException("No field frames");
            } while (!direct.TakenField);
            if (staged.PresentFrame(ref actual, colours)) throw new InvalidOperationException("Repeated display");
            var first = Run(i);
            var next = Run(i + 1);
            Show(i, first);
            Show(i + 1, next);
            Run(i + 2);
            Run(i + 3);
            Show(i + 4, Run(i + 4));
            Run(i + 5);
            Show(i + 6, Run(i + 6)); // sustained overload always picks the newest
            Show(i + 7, Run(i + 7));
            if (staged.PresentFrame(ref actual, colours)) throw new InvalidOperationException("Repeated display");

            // A network stall with no spare clock ticks. Check each surviving
            // picture and the entire stream of writes against direct consumption.
            int oldDrops = 0, newDrops = 0;
            int nextStep = i + 8;
            direct.SmoothMotion = staged.SmoothMotion = true;
            var expectedWrites = new System.Collections.Generic.List<int>();
            var actualWrites = new System.Collections.Generic.List<int>();
            for (int due = 1; due <= NesClock.MaxFramesPerAdvance; due++)
            {
                var pictures = new System.Collections.Generic.List<(long Step, byte[] Pixels)>();
                while (pictures.Count < 7)
                {
                    int step = nextStep++;
                    direct.Step(pads);
                    staged.Step(pads, step, 0);
                    while (direct.TryTake(ref expected, a, null))
                    {
                        expectedWrites.AddRange(a);
                        pictures.Add((step, (byte[])expected.Clone()));
                    }
                }
                if (staged.TrimNetworkBurst(0, b) != 0) throw new InvalidOperationException("Trimmed on idle tick");
                oldDrops += pictures.Count - 3;
                newDrops += staged.TrimNetworkBurst(due, b);
                if (staged.Queued != due + 2) throw new InvalidOperationException("Network frame budget");
                var mask = new bool[pictures.Count];
                NetFrameQueue.Select(pictures.Select(p => p.Step).ToArray(), staged.PresentedStep, staged.Queued, mask);
                for (int k = 0; k < mask.Length; k++)
                {
                    if (!mask[k]) continue;
                    if (!staged.ConsumeFrame(b)) throw new InvalidOperationException("Missing network frame");
                    actualWrites.AddRange(b);
                    Show((int)pictures[k].Step, pictures[k].Pixels);
                }
                if (!actualWrites.SequenceEqual(expectedWrites) || staged.Queued != 0)
                    throw new InvalidOperationException($"Network catch-up audio mismatch at {fps}/{due}");
            }
            GD.Print($"KUNIO NETWORK QUEUE fps={fps} dropped={oldDrops}->{newDrops} writes={actualWrites.Count}");

            // Match NetMatchRunner: the clock can consume several frames before
            // a single presentation. A one-second stall caps at four ticks.
            int burstSteps = fps == 20 ? 3 : fps == 30 ? 4 : 7;
            int firstStep = nextStep;
            for (int n = 0; n < burstSteps; n++)
            {
                direct.Step(pads);
                staged.Step(pads, nextStep++, 0);
                while (direct.TryTake(ref expected, a, null)) expectedWrites.AddRange(a);
            }
            var clock = new NesClock();
            var seen = new System.Collections.Generic.List<long>();
            foreach (long elapsed in new long[] { 1_000_000, 16_667, 16_667, 0 })
            {
                int due = clock.Advance(elapsed);
                int dropped = staged.TrimNetworkBurst(due, b);
                for (int n = 0; n < due && staged.ConsumeFrame(b); n++) actualWrites.AddRange(b);
                if (staged.PresentFrame(ref actual, colours, recovering: dropped != 0)) seen.Add(staged.PresentedStep - firstStep);
                if (staged.Queued > 2) throw new InvalidOperationException("Network stall backlog");
            }
            GD.Print($"KUNIO GROUPED BURST fps={fps} steps={string.Join(",", seen)}");
            if (clock.Dropped != 56 || !seen.SequenceEqual(new long[] { burstSteps - 3, burstSteps - 2, burstSteps - 1 }) ||
                staged.Queued + staged.WaitingForDisplay != 0 || !actualWrites.SequenceEqual(expectedWrites))
                throw new InvalidOperationException($"Grouped network recovery at {fps} Hz showed {string.Join(",", seen)}");
        }
        QueueRecoverySmoke.Check(rom, chr);
        GD.Print("KUNIO STEP DISPLAY 20/30/60 OK");
    }

    public void Event(InputEvent e)
    {
        if (e is InputEventKey { Echo: false } or InputEventJoypadButton or InputEventJoypadMotion) _events++;
    }

    public void Sample(long step, byte pad)
    {
        _samples++;
        if ((pad & ~_previous) != 0) _edges++;
        _previous = pad;
        if (_verbose) GD.Print($"KUNIO SAMPLE step={step} pad={pad:X2} events={_events}");
    }

    public void BeginOfflineStep(long step, byte pad, long first)
    {
        Sample(step, pad);
        _steps++;
        if (step == first + 1) _bursts++;
    }

    public void Advance(int count, int replays, int holds)
    {
        _steps += count;
        if (count > 1) _bursts++;
        _replays = replays;
        _holds = holds;
    }

    public void Queue(int count) => _queuedPeak = Math.Max(_queuedPeak, count);
    // Trace only. Replay the old 6 -> 3 threshold with the same arrivals and
    // clock ticks. It needs a separate backlog after the first different trim.
    public void NetworkQueue(int retained, int due, int dropped)
    {
        _drops += dropped;
        _oldQueue += retained + dropped - _lastQueue;
        if (due > 0 && _oldQueue > 6)
        {
            _oldDrops += _oldQueue - 3;
            _oldQueue = 3;
        }
        _oldQueue = Math.Max(0, _oldQueue - due);
        _lastQueue = Math.Max(0, retained - due);
    }

    public void Upload(PpuFrameSource source, long now)
    {
        long step = source.PresentedStep, at = source.StepStartedAt;
        if (source.CameraX is { } current)
        {
            _pans++;
            if (current.Raw != current.Shown) _adjusted++;
            if (_camera is { } previous)
            {
                if (previous.Raw != current.Raw) _rawMoves++;
                if (previous.Shown != current.Shown) _shownMoves++;
            }
        }
        _camera = source.CameraX;
        _uploads++;
        if (step <= _last) return;
        _last = step;
        _unique++;
        int age = (int)Math.Clamp((now - at) / 1000, 0, _age.Length - 1);
        _age[age]++;
        if (_verbose) GD.Print($"KUNIO UPLOAD step={step} queuedMs={age}");
    }

    private int Percentile(int p)
    {
        int n = 0;
        for (int i = 0; i < _age.Length; i++)
            if ((n += _age[i]) * 100 >= p * _unique) return i;
        return 0;
    }

    public void Report(int clockDrops, int remaining) =>
        GD.Print($"KUNIO STEP TRACE {_mode} steps={_steps} samples={_samples} edges={_edges} events={_events} bursts={_bursts} " +
            $"replayed={_replays} held={_holds} uploads={_uploads} unique={_unique} unseen={_steps - _unique} " +
            $"queueMax={_queuedPeak} remaining={remaining} dropped={_drops} clockDrops={clockDrops} ageMs={Percentile(50)}/{Percentile(95)} " +
            $"field={_pans} cameraX={_rawMoves}/{_shownMoves} adjusted={_adjusted} legacyDrops={_oldDrops}");
}

/// <summary>
/// Runs a match in real time. The NES clock (<see cref="NesClock"/>) decides how many console frames are due; each
/// console frame shows the next frame of the PPU (<see cref="PpuFrameSource"/>), and when the frames of the last logic
/// step are used up Core runs the next step (the original main loop 07:C478 waits for its NMIs the same way).
/// With a palette the screen shows the PPU frames; without one (ROM mode, or a pack without <c>palette/nes.pal</c>)
/// it shows the RAM debug view (<see cref="DebugFrameSource"/>). Each console frame's APU writes go to the
/// <see cref="ApuPlayer"/>. The client holds no game logic.
/// <para>E11.e: with a palette the frames are the modern view (<c>ModernView</c>): 416 × 234 for the 16:9 setting, which
/// is also the match's visibility rule, or 256 × 240 for 4:3; the texture takes that size.</para>
/// <para>E19.g: the fill setting makes a Fill match. Its canvas follows the window (<see cref="VideoApplier.FillScale"/>): every host
/// frame sets the canvas for the window's size, and a frame of a new size makes a new texture. The frame (border) is painted
/// black outside the drawn rectangle until E19.h gives it art.</para>
/// </summary>
public partial class MatchRunner : Node
{
    private StepTrace? _trace;
    private int _width = 256, _height = 240;

    private readonly NesClock _clock = new();
    private readonly byte[] _pads = new byte[4];
    private readonly byte[] _humanPads = new byte[HumanControl.Humans];       // E6.h: the steps' bytes by human number (extended line-ups)
    private byte[]? _localHumans;                                             // E6.h: the human of each local pad
    private byte[] _rgb = new byte[256 * 240 * 3];
    private byte[] _indices = new byte[256 * 240];
    private readonly byte[] _colours = new byte[PpuFrameSource.ExtraColours];   // E16.c: RGB of the indices 64-255 of the last frame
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
    private bool _fill;                                                       // E19.g: a fill canvas that follows the window
    private ColorRect? _backdrop;
    private Kunio.Client.Video.FillFrame? _frame;
    private Rect2I _content;                                                  // E19.h: the picture's part of the fill canvas
    private int _canvasWidth, _canvasHeight;                                  // E19.h: the fill canvas of the last frame shown
    private TextureRect _screen = null!;
    private ClientSettings _settings = null!;
    private NesPalette? _palette;
    private readonly DebugFrameSource _debug = new();
    private AutoPads? _auto;
    private ApuPlayer? _audio;
    private readonly System.Collections.Generic.List<int> _writes = new();
    private bool _audioReported;
    private ImageTexture? _texture;
    private Image? _image;
    private Label _status = null!;
    private long _elapsedUsec, _nextStatus;
    private bool _shown;
    private string? _stopped;
    private ulong _perfMax, _perfTotal;
    private long _perfFrames, _perfOver, _perfMaxAt, _perfMaxSteps;
    private string _perfMaxScreen = "";
    private int _perfGcFrames, _perfGcSlow;
    private double _perfGcMs;
    private ulong _perfUpload, _perfUploadMax, _perfWait, _perfWaitMax;      // E19.i: frame upload (RGB, frame, texture) and worker wait
    private ulong _upload;
    private readonly long[] _perfWeather = new long[7];
    private readonly ulong[] _perfWeatherMax = new ulong[7];
    private readonly int[] _perfHistogram = new int[6];                       // < 2, 4, 8, 16, 32, more ms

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
        var screen = _screen = GetNode<TextureRect>("%Screen");
        byte[]? chr = KunioSession.Chr;
        if (KunioSession.Prg is null || chr is null || (!KunioSession.PowerOn && KunioSession.StartState is null))
        {
            Stop(ClientText.For(new SettingsStore().Load())["match.no_data"]);
            return;
        }
        ClientSettings settings = new SettingsStore().Load(out var inputConfig);
        if (KunioSession.SmokeMatchSeconds > 0 && Environment.GetEnvironmentVariable("KUNIO_SMOKE_SMOOTH_MOTION") == "1")
            settings.SmoothMotion = true;
        if (KunioSession.SmokeMatchSeconds > 0 && int.TryParse(Environment.GetEnvironmentVariable("KUNIO_SMOKE_MATCH_FPS"), out int fps)
            && MatchRate.IsValid(fps)) settings.SimulationFps = fps;
        _trace = StepTrace.Open("offline", settings.SimulationFps);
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
        if (KunioSession.Config is { } skilled && (skilled.SkillRule != settings.SkillRule || skilled.GoalReplays != settings.GoalReplays))
            KunioSession.Config = Kunio.Client.Ui.Screens.MatchConfigs.With(skilled, skillRule: settings.SkillRule, goalReplays: settings.GoalReplays);
        if (KunioSession.HeldMatch == null && KunioSession.Config is { } match && match.SimulationFps != settings.SimulationFps)
            KunioSession.Config = Kunio.Client.Ui.Screens.MatchConfigs.With(match, simulationFps: settings.SimulationFps);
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
        _fill = _palette != null && _match!.ViewRule == ClassicViewRule.Fill;  // a held match keeps the rule it started with
        if (_fill)
        {
            FollowWindow();
            // E19.h: the frame is its own node behind the picture; the picture is only the drawn rectangle.
            var frame = new Kunio.Client.Video.FillFrame();
            screen.GetParent().AddChild(frame);
            screen.GetParent().MoveChild(frame, screen.GetIndex());
            _canvasWidth = _match!.Width;
            _canvasHeight = _match.Height;
            _content = new Rect2I(0, 0, _canvasWidth, _canvasHeight);
            screen.SetMeta(VideoApplier.FillMeta, _content);
        }
        _width = _match!.Width;
        _height = _match.Height;
        if (_fill && KunioSession.SmokeMatchSeconds > 0) GD.Print($"KUNIO SMOKE CANVAS {_width}x{_height}");
        _rgb = new byte[_width * _height * 3];
        _indices = new byte[_width * _height];
        _image = Image.CreateEmpty(_width, _height, false, Image.Format.Rgb8);
        _texture = ImageTexture.CreateFromImage(_image);
        screen.Texture = _texture;
        VideoApplier.Attach(settings, screen);                                  // E4.7.b; the layout uses the texture size
        SettingsOverlay.Applied += ApplyLocalOptions;
        _backdrop = Kunio.Client.Video.Backdrop.Create(screen.GetParent());      // E22.a: bars in the screen's background colour
        _frame = screen.GetParent().GetNodeOrNull<Kunio.Client.Video.FillFrame>(Kunio.Client.Video.FillFrame.NodeName);
        _audio = new ApuPlayer { Name = "Audio", Log = Array.IndexOf(OS.GetCmdlineUserArgs(), "--audio-log") >= 0 };
        // Headless smoke runs have no audio device: the synth runs and counts, nothing is played.
        _audio.Init(KunioSession.Prg, KunioSession.Content, settings.MasterVolume, DisplayServer.GetName() != "headless", _match.Sound);
        _match.ObserveAudio(_audio.Mix);
        _audio.Mix.MatchKey = () => Ui.Screens.LockerRoomView.TrackForMatch();
        AddChild(_audio);
        _startupLog = Array.IndexOf(OS.GetCmdlineUserArgs(), "--startup-log") >= 0;
        if (_startupLog) GD.Print($"KUNIO STARTUP versus={_versus} setupMs={(Time.GetTicksUsec() - entered) / 1000}");
        if (KunioSession.SmokeSkipSteps > 0)
        {
            // Fast-forward with the test input generator, so the game itself reaches a kickoff setup (which draws the
            // field and fades the palette in): a capture state has the RAM but no VRAM or palette.
            var skipPads = new AutoPads(12345);
            try
            {
                for (int i = 0; i < KunioSession.SmokeSkipSteps; i++) { skipPads.Next(_pads); _match.Step(StepPads()); }
                _match.DropQueued(_writes);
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
        if (KunioSession.SmokeAutoplay) _auto = new AutoPads(54321);
        if (KunioSession.SmokeInput)
        {
            // Synthetic Right on pad 0's default key: the same path as a real key press (event -> PadReader -> Core).
            Godot.Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Right, Keycode = Key.Right, Pressed = true });
            _smokePlayer = _match.Ram[0x568];
            if (_smokePlayer < 12) _smokeStartX = _match.Ram[0x314 + _smokePlayer] | _match.Ram[0x327 + _smokePlayer] << 8;
        }
        _elapsedUsec = 0;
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
        ulong t0 = Time.GetTicksUsec();
        int gc0 = 0, gc1 = 0, gc2 = 0;
        TimeSpan gcPause0 = default;
        if (KunioSession.SmokePerf)
        {
            gc0 = GC.CollectionCount(0); gc1 = GC.CollectionCount(1); gc2 = GC.CollectionCount(2);
            gcPause0 = GC.GetTotalPauseDuration();
        }
        _elapsedUsec += micros;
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
        if (_fill) FollowWindow();
        _reader.Sample();
        long stepsBefore = _match.Steps;
        ulong wait = 0;                                                         // time blocked on the step's worker (E11.f)
        try
        {
            for (int i = 0; i < frames; i++)
            {
                ulong w0 = Time.GetTicksUsec();
                while (!_match.WaitFrame())
                {
                    if (KunioSession.Career is { } career && career.LeaveField(_match.Ram))
                    {
                        KunioSession.HeldCareerObserver = _match.LeaveCareer(career.HalfTime);
                        _stopped = "career";
                        GetTree().ChangeSceneToFile(Kunio.Client.Ui.Screens.CareerView.ScenePath);
                        return;
                    }
                    if (_match.BreakHeld) { HoldBreak(); return; }
                    // E14.o: the versus screen is over: no further step of its state (it would run the original's 02/04 menu, whose
                    // data a pack may not hold); the frames already taken are shown and the locker room or the match follows.
                    if (_versus && MatchStarter.VersusOver(_match.Ram)) { EndVersus(); return; }
                    // E8.g: the match ended in the last step: the results now, before another step (several run in one host frame).
                    if (!_versus && KunioSession.Config is { } ended && MatchRules.IsOver(_match.Ram)) { Finish(ended); return; }
                    if (_auto != null) _auto.Next(_pads); else _reader.Read(_pads, _match.Paused);
                    if (_auto != null && s_shotsDir != null && _match.Ram[0x58] == 0 && _match.Ram[0x59] is 0x08 or 0x0C or 0x0A) Array.Clear(_pads);   // E18.r, E22.b
                    if ((_pads[0] & PadBits.Right) != 0) _smokeRightPolls++;
                    _match.Begin(StepPads(), _elapsedUsec);
                    _trace?.BeginOfflineStep(_match.Steps - 1, _pads[0], stepsBefore);
                }
                wait += Time.GetTicksUsec() - w0;
                _trace?.Queue(_match.Queued);
                if (_match.ConsumeFrame(_writes) && _versus) _versusFrames++;
                _audio!.PushFrame(_writes);
                if (KunioSession.SmokeMatchSeconds > 0 && !_audioReported && _audio.Frames == 60)
                {
                    _audioReported = true;
                    if (EditorTest.Active) GD.Print($"EDITOR TEST NSF playing={_audio.Mix.Playing} stands={_audio.Mix.Supporters != null}");
                    GD.Print($"KUNIO SMOKE AUDIO samples={_audio.Samples} frames={_audio.Frames} writes={_audio.Writes} " +
                        $"peak={_audio.Peak:F3} dmc_missing={_audio.DmcMissing}");
                }
            }
        }
        catch (NotSupportedException e)
        {
            Stop(CoreStopped(e));
            return;
        }
        ulong u0 = Time.GetTicksUsec();
        if (_match.PresentFrame(ref _indices, _colours))
        {
            _shown = true;
            if (_palette != null)
            {
                if (_fill)
                {
                    FillToRgb(_match.TakenContent, _match.TakenWidth, _match.TakenHeight, _match.HasExtraColours);
                    _match.PaintTakenArt(_rgb, _width, _height, _match.TakenContent.X, _match.TakenContent.Y);   // E27.i
                }
                else
                {
                    Resize(_match.TakenWidth, _match.TakenHeight);
                    _palette.ToRgb(_indices.AsSpan(0, _width * _height), _rgb, _match.HasExtraColours ? _colours : null);
                    _match.PaintTakenArt(_rgb, _width, _height);                // E27.i: a custom super's own ball art
                }
                if (_versus) _versusArt?.Draw(_rgb, _width, _height, _versusFrames - 1, vehicle: false);
                // The stadium and pitch use the full picture. Only the outer window margins need a background.
                bool field = _match.TakenField;
                if (_backdrop != null)
                    _backdrop.Color = field || _match.TakenStadium ? Backdrop.Colour
                        : Backdrop.FillPillarbox(_rgb, _width, _height, presentation: _versus && _versusArt != null);
                if (_frame != null) _frame.Visible = field && FrameArt();
                if (_versus) _versusArt?.DrawVehicle(_rgb, _width, _height);      // E25.af: over the bars, which FillPillarbox has just painted
            }
            else { _debug.Step = _match.Steps; _debug.Render(_match.Ram, _rgb); }
            BlankFrame = _palette != null && SceneTransition.IsBlank(_rgb, _width, _match.TakenField);
            _image!.SetData(_width, _height, false, Image.Format.Rgb8, _rgb);
            SmokeShot();
            ScoreboardShot();
            _texture!.Update(_image);
            _trace?.Upload(_match, _elapsedUsec);
        }
        _upload = Time.GetTicksUsec() - u0;
        ulong work = Time.GetTicksUsec() - t0;
        if (_startupLog && !_firstFrame && frames > 0)
        {
            _firstFrame = true;
            GD.Print($"KUNIO STARTUP versus={_versus} firstUs={work} waitUs={wait} uploadUs={_upload}");
        }
        if (KunioSession.SmokePerf && _elapsedUsec > 1_000_000)
        {
            _perfFrames++;
            int weather = _match.Ram[0x466] & 0x7F;                             // the active effect: 1 lightning, 2 rain, 3 tornado, 4 rain/snow, 5-6
            int gcCount = GC.CollectionCount(0) - gc0 + GC.CollectionCount(1) - gc1 + GC.CollectionCount(2) - gc2;
            double gcMs = (GC.GetTotalPauseDuration() - gcPause0).TotalMilliseconds;
            if (gcCount > 0) { _perfGcFrames++; _perfGcMs += gcMs; if (work > 8000) _perfGcSlow++; }
            _perfTotal += work;
            _perfUpload += _upload; if (_upload > _perfUploadMax) _perfUploadMax = _upload;
            _perfWait += wait; if (wait > _perfWaitMax) _perfWaitMax = wait;
            if (weather < _perfWeather.Length) { _perfWeather[weather]++; if (work > _perfWeatherMax[weather]) _perfWeatherMax[weather] = work; }
            if (work > 8000) _perfOver++;
            int bucket = work < 2000 ? 0 : work < 4000 ? 1 : work < 8000 ? 2 : work < 16000 ? 3 : work < 32000 ? 4 : 5;
            _perfHistogram[bucket]++;
            if (work > _perfMax) { _perfMax = work; _perfMaxAt = _elapsedUsec / 1000; _perfMaxSteps = _match.Steps - stepsBefore; _perfMaxScreen = $"{_match.Ram[0x58]:X2}/{_match.Ram[0x59]:X2} queued {_match.Queued}"; }
            if (work > 8000) GD.Print($"KUNIO PERF SLOW t={_elapsedUsec / 1000} work={work / 1000.0:F1} steps={_match.Steps - stepsBefore} frames={frames} screen={_match.Ram[0x58]:X2}/{_match.Ram[0x59]:X2} queued={_match.Queued} gc={GC.CollectionCount(0) - gc0}/{GC.CollectionCount(1) - gc1}/{GC.CollectionCount(2) - gc2} gcpause={gcMs:F1} wait={wait / 1000.0:F1} upload={_upload / 1000.0:F1}");
        }
        // --audio-log also reports host frames that took long (work) or came late (delta): E4.11.
        if (_audio!.Log && (work > 8000 || micros > 25000))
            GD.Print($"KUNIO HITCH t={_elapsedUsec / 1000} delta={micros / 1000.0:F1} work={work / 1000.0:F1} frames={frames} steps={_match.Steps - stepsBefore} queued={_match.Queued} screen={_match.Ram[0x58]:X2}/{_match.Ram[0x59]:X2} pause={_match.Ram[0x5C] >> 7}");
        // The diagnostic label and OS window title do not need a native update on every video frame.
        if (_elapsedUsec >= _nextStatus)
        {
            _nextStatus = _elapsedUsec + 250_000;
            var ram = _match.Ram;
            string text = $"step {_match.Steps}  screen {ram[0x58]}/{ram[0x59]:X2}  dropped frames {_clock.Dropped}" +
                $"  audio drops {_audio!.DroppedFrames}/{_audio.Underruns}" +
                (_palette == null ? "  (debug view: no palette in the content pack)" : "");
            _status.Text = text;
            GetWindow().Title = "Kunio — " + text;
        }
        if (KunioSession.SmokeMatchSeconds > 0 && _elapsedUsec >= (long)(KunioSession.SmokeMatchSeconds * 1e6)) SmokeEnd();
        else if (_versus) { if (MatchStarter.VersusOver(_match.Ram)) EndVersus(); }
        else if (KunioSession.Config is { } config && MatchRules.IsOver(_match.Ram)) Finish(config);
    }

    /// <summary>E19.g: the fill canvas for the window's current size; the next frames are composed at it.</summary>
    private void FollowWindow()
    {
        Vector2 area = _screen.GetViewportRect().Size;
        (int width, int height) = ((int)area.X, (int)area.Y);
        if (KunioSession.SmokeWindows is { Length: > 0 } windows)
            (width, height) = windows[(int)Math.Min(_elapsedUsec / 1_000_000, windows.Length - 1)];
        var fill = VideoApplier.FillScale(Math.Max(1, width), Math.Max(1, height));
        _match!.SetCanvas(fill.CanvasWidth, fill.CanvasHeight);
    }

    /// <summary>A frame of another size (a fill canvas after a resize): new buffers and texture, the layout again.</summary>
    private void Resize(int width, int height)
    {
        if (width == _width && height == _height) return;
        _width = width;
        _height = height;
        _rgb = new byte[width * height * 3];
        _image = Image.CreateEmpty(width, height, false, Image.Format.Rgb8);
        _texture = ImageTexture.CreateFromImage(_image);
        _screen.Texture = _texture;
        VideoApplier.ApplyScreen(_settings, _screen);
        if (!_fill && KunioSession.SmokeMatchSeconds > 0) GD.Print($"KUNIO SMOKE CANVAS {width}x{height}");
    }

    /// <summary>RGB of a fill frame (E19.i): only the drawn rectangle, through a 256-colour table (the NES colours, indices from 64
    /// the frame's extra colours as in <see cref="NesPalette.ToRgb(ReadOnlySpan{byte}, Span{byte}, byte[])"/>). E19.h: the picture (texture)
    /// is that rectangle alone; the frame node behind it draws the rest of the canvas. A new rectangle or canvas places the picture
    /// again (a new texture when its size changed).</summary>
    private void FillToRgb((int X, int Y, int Width, int Height) content, int canvasWidth, int canvasHeight, bool extra)
    {
        var rect = new Rect2I(content.X, content.Y, content.Width, content.Height);
        bool moved = rect != _content || canvasWidth != _canvasWidth || canvasHeight != _canvasHeight;
        if (moved && KunioSession.SmokeMatchSeconds > 0 && (canvasWidth != _canvasWidth || canvasHeight != _canvasHeight))
            GD.Print($"KUNIO SMOKE CANVAS {canvasWidth}x{canvasHeight}");
        _content = rect;
        _canvasWidth = canvasWidth;
        _canvasHeight = canvasHeight;
        if (moved) _screen.SetMeta(VideoApplier.FillMeta, rect);
        bool resized = content.Width != _width || content.Height != _height;
        Resize(content.Width, content.Height);
        if (moved && !resized) VideoApplier.ApplyScreen(_settings, _screen);
        _frame!.ConvertPixels(content, canvasWidth, extra, _indices, _colours, _rgb);
    }

    private string Mean(ulong total) => (_perfFrames == 0 ? 0 : total / (double)_perfFrames / 1000).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

    private void SmokeEnd()
    {
        PpuFrameSource match = _match!;
        double seconds = _elapsedUsec / 1e6;
        long steps = match.Steps - KunioSession.SmokeSkipSteps;
        if (KunioSession.SmokeInput)
        {
            int x = _smokePlayer < 12 ? match.Ram[0x314 + _smokePlayer] | match.Ram[0x327 + _smokePlayer] << 8 : -1;
            bool ok = _smokePlayer < 12 && _smokeRightPolls == steps && x > _smokeStartX;
            GD.Print($"KUNIO SMOKE INPUT pad0 object {_smokePlayer} x {_smokeStartX} -> {x}, Right in {_smokeRightPolls}/{steps} polls: {(ok ? "OK" : "FAILED")}");
            if (!ok) { GetTree().Quit(1); return; }
        }
        if (_palette != null)
        {
            int nonBlack = 0;
            var colours = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < _rgb.Length; i += 3)
            {
                if ((_rgb[i] | _rgb[i + 1] | _rgb[i + 2]) != 0) nonBlack++;
                colours.Add(_rgb[i] << 16 | _rgb[i + 1] << 8 | _rgb[i + 2]);
            }
            GD.Print($"KUNIO SMOKE PPU nonblack={nonBlack} colours={colours.Count} frames={match.Frames} size={(_fill ? $"{_canvasWidth}x{_canvasHeight} picture={_width}x{_height}" : $"{_width}x{_height}")}");
        }
        GD.Print($"KUNIO SMOKE AUDIO END frames={_audio!.Frames} samples={_audio.Samples} dropped={_audio.DroppedFrames} refills={_audio.Refills} " +
            $"underruns={_audio.Underruns} dmc_missing={_audio.DmcMissing}");
        if (KunioSession.SmokePerf)
            GD.Print($"KUNIO SMOKE PERF frames={_perfFrames} mean={(_perfFrames == 0 ? 0 : _perfTotal / (double)_perfFrames / 1000):F2}ms " +
                $"max={_perfMax / 1000.0:F1}ms at={_perfMaxAt}ms steps={_perfMaxSteps} screen={_perfMaxScreen} over8ms={_perfOver} " +
                $"histogram(<2,<4,<8,<16,<32,more)={string.Join(",", _perfHistogram)} size={_width}x{_height} " +
                $"weather(0-6)={string.Join(",", _perfWeather)} maxms={string.Join(",", Array.ConvertAll(_perfWeatherMax, m => (m / 1000.0).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)))} gcrun={GC.CollectionCount(0)} gcframes={_perfGcFrames} gcslow={_perfGcSlow} gcpause={_perfGcMs:F1}ms allocated={GC.GetTotalAllocatedBytes() / 1048576}MB " +
                $"upload={Mean(_perfUpload)}/{_perfUploadMax / 1000.0:F1}ms wait={Mean(_perfWait)}/{_perfWaitMax / 1000.0:F1}ms");
        if (KunioSession.SmokePerf && KunioSession.PowerOn)
        {
            // After the measurement, so that it does not warm up the JIT for it.
            var checkPads = new AutoPads(54321);
            string? difference = PpuFrameSource.SelfCheck(KunioSession.Prg!, KunioSession.Chr!, _palette == null ? null : match.ViewRule, 2600, p => checkPads.Next(p), out int matchSteps);
            if (difference == null && matchSteps < 300) difference = $"only {matchSteps} match steps compared";
            GD.Print($"KUNIO SMOKE WORKER {(difference == null ? $"OK: 2600 steps equal, {matchSteps} in play" : "FAILED: " + difference)}");
            if (difference != null) { GetTree().Quit(1); return; }
        }
        GD.Print($"KUNIO SMOKE MATCH steps={steps} seconds={seconds:F2} rate={steps / seconds:F1}/s dropped={_clock.Dropped} screen={match.Ram[0x58]:X2}/{match.Ram[0x59]:X2}");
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
        _trace?.Report(_clock.Dropped, _match == null ? 0 : _match.Queued + _match.WaitingForDisplay);
        SettingsOverlay.Applied -= ApplyLocalOptions;
        _warmup?.Cancel();
        _match?.Dispose();
    }

    // E16.c: KUNIO_MATCH_SHOTS="steps,steps,..." with KUNIO_SCREENSHOTS saves the match frame after those steps (the first match only).
    private static readonly System.Collections.Generic.Queue<long> s_shots = new(
        (System.Environment.GetEnvironmentVariable("KUNIO_MATCH_SHOTS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).ToList());

    private bool FrameArt()
    {
        Image tile = _frame!.Tile;
        bool visible = _frame.UpdateArt(_match!, _colours);
        if (tile == _frame.Tile) return visible;
        tile = _frame.Tile;
        if (s_shotsDir is { } dir && _image != null)                            // the canvas with the new frame (the last picture)
        {
            System.IO.Directory.CreateDirectory(dir);
            Kunio.Client.Video.FillFrame.Preview(_image, _content, _canvasWidth, _canvasHeight, tile)
                .SavePng(System.IO.Path.Combine(dir, $"e19j-frame-{_canvasWidth}x{_canvasHeight}.png"));
        }
        return true;
    }

    private void SmokeShot()
    {
        if (s_shots.Count == 0 || _match == null || _match.Steps < s_shots.Peek() || !_shown) return;
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is not { } dir) return;
        System.IO.Directory.CreateDirectory(dir);
        long shot = s_shots.Dequeue();
        _image!.SavePng(System.IO.Path.Combine(dir, $"e16c-match-{shot}.png"));
        if (_fill)                                                              // E19.h: the canvas with its frame, as the window shows it
            Kunio.Client.Video.FillFrame.Preview(_image, _content, _canvasWidth, _canvasHeight, _frame?.Tile ?? Kunio.Client.Video.FillFrame.LoadTile())
                .SavePng(System.IO.Path.Combine(dir, $"e19h-fill-{shot}-{_canvasWidth}x{_canvasHeight}.png"));
    }

    // E18.r: with KUNIO_SCREENSHOTS the score screens 00/08 (half time), 00/0C (a tie), 00/05 (a goal) and 00/0A (the victory) are saved once each, 60 shown frames after they
    // open (faded in, the text drawn; they fade out before they end): flow-match-0008.png, flow-match-000C.png. The autoplay's A/B would
    // close them at once, so its pads stay empty there.
    private static readonly System.Collections.Generic.HashSet<int> s_scoreboards = new();
    private static readonly string? s_shotsDir = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
    private int _scoreboard = -1, _scoreboardFrames;

    private void ScoreboardShot()
    {
        if (_match == null || !_shown || s_shotsDir is not { } dir) return;
        int screen = _match.Ram[0x58] << 8 | _match.Ram[0x59];
        if (screen != _scoreboard) { _scoreboard = screen; _scoreboardFrames = 0; }
        // E22.b: also the goal screen 00/05 and the victory scene 00/0A (T358 draws both anew: E22.c, E22.d).
        ++_scoreboardFrames;
        if (screen == 0x000A && _scoreboardFrames % 40 == 0 && _scoreboardFrames <= 400)   // E22.b: the victory scene moves: a shot every 40 frames
        {
            System.IO.Directory.CreateDirectory(dir);
            _image!.SavePng(System.IO.Path.Combine(dir, $"flow-match-000A-{_scoreboardFrames:D3}.png"));
            return;
        }
        if (screen == 0x0003 && (_match.Ram[0x5C] & 0x02) != 0 && _scoreboardFrames == 12 && s_scoreboards.Add(0x0103))   // 12 shown: sub-screen 3 is short
        {
            System.IO.Directory.CreateDirectory(dir);                       // E22.c: the GOAL! band after a goal
            _image!.SavePng(System.IO.Path.Combine(dir, "flow-match-0003-goal.png"));
            return;
        }
        if (screen is not (0x0008 or 0x000C or 0x0005) || _scoreboardFrames != 60 || !s_scoreboards.Add(screen)) return;
        System.IO.Directory.CreateDirectory(dir);
        _image!.SavePng(System.IO.Path.Combine(dir, $"flow-match-{screen:X4}.png"));
        GD.Print($"KUNIO FLOW shot scoreboard {screen >> 8:X2}/{screen & 0xFF:X2} at step {_match.Steps}");
    }

    // The match's frame source with its rules and HUD (E14.e, E14.f).
    // The local pads, or with an extended line-up the twelve bytes by human number (LocalHumans: the humans in number order).
    private byte[] StepPads()
    {
        if (_match?.Humans == null) return _pads;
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
        if (EditorTest.Active || config.Mode == MatchMode.PenaltyTraining || KunioSession.SmokeMatchSeconds > 0) return;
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

    private void OpenMatch()
    {
        if (KunioSession.Config != null) s_fieldOpened = true;
        byte[] chr = KunioSession.Chr!;
        _match = KunioSession.PowerOn ? PpuFrameSource.PowerOn(KunioSession.Prg!, chr, _view) : new PpuFrameSource(KunioSession.Prg!, chr, KunioSession.StartState!, _view);
        _match.SmoothCamera = _settings.SmoothCamera;
        _match.SmoothMotion = _settings.SmoothMotion;
        if (KunioSession.SmokeMatchSeconds > 0)
            GD.Print($"KUNIO SMOKE MOTION offline smooth={_match.SmoothMotion} buffered={_reader.TapBuffer}");
        if (KunioSession.Career is { } career)
        {
            _match.ConfigureClassicCareer(_settings.SimulationFps, _settings.GoalReplays);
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
            _match.Rules = new MatchRules(config, Kunio.Client.Ui.Screens.LockerRoomView.Captains(config).Count > 0);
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
                if (KunioSession.Content?.Kits is { Count: > 0 } kits) _match.UseKits(kits, system);   // E16.a: the pack's kits
                if (KunioSession.Content?.SpriteSheets is { Count: > 0 } art) _match.UseSheets(art, system);   // E16.b: art with more colours
                // E20.d: the match's kits by side (the captains' choices, the clash rule), before T358's players take the table; all
                // original: the per-team kits above stay.
                Kunio.Game.Presentation.Modern.MatchKits matchKits = MatchKitChoice.Build(config, KunioSession.Content, KunioSession.Prg!, system);
                if (!matchKits.For(0, false).IsOriginal || !matchKits.For(0, true).IsOriginal || !matchKits.For(1, false).IsOriginal || !matchKits.For(1, true).IsOriginal)
                    _match.SetMatchKits(matchKits, system);
                GD.Print($"Match kits: {MatchKitChoice.Describe(matchKits, config, KunioSession.Prg!, system)}");
                if (KunioSession.SpriteImage is { } sprites)
                {
                    _match.UseT358Players(sprites, system);                         // E16.c: the players as T358 draws them
                    for (int side = 0; side < 2; side++)                            // E7.u: a mod team's own art (RAM side 0 = the host's team)
                        _match.SetArtTeam(side, TeamChoice.ArtTeam(config, config.HostTeam ^ side));
                }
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
        Kunio.Client.Ui.Screens.LockerRoomView.Half = match.Ram[0x559] + 1;
        Kunio.Client.Ui.Screens.LockerRoomView.Turn = 0;
        GD.Print($"Half time: the locker room before half {match.Ram[0x559] + 1}");
        GetTree().ChangeSceneToFile(Kunio.Client.Ui.Screens.LockerRoomView.ScenePath);
    }

    /// <summary>E14.e: a match of the new menus is over: the series records the winner (the score of the left side is the host team's);
    /// E14.g: the results screen, then the team select.</summary>
    private void Finish(MatchConfig config)
    {
        if (EditorTest.Active) { GetTree().Quit(); return; }
        ReadOnlySpan<byte> ram = _match!.Ram;
        int left = ram[0x52E], right = ram[0x52F];                              // BCD: the order of the values is the order of the scores
        int engineWinner = left > right ? 0 : right > left ? 1 : -1;
        int winner = engineWinner < 0 ? -1 : engineWinner == 0 ? config.HostTeam : config.HostTeam ^ 1;
        Kunio.Client.Ui.Screens.TeamSelectView.Series?.FinishGame(winner);
        GD.Print($"Match over: {left:X}-{right:X}, winner team {winner + 1}");
        _stopped = "over";
        // E14.g: the results between games, then the next pick.
        static int Bcd(int b) => (b >> 4) * 10 + (b & 0x0F);
        var goals = new int[2];
        goals[config.HostTeam] = Bcd(left);
        goals[config.HostTeam ^ 1] = Bcd(right);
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
        if (KunioSession.SmokeMatchSeconds > 0) { GD.PrintErr("KUNIO SMOKE MATCH FAILED: " + message); GetTree().Quit(1); }
    }
}
