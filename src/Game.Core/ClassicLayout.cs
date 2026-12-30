using System;

namespace Kunio.Game.Core
{
    // Base addresses from bank_ram.inc. The same bytes have different names during
    // menus, match play and the sound driver. Only the image adapters index them.
    internal static class ClassicLayout
    {
        internal static class Object
        {
            internal const int SpriteSet = 0x61;
            internal const int Animation = 0x74;
            internal const int AnimationTimer = 0x87;
            internal const int AnimationFrame = 0x94;
            internal const int Visibility = 0xD9;
            internal const int Surface = 0x130;
            internal const int XFraction = 0x301;
            internal const int XLow = 0x314;
            internal const int XHigh = 0x327;
            internal const int YFraction = 0x33A;
            internal const int YLow = 0x34D;
            internal const int YHigh = 0x360;
            internal const int ZFraction = 0x373;
            internal const int ZLow = 0x386;
            internal const int ZHigh = 0x399;
            internal const int ScreenX = 0x3AF;
            internal const int LiftedY = 0x3C2;
            internal const int ScreenY = 0x3D5;
            internal const int VelocityXLow = 0x3E8;
            internal const int VelocityXHigh = 0x3F6;
            internal const int VelocityYLow = 0x404;
            internal const int VelocityYHigh = 0x412;
            internal const int VelocityZLow = 0x420;
            internal const int VelocityZHigh = 0x42E;
            internal const int GravityLow = 0x43C;
            internal const int GravityHigh = 0x44A;
            internal const int Movement = 0x459;
            internal const int AnimationDirection = 0x46C;
            internal const int QueuedAction = 0x479;
            internal const int StateFlags = 0x486;
            internal const int MovementAngle = 0x496;
            internal const int Facing = 0x4A3;
            internal const int NewAngle = 0x4B0;
            internal const int ActionTimer = 0x4BD;
            internal const int Partner = 0x4CA;
            internal const int SpeedType = 0x4D7;
            internal const int Health = 0x4E4;
            internal const int Skill = 0x4F1;
            internal const int Behavior = 0x4FD;
            internal const int Face = 0x55C;
            internal const int TargetXLow = 0x620;
            internal const int TargetXHigh = 0x62C;
            internal const int TargetYLow = 0x638;
            internal const int TargetYHigh = 0x644;
            internal const int Control = 0x650;
            internal const int AiOrder = 0x65C;
            internal const int AiTimer = 0x668;
        }

        internal static class Side
        {
            internal const int SideFlags = 0x52A;
            internal const int Identity = 0x52C;
            internal const int Score = 0x52E;
            internal const int Formation = 0x530;
            internal const int Tactics = 0x5D3;
            internal const int Nearest = 0x674;
            internal const int Distance = 0x676;
            internal const int Command = 0x678;
            internal const int PassDirection = 0x67A;
            internal const int Direction = 0x67C;
            internal const int Request = 0x67E;
            internal const int Cue = 0x680;
            internal const int TargetCue = 0x682;
            internal const int CueTimer = 0x684;
            internal const int KeeperInArea = 0x686;
            internal const int SavedKeeper = 0x68C;
        }

        internal static class Camera
        {
            internal const int ScrollXLow = 0xEC;
            internal const int ScrollXHigh = 0xED;
            internal const int ScrollYLow = 0xEE;
            internal const int ScrollYHigh = 0xEF;
            internal const int ProjectionXLow = 0xF0;
            internal const int ProjectionXHigh = 0xF1;
            internal const int ProjectionYLow = 0xF2;
            internal const int ProjectionYHigh = 0xF3;
        }

        internal static class Match
        {
            internal const int RandomLow = 0x45;
            internal const int RandomHigh = 0x46;
            internal const int ControlShadow = 0x4C;
            internal const int MaskShadow = 0x4D;
            internal const int BankSelect = 0x4E;
            internal const int InterruptFlags = 0x4F;
            internal const int FrameDelay = 0x51;
            internal const int FixedHudLine = 0x56;
            internal const int Mode = 0x57;
            internal const int Screen = 0x58;
            internal const int Subscreen = 0x59;
            internal const int PreviousSubscreen = 0x5A;
            internal const int NextSubscreen = 0x5B;
            internal const int MatchFlags = 0x5C;
            internal const int PadCount = 0x5D;
            internal const int CaptainControl = 0x5F;
            internal const int SpriteCount = 0xF4;
            internal const int SpriteOffsetY = 0xF5;
            internal const int FarBank = 0xF6;
            internal const int WeatherScreenX = 0x13D;
            internal const int WeatherScreenY = 0x13E;
            internal const int WeatherTimer = 0x13F;
            internal const int WeatherWorkLow = 0x140;
            internal const int WeatherWorkHigh = 0x141;
            internal const int Frame = 0x300;
            internal const int Rain = 0x3AC;
            internal const int CameraTarget = 0x3AD;
            internal const int CameraWork = 0x3AE;
            internal const int WeatherEffect = 0x466;
            internal const int Profile = 0x493;
            internal const int WeatherOptions = 0x494;
            internal const int WeatherDirection = 0x495;
            internal const int LastOwner = 0x4D6;
            internal const int WetTimer = 0x50D;
            internal const int Transparent = 0x50E;
            internal const int SpecialShot = 0x50F;
            internal const int ShotPhase = 0x510;
            internal const int RedShot = 0x512;
            internal const int SavedXLow = 0x513;
            internal const int SavedXHigh = 0x514;
            internal const int SavedYLow = 0x515;
            internal const int SavedYHigh = 0x516;
            internal const int SenderXLow = 0x517;
            internal const int SenderXHigh = 0x518;
            internal const int SenderYLow = 0x519;
            internal const int SenderYHigh = 0x51A;
            internal const int ShotXLow = 0x51B;
            internal const int ShotXHigh = 0x51C;
            internal const int ShotYLow = 0x51D;
            internal const int ShotYHigh = 0x51E;
            internal const int SettleTimer = 0x523;
            internal const int FlightTimer = 0x524;
            internal const int ElectricTimer = 0x525;
            internal const int JuggleTimer = 0x526;
            internal const int Continent = 0x529;
            internal const int CupRound = 0x54A;
            internal const int LeaguePoints = 0x555;
            internal const int LeagueLosses = 0x557;
            internal const int LeagueWins = 0x558;
            internal const int HalfIndex = 0x559;
            internal const int FieldTune = 0x55A;
            internal const int Restart = 0x55B;
            internal const int Attract = 0x58B;
            internal const int UploadFlags = 0x5AB;
            internal const int FadeFlags = 0x5B2;
            internal const int FadeSpeed = 0x5B3;
            internal const int Brightness = 0x5B4;
            internal const int FadeTimer = 0x5B5;
            internal const int FadeCounter = 0x5B6;
            internal const int ClockFraction = 0x5BE;
            internal const int ClockUnits = 0x5BF;
            internal const int ClockTens = 0x5C0;
            internal const int ClockMinutes = 0x5C1;
            internal const int OptionCounter = 0x5C9;
            internal const int Option = 0x5CA;
            internal const int ShootoutCounter = 0x5CC;
            internal const int OptionButton = 0x5CD;
            internal const int OptionOffset = 0x5CE;
            internal const int OptionPlayer = 0x5D1;
            internal const int SceneTimer = 0x5E2;
            internal const int SceneSpriteCount = 0x5E3;
            internal const int StormIndex = 0x5E4;
            internal const int FieldVariant = 0x5E5;
            internal const int FramesPerStep = 0x5E6;
            internal const int FootprintCount = 0x5F0;
            internal const int Puddles = 0x5F1;
            internal const int FieldChr = 0x5F2;
            internal const int FieldBank = 0x5F3;
            internal const int FieldColor = 0x5F4;
            internal const int GoalFlag = 0x5F5;
            internal const int CameraOffset = 0x5F6;
            internal const int HudDelay = 0x5F7;
            internal const int HudMode = 0x5F8;
            internal const int HudReady = 0x5F9;
            internal const int HudUpload = 0x5FA;
            internal const int Surface = 0x5FB;
            internal const int WindLevel = 0x5FC;
            internal const int WindStrength = 0x5FD;
            internal const int WindDirection = 0x5FE;
            internal const int WindXHigh = 0x5FF;
            internal const int WindXLow = 0x600;
            internal const int WindYHigh = 0x601;
            internal const int WindYLow = 0x602;
            internal const int WeatherBias = 0x603;
            internal const int CareerResult = 0x61F;
            internal const int OccupiedDirections = 0x688;
            internal const int BlockedDirections = 0x689;
            internal const int RestartTimer = 0x68A;
            internal const int RestartOwner = 0x68B;
            internal const int PenaltyPhase = 0x68E;
            internal const int PenaltyAim = 0x68F;
            internal const int AttributeControl = 0x690;
            internal const int TileControl = 0x691;
            internal const int PaletteControl = 0x692;
            internal const int AttributeAddressHigh = 0x693;
            internal const int AttributeAddressLow = 0x694;
            internal const int AttributeCount = 0x695;
            internal const int TileAddressHigh = 0x6B6;
            internal const int TileAddressLow = 0x6B7;
            internal const int TileCount = 0x6B8;
            internal const int PaletteAddressHigh = 0x6D9;
            internal const int PaletteAddressLow = 0x6DA;
            internal const int PaletteCount = 0x6DB;
            internal const int PassMode = 0x6FC;
            internal const int RestartDelay = 0x6FD;
            internal const int SoundId = 0x700;
            internal const int SoundFlags = 0x7E5;
            internal const int SoundRequest = 0x7FF;
        }

        internal static class Table
        {
            internal const int PadHold = 0x04;
            internal const int PadPress = 0x08;
            internal const int SpriteList = 0xA1;
            internal const int SpriteKey = 0xC1;
            internal const int ParticleX = 0x100;
            internal const int ParticleY = 0x10C;
            internal const int ParticlePhase = 0x118;
            internal const int ParticleSpeed = 0x124;
            internal const int OamY = 0x200;
            internal const int OamTile = 0x201;
            internal const int OamAttributes = 0x202;
            internal const int OamX = 0x203;
            internal const int Roster = 0x532;
            internal const int LeagueResult = 0x53E;
            internal const int CupTeam = 0x54B;
            internal const int Assignment = 0x568;
            internal const int ActionEdge = 0x570;
            internal const int HudTile = 0x5A5;
            internal const int BackgroundPalette = 0x5AC;
            internal const int SpritePalette = 0x5AE;
            internal const int SpriteBank = 0x5B8;
            internal const int BackgroundBank = 0x5BC;
            internal const int Condition = 0x5D5;
            internal const int FootprintHigh = 0x5E8;
            internal const int FootprintLow = 0x5EC;
            internal const int Attribute = 0x696;
            internal const int Tile = 0x6B9;
            internal const int Palette = 0x6DC;
        }
    }
}
