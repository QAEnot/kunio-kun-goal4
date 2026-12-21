using System;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>Local artwork in field and stadium name-table coordinates. Zero keeps the live pixel.
    /// Other entries are NES index + 1. Never changes the tile, its priority bit or the gameplay map.</summary>
    public sealed class StadiumSkin
    {
        public const int StandWidth = 512, StandHeight = 240;
        public const int PitchSize = FieldLayer.Width * FieldLayer.Height, StandSize = StandWidth * StandHeight;
        public const int Pitch = 0, Shade = 1, Line = 2, Goal = 3, Fans = 4, Banner = 5, Roles = 6;
        private readonly byte[] _field, _stands, _colours;
        private readonly int _pattern;

        public StadiumSkin(byte[] field, byte[] stands, byte[] colours, int pattern)
        {
            _field = Copy(field, PitchSize);
            _stands = Copy(stands, StandSize);
            _colours = Copy(colours, Roles);
            if ((uint)pattern > 3) throw new ArgumentOutOfRangeException(nameof(pattern));
            _pattern = pattern;
        }

        private static byte[] Copy(byte[] data, int length)
        {
            if (data == null || data.Length != length || Array.Exists(data, c => c > 64))
                throw new ArgumentException("Invalid stadium layer.");
            return (byte[])data.Clone();
        }

        private static byte Tint(byte ink, byte original, byte white) =>
            ink == 0 ? original : StadiumArt.Dim((byte)(ink - 1), white);

        // Pattern is a user-selected decoration. Only transform the field's ground colours.
        // Leave puddles and changed tiles (footprints and moving net) to the live layer.
        public byte FieldPixel(int x, int y, int slot, byte original, byte white, byte light, byte shade)
        {
            byte ink = _field[y * FieldLayer.Width + x];
            if (ink != 0) return Tint(ink, original, white);
            if (slot == 1 || slot == 5 || slot == 13) return Tint(_colours[Line], original, white);
            if (slot == 2 || slot == 14) return Tint(_colours[Goal], original, white);
            if (slot != 0 && slot != 3 && slot != 7) return original;
            bool dark = _pattern switch
            {
                1 => (x & 32) != 0,
                2 => ((x ^ y) & 32) != 0,
                3 => ((x + y) & 32) != 0,
                _ => slot != 0
            };
            return Tint(_colours[dark ? Shade : Pitch], _pattern == 0 ? original : dark ? shade : light, white);
        }

        // The scoreboard and its supports on the second name table stay legible in every design.
        public static bool Scoreboard(int x, int y) => x >= 288 && x < 480 && y >= 32 && y < 144;

        public byte StandPixel(int x, int y, byte original, byte white)
        {
            x &= 511;
            if (y < 0) y = ((y % 128) + 128) % 128;
            if (y >= StandHeight) y = 232 + (y & 7);
            if (Scoreboard(x, y)) return original;
            byte ink = _stands[y * StandWidth + x];
            if (ink == 0)
            {
                // Colours measured on the T358 half-time background, including the original fade.
                if (y < 144 && original == StadiumArt.Dim(0x2B, white)) ink = _colours[Fans];
                if (y >= 144 && y < 192 && original == StadiumArt.Dim(0x12, white)) ink = _colours[Banner];
                if (y >= 192 && original == StadiumArt.Dim(0x2A, white)) ink = _colours[Pitch];
                if (y >= 192 && original == StadiumArt.Dim(0x1A, white)) ink = _colours[Shade];
            }
            return Tint(ink, original, white);
        }
    }
}
