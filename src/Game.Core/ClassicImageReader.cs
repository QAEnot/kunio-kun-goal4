using System;

namespace Kunio.Game.Core
{
    // Borrowed CPU view for literal ports. An index is an offset in a parallel
    // column, including weather, markers and sentinel values. A shifted access
    // may alias the next column. Public gameplay views validate roster indices.
    // Validate full images at entry points, as some readers only have a prefix.
    internal readonly ref struct ClassicImageReader
    {
        private readonly ReadOnlySpan<byte> _bytes;

        internal ClassicImageReader(ReadOnlySpan<byte> bytes)
        {
            _bytes = bytes;
        }

        internal ClassicObjectSlotReader Slot(int offset) => new ClassicObjectSlotReader(_bytes, offset);
        internal ClassicObjectSlotReader Ball => Slot(ClassicFieldState.BallIndex);
        internal ClassicSideSlotReader Team(int offset) => new ClassicSideSlotReader(_bytes, offset);
        internal byte SideFlagsAt(int offset) => _bytes[ClassicLayout.Side.SideFlags + offset];
        internal ClassicCameraViewReader Camera => new ClassicCameraViewReader(_bytes);

        // Scratch addresses vary with the routine. Keep zero-page addressing
        // distinct from indirect reads and CPU mirror decoding.
        internal ReadOnlySpan<byte> Scratch => _bytes.Length >= 256 ? _bytes.Slice(0, 256) : _bytes;
        internal byte Mirrored(int address) => _bytes[address & 0x7FF];

        internal byte SavedZLow => SavedXLow;
        internal byte SavedZHigh => SavedXHigh;
        internal byte AttributeByte(int offset) => _bytes[ClassicLayout.Match.AttributeControl + offset];
        internal ReadOnlySpan<byte> Conditions => _bytes.Slice(ClassicLayout.Table.Condition, 12);

        internal byte RandomLow => _bytes[ClassicLayout.Match.RandomLow];
        internal byte RandomHigh => _bytes[ClassicLayout.Match.RandomHigh];
        internal byte ControlShadow => _bytes[ClassicLayout.Match.ControlShadow];
        internal byte MaskShadow => _bytes[ClassicLayout.Match.MaskShadow];
        internal byte BankSelect => _bytes[ClassicLayout.Match.BankSelect];
        internal byte InterruptFlags => _bytes[ClassicLayout.Match.InterruptFlags];
        internal byte FrameDelay => _bytes[ClassicLayout.Match.FrameDelay];
        internal byte FixedHudLine => _bytes[ClassicLayout.Match.FixedHudLine];
        internal byte Mode => _bytes[ClassicLayout.Match.Mode];
        internal byte Screen => _bytes[ClassicLayout.Match.Screen];
        internal byte Subscreen => _bytes[ClassicLayout.Match.Subscreen];
        internal byte PreviousSubscreen => _bytes[ClassicLayout.Match.PreviousSubscreen];
        internal byte NextSubscreen => _bytes[ClassicLayout.Match.NextSubscreen];
        internal byte MatchFlags => _bytes[ClassicLayout.Match.MatchFlags];
        internal byte PadCount => _bytes[ClassicLayout.Match.PadCount];
        internal byte CaptainControl => _bytes[ClassicLayout.Match.CaptainControl];
        internal byte SpriteCount => _bytes[ClassicLayout.Match.SpriteCount];
        internal byte SpriteOffsetY => _bytes[ClassicLayout.Match.SpriteOffsetY];
        internal byte FarBank => _bytes[ClassicLayout.Match.FarBank];
        internal byte WeatherScreenX => _bytes[ClassicLayout.Match.WeatherScreenX];
        internal byte WeatherScreenY => _bytes[ClassicLayout.Match.WeatherScreenY];
        internal byte WeatherTimer => _bytes[ClassicLayout.Match.WeatherTimer];
        internal byte WeatherWorkLow => _bytes[ClassicLayout.Match.WeatherWorkLow];
        internal byte WeatherWorkHigh => _bytes[ClassicLayout.Match.WeatherWorkHigh];
        internal byte Frame => _bytes[ClassicLayout.Match.Frame];
        internal byte Rain => _bytes[ClassicLayout.Match.Rain];
        internal byte CameraTarget => _bytes[ClassicLayout.Match.CameraTarget];
        internal byte CameraWork => _bytes[ClassicLayout.Match.CameraWork];
        internal byte WeatherEffect => _bytes[ClassicLayout.Match.WeatherEffect];
        internal byte Profile => _bytes[ClassicLayout.Match.Profile];
        internal byte WeatherOptions => _bytes[ClassicLayout.Match.WeatherOptions];
        internal byte WeatherDirection => _bytes[ClassicLayout.Match.WeatherDirection];
        internal byte LastOwner => _bytes[ClassicLayout.Match.LastOwner];
        internal byte WetTimer => _bytes[ClassicLayout.Match.WetTimer];
        internal byte Transparent => _bytes[ClassicLayout.Match.Transparent];
        internal byte SpecialShot => _bytes[ClassicLayout.Match.SpecialShot];
        internal byte ShotPhase => _bytes[ClassicLayout.Match.ShotPhase];
        internal byte RedShot => _bytes[ClassicLayout.Match.RedShot];
        internal byte SavedXLow => _bytes[ClassicLayout.Match.SavedXLow];
        internal byte SavedXHigh => _bytes[ClassicLayout.Match.SavedXHigh];
        internal byte SavedYLow => _bytes[ClassicLayout.Match.SavedYLow];
        internal byte SavedYHigh => _bytes[ClassicLayout.Match.SavedYHigh];
        internal byte SenderXLow => _bytes[ClassicLayout.Match.SenderXLow];
        internal byte SenderXHigh => _bytes[ClassicLayout.Match.SenderXHigh];
        internal byte SenderYLow => _bytes[ClassicLayout.Match.SenderYLow];
        internal byte SenderYHigh => _bytes[ClassicLayout.Match.SenderYHigh];
        internal byte ShotXLow => _bytes[ClassicLayout.Match.ShotXLow];
        internal byte ShotXHigh => _bytes[ClassicLayout.Match.ShotXHigh];
        internal byte ShotYLow => _bytes[ClassicLayout.Match.ShotYLow];
        internal byte ShotYHigh => _bytes[ClassicLayout.Match.ShotYHigh];
        internal byte SettleTimer => _bytes[ClassicLayout.Match.SettleTimer];
        internal byte FlightTimer => _bytes[ClassicLayout.Match.FlightTimer];
        internal byte ElectricTimer => _bytes[ClassicLayout.Match.ElectricTimer];
        internal byte JuggleTimer => _bytes[ClassicLayout.Match.JuggleTimer];
        internal byte Continent => _bytes[ClassicLayout.Match.Continent];
        internal byte CupRound => _bytes[ClassicLayout.Match.CupRound];
        internal byte LeaguePoints => _bytes[ClassicLayout.Match.LeaguePoints];
        internal byte LeagueLosses => _bytes[ClassicLayout.Match.LeagueLosses];
        internal byte LeagueWins => _bytes[ClassicLayout.Match.LeagueWins];
        internal byte HalfIndex => _bytes[ClassicLayout.Match.HalfIndex];
        internal byte FieldTune => _bytes[ClassicLayout.Match.FieldTune];
        internal byte Restart => _bytes[ClassicLayout.Match.Restart];
        internal byte Attract => _bytes[ClassicLayout.Match.Attract];
        internal byte UploadFlags => _bytes[ClassicLayout.Match.UploadFlags];
        internal byte FadeFlags => _bytes[ClassicLayout.Match.FadeFlags];
        internal byte FadeSpeed => _bytes[ClassicLayout.Match.FadeSpeed];
        internal byte Brightness => _bytes[ClassicLayout.Match.Brightness];
        internal byte FadeTimer => _bytes[ClassicLayout.Match.FadeTimer];
        internal byte FadeCounter => _bytes[ClassicLayout.Match.FadeCounter];
        internal byte ClockFraction => _bytes[ClassicLayout.Match.ClockFraction];
        internal byte ClockUnits => _bytes[ClassicLayout.Match.ClockUnits];
        internal byte ClockTens => _bytes[ClassicLayout.Match.ClockTens];
        internal byte ClockMinutes => _bytes[ClassicLayout.Match.ClockMinutes];
        internal byte OptionCounter => _bytes[ClassicLayout.Match.OptionCounter];
        internal byte Option => _bytes[ClassicLayout.Match.Option];
        internal byte ShootoutCounter => _bytes[ClassicLayout.Match.ShootoutCounter];
        internal byte OptionButton => _bytes[ClassicLayout.Match.OptionButton];
        internal byte OptionOffset => _bytes[ClassicLayout.Match.OptionOffset];
        internal byte OptionPlayer => _bytes[ClassicLayout.Match.OptionPlayer];
        internal byte SceneTimer => _bytes[ClassicLayout.Match.SceneTimer];
        internal byte SceneSpriteCount => _bytes[ClassicLayout.Match.SceneSpriteCount];
        internal byte StormIndex => _bytes[ClassicLayout.Match.StormIndex];
        internal byte FieldVariant => _bytes[ClassicLayout.Match.FieldVariant];
        internal byte FramesPerStep => _bytes[ClassicLayout.Match.FramesPerStep];
        internal byte FootprintCount => _bytes[ClassicLayout.Match.FootprintCount];
        internal byte Puddles => _bytes[ClassicLayout.Match.Puddles];
        internal byte FieldChr => _bytes[ClassicLayout.Match.FieldChr];
        internal byte FieldBank => _bytes[ClassicLayout.Match.FieldBank];
        internal byte FieldColor => _bytes[ClassicLayout.Match.FieldColor];
        internal byte GoalFlag => _bytes[ClassicLayout.Match.GoalFlag];
        internal byte CameraOffset => _bytes[ClassicLayout.Match.CameraOffset];
        internal byte HudDelay => _bytes[ClassicLayout.Match.HudDelay];
        internal byte HudMode => _bytes[ClassicLayout.Match.HudMode];
        internal byte HudReady => _bytes[ClassicLayout.Match.HudReady];
        internal byte HudUpload => _bytes[ClassicLayout.Match.HudUpload];
        internal byte Surface => _bytes[ClassicLayout.Match.Surface];
        internal byte WindLevel => _bytes[ClassicLayout.Match.WindLevel];
        internal byte WindStrength => _bytes[ClassicLayout.Match.WindStrength];
        internal byte WindDirection => _bytes[ClassicLayout.Match.WindDirection];
        internal byte WindXHigh => _bytes[ClassicLayout.Match.WindXHigh];
        internal byte WindXLow => _bytes[ClassicLayout.Match.WindXLow];
        internal byte WindYHigh => _bytes[ClassicLayout.Match.WindYHigh];
        internal byte WindYLow => _bytes[ClassicLayout.Match.WindYLow];
        internal byte WeatherBias => _bytes[ClassicLayout.Match.WeatherBias];
        internal byte CareerResult => _bytes[ClassicLayout.Match.CareerResult];
        internal byte OccupiedDirections => _bytes[ClassicLayout.Match.OccupiedDirections];
        internal byte BlockedDirections => _bytes[ClassicLayout.Match.BlockedDirections];
        internal byte RestartTimer => _bytes[ClassicLayout.Match.RestartTimer];
        internal byte RestartOwner => _bytes[ClassicLayout.Match.RestartOwner];
        internal byte PenaltyPhase => _bytes[ClassicLayout.Match.PenaltyPhase];
        internal byte PenaltyAim => _bytes[ClassicLayout.Match.PenaltyAim];
        internal byte AttributeControl => _bytes[ClassicLayout.Match.AttributeControl];
        internal byte TileControl => _bytes[ClassicLayout.Match.TileControl];
        internal byte PaletteControl => _bytes[ClassicLayout.Match.PaletteControl];
        internal byte AttributeAddressHigh => _bytes[ClassicLayout.Match.AttributeAddressHigh];
        internal byte AttributeAddressLow => _bytes[ClassicLayout.Match.AttributeAddressLow];
        internal byte AttributeCount => _bytes[ClassicLayout.Match.AttributeCount];
        internal byte TileAddressHigh => _bytes[ClassicLayout.Match.TileAddressHigh];
        internal byte TileAddressLow => _bytes[ClassicLayout.Match.TileAddressLow];
        internal byte TileCount => _bytes[ClassicLayout.Match.TileCount];
        internal byte PaletteAddressHigh => _bytes[ClassicLayout.Match.PaletteAddressHigh];
        internal byte PaletteAddressLow => _bytes[ClassicLayout.Match.PaletteAddressLow];
        internal byte PaletteCount => _bytes[ClassicLayout.Match.PaletteCount];
        internal byte PassMode => _bytes[ClassicLayout.Match.PassMode];
        internal byte RestartDelay => _bytes[ClassicLayout.Match.RestartDelay];
        internal byte SoundId => _bytes[ClassicLayout.Match.SoundId];
        internal byte SoundChannelFlags(int channel) => _bytes[0x715 + channel];
        internal byte SoundFlags => _bytes[ClassicLayout.Match.SoundFlags];
        internal byte SoundRequest => _bytes[ClassicLayout.Match.SoundRequest];

        internal byte PadHold(int index) => _bytes[ClassicLayout.Table.PadHold + index];
        internal byte PadPress(int index) => _bytes[ClassicLayout.Table.PadPress + index];
        internal byte SpriteList(int index) => _bytes[ClassicLayout.Table.SpriteList + index];
        internal byte SpriteKey(int index) => _bytes[ClassicLayout.Table.SpriteKey + index];
        internal byte ParticleX(int index) => _bytes[ClassicLayout.Table.ParticleX + index];
        internal byte ParticleY(int index) => _bytes[ClassicLayout.Table.ParticleY + index];
        internal byte ParticlePhase(int index) => _bytes[ClassicLayout.Table.ParticlePhase + index];
        internal byte ParticleSpeed(int index) => _bytes[ClassicLayout.Table.ParticleSpeed + index];
        internal byte OamY(int index) => _bytes[ClassicLayout.Table.OamY + index];
        internal byte OamTile(int index) => _bytes[ClassicLayout.Table.OamTile + index];
        internal byte OamAttributes(int index) => _bytes[ClassicLayout.Table.OamAttributes + index];
        internal byte OamX(int index) => _bytes[ClassicLayout.Table.OamX + index];
        internal byte Roster(int index) => _bytes[ClassicLayout.Table.Roster + index];
        internal byte LeagueResult(int index) => _bytes[ClassicLayout.Table.LeagueResult + index];
        internal byte CupTeam(int index) => _bytes[ClassicLayout.Table.CupTeam + index];
        internal byte Assignment(int index) => _bytes[ClassicLayout.Table.Assignment + index];
        internal byte ActionEdge(int index) => _bytes[ClassicLayout.Table.ActionEdge + index];
        internal byte HudTile(int index) => _bytes[ClassicLayout.Table.HudTile + index];
        internal byte BackgroundPalette(int index) => _bytes[ClassicLayout.Table.BackgroundPalette + index];
        internal byte SpritePalette(int index) => _bytes[ClassicLayout.Table.SpritePalette + index];
        internal byte SpriteBank(int index) => _bytes[ClassicLayout.Table.SpriteBank + index];
        internal byte BackgroundBank(int index) => _bytes[ClassicLayout.Table.BackgroundBank + index];
        internal byte Condition(int index) => _bytes[ClassicLayout.Table.Condition + index];
        internal byte FootprintHigh(int index) => _bytes[ClassicLayout.Table.FootprintHigh + index];
        internal byte FootprintLow(int index) => _bytes[ClassicLayout.Table.FootprintLow + index];
        internal byte Attribute(int index) => _bytes[ClassicLayout.Table.Attribute + index];
        internal byte Tile(int index) => _bytes[ClassicLayout.Table.Tile + index];
        internal byte Palette(int index) => _bytes[ClassicLayout.Table.Palette + index];
    }

    internal readonly ref struct ClassicObjectSlotReader
    {
        private readonly ReadOnlySpan<byte> _bytes;
        private readonly int _offset;

        internal ClassicObjectSlotReader(ReadOnlySpan<byte> bytes, int offset)
        {
            _bytes = bytes;
            _offset = offset;
        }

        internal byte SpriteSet => _bytes[ClassicLayout.Object.SpriteSet + _offset];
        internal byte Animation => _bytes[ClassicLayout.Object.Animation + _offset];
        internal byte AnimationTimer => _bytes[ClassicLayout.Object.AnimationTimer + _offset];
        internal byte AnimationFrame => _bytes[ClassicLayout.Object.AnimationFrame + _offset];
        internal byte Visibility => _bytes[ClassicLayout.Object.Visibility + _offset];
        internal byte Surface => _bytes[ClassicLayout.Object.Surface + _offset];
        internal byte XFraction => _bytes[ClassicLayout.Object.XFraction + _offset];
        internal byte XLow => _bytes[ClassicLayout.Object.XLow + _offset];
        internal byte XHigh => _bytes[ClassicLayout.Object.XHigh + _offset];
        internal byte YFraction => _bytes[ClassicLayout.Object.YFraction + _offset];
        internal byte YLow => _bytes[ClassicLayout.Object.YLow + _offset];
        internal byte YHigh => _bytes[ClassicLayout.Object.YHigh + _offset];
        internal byte ZFraction => _bytes[ClassicLayout.Object.ZFraction + _offset];
        internal byte ZLow => _bytes[ClassicLayout.Object.ZLow + _offset];
        internal byte ZHigh => _bytes[ClassicLayout.Object.ZHigh + _offset];
        internal byte ScreenX => _bytes[ClassicLayout.Object.ScreenX + _offset];
        internal byte LiftedY => _bytes[ClassicLayout.Object.LiftedY + _offset];
        internal byte ScreenY => _bytes[ClassicLayout.Object.ScreenY + _offset];
        internal byte VelocityXLow => _bytes[ClassicLayout.Object.VelocityXLow + _offset];
        internal byte VelocityXHigh => _bytes[ClassicLayout.Object.VelocityXHigh + _offset];
        internal byte VelocityYLow => _bytes[ClassicLayout.Object.VelocityYLow + _offset];
        internal byte VelocityYHigh => _bytes[ClassicLayout.Object.VelocityYHigh + _offset];
        internal byte VelocityZLow => _bytes[ClassicLayout.Object.VelocityZLow + _offset];
        internal byte VelocityZHigh => _bytes[ClassicLayout.Object.VelocityZHigh + _offset];
        internal byte GravityLow => _bytes[ClassicLayout.Object.GravityLow + _offset];
        internal byte GravityHigh => _bytes[ClassicLayout.Object.GravityHigh + _offset];
        internal byte Movement => _bytes[ClassicLayout.Object.Movement + _offset];
        internal byte AnimationDirection => _bytes[ClassicLayout.Object.AnimationDirection + _offset];
        internal byte QueuedAction => _bytes[ClassicLayout.Object.QueuedAction + _offset];
        internal byte StateFlags => _bytes[ClassicLayout.Object.StateFlags + _offset];
        internal byte MovementAngle => _bytes[ClassicLayout.Object.MovementAngle + _offset];
        internal byte Facing => _bytes[ClassicLayout.Object.Facing + _offset];
        internal byte NewAngle => _bytes[ClassicLayout.Object.NewAngle + _offset];
        internal byte ActionTimer => _bytes[ClassicLayout.Object.ActionTimer + _offset];
        internal byte Partner => _bytes[ClassicLayout.Object.Partner + _offset];
        internal byte SpeedType => _bytes[ClassicLayout.Object.SpeedType + _offset];
        internal byte Health => _bytes[ClassicLayout.Object.Health + _offset];
        internal byte Skill => _bytes[ClassicLayout.Object.Skill + _offset];
        internal byte Behavior => _bytes[ClassicLayout.Object.Behavior + _offset];
        internal byte Face => _bytes[ClassicLayout.Object.Face + _offset];
        internal byte TargetXLow => _bytes[ClassicLayout.Object.TargetXLow + _offset];
        internal byte TargetXHigh => _bytes[ClassicLayout.Object.TargetXHigh + _offset];
        internal byte TargetYLow => _bytes[ClassicLayout.Object.TargetYLow + _offset];
        internal byte TargetYHigh => _bytes[ClassicLayout.Object.TargetYHigh + _offset];
        internal byte Control => _bytes[ClassicLayout.Object.Control + _offset];
        internal byte AiOrder => _bytes[ClassicLayout.Object.AiOrder + _offset];
        internal byte AiTimer => _bytes[ClassicLayout.Object.AiTimer + _offset];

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

    internal readonly ref struct ClassicSideSlotReader
    {
        private readonly ReadOnlySpan<byte> _bytes;
        private readonly int _offset;

        internal ClassicSideSlotReader(ReadOnlySpan<byte> bytes, int offset)
        {
            _bytes = bytes;
            _offset = offset;
        }

        internal byte SideFlags => _bytes[ClassicLayout.Side.SideFlags + _offset];
        internal byte Identity => _bytes[ClassicLayout.Side.Identity + _offset];
        internal byte Score => _bytes[ClassicLayout.Side.Score + _offset];
        internal byte Formation => _bytes[ClassicLayout.Side.Formation + _offset];
        internal byte Tactics => _bytes[ClassicLayout.Side.Tactics + _offset];
        internal byte Nearest => _bytes[ClassicLayout.Side.Nearest + _offset];
        internal byte Distance => _bytes[ClassicLayout.Side.Distance + _offset];
        internal byte Command => _bytes[ClassicLayout.Side.Command + _offset];
        internal byte PassDirection => _bytes[ClassicLayout.Side.PassDirection + _offset];
        internal byte Direction => _bytes[ClassicLayout.Side.Direction + _offset];
        internal byte Request => _bytes[ClassicLayout.Side.Request + _offset];
        internal byte Cue => _bytes[ClassicLayout.Side.Cue + _offset];
        internal byte TargetCue => _bytes[ClassicLayout.Side.TargetCue + _offset];
        internal byte CueTimer => _bytes[ClassicLayout.Side.CueTimer + _offset];
        internal byte KeeperInArea => _bytes[ClassicLayout.Side.KeeperInArea + _offset];
        internal byte SavedKeeper => _bytes[ClassicLayout.Side.SavedKeeper + _offset];
    }

    internal readonly ref struct ClassicCameraViewReader
    {
        private readonly ReadOnlySpan<byte> _bytes;

        internal ClassicCameraViewReader(ReadOnlySpan<byte> bytes)
        {
            _bytes = bytes;
        }

        internal byte ScrollByte(int index) => _bytes[ClassicLayout.Camera.ScrollXLow + index];
        internal byte ProjectionByte(int index) => _bytes[ClassicLayout.Camera.ProjectionXLow + index];
        internal byte ScrollXLow => _bytes[ClassicLayout.Camera.ScrollXLow];
        internal byte ScrollXHigh => _bytes[ClassicLayout.Camera.ScrollXHigh];
        internal byte ScrollYLow => _bytes[ClassicLayout.Camera.ScrollYLow];
        internal byte ScrollYHigh => _bytes[ClassicLayout.Camera.ScrollYHigh];
        internal byte ProjectionXLow => _bytes[ClassicLayout.Camera.ProjectionXLow];
        internal byte ProjectionXHigh => _bytes[ClassicLayout.Camera.ProjectionXHigh];
        internal byte ProjectionYLow => _bytes[ClassicLayout.Camera.ProjectionYLow];
        internal byte ProjectionYHigh => _bytes[ClassicLayout.Camera.ProjectionYHigh];

        internal ushort ScrollX => (ushort)(ScrollXLow | ScrollXHigh << 8);
        internal ushort ScrollY => (ushort)(ScrollYLow | ScrollYHigh << 8);
        internal ushort ProjectionX => (ushort)(ProjectionXLow | ProjectionXHigh << 8);
        internal ushort ProjectionY => (ushort)(ProjectionYLow | ProjectionYHigh << 8);
    }
}
