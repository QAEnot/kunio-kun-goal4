using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R869A = Add(0x869A, Movement869A.Run869A);
        private static readonly bool R86AA = Add(0x86AA, Movement869A.Run86AA);
    }

    /// <summary>Player handlers 06:869A ($2B) and 06:86AA ($25), ending in the ground tail 8409.</summary>
    internal static class Movement869A
    {
        /// <summary>06:869A: 9927 on entry; every step 9A7A friction 1 and 8409.</summary>
        internal static void Run869A(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80) ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
            ClassicPlanarMotion.ApplyFriction(ram, x, 1, rom);
            ClassicGroundMovement.Tail(ram, x, rom);
        }

        /// <summary>
        /// 06:86AA: on entry 9927, A1F7 variant 1 (dispatch Y), angle $0496 = facing | 06:86E9, facing
        /// $04A3 ^= $80. Every step angle += 06:86E5[$046C · 2 + (facing bit 7 clear ? 1 : 0)],
        /// 99EB profile 7, 8409.
        /// </summary>
        internal static void Run86AA(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            byte raw = cpu.Slot(x).Movement;
            if (raw < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, raw);
                ClassicPlayerAnimation.SelectSubtype(ram, x, 1, unchecked((byte)(raw << 1)), rom);
                cpu.Slot(x).MovementAngle = (byte)(cpu.Slot(x).Facing | ClassicCpuSpace.Bank06(rom, 0x86E9));
                cpu.Slot(x).Facing ^= 0x80;
            }
            int y = (cpu.Slot(x).AnimationDirection << 1) & 0xFF;
            if (cpu.Slot(x).Facing < 0x80) y = (y + 1) & 0xFF;
            cpu.Slot(x).MovementAngle = (byte)(cpu.Slot(x).MovementAngle + ClassicCpuSpace.Bank06(rom, 0x86E5 + y));
            ClassicPlanarMotion.SetProfileVelocity(ram, x, 7, rom);
            ClassicGroundMovement.Tail(ram, x, rom);
        }
    }
}
