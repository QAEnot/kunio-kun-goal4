using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Audio;
using Kunio.Game.Content.Packs;
using Kunio.Game.Presentation;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Client.Video;

/// <summary>
/// The match as the console shows it: owns the match RAM and a <see cref="ClassicPresentation"/>, runs one logic step
/// at a time and queues the frames of its NMIs (about three per step). The runner takes one frame per console frame
/// and steps again when the queue is empty, which is the pacing of the original main loop (07:C478 waits for its NMIs).
/// Every queued frame also carries the APU writes of its NMI: Core calls the sink (which queues the frame) and then the
/// sound driver, so a write belongs to the frame queued last. Writes made while no frame of this step is queued yet
/// (sound requests from the step's logic) are carried into the next frame. Each write is <c>address &lt;&lt; 8 | value</c>.
/// <para>
/// E11.f: rendering is about 98 % of a step, so <see cref="Begin"/> runs the step on a worker thread and
/// <see cref="WaitFrame"/> waits only for the next finished frame; the step's other frames are drawn meanwhile. A frame
/// is finished when the next one's rendering starts or the step ends (its APU writes follow it). The pads are still read when
/// the queue is empty, so no input delay is added and no frame is dropped. All members are for one (main) thread;
/// <see cref="Ram"/> is a copy taken at the end of the last finished step.
/// </para>
/// </summary>
public sealed partial class PpuFrameSource : IDisposable
{
    private const int MaxPixels = PpuFrame.Width * PpuFrame.Height;
    private readonly int _pixels;
    private readonly bool _modern, _fill;
    private int _canvas = ModernView.WideWidth << 16 | ModernView.WideHeight;   // E19.g: the fill canvas (width << 16 | height), any thread
    private int _stepCanvas;
    private readonly ClassicPresentation _presentation;
    private readonly QueuedFrame?[] _history = new QueuedFrame[GoalReplay.Capacity];
    private QueuedFrame? _scoreboard;
    private IMatchObserver? _referee;

    // Only the offline match enables this. Network pictures can rerun steps.
    public (string Series, string Match)? Recording { get; private set; }

    public void Observe(IMatchObserver observer, string series, string match)
    {
        Recording = (series, match);
        _referee = observer;
    }

    // ClassicCareer recreates the field at each break. Transfer the recorder only
    // between steps, after LeaveField has accepted the transition.
    internal void ObserveCareer(IMatchObserver observer) => _referee = observer;

    internal IMatchObserver? LeaveCareer(bool halfTime)
    {
        if (!halfTime) EndObservation(true);
        var held = _referee;
        _referee = null;
        return held;
    }

    private void EndObservation(bool careerFinished = false)
    {
        if (_referee == null) return;
        try { _referee.End(careerFinished || Kunio.Game.Core.Flow.MatchRules.IsOver(_ram)); }
        catch (Exception e) { Godot.GD.PrintErr($"Referee export failed: {e.Message}"); }
        _referee = null;
    }
    private readonly ClassicPrgRom _rom;
    private readonly byte[] _ram;
    private readonly PpuFrameQueue _queue = new();
    private long _stepId, _stepAt;
    private readonly ClassicApu _apu = new();
    private readonly ClassicApu _skippedMusic = new();
    private readonly List<int> _carry = new();
    private List<int> _writeTarget;
    private object Gate => _queue.Sync; // Worker completion and frame publication wake the same waiter.
    private readonly byte[] _doneRam = new byte[ClassicMatch.StateSize], _viewRam = new byte[ClassicMatch.StateSize];
    private byte[] _pads = new byte[4];
    private QueuedFrame? _pending; // Not published until the final APU writes arrive.
    private Thread? _worker;
    private Debug.MatchProfile? _profile;
    private bool _running, _quit;
    private ExceptionDispatchInfo? _error;

    /// <param name="view">The modern view (E11.e): frames are <see cref="ModernView"/> frames for this rule (16:9 or 4:3),
    /// and the rule is the match's visibility rule (E11.g). Null: the console's 256 × 240 frames, Classic rule.</param>
    public PpuFrameSource(ClassicPrgRom rom, byte[] chr, ReadOnlySpan<byte> state, ClassicViewRule? view = null)
    {
        _rom = rom ?? throw new ArgumentNullException(nameof(rom));
        if (state.Length != ClassicMatch.StateSize) throw new ArgumentException($"A state is {ClassicMatch.StateSize} bytes.", nameof(state));
        _ram = state.ToArray();
        _presentation = new ClassicPresentation(chr);
        (_modern, _pixels) = Modern(_presentation, view);
        _fill = view == ClassicViewRule.Fill;
        _presentation.RenderProbe = PublishBeforeRender;
        _presentation.InterruptsFromState(_ram);
        _ram.CopyTo(_doneRam, 0);
        _writeTarget = _carry;
        _apu.Write = (address, value) => _writeTarget.Add(address << 8 | value);
        // A capture has no APU state: start from the power-on writes (07:FDC2..FDCB). Assumption: the driver's last
        // $4015 write before the capture was $0F (every request ends with it, 00:809E), which is what the console has.
        _carry.Add(0x4017 << 8 | 0x40);
        _carry.Add(0x4015 << 8 | 0x0F);
    }

    /// <summary>
    /// The game from power-on (E4.8): RAM zero, then the reset handler and runtime setup (<see cref="ClassicPowerOn"/>)
    /// with their NMIs drawn by the presentation (the first palette upload) and dropped; the first <see cref="Step"/> is
    /// the first main-loop pass, on the title screen. The same setup as MesenStartScreensTests (pixel-identical with
    /// Mesen along three menu routes).
    /// </summary>
    public static PpuFrameSource PowerOn(ClassicPrgRom rom, byte[] chr, ClassicViewRule? view = null) => new(rom, chr, view);

    private PpuFrameSource(ClassicPrgRom rom, byte[] chr, ClassicViewRule? view)
    {
        _rom = rom ?? throw new ArgumentNullException(nameof(rom));
        _ram = new byte[ClassicMatch.StateSize];
        _presentation = new ClassicPresentation(chr);
        (_modern, _pixels) = Modern(_presentation, view);
        _fill = view == ClassicViewRule.Fill;
        _presentation.RenderProbe = PublishBeforeRender;
        _writeTarget = _carry;
        _apu.Write = (address, value) => _writeTarget.Add(address << 8 | value);
        _presentation.PowerOn(_ram, rom, null, _apu);                       // its APU writes go to the first frame (E4.11)
        _ram.CopyTo(_doneRam, 0);
    }

    private static (bool, int) Modern(ClassicPresentation presentation, ClassicViewRule? view)
    {
        // All client views, including the console menus, show every sprite on a scanline.
        presentation.State.SpriteLimit = false;
        if (view is not { } rule) return (false, MaxPixels);
        presentation.Field = new FieldLayer();
        presentation.Sprites = new SpriteLayer();
        presentation.StepState.ViewRule = rule;
        presentation.ConsoleFieldLines = false;                             // the view draws them (E11.f)
        if (rule == ClassicViewRule.Fill) return (true, ModernView.WideWidth * ModernView.WideHeight);
        return (true, ModernView.Width(rule) * ModernView.Height(rule));
    }

    /// <summary>Frame size in pixels: the fill canvas (<see cref="SetCanvas"/>), <see cref="ModernView"/>'s for the other modern
    /// views, else 256 × 240. A frame already queued keeps the size it was composed at (<see cref="TakenWidth"/>).</summary>
    public int Width => _fill ? Volatile.Read(ref _canvas) >> 16 : _modern ? ModernView.Width(_presentation.StepState.ViewRule) : PpuFrame.Width;
    public int Height => _fill ? Volatile.Read(ref _canvas) & 0xFFFF : _modern ? ModernView.Height(_presentation.StepState.ViewRule) : PpuFrame.Height;

    /// <summary>E19.g: the fill canvas for the next frames (at least 416 × 234, <see cref="ModernView.FillCanvas"/>); any thread, at any
    /// time (the window was resized). Ignored by the other views.</summary>
    public void SetCanvas(int width, int height)
    {
        if (width < ModernView.WideWidth || height < ModernView.WideHeight || width > 0xFFFF || height > 0xFFFF)
            throw new ArgumentOutOfRangeException(nameof(width), $"A fill canvas is 416 x 234 to 65535 x 65535, not {width} x {height}.");
        Volatile.Write(ref _canvas, width << 16 | height);
    }

    /// <summary>Size of the frame <see cref="TryTake(ref byte[], List{int}?, byte[]?)"/> took last.</summary>
    public int TakenWidth { get; private set; }
    public int TakenHeight { get; private set; }
    /// <summary>The part of the frame taken last that is not frame (border): the whole frame except in a fill canvas
    /// (<see cref="ModernView.FillContent"/>).</summary>
    public (int X, int Y, int Width, int Height) TakenContent { get; private set; }

    /// <summary>E22.a: the taken frame shows the match field (the presentation's field view); false for every other screen.</summary>
    public bool TakenField { get; private set; }
    internal (int Raw, int Shown)? CameraX { get; private set; }

    /// <summary>E22.c: the taken frame is a stadium sub-screen, which fills the canvas itself (no bars to paint).</summary>
    public bool TakenStadium { get; private set; }

    /// <summary>The match's visibility rule (E11.g), fixed for the match.</summary>
    public ClassicViewRule ViewRule => _presentation.StepState.ViewRule;

    internal bool SmoothCamera
    {
        set
        {
            WaitIdle();
            _presentation.SmoothCamera = _modern && value;
        }
    }

    internal bool SmoothMotion
    {
        get => _presentation.SmoothMotion;
        set
        {
            WaitIdle();
            _presentation.SmoothMotion = _modern && value;
        }
    }

    // Called at the same idle boundary as BreakHeld before starting a new local step.
    internal bool Paused => _presentation.StepState.Pause != 0;
    internal bool PlayingReplay => _presentation.StepState.Replay.Playing;

    /// <summary>E6.h: the humans of an extended line-up (<c>MatchStart.Humans</c>); the steps then take 12 pad bytes by human number.</summary>
    public Kunio.Game.Core.Flow.HumanControl? Humans
    {
        get => _presentation.StepState.Humans;
        set => _presentation.StepState.Humans = value;
    }

    internal void ConfigureClassicCareer(int simulationFps, bool goalReplays, int replaySeconds, int replaySlowdown)
    {
        _presentation.StepState.ClassicSimulationFps = Kunio.Game.Core.Flow.MatchRate.Validate(simulationFps);
        _presentation.StepState.ClassicCareerGroundPass = true;
        _presentation.StepState.PlayableCareer = true;
        _presentation.StepState.CareerGoalReplays = goalReplays;
        _presentation.StepState.Replay.Configure(replaySeconds, replaySlowdown);
    }

    /// <summary>The rules of a match of the new menus (E13, E14.e); null: the original's. Set before the first step.</summary>
    public Kunio.Game.Core.Flow.MatchRules? Rules
    {
        get => _presentation.StepState.Rules;
        set => _presentation.StepState.Rules = value;
    }

    /// <summary>E7.j: the sides' team records (<see cref="Kunio.Game.Core.TeamRecord"/>); null: the original's tables. Set before the first step.</summary>
    public Kunio.Game.Core.TeamRecord[]? Teams
    {
        get => _presentation.StepState.Teams;
        set => _presentation.StepState.Teams = value;
    }

    /// <summary>Bytes of the RGB of the colour indices 64-255.</summary>
    public const int ExtraColours = SpritePalettes.Bytes;

    private StadiumAmbience? _ambience;
    private bool _supporters;
    internal void UseDesign(StadiumFile? design)
    {
        _presentation.StadiumSkin = Kunio.Client.Boot.StadiumChoice.Skin(design);
        _ambience = design?.Sound;
    }

    /// <summary>E22.c: draw the stadium screens and the "GOAL!" band as T358 (null: the original's pictures).</summary>
    public void UseStadium(Kunio.Game.Presentation.Modern.StadiumArt? art) => _presentation.Stadium = art;

    /// <summary>E16.c: draw the players of the modern view with the T358 hack's graphics (<paramref name="image"/>; null: the
    /// original's). <paramref name="systemPalette"/> gives the kit colours. Set before the first step.</summary>
    /// <summary>E7.u: RAM side <paramref name="side"/>'s players drawn with image team <paramref name="team"/> (-1: the engine team).</summary>
    public void SetArtTeam(int side, int team) => _presentation.Sprites?.Players?.SetArtTeam(side, team);

    /// <summary>E27.i: the ball art of the custom supers (null: the original's looks). Set before the first step.</summary>
    public void UseBallArt(OwnBallArt? art)
    {
        if (_presentation.Sprites is { } sprites) sprites.OwnBallArt = art;
    }

    private readonly List<RgbPixel> _takenArt = new();

    /// <summary>E27.i: the own-colour pixels of the frame last taken, at canvas places (<see cref="TakenWidth"/> × <see cref="TakenHeight"/>);
    /// paint them after the colour indices (<see cref="PaintTakenArt"/>).</summary>
    public IReadOnlyList<RgbPixel> TakenArt => _takenArt;

    /// <summary>E27.i: paints <see cref="TakenArt"/> into <paramref name="rgb"/>, a <paramref name="width"/> × <paramref name="height"/>
    /// picture whose pixel (0, 0) is canvas (<paramref name="originX"/>, <paramref name="originY"/>).</summary>
    public void PaintTakenArt(byte[] rgb, int width, int height, int originX = 0, int originY = 0)
    {
        if (_takenArt.Count > 0) ModernView.PaintArt(_takenArt, rgb, width, height, originX, originY);
    }

    public void UseT358Players(Kunio.Game.Core.Sprites.T358SpriteImage? image, byte[] systemPalette)
    {
        if (_presentation.Sprites is not { } sprites) return;
        sprites.Players = image == null ? null : new T358Players(image, sprites.Palettes ?? new SpritePalettes(systemPalette));
    }

    // Both assets are needed for T358 figures at half-time and after a goal.
    public void UseClassicArt(Kunio.Game.Core.Sprites.T358SpriteImage? image, byte[] systemPalette, StadiumArt? stadium)
    {
        UseStadium(stadium);
        if (_presentation.Sprites is not { } sprites) return;
        if (image != null)
        {
            sprites.Players = T358Players.WithDefaultKits(image, systemPalette);
            return;
        }

        // The original sprites use the same white kit colour for all teams.
        Kit away = KitClash.Darkened(Kit.Original, _rom, SpritePalettes.TeamOf(_ram, 1), systemPalette);
        SetMatchKits(MatchKits.Original.WithSide(1, away, away, ""), systemPalette);
    }

    /// <summary>E16.a: colour the players of the modern view by the kits of <paramref name="kits"/> (the pack's entries in load order;
    /// a later entry's colour replaces an earlier one's role by role). Set before the first step; call before <see cref="UseT358Players"/>
    /// or after, both share the table.</summary>
    public void UseKits(IReadOnlyList<Kunio.Game.Content.Kits.KitEntry> kits, byte[] systemPalette)
    {
        if (_presentation.Sprites is not { } sprites) return;
        SpritePalettes palettes = sprites.Palettes ?? new SpritePalettes(systemPalette);
        foreach (Kunio.Game.Content.Kits.KitEntry e in kits)
        {
            Kit kit = palettes.KitOf(e.Team, e.Keeper);
            foreach (KeyValuePair<string, Kunio.Game.Content.Kits.KitValue> c in e.Colours)
            {
                int role = IndexOf(Kunio.Game.Content.Kits.KitFile.Roles, c.Key);
                if (role < 0) continue;
                kit = kit.With((KitRole)role, c.Value.IsNes ? KitColour.Nes(c.Value.NesIndex) : KitColour.Rgb(c.Value.R, c.Value.G, c.Value.B));
            }
            palettes.SetKit(e.Team, e.Keeper, kit);
        }
        sprites.Palettes = palettes;
    }

    /// <summary>E20.d: colour the players by side with the match's kits (<see cref="MatchKits"/>, the clash rule applied): they replace
    /// the per-team kits of <see cref="UseKits"/>, so a team playing itself wears two kits. Set before the first step.</summary>
    public void SetMatchKits(MatchKits? kits, byte[] systemPalette)
    {
        if (_presentation.Sprites is not { } sprites) return;
        sprites.Palettes ??= new SpritePalettes(systemPalette);
        sprites.Palettes.Match = kits;
    }

    /// <summary>E16.b: draw the players' CHR tiles that have art in <paramref name="sheets"/> (the pack's, load order) with it, while
    /// T358's players are not drawn. Set before the first step.</summary>
    public void UseSheets(IReadOnlyList<Kunio.Game.Content.Packs.SpriteSheet> sheets, byte[] systemPalette)
    {
        if (_presentation.Sprites is not { } sprites || sheets.Count == 0) return;
        var art = new SpriteSheets();
        foreach (Kunio.Game.Content.Packs.SpriteSheet s in sheets) art.Add(s.FirstTile, s.TileCount, s.Pixels, s.Colours);
        sprites.Sheets = art;
        sprites.Palettes ??= new SpritePalettes(systemPalette);
    }

    private static int IndexOf(IReadOnlyList<string> list, string value)
    {
        for (int i = 0; i < list.Count; i++) if (list[i] == value) return i;
        return -1;
    }

    /// <summary>E16.c: the modern view draws the players with T358's graphics.</summary>
    public bool DrawsT358Players => _presentation.Sprites?.Players != null;

    /// <summary>E16.a: the frames carry RGB colours of the indices 64-255 (T358 players or kits).</summary>
    public bool HasExtraColours => _presentation.Sprites?.Palettes != null;

    /// <summary>E14.h.5: the sound data the match's driver reads (T358's music); null: the ROM's. Set before the first step.</summary>
    public ClassicSoundImage? Sound
    {
        get => _presentation.StepState.Sound;
        set => _presentation.StepState.Sound = value;
    }

    /// <summary>E14.n: the last step ended in a held break between halves (<see cref="Kunio.Game.Core.Flow.MatchRules.HoldsBreaks"/>): end it with
    /// <see cref="EndBreak"/> before the next step. Read it when no step runs (<see cref="WaitFrame"/> returned false).</summary>
    public bool BreakHeld
    {
        get
        {
            WaitIdle();
            return Kunio.Game.Core.Flow.MatchRules.Held(_presentation.StepState);
        }
    }

    /// <summary>E14.n: writes the half settings (<paramref name="settings"/>) and ends the held break; the next step is the kickoff setup.</summary>
    public void EndBreak(Kunio.Game.Core.Flow.RamEdit? settings)
    {
        WaitIdle();
        if (Rules is not { } rules) throw new InvalidOperationException("No rules, no held break.");
        settings?.Invoke(_ram);
        rules.EndBreak(_ram, _rom, _presentation.StepState);
        lock (Gate) _ram.CopyTo(_doneRam, 0);
    }

    /// <summary>E5.m: loads a match snapshot (<see cref="ClassicMatch.SaveState"/> of the network session) as the state of the next step:
    /// RAM and step state. The presentation's own state (VRAM, banks, the frames queued) stays: the network picture draws the session's
    /// newest steps, and a rollback is corrected from the next drawn step on.</summary>
    public void LoadSnapshot(ReadOnlySpan<byte> snapshot, int? networkStep = null)
    {
        WaitIdle();
        ClassicMatch.LoadSnapshot(snapshot, _ram, _presentation.StepState);
        if (networkStep is int step)
        {
            _stepId = step;
            _presentation.BeginNetworkStep(step);
        }
        lock (Gate) _ram.CopyTo(_doneRam, 0);
    }

    /// <summary>E5.n: the APU registers as the picture's sound driver (and <see cref="WriteApu"/>) last wrote them.</summary>
    public ReadOnlySpan<byte> ApuRegisters => _apu.Registers;

    // Presentation only. Negative words travel alongside register writes in the same frame queue.
    public void ObserveAudio()
    {
        _apu.Requested = (sound, music) =>
            _writeTarget.Add(Audio.SoundMix.Request(sound, music, LiveState.FieldTune, _presentation.StepState.ReplayEnabled));
        // A newly skipped kickoff can be the only start request for a whole half.
        // Preserve persistent changes only, without replaying effects or APU writes.
        _skippedMusic.Requested = (sound, music) =>
        {
            if (music || sound == 0 || sound >= 0xFC)
                _carry.Add(Audio.SoundMix.Request(sound, music, LiveState.FieldTune, _presentation.StepState.ReplayEnabled));
        };
    }

    internal void ObserveAudio(Audio.SoundMix mix)
    {
        mix.UseStadium(_ambience);
        _supporters = mix.Supporters != null;
        ObserveAudio();
    }

    internal static StadiumSynth.Reaction? CrowdCue(IReadOnlyList<MatchFact> facts)
    {
        StadiumSynth.Reaction? cue = null;
        for (int i = 0; i < facts.Count; i++)
        {
            var fact = facts[i];
            StadiumSynth.Reaction? next = fact.Action switch
            {
                MatchAction.Goal => StadiumSynth.Reaction.Goal,
                MatchAction.Frame => StadiumSynth.Reaction.Post,
                MatchAction.Contact when fact.ThreatensGoal => StadiumSynth.Reaction.Save,
                MatchAction.Shot or MatchAction.PassShot or MatchAction.ShootoutKick => StadiumSynth.Reaction.Shot,
                _ => null
            };
            if (cue == null || next > cue) cue = next;
        }
        return cue;
    }

    /// <summary>E5.n: sets the register shadow without writing anything (the synth already has these values).</summary>
    public void SetApuRegisters(ReadOnlySpan<byte> registers)
    {
        WaitIdle();
        registers.CopyTo(_apu.Registers);
    }

    /// <summary>E5.n: an APU write between steps: it joins the next queued frame's writes and the register shadow.</summary>
    public void WriteApu(int address, byte value)
    {
        WaitIdle();
        _apu.Registers[address - 0x4000] = value;
        _carry.Add(address << 8 | value);
    }

    /// <summary>The 16:9 panel under the field (E14.f); null: the original's status bar. Set it before the first step: it is drawn on the
    /// rendering thread.</summary>
    public Hud? Hud
    {
        get => _hud;
        set { _hud = value; ModernView.Attach(_presentation, value); }
    }

    private Hud? _hud;

    // Publish one coherent sample for each group of display-thread reads.
    internal ClassicMatchState ReadState() => new ClassicMatchState(Ram);
    private ClassicMatchState LiveState => new ClassicMatchState(_ram);

    public ReadOnlySpan<byte> Ram
    {
        get
        {
            lock (Gate) _doneRam.CopyTo(_viewRam, 0);
            return _viewRam;
        }
    }

    public long Steps { get; private set; }
    public long Frames => _presentation.Frames;
    public int Queued => _queue.Count;
    internal int WaitingForDisplay => _queue.WaitingForDisplay;
    internal long PresentedStep => _queue.PresentedStep;
    internal bool Previewing => _queue.Previewing;
    internal long StepStartedAt => _queue.StepStartedAt;

    /// <summary>One logic step with the four pad bytes on the calling thread; its frames join the queue.</summary>
    public void Step(ReadOnlySpan<byte> pads) => Step(pads, Steps, 0);

    private FieldCorrection? _correction;
    private int _serverLoads;
    internal int CorrectedPictures { get; private set; }

    internal void StepNetwork(ReadOnlySpan<byte> pads, int step, long at, int human, ReadOnlySpan<byte> padHumans, int serverLoads)
    {
        if (!SmoothMotion || _presentation.StepState.Replay.Playing || _presentation.StepState.FieldPaused(_ram))
        {
            _correction = null;
            Step(pads, step, at);
            return;
        }
        var correction = _correction ??= new FieldCorrection();
        if (serverLoads != _serverLoads) correction.Reset();
        _serverLoads = serverLoads;
        correction.Begin(step, _ram, FieldCorrection.LocalObject(_ram, Humans, padHumans, human));
        Step(pads, step, at);
        correction.Remember(step, _ram);
    }

    internal void Step(ReadOnlySpan<byte> pads, long step, long at)
    {
        WaitIdle();
        (_stepId, _stepAt) = (step, at);
        RunStep(pads);
        Steps++;
    }

    /// <summary>E25.u: one logic step that draws nothing and makes no sound (<see cref="ClassicPresentation.Quiet"/>): the network picture
    /// runs the session's re-simulated and skipped steps so its VRAM and field layer follow the session's run (a missed full upload of
    /// the field after a goal left the stadium screen's tiles on the field). Only new steps can carry persistent
    /// music requests forward. Replays always leave the audio queue and the APU shadow alone.</summary>
    public void StepQuietly(ReadOnlySpan<byte> pads, bool preserveMusic = false)
    {
        WaitIdle();
        PrepareCanvas();
        _presentation.Quiet = true;
        BeginHighlightStep();
        _presentation.CaptureCorrections = _presentation.StepState.ReplayEnabled || _recordPlay;
        try
        {
            _presentation.Step(_ram, _rom, pads, CaptureCorrection, preserveMusic ? _skippedMusic : null);
            EndHighlightStep();
        }
        finally
        {
            _presentation.StepState.Facts = null;
            _presentation.Quiet = _presentation.CaptureCorrections = false;
            lock (Gate) _ram.CopyTo(_doneRam, 0);
        }
    }

    /// <summary>Starts one logic step on the worker thread (<see cref="WaitFrame"/> returns its frames).</summary>
    public void Begin(ReadOnlySpan<byte> pads) => Begin(pads, 0);

    internal void Begin(ReadOnlySpan<byte> pads, long at, Debug.MatchProfile? profile = null)
    {
        WaitIdle();
        _profile = profile;
        (_stepId, _stepAt) = (Steps, at);
        if (_pads.Length != pads.Length) _pads = new byte[pads.Length];
        pads.CopyTo(_pads);
        Steps++;
        lock (Gate)
        {
            _running = true;
            if (_worker == null)
            {
                _worker = new Thread(Work) { IsBackground = true, Name = "Kunio step" };
                _worker.Start();
            }
            Monitor.PulseAll(Gate);
        }
    }

    /// <summary>Waits until a frame can be taken (true) or the running step has ended without one (false: begin the
    /// next step). Throws the step's exception once its frames are taken.</summary>
    public bool WaitFrame()
    {
        lock (Gate)
        {
            while (!_queue.HasReady && _running) Monitor.Wait(Gate);
            if (_queue.HasReady) return true;
            ThrowError();
            return false;
        }
    }

    internal int TrimNetworkBurst(int due, List<int> skipped, bool spareAfterTick = false)
    {
        if (due <= 0) return 0;
        WaitIdle();
        return _queue.TrimNetworkBurst(due, skipped, spareAfterTick ? (TakenWidth, TakenHeight) : null);
    }

    // During synchronous fast-forward, recycle pictures as soon as the step finishes.
    // Leave _carry for QueueAudio: a pause marker precedes those writes on the next frame.
    // DropQueued flushes any final carry once, after all skipped steps.
    internal int FastForwardStep(ReadOnlySpan<byte> pads, List<int> writes)
    {
        Step(pads);
        int count = Queued;
        _queue.Drain(writes);
        return count;
    }

    /// <summary>Drop the queued frames after a fast-forward, optionally retaining their APU writes.</summary>
    public void DropQueued(List<int>? writes = null)
    {
        WaitIdle();
        _queue.Drain(writes);
        if (writes != null) writes.AddRange(_carry);
        _carry.Clear();
    }

    /// <summary>Takes the oldest finished frame into <paramref name="indices"/> (<see cref="Width"/> × <see cref="Height"/> colour indices) and its APU
    /// writes into <paramref name="writes"/> (cleared first).</summary>
    public bool TryTake(byte[] indices, List<int>? writes = null) => TryTake(indices, writes, null);

    /// <summary>As above; <paramref name="colours"/> (<see cref="ExtraColours"/> bytes) takes the RGB of the frame's indices 64-255 (E16.c).</summary>
    public bool TryTake(byte[] indices, List<int>? writes, byte[]? colours) => TryTake(ref indices, writes, colours, false);

    /// <summary>As above; <paramref name="indices"/> grows when the frame is larger (a fill canvas after a resize). The frame's size is
    /// <see cref="TakenWidth"/> × <see cref="TakenHeight"/>.</summary>
    public bool TryTake(ref byte[] indices, List<int>? writes, byte[]? colours) => TryTake(ref indices, writes, colours, true);

    private bool TryTake(ref byte[] indices, List<int>? writes, byte[]? colours, bool grow)
    {
        writes?.Clear();
        var frame = _queue.Take();
        if (frame == null) return false;
        try
        {
            writes?.AddRange(frame.Writes);
            frame.CopyPixels(ref indices, grow);
            ReadMetadata(frame, colours);
            return true;
        }
        finally { _queue.Release(frame); }
    }

    internal void ClearDisplay() => _queue.ClearDisplay();
    internal bool ConsumeFrame(List<int> writes) => _queue.ConsumeFrame(writes);

    // The display owns its buffer exclusively and hands it back on the next successful
    // presentation. TryTake callers keep their arrays and always receive copies.
    internal bool PresentFrame(ref byte[] indices, byte[] colours, bool recovering = false, bool idleNetworkTick = false)
    {
        var frame = _queue.TakeForDisplay(recovering);
        if (frame == null)
        {
            if (!idleNetworkTick) return false;
            var borrowed = _queue.BorrowNetworkEndpoint(TakenWidth, TakenHeight);
            if (borrowed == null) return false;
            borrowed.CopyPixels(ref indices, grow: true);
            ReadMetadata(borrowed, colours);
            return true;
        }
        try
        {
            frame.ExchangePixels(ref indices);
            ReadMetadata(frame, colours);
            return true;
        }
        finally { _queue.Release(frame); }
    }

    private void ReadMetadata(QueuedFrame f, byte[]? colours)
    {
        TakenWidth = f.Width;
        TakenHeight = f.Height;
        TakenContent = f.Content;
        TakenField = f.Field;
        CameraX = f.CameraX;
        TakenStadium = f.Stadium;
        if (colours != null) Buffer.BlockCopy(f.Colours, 0, colours, 0, ExtraColours);
        _takenArt.Clear();
        _takenArt.AddRange(f.Art);
    }

    /// <summary>Ends the worker thread (after the step it is running).</summary>
    public void Dispose()
    {
        lock (Gate) { _quit = true; Monitor.PulseAll(Gate); }
        if (_worker == null) EndObservation();
        else _worker.Join(1000);
    }

    /// <summary>Runs the same steps on the calling thread and on the worker and compares every frame and APU write.
    /// Null: equal; else the first difference.
    /// <paramref name="matchSteps"/>: the compared steps that were in play ($58/$59 = 0/2).</summary>
    public static string? SelfCheck(ClassicPrgRom rom, byte[] chr, ClassicViewRule? view, int steps, Action<byte[]> nextPads, out int matchSteps)
    {
        matchSteps = 0;
        using PpuFrameSource a = PowerOn(rom, chr, view), b = PowerOn(rom, chr, view);
        byte[] pads = new byte[4], pa = new byte[a._pixels], pb = new byte[b._pixels];
        List<int> wa = new(), wb = new();
        for (int i = 0; i < steps; i++)
        {
            nextPads(pads);
            a.Step(pads);
            b.Begin(pads);
            for (int frame = 0; ; frame++)
            {
                bool more = a.TryTake(pa, wa);
                if (more != b.WaitFrame()) return $"step {i}: frame count differs at frame {frame}";
                if (!more) break;
                b.TryTake(pb, wb);
                if (!pa.AsSpan().SequenceEqual(pb)) return $"step {i} frame {frame}: pixels differ";
                if (wa.Count != wb.Count) return $"step {i} frame {frame}: APU write count differs";
                for (int k = 0; k < wa.Count; k++) if (wa[k] != wb[k]) return $"step {i} frame {frame}: APU write {k} differs";
            }
            if (!a.Ram.SequenceEqual(b.Ram)) return $"step {i}: RAM differs";
            if (a.LiveState.OnField) matchSteps++;
        }
        return null;
    }

    /// <summary>Runs a throw-away match from power-on at low priority on a background thread, so the JIT has compiled
    /// the match code before the player's first kickoff (E11.f). It shares no mutable state with the player's match.</summary>
    public static void WarmUp(ClassicPrgRom rom, byte[] chr, ClassicViewRule? view, int steps, Action<byte[]> nextPads, bool report)
    {
        var thread = new Thread(() =>
        {
            try
            {
                long t = Environment.TickCount64;
                using PpuFrameSource source = PowerOn(rom, chr, view);
                byte[] pads = new byte[4];
                int match = 0;
                for (int i = 0; i < steps; i++) { nextPads(pads); source.Step(pads); source.DropQueued(); if (source.LiveState.OnField) match++; }
                if (report) Godot.GD.Print($"KUNIO SMOKE WARMUP done, {match} match steps, {Environment.TickCount64 - t} ms");
            }
            catch (NotSupportedException) { }                               // only a warm-up: the real match reports it
        }) { IsBackground = true, Name = "Kunio warm-up", Priority = ThreadPriority.BelowNormal };
        thread.Start();
    }

    private void Work()
    {
        while (true)
        {
            lock (Gate)
            {
                while (!_running && !_quit) Monitor.Wait(Gate);
                if (_quit) break;
            }
            ExceptionDispatchInfo? error = null;
            _profile?.Step.Start();
            try { RunStep(_pads); }
            catch (Exception e) { error = ExceptionDispatchInfo.Capture(e); }   // rethrown on the main thread
            _profile?.Step.Stop();
            lock (Gate)
            {
                _error = error;
                _running = false;
                Monitor.PulseAll(Gate);
            }
        }
        EndObservation();
    }

    private readonly List<MatchFact> _facts = new();

    // The projected sprites and the final crop use the same canvas even
    // across a resize. Corrected replay frames take the current size too.
    private void PrepareCanvas()
    {
        _stepCanvas = Volatile.Read(ref _canvas);
        var layout = ModernView.Layout(_stepCanvas >> 16, _stepCanvas & 0xFFFF, ViewRule);
        _presentation.LocalFieldSize = _modern ? (layout.Width, layout.FieldHeight) : null;
    }

    private void RunStep(ReadOnlySpan<byte> pads)
    {
        try
        {
            // Only displayed steps feed commentary. StepQuietly replays network corrections.
            var state = _presentation.StepState;
            bool field = LiveState.Screen == 0 && LiveState.Subscreen is 0 or 1 or 2 or 3 or 6;
            PrepareCanvas();
            _facts.Clear();
            var crowd = _presentation.StadiumSkin;
            if (_referee != null || (field && (Hud != null || _supporters || crowd?.HasReactions == true))) state.Facts = _facts;
            BeginHighlightStep();
            _presentation.Step(_ram, _rom, pads, Enqueue, _apu);
            EndHighlightStep();
            if (state.Replay.Playing) return;
            if (field && state.Pause == 0) crowd?.ObserveCrowd(_ram, _facts);
            if (field && state.Pause == 0 && _supporters && CrowdCue(_facts) is { } cue)
                _carry.Add(Audio.SoundMix.Reaction(cue));
            if (field && state.Pause == 0) Hud?.Advance(_ram, _facts, state.Humans,
                state.Rules is { EndlessShootout: false } ? state.Kick : null, state.Rules);
            if (_referee != null)
            {
                try { _referee.Record(_ram, Humans, _facts); }
                catch (Exception e)
                {
                    Godot.GD.PrintErr($"Referee stopped: {e.Message}");
                    EndObservation();
                }
            }
        }
        finally
        {
            _presentation.StepState.Facts = null;
            Publish();
            _writeTarget = _carry;
            lock (Gate) _ram.CopyTo(_doneRam, 0);
        }
    }

    internal void FinishProfile()
    {
        WaitIdle();
        _profile = null;
    }

    private void WaitIdle()
    {
        lock (Gate)
        {
            while (_running) Monitor.Wait(Gate);
            ThrowError();
        }
    }

    private void ThrowError()
    {
        ExceptionDispatchInfo? error = _error;
        _error = null;
        error?.Throw();
    }

    // The synchronous network client finishes effect corrections before queue compaction.
    internal Action<long, List<int>>? AudioQueued { get; set; }

    private void Publish()
    {
        if (_pending == null) return;
        AudioQueued?.Invoke(_pending.Step, _pending.Writes);
        _queue.Publish(_pending);
        _pending = null;
    }

    // The next frame's rendering starts (probe 0): every APU write of the previous NMI has been made.
    private void PublishBeforeRender(int probe)
    {
        if (probe != 0) return;
        Publish();
        _writeTarget = _carry;
    }

    private void Enqueue(PpuFrame frame)
    {
        Publish();
        var f = _queue.Rent();
        (f.Step, f.At) = (_stepId, _stepAt);
        var state = _presentation.StepState;
        var replay = state.Replay;
        var saved = replay.Playing ? (replay.IsLastShot ? _shot?.Read(replay) : _history[replay.Index]) ?? _scoreboard : null;
        if (saved != null)
        {
            _correction?.Reset();
            f.CopyPicture(saved);
        }
        else
        {
            var picture = _profile?.Picture(_presentation.StadiumRendered && _modern, _presentation.FieldViewRendered);
            picture?.Start();
            Compose(frame, f);
            picture?.Stop();
            HistoryFrame(replay)?.CopyPicture(f);
            if (replay.Recording && replay.IsLastShot) _shot!.Add(_stepId, replay.Index, f);
            if (_correction != null && _presentation.DrawCorrection(_correction))
            {
                Compose(frame, f);
                CorrectedPictures++;
            }
            // A spectator can arrive too late for part or all of the play.
            if (state.ReplayEnabled && LiveState.Subscreen == 5 && LiveState.SceneTimer == 1)
                (_scoreboard ??= new QueuedFrame()).CopyPicture(f);
        }
        QueueAudio(f);
    }

    private void CaptureCorrection(PpuFrame frame)
    {
        var replay = _presentation.StepState.Replay;
        bool shot = replay.Recording && replay.IsLastShot;
        var saved = HistoryFrame(replay) ?? (shot ? _shot!.Scratch : null);
        if (saved == null) return;
        Compose(frame, saved);
        if (shot) _shot!.Add(_stepId, replay.Index, saved);
    }

    private void Compose(PpuFrame frame, QueuedFrame f)
    {
        if (_fill)
        {
            int canvas = _stepCanvas != 0 ? _stepCanvas : Volatile.Read(ref _canvas);
            int cw = canvas >> 16, ch = canvas & 0xFFFF;
            f.EnsureCapacity(cw * ch);
            ModernView.Compose(_presentation, frame, f.Pixels, cw, ch, Hud);
            f.Width = cw;
            f.Height = ch;
            f.Content = ModernView.FillContent(_presentation, cw, ch);
        }
        else
        {
            f.EnsureCapacity(_pixels);
            if (_modern) ModernView.Compose(_presentation, frame, f.Pixels, Hud);
            else Buffer.BlockCopy(frame.Pixels, 0, f.Pixels, 0, _pixels);
            f.Width = Width;
            f.Height = Height;
            f.Content = (0, 0, f.Width, f.Height);
        }
        if (_presentation.Sprites?.Palettes is { } palettes) palettes.Colours.CopyTo(f.Colours);
        if (!_modern) f.Art.Clear();
        else if (_fill) ModernView.Art(_presentation, f.Width, f.Height, f.Art);
        else ModernView.Art(_presentation, f.Art);
        f.Field = _presentation.FieldViewRendered;
        f.CameraX = null;
        if (f.Field && new ClassicMatchState(_presentation.FrameRam).Subscreen == 2)
        {
            int raw = new ClassicMatchState(_presentation.FrameRam).CameraX;
            int width = f.Content.Width;
            f.CameraX = (ModernView.DrawnOrigin(raw, 0, width, 1).Left,
                ModernView.DrawnOrigin(_presentation.DrawCamera.X, 0, width, 1).Left);
        }
        f.Stadium = _presentation.StadiumRendered && _modern;
    }

    private void QueueAudio(QueuedFrame f)
    {
        // A rollback can skip the pause request entirely. Carry the resulting state
        // even on stadiums without a crowd, so every displayed frame can recover.
        var state = _presentation.StepState;
        if (_supporters || state.Rules != null || state.ReplayEnabled)
            f.Writes.Add(state.Pause != 0 ? Audio.SoundMix.Paused :
                state.Replay.Playing ? Audio.SoundMix.Replay :
                _supporters && _presentation.StadiumSkin?.DrumStrike == true ? Audio.SoundMix.Strike : Audio.SoundMix.Running);
        f.Writes.AddRange(_carry);
        _carry.Clear();
        _writeTarget = f.Writes;
        _pending = f;
    }
}
