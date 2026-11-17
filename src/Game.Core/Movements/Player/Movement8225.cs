using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R8225 = Add(0x8225, Movement8225.Run8225);
        private static readonly bool R8437 = Add(0x8437, Movement8225.Run8437);
    }

    /// <summary>Player handlers 06:8225 ($06) and 06:8437 ($1D).</summary>
    internal static class Movement8225
    {
        /// <summary>
        /// 06:8225. On entry 9927, 9CC9, 9FDA, sound $46. Every step A5A7, then: if $0466 &amp; $7F = 1
        /// (slot-13 movement) the animation byte $0074,X := $24; else if the electric-ball timer $0525
        /// is 0 → 8B6C; else $24 on odd frames ($0300 bit 0). Then 9D29. No friction/integration.
        /// </summary>
        internal static void Run8225(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, x);
            if (ram[0x459 + x] < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, ram[0x459 + x]);
                ClassicBallMotion.Stop(ram, x);
                if ((ram[0x486 + x] & 0x40) != 0) ClassicBallCarry.Release(ram); // 9FDA
                ClassicSoundEffects.Request(ram, 0x46, rom);
            }
            ClassicPlayerAnimation.AdvanceAny(ram, x, rom);
            if ((ram[0x466] & 0x7F) == 1) ram[0x74 + x] = 0x24;
            else if (ram[0x525] == 0) ClassicPlayerAnimation.EndMovement(ram, x, rom);
            else if ((ram[0x300] & 1) != 0) ram[0x74 + x] = 0x24;
            ClassicFieldMotion.FlipAnimation(ram, x);
        }

        /// <summary>06:8437: 9927 on entry; every step 9CE4, 9D19, 99EB profile 5, 8409.</summary>
        internal static void Run8437(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, x);
            if (ram[0x459 + x] < 0x80) ClassicActionTransition.InitializeMovement(ram, x, ram[0x459 + x]);
            ClassicPlanarMotion.UpdateFacing(ram, x);
            ClassicPlanarMotion.UpdateAngle(ram, x);
            ClassicPlanarMotion.SetProfileVelocity(ram, x, 5, rom);
            ClassicGroundMovement.Tail(ram, x, rom);
        }
    }
}
