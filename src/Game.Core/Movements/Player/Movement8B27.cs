using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R8B27 = Add(0x8B27, Movement8B27.Run8B27);
        private static readonly bool R8B37 = Add(0x8B37, Movement8B27.Run8B37);
        private static readonly bool R8B59 = Add(0x8B59, Movement8B27.Run8B59);
    }

    /// <summary>Player handlers 06:8B27 ($43), 06:8B37 ($47) and 06:8B59 ($44).</summary>
    internal static class Movement8B27
    {
        /// <summary>06:8B27: on entry 9927, 9B60 launch $0A, then 8B44; every step 8A1F.</summary>
        internal static void Run8B27(Span<byte> ram, int x, ClassicPrgRom rom) => Launch(ram, x, 0x0A, rom);

        /// <summary>06:8B37: on entry 9927, 9B60 launch 0, then 8B44; every step 8A1F.</summary>
        internal static void Run8B37(Span<byte> ram, int x, ClassicPrgRom rom) => Launch(ram, x, 0, rom);

        /// <summary>06:8B59: on entry 9927, 9B60 launch 4; every step A133 and 8750.</summary>
        internal static void Run8B59(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicVerticalMotion.Launch(ram, x, 4, rom);
            }
            ClassicAirMovement.AngleBoost(ram, x, rom);
            ClassicAirMovement.Flight(ram, x, rom);
        }

        // 8B44 after the launch: angle $0496 = facing | $40, 99EB profile 5, sound $38.
        private static void Launch(Span<byte> ram, int x, byte profile, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicVerticalMotion.Launch(ram, x, profile, rom);
                cpu.Slot(x).MovementAngle = (byte)(cpu.Slot(x).Facing | 0x40);
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 5, rom);
                ClassicSoundEffects.Request(ram, 0x38, rom);
            }
            ClassicAirMovement.Tail8A1F(ram, x, rom);
        }
    }
}
