using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Literal state transition of 06:9B95..9CC8 (file 0x19BA5..0x19CD8).
    /// Uses the Classic 2 KiB RAM layout to support differential verification.
    /// This is one subroutine call, not a frame or complete physics step.
    /// No collision, landing, action dispatch or call scheduling is implied.
    /// </summary>
    public static class ClassicMotionIntegrator
    {
        public static void Integrate(Span<byte> ram, int objectIndex)
        {
            if (ram.Length != 0x800)
                throw new ArgumentException("Classic CPU RAM must contain 2048 bytes.", nameof(ram));
            if ((uint)objectIndex > 13)
                throw new ArgumentOutOfRangeException(nameof(objectIndex));

            int x = objectIndex;
            ram[0x513] = ram[0x314 + x];
            ram[0x514] = ram[0x327 + x];
            ram[0x515] = ram[0x34D + x];
            ram[0x516] = ram[0x360 + x];

            AddPosition(ram, x, 0x301, 0x314, 0x327, 0x3E8, 0x3F6);
            if (ram[0x58] != 1 && ram[0x58] != 3)
                AddPosition(ram, x, 0x33A, 0x34D, 0x360, 0x404, 0x412);
            if (x >= 13) return;

            // Position uses old Z velocity; gravity affects the next call.
            AddPosition(ram, x, 0x373, 0x386, 0x399, 0x420, 0x42E);
            if (x == 12 && ram[0x524] != 0) ram[0x524]--;

            if (ram[0x4BD + x] == 0)
            {
                SetWord(ram, 0x420 + x, 0x42E + x,
                    Word(ram, 0x420 + x, 0x42E + x) - Word(ram, 0x43C + x, 0x44A + x));
            }
            else
            {
                int decrement = x == 12 && (ram[0x50D] & 0x80) != 0 && ram[0x510] == 0 ? 2 : 1;
                int timer = ram[0x4BD + x] - decrement;
                ram[0x4BD + x] = (byte)(timer < 0 ? 0 : timer);
            }

            if (ram[0x58] != 0 || ram[0x5FC] == 0) return;
            if (x == 12)
            {
                if ((ram[0x486 + x] & 0x20) != 0) return;
                if ((ram[0x50D] & 0x80) != 0)
                {
                    // The ROM mutates the shared wind words before adding them.
                    SetWord(ram, 0x600, 0x5FF, Word(ram, 0x600, 0x5FF) << 1);
                    SetWord(ram, 0x602, 0x601, Word(ram, 0x602, 0x601) << 1);
                }
            }
            else if ((ram[0x486 + x] & 0x80) == 0) return;

            SetWord(ram, 0x3E8 + x, 0x3F6 + x,
                Word(ram, 0x3E8 + x, 0x3F6 + x) + Word(ram, 0x600, 0x5FF));
            SetWord(ram, 0x404 + x, 0x412 + x,
                Word(ram, 0x404 + x, 0x412 + x) + Word(ram, 0x602, 0x601));
        }

        private static int Word(Span<byte> ram, int low, int high) => ram[low] | (ram[high] << 8);

        private static void SetWord(Span<byte> ram, int low, int high, int value)
        {
            ram[low] = unchecked((byte)value);
            ram[high] = unchecked((byte)(value >> 8));
        }

        private static void AddPosition(Span<byte> ram, int x, int fraction, int low, int high,
            int velocityLow, int velocityHigh)
        {
            int position = ram[fraction + x] | (ram[low + x] << 8) | (ram[high + x] << 16);
            short velocity = unchecked((short)Word(ram, velocityLow + x, velocityHigh + x));
            int result = FixedPointMath.AddVelocity(position, velocity);
            ram[fraction + x] = (byte)(result & 0xFF);
            ram[low + x] = (byte)((result >> 8) & 0xFF);
            ram[high + x] = (byte)(result >> 16);
        }
    }
}
