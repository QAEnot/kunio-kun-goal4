using System;

namespace Kunio.Game.Presentation.Modern
{
    public sealed partial class StadiumSkin
    {
        public enum Decoration { Drum, Smoke, Confetti }
        private bool _hasEffects;
        // A single transient for simultaneous mallets, consumed with the displayed frame.
        public bool DrumStrike { get; private set; }

        public void AddEffect(bool stands, int x, int y, int width, int height, byte[] owners, byte owner,
            Decoration kind, byte primary, byte secondary, int side, int speed, int density, bool goalOnly)
        {
            int stride = stands ? StandWidth : FieldLayer.Width;
            int length = stands ? StandSize : PitchSize;
            if (width < 8 || height < 8 || x < 0 || y < 0 || x > stride - width || y > length / stride - height ||
                owners.Length != length || owner == 0 || (uint)kind > 2 || primary < 1 || primary > 64 ||
                secondary < 1 || secondary > 64 || side < -1 || side > 1 || speed < 1 || speed > 10 ||
                density < 1 || density > 10 || (goalOnly && kind != Decoration.Smoke))
                throw new ArgumentException("Invalid stadium decoration");
            RegisterOverlay(new Effect
            {
                X = x, Y = y, Width = width, Height = height, Owner = owner, Stride = stride,
                Kind = kind, Primary = primary, Secondary = secondary, Side = side, Speed = speed,
                Density = density, GoalOnly = goalOnly || kind == Decoration.Confetti
            }, stands, owners);
            _hasEffects = true;
        }

        private sealed class Effect : Overlay
        {
            public Decoration Kind;
            public byte Primary, Secondary;
            public int Side, Speed, Density;
            public bool GoalOnly;
            public bool Strike;
            private int _tick = -2;

            public override bool Advance(long frame, int goalFrame, int scorer)
            {
                bool active = (Clock != null && GoalOnly) || (goalFrame >= 0 && goalFrame < 120 && (Side < 0 || Side == scorer));
                int tick;
                if (GoalOnly && !active) tick = -1;
                else if (Kind == Decoration.Confetti) tick = goalFrame * (Speed + 5) / 10;
                else if (Kind == Decoration.Smoke) tick = (int)((GoalOnly ? goalFrame : frame) * (Speed + 3) / 16 % 96);
                else tick = (int)(frame * (Speed + 3) * (active ? 2 : 1) / 12 % 16);
                // Each half-turn lands a mallet. Fast tempos can skip over the contact phase.
                Strike = Kind == Decoration.Drum && _tick >= 0 && tick != _tick &&
                    (tick % 8 == 0 || (tick % 8 < _tick % 8 && ((tick - _tick) & 15) <= 3));
                if (tick == _tick) return false;
                _tick = tick;
                return true;
            }

            public override void Draw()
            {
                if (_tick < 0) return;
                if (Kind == Decoration.Drum) Drum();
                else if (Kind == Decoration.Smoke) Plume();
                else Burst();
            }

            private void Dot(int x, int y, byte ink)
            {
                if ((uint)x >= Width || (uint)y >= Height) return;
                int index = (Y + y) * Stride + X + x;
                if (Owners[index] <= Owner) Surface[index] = ink;
            }

            // Raised rim, lacing and two mallets swinging out of phase. Use a fixed pixel
            // grid so enlarging the object also enlarges the sticks and outlines.
            private void Drum()
            {
                const byte black = 0x10, white = 0x31, wood = 0x28;
                int left = 14 - (16 - Wave[(_tick + 4) & 15]) * 12 / 32;
                int right = 16 - left;
                for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    int u = x * 32 / Width, v = y * 32 / Height;
                    int dx = 2 * u - 31, dy = v - 16;
                    int ellipse = dx * dx + dy * dy * 16;
                    byte ink = 0;
                    if (u >= 2 && u <= 29 && v >= 16 && v <= 30 - dx * dx / 180)
                    {
                        int row = v - 16 + dx * dx / 180;
                        ink = row >= 14 || u == 2 || u == 29 ? black :
                            row >= 12 || row <= 5 || ((u + v) % 8 == 0) || ((u - v) % 8 == 0) ? Secondary : Primary;
                    }
                    if (ellipse < 850) ink = ellipse > 700 ? black : ellipse > 500 ? Primary : white;
                    int hand = u < 16 ? left : right, a = u < 16 ? u : 31 - u;
                    int tip = 6 + hand / 3;
                    if (a <= tip && v >= 1)
                    {
                        int line = (v - 7) * tip - (hand - 7) * a;
                        if (line >= -tip && line <= tip) ink = line < 0 ? black : wood;
                    }
                    int r = (a - tip) * (a - tip) + (v - hand) * (v - hand);
                    if (r <= 6) ink = r > 3 ? black : Secondary;
                    if (hand == 14 && v == 13 && a >= 13) ink = Primary;
                    if (ink != 0) Dot(x, y, ink);
                }
            }

            private void Plume()
            {
                // Older puffs expand and drift. Ordered stippling lets the crowd show through.
                int count = 8 + Density * 2;
                for (int i = 0; i < count; i++)
                {
                    int age = (_tick + i * 96 / count) % 96;
                    int cy = Height - 5 - age * Height / 96;
                    int sway = Wave[(age / 6 + _tick / 6) & 15] + Wave[(age / 4 + i * 3) & 15] / 2;
                    int cx = Width / 2 + age * Width * (24 + sway) / 12288;
                    int radius = 2 + Width * (age + 14) / 500;
                    if (radius > 32) radius = 32;
                    for (int y = -radius; y <= radius; y++)
                    for (int x = -radius; x <= radius; x++)
                    {
                        int dist = x * x + y * y;
                        if (dist > radius * radius || ((x * 3 + y * 5 + i) & 15) * 7 < age - 22) continue;
                        Dot(cx + x, cy + y, y < -radius / 3 || dist > radius * radius * 3 / 4 ? Secondary : Primary);
                    }
                }
                // Keep the jet connected to its source between two successive puffs.
                for (int j = 5; j <= 5 + Height / count; j++)
                for (int i = -1; i <= 1; i++) Dot(Width / 2 + i, Height - j - 1, Secondary);
                for (int j = 0; j < 5; j++)
                for (int i = -2; i <= 2; i++) Dot(Width / 2 + i, Height - j - 1, j == 4 ? (byte)0x31 : Primary);
            }

            private void Burst()
            {
                // Two corner launchers. Each strip has a fixed launch delay, parabolic path
                // and flutter phase. No random state is shared with gameplay or rollback.
                for (int i = 0; i < Density * 12; i++)
                {
                    int age = _tick - (i * 13 % 23);
                    if (age < 0 || age > 92) continue;
                    int flight = 52 + i * 29 % 40;
                    int rise = (Height - 2) * (54 + i * 37 % 46) / 100;
                    int y = Height - 2 - 4 * rise * age * (flight - age) / (flight * flight);
                    int x = Width / 12 + age * Width * (22 + i * 17 % 68) / (flight * 100);
                    x += Wave[(age / 3 + i) & 15] * age / 220;
                    if ((i & 1) != 0) x = Width - 1 - x;
                    byte ink = i % 5 == 0 ? (byte)0x31 : (i & 2) == 0 ? Primary : Secondary;
                    int tilt = (age + i) / 4 % 3 - 1;
                    Dot(x + tilt, y + 2, 0x10);
                    Dot(x, y, ink);
                    Dot(x + tilt, y + 1, ink);
                    if (((age + i) & 3) != 0)
                    {
                        Dot(x + 1, y, ink);
                        Dot(x + tilt + 1, y + 1, ink);
                    }
                }
            }
        }
    }
}
