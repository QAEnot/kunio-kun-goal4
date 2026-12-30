using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Port;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation
{
    /// <summary>
    /// Runs Core logic steps and produces one rendered <see cref="PpuFrame"/> per NMI, as the console does:
    /// the presentation leaves run at their place inside the step (far $01/$11/$03, 07:DE0B, DE47, F3A5, E3D9),
    /// every full NMI runs the ported handler (07:FBBB), and the HUD split IRQ (07:FCD9) is applied with its
    /// raster timing when the full NMI armed it and the CPU's I flag is clear.
    /// <para>
    /// The simulation is not changed by the presentation for the bytes Core owns: the sound driver of the NMI is
    /// Core's (the handler's own driver run is undone), and the bytes the presentation writes are listed in
    /// <see cref="PresentationOwned"/>. A step through this class leaves the same simulation state as
    /// <see cref="ClassicHeadlessHost"/>.
    /// </para>
    /// </summary>
    public sealed class ClassicPresentation : IClassicStepHost, IClassicFrameSink
    {
        private readonly ClassicHeadlessHost _headless = new ClassicHeadlessHost();
        private readonly ScanlineRenderer _renderer;
        private readonly PpuFrame _frame = new PpuFrame();
        private readonly byte[] _scratch = new byte[ClassicRam.Size];
        private readonly byte[] _spriteRam = new byte[ClassicRam.Size];
        private readonly ScanlineRenderer.DotHook _splitHook;
        private ClassicPrgRom? _rom;
        private Action<PpuFrame>? _output;
        private IReadOnlyList<RasterWrite>? _split;
        private int _splitNext;
        private bool _cliAfterFieldSetup;
        private bool _mirroringAfterFieldSetup;
        private bool _spriteBanksPending;
        private bool _backgroundBanksPending;

        /// <summary>Sprite CHR bank updates (07:EE9A) applied so far.</summary>
        public int SpriteBankUpdates { get; private set; }

        // 07:EE9A writes R2..R5 := $05B8..$05BB. Core reports it as a leaf without RAM, so the writes happen at the next
        // callback that has the RAM; in the field setup that is E3D9, and CF93 does not change $05B8..$05BB between
        // (CFB2 JSR EE9A, then only $05AC/$05AD/$05BC/$05BD). The bank-select shadow $4E is Core's and is not touched.
        // CF93 then sets $05BC/$05BD and calls 07:EE7D (R0/R1 := $05BC/$05BD, CFD4), reported the same way; the next
        // callback with the RAM is the ECA9 wait (CFDB), and nothing between changes $05BC/$05BD.
        private void ApplySpriteBanks(Span<byte> ram)
        {
            var image = new ClassicImageReader(ram);
            if (_spriteBanksPending)
            {
                _spriteBanksPending = false;
                for (int r = 2; r < 6; r++) { Bus.Write(0x8000, (byte)r); Bus.Write(0x8001, image.SpriteBank(r - 2)); }
                Bus.Write(0x8000, image.BankSelect);
                SpriteBankUpdates++;
            }
            if (_backgroundBanksPending)
            {
                _backgroundBanksPending = false;
                for (int r = 0; r < 2; r++) { Bus.Write(0x8000, (byte)r); Bus.Write(0x8001, image.BackgroundBank(r)); }
                Bus.Write(0x8000, image.BankSelect);
            }
        }

        public ClassicPresentation(byte[] chr) : this(new PpuState(chr)) { }

        public ClassicPresentation(PpuState state)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            Bus = new PpuBus(state);
            _renderer = new ScanlineRenderer(state);
            _splitHook = SplitHook;
        }

        public PpuState State { get; }
        public PpuBus Bus { get; }

        private FieldLayer? _field;

        /// <summary>The whole-field background (E11.b), kept up to date from the field map and the name-table writes when
        /// set; null (the default) skips it. Each frame of the match screen renders its view into <see cref="FieldPixels"/>.</summary>
        public FieldLayer? Field
        {
            get => _field;
            set
            {
                _field = value;
                if (value == null) { Bus.NameTableWritten = null; return; }
                value.Skin = StadiumSkin;
                value.SetFootprintPages(StepState.FootprintPages);
                Bus.NameTableWritten = (address, data) => value.Write(address, data, Bus.Source, Bus.SourceIndex);
            }
        }

        /// <summary>Every object's sprites every frame, without flicker or limits (E11.c); null skips them.</summary>
        public SpriteLayer? Sprites { get; set; }

        /// <summary>The field view with the sprites of <see cref="Sprites"/> and the weather sprites (OAM 0-11), same size as
        /// <see cref="FieldPixels"/>.</summary>
        public byte[] ViewPixels { get; private set; } = Array.Empty<byte>();

        private readonly List<SpritePart> _viewParts = new List<SpritePart>();

        private readonly List<RgbPixel> _viewArt = new List<RgbPixel>();

        /// <summary>E27.i: pixels in their own RGB colours over <see cref="ViewPixels"/> (X, Y in the view), drawn over everything there:
        /// a custom super's ball art (<see cref="SpriteLayer.OwnBallArt"/>). The client paints them after the colour indices
        /// (<see cref="ModernView.Art(ClassicPresentation, List{RgbPixel})"/>).</summary>
        public IReadOnlyList<RgbPixel> ViewArt => _viewArt;

        /// <summary>The weather sprites of the modern view (E11.h).</summary>
        public WideWeather Weather { get; } = new WideWeather();

        /// <summary>Height of the field area above the HUD split (line 184).</summary>
        public const int FieldLines = WideView.FieldLines;

        /// <summary>The field view of the last frame (<see cref="FieldViewWidth"/> × <see cref="FieldViewHeight"/> colours), when
        /// <see cref="FieldViewRendered"/>.</summary>
        public byte[] FieldPixels { get; private set; } = Array.Empty<byte>();

        /// <summary>Non-zero colour indices of <see cref="FieldPixels"/> (sprite priority behind the background).</summary>
        public bool[] FieldOpaque { get; private set; } = Array.Empty<bool>();

        /// <summary>Width of the field view: 256 under <see cref="ClassicViewRule.Classic"/>, <see cref="WideView.Width"/> under Wide,
        /// <see cref="FillView.Width"/> under Fill (E19.d: the whole rule area).</summary>
        public int FieldViewWidth => StepState.ViewRule switch
        {
            ClassicViewRule.Wide => WideView.Width,
            ClassicViewRule.Fill => FillView.Width,
            _ => 256,
        };

        /// <summary>Height of the field view: <see cref="FieldLines"/>, or <see cref="FillView.Height"/> under Fill (E19.d).</summary>
        public int FieldViewHeight => StepState.ViewRule == ClassicViewRule.Fill ? FillView.Height : FieldLines;

        /// <summary>Field X and Y of the last rendered view.</summary>
        public int FieldViewX { get; private set; }
        public int FieldViewY { get; private set; }

        private readonly FieldCamera _fieldCamera = new FieldCamera();

        /// <summary>Client-side field motion. Disabled for console and reference renders.</summary>
        public bool SmoothCamera { get; set; }
        /// <summary>Show the result of this step, spread over its own video frames.</summary>
        public bool SmoothMotion { get; set; }
        /// <summary>Visible field before scaling on this client, including the actual Fill crop.
        /// A reference renderer leaves this unset for independent world and camera sampling.</summary>
        public (int Width, int Height)? LocalFieldSize { get; set; }
        private bool _trackPan, _havePose, _panPose;
        private bool _pendingList;
        private FieldMotion? _motion;
        private bool _moving, _wasPaused;
        /// <summary>Camera used to draw the world and crop Fill, in original scroll coordinates.</summary>
        public (int X, int Y) DrawCamera { get; private set; }

        /// <summary>Called once per tapped snapshot, including quiet resimulation.
        /// Only a consecutive predecessor can supply the Current pose.</summary>
        public void BeginNetworkStep(int step)
        {
            Sprites?.Players?.BeginNetworkStep(step);
            if (!_fieldCamera.BeginNetworkStep(step)) _havePose = false;
        }

        /// <summary>Called after each field view render, with the PPU in the field's state (the HUD's minimap, E14.f: by the time the
        /// frame is composed the status bar's CHR banks are mapped).</summary>
        public Action<FieldLayer, PpuState>? FieldRendered { get; set; }

        // The HUD and field share the same pad-to-human mapping even in a four-pad lineup.
        internal byte[]? PadHumans { get; set; }
        private bool DrawFieldNumbers => StepState.Humans != null || StepState.Rules != null && PadHumans != null;

        /// <summary>The RAM when the last field view was rendered (the HUD's input, E14.f).</summary>
        public byte[] FrameRam { get; } = new byte[ClassicMatch.StateSize];

        /// <summary>True when the last frame rendered a field view (match screen, field loaded).</summary>
        public bool FieldViewRendered { get; private set; }

        private void FieldCamera(ReadOnlySpan<byte> ram)
        {
            if (_field != null) _field.CameraX = new ClassicMatchState(ram).CameraX;
        }

        private bool _canCorrect;

        private bool SampleCamera(ReadOnlySpan<byte> ram, out (int X, int Y) drawn)
        {
            var image = new ClassicMatchState(ram);
            bool follow = SmoothCamera && StepState.Pause == 0 && FieldMotion.OnPitch(ram) &&
                (SmoothMotion || image.Subscreen == 2) && _field?.Loaded == true;
            if (!follow) _fieldCamera.Reset();
            drawn = follow ? _fieldCamera.Follow(image.CameraX, image.CameraY, image.FramesPerStep) : (image.CameraX, image.CameraY);
            return follow;
        }

        private void RenderField(Span<byte> ram)
        {
            _canCorrect = false;
            FieldViewRendered = false;
            _viewArt.Clear();
            var image = new ClassicMatchState(ram);
            bool follow = SampleCamera(ram, out var drawn);
            // The match screen in play: the score sub-screens ($59 = 5 or >= 8) draw their own pictures.
            if (_field == null || !_field.Loaded || image.Screen != 0 || image.Subscreen == 5 || image.Subscreen >= 8) return;
            ClassicViewRule rule = StepState.ViewRule;
            int camera = image.CameraX, width = FieldViewWidth, height = FieldViewHeight;
            int left = rule == ClassicViewRule.Wide ? WideView.Left(camera) : rule == ClassicViewRule.Fill ? FillView.Left(camera) : camera;
            int cameraY = image.CameraY;
            int top = rule == ClassicViewRule.Fill ? FillView.Top(cameraY) : cameraY;
            if (FieldPixels.Length != width * height) { FieldPixels = new byte[width * height]; FieldOpaque = new bool[width * height]; }
            // Classic: the leftmost 8 px are masked (PPUMASK bit 1) and their name-table column is the one the stream
            // overwrites with the column entering on the right, so a column there counts as off view.
            if (rule != ClassicViewRule.Classic) _field.EnterView(left, width);
            else _field.EnterView(left + 8, width - 8);
            // Track stream columns and HUD with the original camera. Rasterize the world
            // at the display origin, keeping sprite offsets relative to the raw scroll.
            DrawCamera = drawn;
            if (follow)
            {
                left = rule == ClassicViewRule.Wide ? WideView.Left(DrawCamera.X)
                    : rule == ClassicViewRule.Fill ? FillView.Left(DrawCamera.X) : DrawCamera.X;
                top = rule == ClassicViewRule.Fill ? FillView.Top(DrawCamera.Y) : DrawCamera.Y;
            }
            _field.RenderView(State, left, top, width, height, FieldPixels, FieldOpaque);
            FieldViewX = left;
            FieldViewY = top;
            FieldViewRendered = true;
            image.CopyImageTo(FrameRam);
            FieldRendered?.Invoke(_field, State);
            if (Sprites == null) return;
            if (ViewPixels.Length != FieldPixels.Length) ViewPixels = new byte[FieldPixels.Length];
            Array.Copy(FieldPixels, ViewPixels, FieldPixels.Length);
            bool pan = _trackPan && follow && !StepState.FieldPaused(ram);
            var cameraPan = pan && LocalFieldSize is { } size
                ? new FieldPan(new ClassicMatchState(_spriteRam), image, DrawCamera, size) : default;
            bool sample = (_moving || (pan && _panPose)) && FieldMotion.OnPitch(ram) && StepState.Pause == 0 &&
                _motion!.Draw(_scratch, ram, rule, camera: cameraPan, currentPose: _panPose);
            // Paused steps consume the previous sprite list without producing the next one.
            // Recreate it from frozen positions, including on a rollback into an existing pause.
            if ((image.Subscreen == 2 || image.Subscreen == 6) && (StepState.FieldPaused(ram) || _wasPaused && Sprites.Parts.Count == 0))
            {
                ram.CopyTo(_scratch);
                new ClassicMatchEditor(_scratch).ProjectCamera(image);
                new ClassicImage(_scratch).SpriteCount = 0;
                for (int o = 0; o <= 12; o++) ClassicSpriteOrder.Append(_scratch, o, _rom!);
                for (int o = 14; o <= 18; o++) ClassicSpriteOrder.Append(_scratch, o, _rom!);
                ClassicSpriteVisibility.Update(_scratch, rule);
                sample = true;
            }
            _canCorrect = sample && !_panPose && !Quiet && !StepState.FieldPaused(ram) && !StepState.Replay.Playing;
            DrawFieldSprites(ram, sample);
        }

        // Called only for a newly queued live frame, after the unmodified
        // image has been saved for replays. The simulation never sees _scratch.
        public bool DrawCorrection(FieldCorrection correction)
        {
            if (!_canCorrect) { correction.Reset(); return false; }
            _canCorrect = false;
            if (!correction.Apply(_scratch)) return false;
            ClassicSpriteVisibility.Update(_scratch, StepState.ViewRule);
            _viewArt.Clear();
            Array.Copy(FieldPixels, ViewPixels, FieldPixels.Length);
            DrawFieldSprites(FrameRam, true, redraw: true);
            return true;
        }

        private void DrawFieldSprites(Span<byte> ram, bool sample, bool redraw = false)
        {
            if (Sprites == null) return;
            ClassicViewRule rule = StepState.ViewRule;
            int width = FieldViewWidth, height = FieldViewHeight;
            int left = FieldViewX, top = FieldViewY;
            var image = new ClassicMatchState(ram);
            int camera = image.CameraX, cameraY = image.CameraY;
            if (sample) Sprites.DrawMotion(_scratch, _rom!);
            _viewParts.Clear();
            int offset = camera - left;                                         // parts are relative to $F0; OAM X to the scroll $EC
            Weather.AddParts(ram, rule, left, top, _viewParts);                 // weather sprites (OAM 0-11) first
            _viewParts.AddRange(Sprites.Parts);
            // E16.a/b: kit and sheet colours with this frame's palette (the one the CHR parts are drawn with).
            if (!redraw && _rom != null) Sprites.Palettes?.Update(ram, _rom, State, Sprites.Players == null ? Sprites.Sheets : null);
            SpriteLayer.Render(State, _viewParts, offset, cameraY - top, width, height, ViewPixels, FieldOpaque,
                rule == ClassicViewRule.Classic && (State.Mask & 0x04) == 0, Sprites.Players,
                Sprites.Palettes, Sprites.Sheets);
            if (DrawFieldNumbers && State.SpritesEnabled && State.ShowSprites)
                Modern.FieldNumbers.Draw(sample ? _scratch : _spriteRam, StepState.Humans, ViewPixels, width, height, offset, cameraY - top,
                    PadHumans, compact: true, parts: Sprites.Parts, tall: (State.Control & 0x20) != 0,
                    rules: StepState.Rules);
            if (Sprites.BallArt is { } art && State.SpritesEnabled && State.ShowSprites)
            {
                // E27.i: the art's offsets are from the ball's point as SpriteLayer.Render places a part's row 0 (Y + 1).
                int hide = rule == ClassicViewRule.Classic && (State.Mask & 0x04) == 0 ? 8 : 0;
                foreach (RgbPixel p in art.Pixels)
                {
                    int x = art.X + offset + p.X, y = art.Y + 1 + (cameraY - top) + p.Y;
                    if (x >= hide && x < width && y >= 0 && y < height) _viewArt.Add(p.At(x, y));
                }
            }
        }

        /// <summary>E25.u: steps run without drawing (no pixels, no frames, no render probes): the network picture runs the session's
        /// re-simulated and skipped steps this way, so what the steps leave in the presentation (VRAM, the field layer, banks) follows the
        /// session's run.</summary>
        public bool Quiet { get; set; }

        /// <summary>Build corrected replay pictures on a rollback without ticking local stadium animations.</summary>
        public bool CaptureCorrections { get; set; }

        /// <summary>
        /// The CPU's interrupt-disable flag. CLI at 07:D01D (end of the field setup CF93, called only from the kickoff
        /// setup C541), SEI at 07:C73F (right after 07:D04F, called only from the screen-change tail C735). Starting
        /// from a saved state the flag is not in RAM; <see cref="InterruptsFromState"/> guesses it.
        /// </summary>
        public bool InterruptDisable { get; set; }

        /// <summary>Measurement probe (E11.f): 0 before the field view, 1 before the console frame, 2 after it.</summary>
        public Action<int>? RenderProbe { get; set; }

        /// <summary>Off: when the field view is rendered, the console frame's field lines 0-183 are not output (a client
        /// that shows <see cref="ViewPixels"/> there, E11.f). On (default): the whole console frame, as tests compare it.</summary>
        public bool ConsoleFieldLines { get; set; } = true;

        /// <summary>E22.c: T358's stadium tiles and "GOAL!" band (the pack's stadium image), or null for the original's pictures.</summary>
        public StadiumArt? Stadium { get; set; }

        private StadiumSkin? _skin;
        /// <summary>Optional local appearance, independent of the order the layers are installed.</summary>
        public StadiumSkin? StadiumSkin
        {
            get => _skin;
            set { _skin = value; if (_field != null) _field.Skin = value; }
        }

        // E22.d: frames of the current stadium sub-screen, the T358 figures drawn over it.
        private int _scorer = -1, _runStart;
        private readonly byte[] _run = new byte[ClassicRam.Size];
        private int _stadiumFrame, _stadiumScreen = -1;
        private readonly List<SpritePart> _stadiumParts = new List<SpritePart>();
        private static readonly bool[] NoBackground = new bool[PpuFrame.Width * PpuFrame.Height];

        /// <summary>E22.c: the frame just rendered is a stadium sub-screen (00/05, 00/08, 00/0A, 00/0C), with or without <see cref="Stadium"/>.</summary>
        public bool StadiumRendered { get; private set; }

        /// <summary>E22.c: that frame's scroll over the two name tables side by side (X 0-511) and down (Y).</summary>
        public int StadiumScrollX { get; private set; }
        public int StadiumScrollY { get; private set; }

        /// <summary>E22.c: frames of the "GOAL!" band so far (1 = the first frame of sub-screen 3 after a goal), 0 when not shown;
        /// only with <see cref="Stadium"/>.</summary>
        public int GoalBandFrame { get; private set; }

        /// <summary>Frames produced so far.</summary>
        public long Frames { get; private set; }

        /// <summary>NMIs that Core reported as full NMIs while <c>$4F</c> selected the wait variant (should stay 0).</summary>
        public int UnexpectedWaitNmis { get; private set; }

        /// <summary>HUD split IRQs taken so far.</summary>
        public int SplitIrqs { get; private set; }

        /// <summary>
        /// RAM bytes that the presentation writes and a headless step leaves different, measured by
        /// ClassicPresentationTests (3 seeds × 3000 steps): NMI scratch and PPU shadows (<c>$0C/$0D</c>, <c>$4C</c>, <c>$4E</c>,
        /// <c>$51</c>, <c>$55</c>, <c>$F6</c>), leaf scratch (<c>$1C-$3C</c>, <c>$44</c>, <c>$A1-$B0</c>; unnamed in the source listing), weather and
        /// field-column buffers <c>$0100-$016B</c>, the OAM buffer <c>$0200-$02FF</c>, HUD and CHR bank buffers
        /// <c>$058D-$05BD</c>, sprite limit / footprints / goal and status-bar flags <c>$05E3-$05FA</c>, the VRAM queues
        /// <c>$0690-$06FF</c>.
        /// </summary>
        public static bool PresentationOwned(int address) =>
            address == 0x0C || address == 0x0D || address == 0x4C || address == 0x4E || address == 0x51 || address == 0x55
            || address == 0x44 || address == 0xF6
            || (address >= 0x1C && address <= 0x3C) || (address >= 0xA1 && address <= 0xB0)
            || (address >= 0x100 && address <= 0x16B) || (address >= 0x200 && address <= 0x2FF)
            || (address >= 0x58D && address <= 0x5BD) || (address >= 0x5E3 && address <= 0x5FA)
            || (address >= 0x690 && address <= 0x6FF);

        /// <summary>Sets <see cref="InterruptDisable"/> for a state saved at a step boundary: clear on a match screen
        /// between the kickoff setup and the next screen change (<c>$58</c> = 0, <c>$59</c> ∈ 1..4, 6), set otherwise
        /// on the match screen (score screens). Hypothesis, see NOTES.md.</summary>
        public void InterruptsFromState(ReadOnlySpan<byte> ram)
        {
            var image = new ClassicMatchState(ram);
            int sub = image.Subscreen;
            InterruptDisable = !(image.Screen == 0 && ((sub >= 1 && sub <= 4) || sub == 6));
        }

        /// <summary>Power-on (<see cref="ClassicPowerOn"/>) with its NMIs drawn, so the first palette upload (07:D036) reaches
        /// the PPU; <paramref name="frame"/> receives those frames. RAM as <see cref="ClassicPowerOn.Run(Span{byte}, ClassicPrgRom)"/>.</summary>
        public void PowerOn(Span<byte> ram, ClassicPrgRom rom, Action<PpuFrame>? frame, ClassicApu? apu = null)
        {
            _rom = rom ?? throw new ArgumentNullException(nameof(rom));
            _output = frame;
            ClassicPowerOn.Run(ram, rom, this, apu);
        }

        /// <summary>What the steps leave besides RAM (the pad 3 freeze, E4.10).</summary>
        public ClassicStepState StepState { get; } = new ClassicStepState();

        /// <summary>Runs one logic step; <paramref name="frame"/> receives each frame (the same object every time). Four pad bytes, or with
        /// <see cref="ClassicStepState.Humans"/> (E6.h, as <see cref="ClassicMatch.Step"/>) twelve by human number.</summary>
        public void Step(Span<byte> ram, ClassicPrgRom rom, ReadOnlySpan<byte> pads, Action<PpuFrame>? frame, ClassicApu? apu = null)
        {
            Kunio.Game.Core.Flow.HumanControl? humans = StepState.Humans;
            if (humans == null && pads.Length != ClassicPadPoll.PadCount) throw new ArgumentException("Four pad bytes are required.", nameof(pads));
            if (humans != null && pads.Length != Kunio.Game.Core.Flow.HumanControl.Humans) throw new ArgumentException("Twelve pad bytes are required.", nameof(pads));
            _rom = rom ?? throw new ArgumentNullException(nameof(rom));
            _output = frame;
            using var bots = Kunio.Game.Core.Flow.BotControls.ForStep(StepState.Rules, ram, humans);
            if (humans == null) pads.CopyTo(_headless.Pads);
            else
            {
                Kunio.Game.Core.Flow.HumanWindow.Poll(humans, pads);
                Kunio.Game.Core.Flow.HumanWindow.SlotPads(ram, humans, pads, _headless.Pads);
            }
            var image = new ClassicImageReader(ram);
            // A snapshot can enter the goal band directly.
            if (StadiumArt.IsGoal(ram) && GoalBandFrame == 0) _scorer = image.LastOwner;
            _wasPaused = StepState.FieldPaused(ram);
            // The career results routine calls visibility internally (02:BB3C, AA1B).
            bool results = CareerResults(image);
            _moving = SmoothMotion && (!Quiet || CaptureCorrections) && Sprites != null && !_wasPaused && image.MatchFlags < 0x80 &&
                ((FieldMotion.OnPitch(ram) && _field?.Loaded == true) || StadiumArt.IsStadium(ram) || results);
            _pendingList = _moving && results;
            _trackPan = LocalFieldSize != null && SmoothCamera && !_wasPaused && !StepState.Replay.Playing &&
                Sprites != null && _field?.Loaded == true && FieldMotion.OnPitch(ram) &&
                (image.FramesPerStep == 2 || image.FramesPerStep == 3);
            _panPose = false;
            if (!_trackPan || SmoothMotion) _havePose = false;
            // A corrected snapshot can have a different scroll from the last
            // prediction. Project the whole step from its own camera origin.
            if (_trackPan && StepState.Rules?.Netplay == true)
            {
                if (_havePose || _moving) _fieldCamera.StartAt(image.Camera.ScrollX, image.Camera.ScrollY);
                // Current has no starting pose on the first step of a rewind.
                // Never average its recorded picture with the discarded prediction.
                else _fieldCamera.Reset();
            }
            if (_moving) (_motion ??= new FieldMotion()).Begin(ram);
            ClassicMatchStep.Run(ram, rom, this, apu, this, StepState);
            _moving = false;
        }

        // IClassicStepHost

        public void Leaf(ushort routine, int x, bool ported)
        {
            switch (routine)
            {
                case 0xFF14: // The next NMI can use this step's depth list even when far $11 is absent.
                    _pendingList = _moving;
                    break;
                case 0xC326:                                                    // CF93 field setup (only caller C541)
                    _mirroringAfterFieldSetup = true;
                    _cliAfterFieldSetup = true;
                    break;
                case 0xEE7D when _mirroringAfterFieldSetup:                     // CFC2: $A000 := 1 just before EE7D
                    Bus.Write(0xA000, 1);
                    _mirroringAfterFieldSetup = false;
                    _backgroundBanksPending = true;
                    break;
                case 0xDE0B when _cliAfterFieldSetup:                           // D01D CLI, then C544 JSR DE0B
                    InterruptDisable = false;
                    _cliAfterFieldSetup = false;
                    break;
                case 0xEE9A:                                                    // CFB2: sprite CHR banks R2..R5
                    _spriteBanksPending = true;
                    break;
                case 0xFF10:                                                    // far $10 (02:B429) and far $05 (01:B8A1)
                case 0xFF05:                                                    // both end with JSR EE9A (ClassicMatchStep.CallFar)
                    _spriteBanksPending = true;
                    break;
                case 0xCA58:                                                    // CA4B: $A000 := 0 in CA1F, before CA58
                    Bus.Write(0xA000, 0);
                    break;
                case 0xD04F:                                                    // C73A JSR D04F, INC $59, C73F SEI
                    InterruptDisable = true;
                    break;
            }
        }

        // Current draws the pose at step entry. Preserve its list before the
        // sprite build consumes it, keeping the simulation's next pose separate.
        private void CaptureFieldPose(ReadOnlySpan<byte> ram)
        {
            if (_havePose && (!Quiet || CaptureCorrections))
            {
                var state = new ClassicMatchState(ram);
                _panPose = state.CameraX != state.SpriteCameraX || state.CameraY != state.SpriteCameraY;
                if (_panPose) (_motion ??= new FieldMotion()).Begin(_spriteRam);
            }
            if (DrawFieldNumbers || _trackPan) ram.CopyTo(_spriteRam);
            // A quiet network step still supplies the corrected predecessor
            // for the next visible step, even when it produced no replay frame.
            _havePose = _trackPan && !SmoothMotion;
            if (!_panPose) return;
            Sprites!.CopyBuildList(_spriteRam);
            _motion!.End(_spriteRam);
        }

        public void Execute(ushort routine, Span<byte> ram, int x, byte a)
        {
            ApplySpriteBanks(ram);
            FieldCamera(ram);
            if (!ClassicHeadlessHost.IsPresentation(routine)) { _headless.Execute(routine, ram, x, a); return; }   // throws
            ClassicPrgRom rom = _rom ?? throw new InvalidOperationException("Execute outside Step.");
            if (routine == ClassicMatchStep.Far(0x01))
            {
                CaptureFieldPose(ram);
                Sprites?.Players?.Update(ram, rom, State, StepState);           // E16.c: T358's frames and colours of this frame
                if (Sprites != null) Sprites.FullHeight = StepState.ViewRule == ClassicViewRule.Fill;
                if (Sprites != null) Sprites.HideSlotMarkers = DrawFieldNumbers;
                if (Sprites != null) Sprites.Supers = StepState.CustomSupers;               // E27.i: whose ball art
                Sprites?.Build(ram, rom);                                       // before 8031 consumes $F4
                if (Sprites != null) Weather.BeforeSpriteBuild(ram);
                ClassicSpriteOam.Run(ram, rom);
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x01);
            }
            else if (routine == ClassicMatchStep.Far(0x11))
            {
                Sprites?.SaveList(ram);                                         // the depth order before the flicker
                if (_pendingList) CaptureMotion(ram, rom);
                ClassicSpriteFlicker.Run(ram);
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x11);
            }
            else if (routine == ClassicMatchStep.Far(0x03)) { ClassicSetupText.Run(ram, rom, Bus); ClassicCpuSpace.FarCallEffects(ram, rom, 0x03); }
            else if (routine == 0xDE0B) ClassicBackgroundBank.Run(ram, Bus);
            else if (routine == 0xDE47) { _field?.UpdateMap(ram, rom); ClassicGraphicsStream.Run(ram, rom, Bus); }
            else if (routine == 0xF3A5) ClassicHudBuffer.Run(ram);
            else
            {
                ClassicFieldNameTables.Run(ram, rom, Bus);                      // E3D9
                if (_field != null) { _field.Load(ram, rom); _field.ResetView(); }
            }
        }

        public void ReadPads(Span<byte> pads) => _headless.ReadPads(pads);

        private static bool CareerResults(ClassicImageReader image) => image.Screen == 3 && image.Subscreen == 1;

        private void CaptureMotion(Span<byte> ram, ClassicPrgRom rom)
        {
            _pendingList = false;
            var image = new ClassicImageReader(ram);
            if (image.MatchFlags >= 0x80 || StepState.Pause != 0) return;
            if (FieldMotion.OnPitch(ram)) Sprites?.Players?.Preview(ram, rom, StepState);
            else if (!StadiumArt.IsStadium(ram) && !CareerResults(image)) return;
            _motion!.End(ram);
        }

        // IClassicFrameSink

        public void Nmi(Span<byte> ram)
        {
            if (StepState.Replay.Playing)
            {
                // The client replaces this frame with the recorded picture, keeping live audio.
                if (!Quiet) _output?.Invoke(_frame);
                return;
            }
            ClassicPrgRom rom = _rom ?? throw new InvalidOperationException("NMI outside Step.");
            // Kickoff, restarts and score screens have no pre-flicker hook. Capture once,
            // after visibility and before any of the video callbacks can change the list.
            if (_pendingList) CaptureMotion(ram, rom);
            ApplySpriteBanks(ram);
            FieldCamera(ram);
            var image = new ClassicImageReader(ram);
            int flag = image.InterruptFlags & 0xC0;
            if (flag == 0)
            {
                UnexpectedWaitNmis++;
                WaitNmi(ram);
                return;
            }
            // E38.b: a faster match ends the step before all three VRAM phases have had an NMI.
            bool finishMatchUploads = (StepState.Rules?.SimulationFps ?? StepState.ClassicSimulationFps) != 20
                && image.FrameDelay + 1 == image.FramesPerStep;
            ClassicNmiFrame.Run(ram, rom, Bus, null, 6, coreEffects: false, finishMatchUploads: finishMatchUploads);
            _split = flag == 0xC0 && !InterruptDisable ? ClassicHudSplit.Run(ram, 6) : null;
            if (_split != null) SplitIrqs++;
            Render(ram);
            // Core runs this NMI's weather right after the sink (07:FCAF); the second precipitation set takes the same
            // step here, so both sets are one frame ahead of the frame just drawn, as OAM is.
            if (flag == 0xC0) Weather.BeforeWeatherUpdate(ram);
            if (flag == 0xC0 && Sprites != null && StepState.ViewRule != ClassicViewRule.Classic) Weather.Nmi(ram, rom);
        }

        public void WaitNmi(Span<byte> ram)
        {
            ApplySpriteBanks(ram);
            Bus.Write(0x2000, (byte)(new ClassicImageReader(ram).ControlShadow & 0x7F));                       // FBCB-FBD1
            Bus.Read(0x2002);                                                   // FBD4
            _split = null;
            Render(ram);
        }

        /// <summary>07:E828: the verified loader port (E4.3.u) runs on a copy of the RAM for its PPU and mapper writes;
        /// Core applies the RAM effects itself right after.</summary>
        public void ScreenLoad(Span<byte> ram, byte screen)
        {
            ClassicPrgRom rom = _rom ?? throw new InvalidOperationException("Screen load outside Step.");
            ApplySpriteBanks(ram);
            FieldCamera(ram);
            ram.CopyTo(_scratch);
            // T358 03:B8BE selects $0E/$0F for gap codes 0/1. Both records at FE:EA90/EA98
            // use the original's $11 crowd. Core still schedules the wave / blocks by gap.
            if (Stadium != null && new ClassicMatchState(ram).Screen == 0 && screen == 0x10) screen = 0x11;
            ClassicScreenLoaderPpu.Run(_scratch, rom, Bus, screen);
            ScreenLoads++;
        }

        /// <summary>Full-screen loads (07:E828) drawn so far.</summary>
        public int ScreenLoads { get; private set; }

        /// <summary>PPU-only routines inside Core's ports: 01:B55C (scoreboard) and 01:B955 (border) of far $05, drawn by
        /// <see cref="ClassicScoreBoard"/> on a copy of the RAM (Core applies the RAM effects right after).</summary>
        public void PpuRoutine(Span<byte> ram, int sourceBank, ushort routine)
        {
            ClassicPrgRom rom = _rom ?? throw new InvalidOperationException("PPU routine outside Step.");
            if (sourceBank == 7 && routine == 0xEE9A)                           // ported screens: EE9A at its place
            {
                _spriteBanksPending = true;
                ApplySpriteBanks(ram);
                Bus.Write(0x8000, 5);                                           // EE9A leaves R5 selected
                return;
            }
            ApplySpriteBanks(ram);
            FieldCamera(ram);
            ram.CopyTo(_scratch);
            if (sourceBank == 1 && routine == 0xB55C) ClassicScoreBoard.Scores(_scratch, rom, Bus);
            else if (sourceBank == 1 && routine == 0xB955) ClassicScoreBoard.Border(_scratch, rom, Bus);
            else if (sourceBank == 5 && routine == 0xBE34) ClassicChrTextCopy.Run(_scratch, Bus);
            else if (sourceBank == 5 && (routine == 0x8953 || routine == 0x8947)) ClassicResultsMarks.Run(_scratch, rom, Bus, routine == 0x8953);
            else throw new NotSupportedException($"PPU routine {sourceBank:X2}:{routine:X4} has no presentation port.");
        }

        public void VramUpload(Span<byte> ram)
        {
            ClassicPrgRom rom = _rom ?? throw new InvalidOperationException("VRAM upload outside Step.");
            FieldCamera(ram);
            ClassicVramDispatch.Run(ram, rom, Bus);
        }

        // 05:B4F2 starts at B52D[side]. T358Machine: +/- $0480 per three video
        // frames, first visible pose at 7. $6E45 sets bit 6 (no camera lead) from
        // the start. Recompute the short pan from the step number so a replay cannot
        // advance it twice. Only the picture uses these coordinates.
        private int GoalRun(ReadOnlySpan<byte> ram)
        {
            var image = new ClassicImageReader(ram);
            int side = (image.Team(0).SideFlags & 1) != 0 ? 0 : 1;
            int frames = image.FramesPerStep == 0 ? 1 : image.FramesPerStep;
            int step = (image.Frame - _runStart) & 255;
            int frame = step * 3 + (image.FrameDelay - 1) * 3 / frames + 1;
            // The stadium run has its own clock. Keep each step's exact last picture
            // and the original pose clock, including the first six hidden frames.
            int remaining = SmoothMotion && image.FrameDelay < frames ? frames - image.FrameDelay : 0;
            int target = remaining > 0 ? step * 3 + (frames - 1) * 3 / frames + 1 : frame;
            int ticks = target < 5 ? 0 : (target - 5) / 3;
            ram.CopyTo(_run);
            ClassicMatchFlow.ResetCamera(_run);
            var picture = new ClassicImage(_run);
            var runner = picture.Slot(side);
            picture.CameraTarget = (byte)(0x40 | side);
            runner.Facing = side == 0 ? (byte)0x80 : (byte)0;
            int origin = _rom!.ReadWord(ClassicRomAddress.Source(2, (ushort)(0xB52D + 4 * side)));
            int previousX = origin, previousCamera = picture.Camera.ProjectionX;
            for (int tick = 0; tick <= ticks; tick++)
            {
                int x = (origin * 2 + tick * (side == 0 ? -9 : 9)) >> 1;
                if (tick == ticks - 1) previousX = x;
                runner.XWord.Write(x);
                if (tick == 0) continue;
                ClassicCamera.Apply(_run);
                ClassicCamera.Follow(_run);
                if (tick == ticks - 1) previousCamera = picture.Camera.ProjectionX;
            }
            if (remaining > 0 && ticks > 0)
            {
                int x = runner.X;
                int camera = picture.Camera.ProjectionX;
                var axis = default(FieldPan.Axis);
                if (SmoothCamera) axis = FieldPan.Axis.Stadium(previousCamera, camera, remaining, frames, out camera);
                else if (frame < 5 + ticks * 3) camera = previousCamera;
                runner.XWord.Write(axis.Position(x, x - previousX, remaining, frames, smooth: true));
                picture.Camera.ProjectionXWord.Write(camera);
            }
            return frame;
        }

        // PPUMASK always equals $4D: the four STA $2001 (07:C417, ECC7, EF60, FD9A) each follow STA $4D with the same
        // value, and nothing else writes $4D. The main code's writes are not reported by Core, so the frame uses $4D.
        private void Render(Span<byte> ram)
        {
            var image = new ClassicImageReader(ram);
            Bus.Write(0x2001, image.MaskShadow);
            StadiumRendered = StadiumArt.IsStadium(ram);                        // E22.c
            _renderer.Skin = StadiumRendered ? Stadium : null;
            _renderer.Stands = StadiumRendered ? StadiumSkin : null;
            bool run = StadiumRendered && image.Subscreen == 5 && Stadium != null && Sprites?.Players != null;
            bool scoreSample = _moving && !run && (StadiumRendered || CareerResults(image)) &&
                _motion!.Draw(_run, ram, ClassicViewRule.Classic, pan: StadiumRendered && SmoothCamera);
            if (run)
            {
                if (_stadiumScreen != 5) _runStart = image.Frame;
                _stadiumFrame = GoalRun(ram);
            }
            if (run || scoreSample && StadiumRendered)
            {
                // Feed the same scroll to the centre, the wings and the figures.
                var projection = new ClassicImageReader(_run).Camera;
                State.T = (State.T & ~0x041F) | ((projection.ProjectionXHigh & 1) << 10) | (projection.ProjectionXLow >> 3);
                State.FineX = projection.ProjectionXLow & 7;
            }
            if (StadiumRendered)
            {
                int t = State.T;
                StadiumScrollX = ((t >> 10) & 1) * 256 + (t & 0x1F) * 8 + State.FineX;
                StadiumScrollY = ((t >> 5) & 0x1F) * 8 + ((t >> 12) & 7);
                _renderer.StandX = StadiumScrollX;
                _renderer.StandY = StadiumScrollY;
            }
            // T358 $64C0 saves $04D6 in $0796. BE42 reuses $04D6 during the run.
            if (StadiumArt.IsGoal(ram))
            {
                if (_scorer < 0) _scorer = image.LastOwner;
            }
            else if (image.Subscreen != 4 && image.Subscreen != 5) _scorer = -1;
            GoalBandFrame = Stadium != null && StadiumArt.IsGoal(ram) ? GoalBandFrame + 1 : 0;
            int screen = image.Screen << 8 | image.Subscreen;
            if (!run) _stadiumFrame = StadiumRendered && screen == _stadiumScreen ? _stadiumFrame + 1 : 1;
            _stadiumScreen = StadiumRendered ? screen : -1;
            if (Quiet && !(CaptureCorrections && (StepState.Replay.Recording || !StepState.ReplayEnabled)))
            {
                // Keep the 60 Hz average on the corrected timeline even when
                // the step is skipped and no replay pixels are requested.
                if (StepState.Rules?.Netplay == true) SampleCamera(ram, out _);
                // E25.u: no pixels and no frame; the field layer's view still moves (EnterView resets the columns entering it).
                FieldViewRendered = false;
                if (_field != null && _field.Loaded && image.Screen == 0 && image.Subscreen != 5 && image.Subscreen < 8)
                {
                    int camera = image.Camera.ScrollX, width = FieldViewWidth;
                    ClassicViewRule rule = StepState.ViewRule;
                    int left = rule == ClassicViewRule.Wide ? WideView.Left(camera) : rule == ClassicViewRule.Fill ? FillView.Left(camera) : camera;
                    if (rule != ClassicViewRule.Classic) _field.EnterView(left, width);
                    else _field.EnterView(left + 8, width - 8);
                }
                _splitNext = 0;
                _split = null;
                Frames++;
                return;
            }
            if (!Quiet && StepState.Pause == 0) StadiumSkin?.TickCrowd(ram);
            if (!Quiet) StadiumSkin?.TickBoards(); // quiet rollback replays do not advance local advertising
            RenderProbe?.Invoke(0);
            RenderField(ram);
            RenderProbe?.Invoke(1);
            _splitNext = 0;
            _renderer.SkipOutputLines = !ConsoleFieldLines && FieldViewRendered && Sprites != null ? FieldLines : 0;
            // T358 hides the old OAM even before the runner appears and during the fade.
            // 05:B53D-B59F leaves all victory figures hidden, with zero movements.
            _stadiumParts.Clear();
            bool themed = StadiumRendered && Stadium != null && (image.Subscreen == 10 ||
                (Sprites?.Players != null && T358Players.HasStadiumFigures(image.Subscreen)));
            bool figures = themed && image.Subscreen != 10 &&
                Sprites!.Players!.EmitStadium(run || scoreSample ? _run.AsSpan() : ram, _stadiumFrame, _stadiumParts, _scorer);
            bool show = State.ShowSprites;
            if (themed) State.ShowSprites = false;
            if (scoreSample && !themed)
            {
                // Without replacement art the original score screens use OAM. Substitute only
                // the displayed copy and leave the console's sprite DMA intact.
                ClassicSpriteOam.Run(_run, _rom!);
                var backup = _scratch.AsSpan(0, State.Oam.Length);
                State.Oam.AsSpan().CopyTo(backup);
                new ClassicMatchState(_run).Oam.CopyTo(State.Oam);
                try { RenderConsole(); }
                finally { backup.CopyTo(State.Oam); }
            }
            else RenderConsole();
            State.ShowSprites = show;
            if (figures)
            {
                if (_rom != null) Sprites!.Palettes?.Update(ram, _rom, State, null);
                SpriteLayer.Render(State, _stadiumParts, 0, PpuFrame.Width, PpuFrame.Height, _frame.Pixels, NoBackground, false, Sprites!.Players);
            }
            RenderProbe?.Invoke(2);
            _split = null;
            Frames++;
            _output?.Invoke(_frame);
        }

        private void RenderConsole()
        {
            // ClassicHudSplit emits the IRQ accesses in cycle order. Only the lines
            // between its first and last accesses need the full dot callback.
            var writes = _split;
            if (writes != null && writes.Count != 0)
                _renderer.RenderFrame(_frame, _splitHook, writes[0].Line, writes[writes.Count - 1].Line);
            else
                _renderer.RenderFrame(_frame, null);
        }

        // Raster accesses are applied before the renderer processes dot + 1 (the calibration of MesenFrameTests).
        private void SplitHook(int line, int dot)
        {
            IReadOnlyList<RasterWrite>? split = _split;
            if (split == null) return;
            while (_splitNext < split.Count && split[_splitNext].Line == line && (split[_splitNext].Dot + 1 <= dot || dot == 340))
            {
                RasterWrite w = split[_splitNext++];
                if (w.Address == 0x2002) Bus.Read(0x2002);
                else Bus.Write(w.Address, w.Value);
            }
        }
    }
}
