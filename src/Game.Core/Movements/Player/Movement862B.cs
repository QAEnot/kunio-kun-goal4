using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R862B = Add(0x862B, Movement862B.Run862B);
        private static readonly bool R8651 = Add(0x8651, Movement862B.Run8651);
    }

    /// <summary>Player handlers 06:862B ($27) and 06:8651 ($2A), ending in the ground tail 8409.</summary>
    internal static class Movement862B
    {
        /// <summary>06:862B: on entry 9927, A1F7 variant 1 (dispatch Y), 9D19, vertical state cleared,
        /// 99EB profile 3; every step only 8409.</summary>
        internal static void Run862B(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            byte raw = cpu.Slot(x).Movement;
            if (raw < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, raw);
                ClassicPlayerAnimation.SelectSubtype(ram, x, 1, unchecked((byte)(raw << 1)), rom);
                ClassicPlanarMotion.UpdateAngle(ram, x);
                ClearVertical(ram, x);
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 3, rom);
            }
            ClassicGroundMovement.Tail(ram, x, rom);
        }

        /// <summary>06:8651: on entry 9927, 9D19, vertical state cleared; every step 9A7A friction 1
        /// when $0094,X = 0, else 99EB profile 4; then 8409.</summary>
        internal static void Run8651(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            byte raw = cpu.Slot(x).Movement;
            if (raw < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, raw);
                ClassicPlanarMotion.UpdateAngle(ram, x);
                ClearVertical(ram, x);
            }
            if (cpu.Slot(x).AnimationFrame == 0) ClassicPlanarMotion.ApplyFriction(ram, x, 1, rom);
            else ClassicPlanarMotion.SetProfileVelocity(ram, x, 4, rom);
            ClassicGroundMovement.Tail(ram, x, rom);
        }

        // $042E, $0420, $044A, $043C := 0 (in this order in the ROM; no reads in between).
        internal static void ClearVertical(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).VelocityZHigh = cpu.Slot(x).VelocityZLow = cpu.Slot(x).GravityHigh = cpu.Slot(x).GravityLow = 0;
        }
    }
}
