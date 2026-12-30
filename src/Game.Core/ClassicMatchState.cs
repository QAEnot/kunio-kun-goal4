using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Core
{
    /// <summary>A borrowed view of the CPU portion of a match, snapshot or drawing sample.
    /// Individual reads also work on prefixes containing the requested field. Complete field,
    /// scoreboard and team views retain their existing full-image checks.</summary>
    public readonly ref struct ClassicMatchState
    {
        private readonly ReadOnlySpan<byte> _ram;
        public ClassicMatchState(ReadOnlySpan<byte> ram) =>
            _ram = ram.Length > ClassicMatch.StateSize ? ram.Slice(0, ClassicMatch.StateSize) : ram;

        private ClassicImageReader Image => new ClassicImageReader(_ram);
        public ClassicFieldState Fields => new ClassicFieldState(_ram);
        public ClassicScoreboard Scoreboard => new ClassicScoreboard(_ram);
        public ClassicTeamState Team(int side) => new ClassicTeamState(_ram, side);

        public byte Mode => Image.Mode;
        public byte Screen => Image.Screen;
        public byte Subscreen => Image.Subscreen;
        public byte Flags => Image.MatchFlags;
        public byte Frame => Image.Frame;
        public byte FramesPerStep => Image.FramesPerStep;
        public byte HalfIndex => Image.HalfIndex;
        public byte FieldTune => Image.FieldTune;
        public byte Restart => Image.Restart;
        public byte ShootoutCounter => Image.ShootoutCounter;
        public byte FadeFlags => Image.FadeFlags;
        public byte SceneTimer => Image.SceneTimer;
        public bool Shootout => (Mode & 0x20) != 0;
        public bool OnField => Screen == 0 && Subscreen == 2;
        public bool PauseFlag => (Flags & 0x80) != 0;
        public byte LastOwner => Image.LastOwner;
        public bool Held => (Image.Ball.StateFlags & 0x40) != 0;
        public byte LeftBcd => Image.Team(0).Score;
        public byte RightBcd => Image.Team(1).Score;
        public byte LeftFlags => Image.Team(0).SideFlags;
        public byte AssignedObject(int pad) => (uint)pad < ClassicPadPoll.PadCount
            ? Image.Assignment(pad) : throw new ArgumentOutOfRangeException(nameof(pad));

        public byte RosterIndex(int player)
        {
            CheckPlayer(player);
            return Image.Roster(player);
        }

        public byte Health(int player)
        {
            CheckPlayer(player);
            return Image.Slot(player).Health;
        }

        internal static void CheckPlayer(int player)
        {
            if ((uint)player >= ClassicFieldState.PlayerCount) throw new ArgumentOutOfRangeException(nameof(player));
        }

        public ClassicFieldObject Object(int index)
        {
            ClassicFieldState.CheckObject(index);
            return new ClassicFieldObject(_ram.Slice(index));
        }

        public byte Animation(int index)
        {
            ClassicFieldState.CheckObject(index);
            return Image.Slot(index).Animation;
        }

        public byte Facing(int index) => Object(index).Facing;
        public byte Movement(int index) => Object(index).Movement;
        public byte HeightLow(int index) => Object(index).HeightLow;
        public ushort CameraX => Image.Camera.ScrollX;
        public ushort CameraY => Image.Camera.ScrollY;
        public ushort SpriteCameraX => Image.Camera.ProjectionX;
        public ushort SpriteCameraY => Image.Camera.ProjectionY;
        public byte SpriteOffsetY => Image.SpriteOffsetY;
        public byte Surface => Image.Surface;
        public byte WindStrength => Image.WindStrength;
        public byte WeatherEffect => Image.WeatherEffect;
        public byte GroundBank => Image.FieldChr;

        // The driver can run in a separate image for the menus or sound effects.
        public byte ActiveTune => (Image.SoundFlags & 2) != 0 ? Image.SoundId : (byte)0;
        public int EffectChannels
        {
            get
            {
                int mask = 0;
                for (int channel = 4; channel <= 8; channel++)
                    if (Image.SoundChannelFlags(channel) != 0) mask |= 1 << channel;
                return mask;
            }
        }

        internal void CopyImageTo(Span<byte> destination) => _ram.Slice(0, ClassicMatch.StateSize).CopyTo(destination);
        internal ReadOnlySpan<byte> CurrentSpriteList => SpriteList(Image.SpriteCount);
        internal ReadOnlySpan<byte> SpriteList(int count) => _ram.Slice(ClassicLayout.Table.SpriteList, count);
        internal ReadOnlySpan<byte> PaletteBuffer => _ram.Slice(ClassicLayout.Table.Palette, 0x20);
        internal ReadOnlySpan<byte> Oam => _ram.Slice(ClassicLayout.Table.OamY, 256);
        internal ReadOnlySpan<byte> WeatherOam => _ram.Slice(ClassicLayout.Table.OamY, 12 * 4);

        // A separate drawing sample runs the original precipitation routines.
        // Transfer the four 12-byte columns and their phase between samples.
        internal void CopyParticlesTo(Span<byte> target)
        {
            _ram.Slice(ClassicLayout.Table.ParticleX, 4 * 12).CopyTo(target.Slice(ClassicLayout.Table.ParticleX));
            new ClassicImage(target).StormIndex = Image.StormIndex;
        }
    }

    /// <summary>Edits used by the client, replay fixtures and previews. Only the CPU portion
    /// is writable through this view, including when a caller passes a complete snapshot.</summary>
    public readonly ref struct ClassicMatchEditor
    {
        private readonly Span<byte> _ram;
        public ClassicMatchEditor(Span<byte> ram) =>
            _ram = ram.Length > ClassicMatch.StateSize ? ram.Slice(0, ClassicMatch.StateSize) : ram;

        private ClassicImage Image => new ClassicImage(_ram);
        public void SetFieldTune(byte tune) => Image.FieldTune = tune;
        public void SetSubscreen(byte subscreen) => Image.Subscreen = subscreen;
        public void SetScore(int side, byte bcd)
        {
            ClassicTeamState.CheckSide(side);
            Image.Team(side).Score = bcd;
        }

        public void SetHealth(int player, byte value)
        {
            ClassicMatchState.CheckPlayer(player);
            Image.Slot(player).Health = value;
        }

        /// <summary>Move the player flags and last touch. The ball's held bit is independent.</summary>
        public void TransferPossession(int previous, int next)
        {
            ClassicMatchState.CheckPlayer(previous);
            ClassicMatchState.CheckPlayer(next);
            var image = Image;
            image.LastOwner = (byte)next;
            image.Slot(previous).StateFlags &= 0xBF;
            image.Slot(next).StateFlags |= 0x40;
        }

        public void GroundPlayer(int player)
        {
            ClassicMatchState.CheckPlayer(player);
            var slot = Image.Slot(player);
            slot.ZHigh = slot.ZLow = slot.ZFraction = 0;
        }

        internal void SetSpritePosition(int index, int x, int y, int z)
        {
            var slot = Image.Slot(index);
            slot.XWord.Write(x);
            slot.YWord.Write(y);
            slot.ZWord.Write(z);
        }

        internal void ProjectCamera(ClassicMatchState source)
        {
            var camera = Image.Camera;
            ushort x = source.CameraX, y = source.CameraY;
            camera.ProjectionXWord.Write(x);
            camera.ProjectionYWord.Write(y);
        }

        internal void SetSpriteCameraX(int x) => Image.Camera.ProjectionXWord.Write(x);
    }
}
