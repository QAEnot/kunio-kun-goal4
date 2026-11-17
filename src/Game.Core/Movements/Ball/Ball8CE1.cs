using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R8CE1 = Add(0x8CE1, Ball8CE1.Run8CE1);
        private static readonly bool R8CE2 = Add(0x8CE2, Ball8CE1.Run8CE2);
    }

    /// <summary>Ball handlers 06:8CE1 ($00) and 06:8CE2 ($16).</summary>
    internal static class Ball8CE1
    {
        /// <summary>06:8CE1 is a bare RTS.</summary>
        internal static void Run8CE1(Span<byte> ram, int x, ClassicPrgRom rom) { }

        /// <summary>
        /// 06:8CE2. On entry 9927, spin $04C9 := $40, 949C profile 5. While the vertical velocity $042E
        /// is not negative: angle $04B0 += $04C9 &amp; $FC, 93D1 with A = 2, plus the slot-13 velocity
        /// ($03F5/$0403, $0411/$041F). Then 9642, 9B95 and the landing 8F97.
        /// </summary>
        internal static void Run8CE2(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, x);
            if (ram[0x459 + x] < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, ram[0x459 + x]);
                ram[0x4C9] = 0x40;
                ClassicBallMotion.SetVerticalProfile(ram, x, 5, rom);
            }
            if (ram[0x42E + x] < 0x80)
            {
                ram[0x4B0 + x] = (byte)(ram[0x4B0 + x] + (ram[0x4C9] & 0xFC));
                ClassicBallCarry.AngleVelocity(ram, x, 2, rom);
                AddWord(ram, 0x3E8 + x, 0x3F6 + x, ram[0x3F5] | ram[0x403] << 8);
                AddWord(ram, 0x404 + x, 0x412 + x, ram[0x411] | ram[0x41F] << 8);
            }
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicBallPass.Land(ram, x, rom);
        }

        internal static void AddWord(Span<byte> ram, int lo, int hi, int value)
        {
            int r = (ram[lo] | ram[hi] << 8) + value;
            ram[lo] = (byte)r;
            ram[hi] = (byte)(r >> 8);
        }
    }
}
