using System;

namespace Kunio.Game.Core
{
    // Borrowed CPU view for literal ports. An index is an offset in a parallel
    // column, including weather, markers and sentinel values. A shifted access
    // may alias the next column. Public gameplay views validate roster indices.
    // Validate full images at entry points, as some readers only have a prefix.
    internal readonly ref struct ClassicImage
    {
        private readonly Span<byte> _bytes;

        internal ClassicImage(Span<byte> bytes)
        {
            _bytes = bytes;
        }

        internal const int SpriteListBase = ClassicLayout.Table.SpriteList;
        internal const int ProfileAddress = ClassicLayout.Match.Profile;

        internal static ClassicImage From(Span<byte> ram) => new ClassicImage(ram);
        internal static ClassicImage From(byte[] ram) => new ClassicImage(ram);
        internal static ClassicImageReader From(ReadOnlySpan<byte> ram) => new ClassicImageReader(ram);

        internal ClassicObjectSlot Slot(int offset) => new ClassicObjectSlot(_bytes, offset);
        internal ClassicObjectSlot Ball => Slot(ClassicFieldState.BallIndex);
        internal ClassicSideSlot Team(int offset) => new ClassicSideSlot(_bytes, offset);
        internal ClassicCameraView Camera => new ClassicCameraView(_bytes);

        // Scratch addresses vary with the routine. Keep zero-page addressing
        // distinct from indirect reads and CPU mirror decoding.
        internal ClassicScratch Scratch => new ClassicScratch(_bytes);
        // The AI list is indexed with absolute,Y and can cross the zero page.
        internal ref byte AiCandidateByte(int offset) => ref _bytes[0x2C + offset];
        internal ref byte Mirrored(int address) => ref _bytes[address & 0x7FF];

        internal ClassicWord ScratchWord(int low) => Scratch.Word(low);
        internal ClassicWord WindX => new ClassicWord(_bytes, ClassicLayout.Match.WindXLow, ClassicLayout.Match.WindXHigh);
        internal ClassicWord WindY => new ClassicWord(_bytes, ClassicLayout.Match.WindYLow, ClassicLayout.Match.WindYHigh);

        internal ref byte SavedZLow => ref SavedXLow;
        internal ref byte SavedZHigh => ref SavedXHigh;
        // E9DF reuses a byte of the velocity table while loading the screen.
        internal ref byte PatternAddressHigh => ref Slot(3).VelocityYHigh;
        // 01:B0B9 uses the AI targets as a four-block buffer before kickoff.
        internal Span<byte> FootprintTiles => _bytes.Slice(ClassicLayout.Object.TargetXLow, 16);
        internal ref byte CrowdVariant => ref _bytes[ClassicLayout.Object.TargetXLow + 16];

        internal ref byte AttributeByte(int offset) => ref _bytes[ClassicLayout.Match.AttributeControl + offset];
        internal Span<byte> Conditions => _bytes.Slice(ClassicLayout.Table.Condition, 12);
        // Full-column passes in B26E and TeamStep. Indexed lookups outside the
        // roster still go through Slot so that shifted aliases remain valid.
        internal Span<byte> VisibilityFlags => _bytes.Slice(ClassicLayout.Object.Visibility, 19);
        internal Span<byte> PlayerAiTimers => _bytes.Slice(ClassicLayout.Object.AiTimer, ClassicFieldState.PlayerCount);
        internal Span<byte> PlayerAiOrders => _bytes.Slice(ClassicLayout.Object.AiOrder, ClassicFieldState.PlayerCount);
        internal byte MovementAt(int offset) => _bytes[ClassicLayout.Object.Movement + offset];

        internal ref byte RandomLow => ref _bytes[ClassicLayout.Match.RandomLow];
        internal ref byte RandomHigh => ref _bytes[ClassicLayout.Match.RandomHigh];
        internal ref byte ControlShadow => ref _bytes[ClassicLayout.Match.ControlShadow];
        internal ref byte MaskShadow => ref _bytes[ClassicLayout.Match.MaskShadow];
        internal ref byte BankSelect => ref _bytes[ClassicLayout.Match.BankSelect];
        internal ref byte InterruptFlags => ref _bytes[ClassicLayout.Match.InterruptFlags];
        internal ref byte FrameDelay => ref _bytes[ClassicLayout.Match.FrameDelay];
        internal ref byte FixedHudLine => ref _bytes[ClassicLayout.Match.FixedHudLine];
        internal ref byte Mode => ref _bytes[ClassicLayout.Match.Mode];
        internal ref byte Screen => ref _bytes[ClassicLayout.Match.Screen];
        internal ref byte Subscreen => ref _bytes[ClassicLayout.Match.Subscreen];
        internal ref byte PreviousSubscreen => ref _bytes[ClassicLayout.Match.PreviousSubscreen];
        internal ref byte NextSubscreen => ref _bytes[ClassicLayout.Match.NextSubscreen];
        internal ref byte MatchFlags => ref _bytes[ClassicLayout.Match.MatchFlags];
        internal ref byte PadCount => ref _bytes[ClassicLayout.Match.PadCount];
        internal ref byte CaptainControl => ref _bytes[ClassicLayout.Match.CaptainControl];
        internal ref byte SpriteCount => ref _bytes[ClassicLayout.Match.SpriteCount];
        internal ref byte SpriteOffsetY => ref _bytes[ClassicLayout.Match.SpriteOffsetY];
        internal ref byte FarBank => ref _bytes[ClassicLayout.Match.FarBank];
        internal ref byte WeatherScreenX => ref _bytes[ClassicLayout.Match.WeatherScreenX];
        internal ref byte WeatherScreenY => ref _bytes[ClassicLayout.Match.WeatherScreenY];
        internal ref byte WeatherTimer => ref _bytes[ClassicLayout.Match.WeatherTimer];
        internal ref byte WeatherWorkLow => ref _bytes[ClassicLayout.Match.WeatherWorkLow];
        internal ref byte WeatherWorkHigh => ref _bytes[ClassicLayout.Match.WeatherWorkHigh];
        internal ref byte Frame => ref _bytes[ClassicLayout.Match.Frame];
        internal ref byte Rain => ref _bytes[ClassicLayout.Match.Rain];
        internal ref byte CameraTarget => ref _bytes[ClassicLayout.Match.CameraTarget];
        internal ref byte CameraWork => ref _bytes[ClassicLayout.Match.CameraWork];
        internal ref byte WeatherEffect => ref _bytes[ClassicLayout.Match.WeatherEffect];
        internal ref byte Profile => ref _bytes[ClassicLayout.Match.Profile];
        internal ref byte WeatherOptions => ref _bytes[ClassicLayout.Match.WeatherOptions];
        internal ref byte WeatherDirection => ref _bytes[ClassicLayout.Match.WeatherDirection];
        internal ref byte LastOwner => ref _bytes[ClassicLayout.Match.LastOwner];
        internal ref byte WetTimer => ref _bytes[ClassicLayout.Match.WetTimer];
        internal ref byte Transparent => ref _bytes[ClassicLayout.Match.Transparent];
        internal ref byte SpecialShot => ref _bytes[ClassicLayout.Match.SpecialShot];
        internal ref byte ShotPhase => ref _bytes[ClassicLayout.Match.ShotPhase];
        internal ref byte RedShot => ref _bytes[ClassicLayout.Match.RedShot];
        internal ref byte SavedXLow => ref _bytes[ClassicLayout.Match.SavedXLow];
        internal ref byte SavedXHigh => ref _bytes[ClassicLayout.Match.SavedXHigh];
        internal ref byte SavedYLow => ref _bytes[ClassicLayout.Match.SavedYLow];
        internal ref byte SavedYHigh => ref _bytes[ClassicLayout.Match.SavedYHigh];
        internal ref byte SenderXLow => ref _bytes[ClassicLayout.Match.SenderXLow];
        internal ref byte SenderXHigh => ref _bytes[ClassicLayout.Match.SenderXHigh];
        internal ref byte SenderYLow => ref _bytes[ClassicLayout.Match.SenderYLow];
        internal ref byte SenderYHigh => ref _bytes[ClassicLayout.Match.SenderYHigh];
        internal ref byte ShotXLow => ref _bytes[ClassicLayout.Match.ShotXLow];
        internal ref byte ShotXHigh => ref _bytes[ClassicLayout.Match.ShotXHigh];
        internal ref byte ShotYLow => ref _bytes[ClassicLayout.Match.ShotYLow];
        internal ref byte ShotYHigh => ref _bytes[ClassicLayout.Match.ShotYHigh];
        internal ref byte SettleTimer => ref _bytes[ClassicLayout.Match.SettleTimer];
        internal ref byte FlightTimer => ref _bytes[ClassicLayout.Match.FlightTimer];
        internal ref byte ElectricTimer => ref _bytes[ClassicLayout.Match.ElectricTimer];
        internal ref byte JuggleTimer => ref _bytes[ClassicLayout.Match.JuggleTimer];
        internal ref byte Continent => ref _bytes[ClassicLayout.Match.Continent];
        internal ref byte CupRound => ref _bytes[ClassicLayout.Match.CupRound];
        internal ref byte LeaguePoints => ref _bytes[ClassicLayout.Match.LeaguePoints];
        internal ref byte LeagueLosses => ref _bytes[ClassicLayout.Match.LeagueLosses];
        internal ref byte LeagueWins => ref _bytes[ClassicLayout.Match.LeagueWins];
        internal ref byte HalfIndex => ref _bytes[ClassicLayout.Match.HalfIndex];
        internal ref byte FieldTune => ref _bytes[ClassicLayout.Match.FieldTune];
        internal ref byte Restart => ref _bytes[ClassicLayout.Match.Restart];
        internal ref byte Attract => ref _bytes[ClassicLayout.Match.Attract];
        internal ref byte UploadFlags => ref _bytes[ClassicLayout.Match.UploadFlags];
        internal ref byte FadeFlags => ref _bytes[ClassicLayout.Match.FadeFlags];
        internal ref byte FadeSpeed => ref _bytes[ClassicLayout.Match.FadeSpeed];
        internal ref byte Brightness => ref _bytes[ClassicLayout.Match.Brightness];
        internal ref byte FadeTimer => ref _bytes[ClassicLayout.Match.FadeTimer];
        internal ref byte FadeCounter => ref _bytes[ClassicLayout.Match.FadeCounter];
        internal ref byte ClockFraction => ref _bytes[ClassicLayout.Match.ClockFraction];
        internal ref byte ClockUnits => ref _bytes[ClassicLayout.Match.ClockUnits];
        internal ref byte ClockTens => ref _bytes[ClassicLayout.Match.ClockTens];
        internal ref byte ClockMinutes => ref _bytes[ClassicLayout.Match.ClockMinutes];
        internal ref byte OptionCounter => ref _bytes[ClassicLayout.Match.OptionCounter];
        internal ref byte Option => ref _bytes[ClassicLayout.Match.Option];
        internal ref byte ShootoutCounter => ref _bytes[ClassicLayout.Match.ShootoutCounter];
        internal ref byte OptionButton => ref _bytes[ClassicLayout.Match.OptionButton];
        internal ref byte OptionOffset => ref _bytes[ClassicLayout.Match.OptionOffset];
        internal ref byte OptionPlayer => ref _bytes[ClassicLayout.Match.OptionPlayer];
        internal ref byte SceneTimer => ref _bytes[ClassicLayout.Match.SceneTimer];
        internal ref byte SceneSpriteCount => ref _bytes[ClassicLayout.Match.SceneSpriteCount];
        internal ref byte StormIndex => ref _bytes[ClassicLayout.Match.StormIndex];
        internal ref byte FieldVariant => ref _bytes[ClassicLayout.Match.FieldVariant];
        internal ref byte FramesPerStep => ref _bytes[ClassicLayout.Match.FramesPerStep];
        internal ref byte FootprintCount => ref _bytes[ClassicLayout.Match.FootprintCount];
        internal ref byte Puddles => ref _bytes[ClassicLayout.Match.Puddles];
        internal ref byte FieldChr => ref _bytes[ClassicLayout.Match.FieldChr];
        internal ref byte FieldBank => ref _bytes[ClassicLayout.Match.FieldBank];
        internal ref byte FieldColor => ref _bytes[ClassicLayout.Match.FieldColor];
        internal ref byte GoalFlag => ref _bytes[ClassicLayout.Match.GoalFlag];
        internal ref byte CameraOffset => ref _bytes[ClassicLayout.Match.CameraOffset];
        internal ref byte HudDelay => ref _bytes[ClassicLayout.Match.HudDelay];
        internal ref byte HudMode => ref _bytes[ClassicLayout.Match.HudMode];
        internal ref byte HudReady => ref _bytes[ClassicLayout.Match.HudReady];
        internal ref byte HudUpload => ref _bytes[ClassicLayout.Match.HudUpload];
        internal ref byte Surface => ref _bytes[ClassicLayout.Match.Surface];
        internal ref byte WindLevel => ref _bytes[ClassicLayout.Match.WindLevel];
        internal ref byte WindStrength => ref _bytes[ClassicLayout.Match.WindStrength];
        internal ref byte WindDirection => ref _bytes[ClassicLayout.Match.WindDirection];
        internal ref byte WindXHigh => ref _bytes[ClassicLayout.Match.WindXHigh];
        internal ref byte WindXLow => ref _bytes[ClassicLayout.Match.WindXLow];
        internal ref byte WindYHigh => ref _bytes[ClassicLayout.Match.WindYHigh];
        internal ref byte WindYLow => ref _bytes[ClassicLayout.Match.WindYLow];
        internal ref byte WeatherBias => ref _bytes[ClassicLayout.Match.WeatherBias];
        internal ref byte CareerResult => ref _bytes[ClassicLayout.Match.CareerResult];
        internal ref byte OccupiedDirections => ref _bytes[ClassicLayout.Match.OccupiedDirections];
        internal ref byte BlockedDirections => ref _bytes[ClassicLayout.Match.BlockedDirections];
        internal ref byte RestartTimer => ref _bytes[ClassicLayout.Match.RestartTimer];
        internal ref byte RestartOwner => ref _bytes[ClassicLayout.Match.RestartOwner];
        internal ref byte PenaltyPhase => ref _bytes[ClassicLayout.Match.PenaltyPhase];
        internal ref byte PenaltyAim => ref _bytes[ClassicLayout.Match.PenaltyAim];
        internal ref byte AttributeControl => ref _bytes[ClassicLayout.Match.AttributeControl];
        internal ref byte TileControl => ref _bytes[ClassicLayout.Match.TileControl];
        internal ref byte PaletteControl => ref _bytes[ClassicLayout.Match.PaletteControl];
        internal ref byte AttributeAddressHigh => ref _bytes[ClassicLayout.Match.AttributeAddressHigh];
        internal ref byte AttributeAddressLow => ref _bytes[ClassicLayout.Match.AttributeAddressLow];
        internal ref byte AttributeCount => ref _bytes[ClassicLayout.Match.AttributeCount];
        internal ref byte TileAddressHigh => ref _bytes[ClassicLayout.Match.TileAddressHigh];
        internal ref byte TileAddressLow => ref _bytes[ClassicLayout.Match.TileAddressLow];
        internal ref byte TileCount => ref _bytes[ClassicLayout.Match.TileCount];
        internal ref byte PaletteAddressHigh => ref _bytes[ClassicLayout.Match.PaletteAddressHigh];
        internal ref byte PaletteAddressLow => ref _bytes[ClassicLayout.Match.PaletteAddressLow];
        internal ref byte PaletteCount => ref _bytes[ClassicLayout.Match.PaletteCount];
        internal ref byte PassMode => ref _bytes[ClassicLayout.Match.PassMode];
        internal ref byte RestartDelay => ref _bytes[ClassicLayout.Match.RestartDelay];
        internal ref byte SoundId => ref _bytes[ClassicLayout.Match.SoundId];
        internal ref byte SoundFlags => ref _bytes[ClassicLayout.Match.SoundFlags];
        internal ref byte SoundRequest => ref _bytes[ClassicLayout.Match.SoundRequest];

        internal ref byte PadHold(int index) => ref _bytes[ClassicLayout.Table.PadHold + index];
        internal ref byte PadPress(int index) => ref _bytes[ClassicLayout.Table.PadPress + index];
        internal ref byte SpriteList(int index) => ref _bytes[ClassicLayout.Table.SpriteList + index];
        internal ref byte SpriteKey(int index) => ref _bytes[ClassicLayout.Table.SpriteKey + index];
        internal ref byte ParticleX(int index) => ref _bytes[ClassicLayout.Table.ParticleX + index];
        internal ref byte ParticleY(int index) => ref _bytes[ClassicLayout.Table.ParticleY + index];
        internal ref byte ParticlePhase(int index) => ref _bytes[ClassicLayout.Table.ParticlePhase + index];
        internal ref byte ParticleSpeed(int index) => ref _bytes[ClassicLayout.Table.ParticleSpeed + index];
        internal ref byte OamY(int index) => ref _bytes[ClassicLayout.Table.OamY + index];
        internal ref byte OamTile(int index) => ref _bytes[ClassicLayout.Table.OamTile + index];
        internal ref byte OamAttributes(int index) => ref _bytes[ClassicLayout.Table.OamAttributes + index];
        internal ref byte OamX(int index) => ref _bytes[ClassicLayout.Table.OamX + index];
        internal ref byte Roster(int index) => ref _bytes[ClassicLayout.Table.Roster + index];
        internal ref byte LeagueResult(int index) => ref _bytes[ClassicLayout.Table.LeagueResult + index];
        internal ref byte CupTeam(int index) => ref _bytes[ClassicLayout.Table.CupTeam + index];
        internal ref byte Assignment(int index) => ref _bytes[ClassicLayout.Table.Assignment + index];
        internal ref byte ActionEdge(int index) => ref _bytes[ClassicLayout.Table.ActionEdge + index];
        internal ref byte HudTile(int index) => ref _bytes[ClassicLayout.Table.HudTile + index];
        internal ref byte BackgroundPalette(int index) => ref _bytes[ClassicLayout.Table.BackgroundPalette + index];
        internal ref byte SpritePalette(int index) => ref _bytes[ClassicLayout.Table.SpritePalette + index];
        internal ref byte SpriteBank(int index) => ref _bytes[ClassicLayout.Table.SpriteBank + index];
        internal ref byte BackgroundBank(int index) => ref _bytes[ClassicLayout.Table.BackgroundBank + index];
        internal ref byte Condition(int index) => ref _bytes[ClassicLayout.Table.Condition + index];
        internal ref byte FootprintHigh(int index) => ref _bytes[ClassicLayout.Table.FootprintHigh + index];
        internal ref byte FootprintLow(int index) => ref _bytes[ClassicLayout.Table.FootprintLow + index];
        internal ref byte Attribute(int index) => ref _bytes[ClassicLayout.Table.Attribute + index];
        internal ref byte Tile(int index) => ref _bytes[ClassicLayout.Table.Tile + index];
        internal ref byte Palette(int index) => ref _bytes[ClassicLayout.Table.Palette + index];
    }

    internal readonly ref struct ClassicObjectSlot
    {
        private readonly Span<byte> _bytes;
        private readonly int _offset;

        internal ClassicObjectSlot(Span<byte> bytes, int offset)
        {
            _bytes = bytes;
            _offset = offset;
        }

        internal ref byte SpriteSet => ref _bytes[ClassicLayout.Object.SpriteSet + _offset];
        internal ref byte Animation => ref _bytes[ClassicLayout.Object.Animation + _offset];
        internal ref byte AnimationTimer => ref _bytes[ClassicLayout.Object.AnimationTimer + _offset];
        internal ref byte AnimationFrame => ref _bytes[ClassicLayout.Object.AnimationFrame + _offset];
        internal ref byte Visibility => ref _bytes[ClassicLayout.Object.Visibility + _offset];
        internal ref byte Surface => ref _bytes[ClassicLayout.Object.Surface + _offset];
        internal ref byte XFraction => ref _bytes[ClassicLayout.Object.XFraction + _offset];
        internal ref byte XLow => ref _bytes[ClassicLayout.Object.XLow + _offset];
        internal ref byte XHigh => ref _bytes[ClassicLayout.Object.XHigh + _offset];
        internal ref byte YFraction => ref _bytes[ClassicLayout.Object.YFraction + _offset];
        internal ref byte YLow => ref _bytes[ClassicLayout.Object.YLow + _offset];
        internal ref byte YHigh => ref _bytes[ClassicLayout.Object.YHigh + _offset];
        internal ref byte ZFraction => ref _bytes[ClassicLayout.Object.ZFraction + _offset];
        internal ref byte ZLow => ref _bytes[ClassicLayout.Object.ZLow + _offset];
        internal ref byte ZHigh => ref _bytes[ClassicLayout.Object.ZHigh + _offset];
        internal ref byte ScreenX => ref _bytes[ClassicLayout.Object.ScreenX + _offset];
        internal ref byte LiftedY => ref _bytes[ClassicLayout.Object.LiftedY + _offset];
        internal ref byte ScreenY => ref _bytes[ClassicLayout.Object.ScreenY + _offset];
        internal ref byte VelocityXLow => ref _bytes[ClassicLayout.Object.VelocityXLow + _offset];
        internal ref byte VelocityXHigh => ref _bytes[ClassicLayout.Object.VelocityXHigh + _offset];
        internal ref byte VelocityYLow => ref _bytes[ClassicLayout.Object.VelocityYLow + _offset];
        internal ref byte VelocityYHigh => ref _bytes[ClassicLayout.Object.VelocityYHigh + _offset];
        internal ref byte VelocityZLow => ref _bytes[ClassicLayout.Object.VelocityZLow + _offset];
        internal ref byte VelocityZHigh => ref _bytes[ClassicLayout.Object.VelocityZHigh + _offset];
        internal ref byte GravityLow => ref _bytes[ClassicLayout.Object.GravityLow + _offset];
        internal ref byte GravityHigh => ref _bytes[ClassicLayout.Object.GravityHigh + _offset];
        internal ref byte Movement => ref _bytes[ClassicLayout.Object.Movement + _offset];
        internal ref byte AnimationDirection => ref _bytes[ClassicLayout.Object.AnimationDirection + _offset];
        internal ref byte QueuedAction => ref _bytes[ClassicLayout.Object.QueuedAction + _offset];
        internal ref byte StateFlags => ref _bytes[ClassicLayout.Object.StateFlags + _offset];
        internal ref byte MovementAngle => ref _bytes[ClassicLayout.Object.MovementAngle + _offset];
        internal ref byte Facing => ref _bytes[ClassicLayout.Object.Facing + _offset];
        internal ref byte NewAngle => ref _bytes[ClassicLayout.Object.NewAngle + _offset];
        internal ref byte ActionTimer => ref _bytes[ClassicLayout.Object.ActionTimer + _offset];
        internal ref byte Partner => ref _bytes[ClassicLayout.Object.Partner + _offset];
        internal ref byte SpeedType => ref _bytes[ClassicLayout.Object.SpeedType + _offset];
        internal ref byte Health => ref _bytes[ClassicLayout.Object.Health + _offset];
        internal ref byte Skill => ref _bytes[ClassicLayout.Object.Skill + _offset];
        internal ref byte Behavior => ref _bytes[ClassicLayout.Object.Behavior + _offset];
        internal ref byte Face => ref _bytes[ClassicLayout.Object.Face + _offset];
        internal ref byte TargetXLow => ref _bytes[ClassicLayout.Object.TargetXLow + _offset];
        internal ref byte TargetXHigh => ref _bytes[ClassicLayout.Object.TargetXHigh + _offset];
        internal ref byte TargetYLow => ref _bytes[ClassicLayout.Object.TargetYLow + _offset];
        internal ref byte TargetYHigh => ref _bytes[ClassicLayout.Object.TargetYHigh + _offset];
        internal ref byte Control => ref _bytes[ClassicLayout.Object.Control + _offset];
        internal ref byte AiOrder => ref _bytes[ClassicLayout.Object.AiOrder + _offset];
        internal ref byte AiTimer => ref _bytes[ClassicLayout.Object.AiTimer + _offset];

        internal ClassicWord XWord => FieldWord.X.At(_bytes, _offset);
        internal ClassicWord YWord => FieldWord.Y.At(_bytes, _offset);
        internal ClassicWord ZWord => FieldWord.Z.At(_bytes, _offset);
        internal ClassicWord VelocityXWord => FieldWord.VelocityX.At(_bytes, _offset);
        internal ClassicWord VelocityYWord => FieldWord.VelocityY.At(_bytes, _offset);
        internal ClassicWord VelocityZWord => FieldWord.VelocityZ.At(_bytes, _offset);
        internal ClassicWord GravityWord => FieldWord.Gravity.At(_bytes, _offset);

        internal ushort X => (ushort)(XLow | XHigh << 8);
        internal ushort Y => (ushort)(YLow | YHigh << 8);
        internal ushort Z => (ushort)(ZLow | ZHigh << 8);
        internal ushort VelocityX => (ushort)(VelocityXLow | VelocityXHigh << 8);
        internal ushort VelocityY => (ushort)(VelocityYLow | VelocityYHigh << 8);
        internal ushort VelocityZ => (ushort)(VelocityZLow | VelocityZHigh << 8);
        internal ushort Gravity => (ushort)(GravityLow | GravityHigh << 8);
        internal ushort TargetX => (ushort)(TargetXLow | TargetXHigh << 8);
        internal ushort TargetY => (ushort)(TargetYLow | TargetYHigh << 8);
    }

    internal readonly ref struct ClassicSideSlot
    {
        private readonly Span<byte> _bytes;
        private readonly int _offset;

        internal ClassicSideSlot(Span<byte> bytes, int offset)
        {
            _bytes = bytes;
            _offset = offset;
        }

        internal ref byte SideFlags => ref _bytes[ClassicLayout.Side.SideFlags + _offset];
        internal ref byte Identity => ref _bytes[ClassicLayout.Side.Identity + _offset];
        internal ref byte Score => ref _bytes[ClassicLayout.Side.Score + _offset];
        internal ref byte Formation => ref _bytes[ClassicLayout.Side.Formation + _offset];
        internal ref byte Tactics => ref _bytes[ClassicLayout.Side.Tactics + _offset];
        internal ref byte Nearest => ref _bytes[ClassicLayout.Side.Nearest + _offset];
        internal ref byte Distance => ref _bytes[ClassicLayout.Side.Distance + _offset];
        internal ref byte Command => ref _bytes[ClassicLayout.Side.Command + _offset];
        internal ref byte PassDirection => ref _bytes[ClassicLayout.Side.PassDirection + _offset];
        internal ref byte Direction => ref _bytes[ClassicLayout.Side.Direction + _offset];
        internal ref byte Request => ref _bytes[ClassicLayout.Side.Request + _offset];
        internal ref byte Cue => ref _bytes[ClassicLayout.Side.Cue + _offset];
        internal ref byte TargetCue => ref _bytes[ClassicLayout.Side.TargetCue + _offset];
        internal ref byte CueTimer => ref _bytes[ClassicLayout.Side.CueTimer + _offset];
        internal ref byte KeeperInArea => ref _bytes[ClassicLayout.Side.KeeperInArea + _offset];
        internal ref byte SavedKeeper => ref _bytes[ClassicLayout.Side.SavedKeeper + _offset];
    }

    internal readonly ref struct ClassicCameraView
    {
        private readonly Span<byte> _bytes;

        internal ClassicCameraView(Span<byte> bytes)
        {
            _bytes = bytes;
        }

        internal ref byte ScrollByte(int index) => ref _bytes[ClassicLayout.Camera.ScrollXLow + index];
        internal ref byte ProjectionByte(int index) => ref _bytes[ClassicLayout.Camera.ProjectionXLow + index];
        internal ref byte ScrollXLow => ref _bytes[ClassicLayout.Camera.ScrollXLow];
        internal ref byte ScrollXHigh => ref _bytes[ClassicLayout.Camera.ScrollXHigh];
        internal ref byte ScrollYLow => ref _bytes[ClassicLayout.Camera.ScrollYLow];
        internal ref byte ScrollYHigh => ref _bytes[ClassicLayout.Camera.ScrollYHigh];
        internal ref byte ProjectionXLow => ref _bytes[ClassicLayout.Camera.ProjectionXLow];
        internal ref byte ProjectionXHigh => ref _bytes[ClassicLayout.Camera.ProjectionXHigh];
        internal ref byte ProjectionYLow => ref _bytes[ClassicLayout.Camera.ProjectionYLow];
        internal ref byte ProjectionYHigh => ref _bytes[ClassicLayout.Camera.ProjectionYHigh];

        internal ClassicWord ProjectionXWord => new ClassicWord(_bytes, ClassicLayout.Camera.ProjectionXLow, ClassicLayout.Camera.ProjectionXHigh);
        internal ClassicWord ProjectionYWord => new ClassicWord(_bytes, ClassicLayout.Camera.ProjectionYLow, ClassicLayout.Camera.ProjectionYHigh);

        internal ushort ScrollX => (ushort)(ScrollXLow | ScrollXHigh << 8);
        internal ushort ScrollY => (ushort)(ScrollYLow | ScrollYHigh << 8);
        internal ushort ProjectionX => (ushort)(ProjectionXLow | ProjectionXHigh << 8);
        internal ushort ProjectionY => (ushort)(ProjectionYLow | ProjectionYHigh << 8);
    }

    // The same locations serve as operands, results and pointers in different
    // routines. Indices in this view are zero-page registers, never object slots.
    internal readonly ref struct ClassicScratch
    {
        private readonly Span<byte> _image;

        internal ClassicScratch(Span<byte> image) => _image = image;

        // A constant register folds away the page check. The span still checks
        // short images. Only a borrowed word needs its own bounded view.
        internal ref byte this[int register]
        {
            get
            {
                if ((uint)register >= 256u) throw new IndexOutOfRangeException();
                return ref _image[register];
            }
        }

        private Span<byte> Page => _image.Length >= 256 ? _image.Slice(0, 256) : _image;
        internal ClassicWord Word(int low) => new ClassicWord(Page, low, low + 1);
        // Contiguous registers only. Split and reversed field words still use ClassicWord.
        internal ushort Read16(int low) => (ushort)(this[low] | this[low + 1] << 8);

        internal void Write16(int low, int value)
        {
            this[low] = unchecked((byte)value);
            this[low + 1] = unchecked((byte)(value >> 8));
        }

        internal int Read24(int low) => Read16(low) | this[low + 2] << 16;

        internal void Write24(int low, int value)
        {
            Write16(low, value);
            this[low + 2] = unchecked((byte)(value >> 16));
        }
    }

    // Live pair, including split columns and reversed wind bytes. Read the
    // individual bytes when a routine interleaves stores with PRG reads.
    internal readonly ref struct ClassicWord
    {
        private readonly Span<byte> _bytes;
        private readonly int _low, _high;

        internal ClassicWord(Span<byte> bytes, int low, int high)
        {
            _bytes = bytes;
            _low = low;
            _high = high;
        }

        internal ref byte Low => ref _bytes[_low];
        internal ref byte High => ref _bytes[_high];
        internal ushort Value => (ushort)(Low | High << 8);

        internal void Write(int value)
        {
            Low = unchecked((byte)value);
            High = unchecked((byte)(value >> 8));
        }

        internal void Add(int delta) => Write(Value + delta);
        internal void Negate() => Write(-Value);

        internal void HalveSigned()
        {
            int high = High;
            High = (byte)((high >> 1) | (high & 0x80));
            Low = (byte)((Low >> 1) | ((high & 1) << 7));
        }
    }
}
