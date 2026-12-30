using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R879F = Add(0x879F, Movement879F.Run879F);
        private static readonly bool R87DF = Add(0x87DF, Movement879F.Run87DF);
        private static readonly bool R884E = Add(0x884E, Movement879F.Run884E);
    }

    /// <summary>Player handlers 06:879F ($56), 06:87DF ($57) and 06:884E ($55), all ending in the
    /// flight tail 8750 (<see cref="ClassicAirMovement.Flight"/>). Gameplay names are hypotheses.</summary>
    internal static class Movement879F
    {
        /// <summary>06:879F: on entry 9927, sound $2B, 9B60 launch 0. Every step 8C72 copies the planar
        /// velocity of the linked object Y = $04CA,X, A1F7 variant 0 with that Y, A133, 8750.</summary>
        internal static void Run879F(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicSoundEffects.Request(ram, 0x2B, rom);
                ClassicVerticalMotion.Launch(ram, x, 0, rom);
            }
            byte linked = cpu.Slot(x).Partner;
            CopyVelocity(ram, x, linked);
            ClassicPlayerAnimation.SelectSubtype(ram, x, 0, linked, rom);
            ClassicAirMovement.AngleBoost(ram, x, rom);
            ClassicAirMovement.Flight(ram, x, rom);
        }

        /// <summary>06:87DF: on entry 9927, sound $2B, angle $0496 = facing | $40, 9B60 launch $0A; 8750.</summary>
        internal static void Run87DF(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicSoundEffects.Request(ram, 0x2B, rom);
                cpu.Slot(x).MovementAngle = (byte)(cpu.Slot(x).Facing | 0x40);
                ClassicVerticalMotion.Launch(ram, x, 0x0A, rom);
            }
            ClassicAirMovement.Flight(ram, x, rom);
        }

        /// <summary>
        /// 06:884E: on entry 9927, $04BD = $40, 9B60 launch 8, 9FDA, sound $39. Every step while the
        /// vertical velocity $042E is not negative: angle $0496 += $04BD &amp; $FC, 99EB profile 4, and the
        /// velocity of slot 13 ($03F5/$0403, $0411/$041F) is added to X/Y velocity. Then 8750.
        /// </summary>
        internal static void Run884E(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                cpu.Slot(x).ActionTimer = 0x40;
                ClassicVerticalMotion.Launch(ram, x, 8, rom);
                if ((cpu.Slot(x).StateFlags & 0x40) != 0) ClassicBallCarry.Release(ram); // 9FDA
                ClassicSoundEffects.Request(ram, 0x39, rom);
            }
            if (cpu.Slot(x).VelocityZHigh < 0x80)
            {
                cpu.Slot(x).MovementAngle = (byte)(cpu.Slot(x).MovementAngle + (cpu.Slot(x).ActionTimer & 0xFC));
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 4, rom);
                cpu.Slot(x).VelocityXWord.Add(cpu.Slot(13).VelocityX);
                cpu.Slot(x).VelocityYWord.Add(cpu.Slot(13).VelocityY);
            }
            ClassicAirMovement.Flight(ram, x, rom);
        }

        // 06:8C72
        internal static void CopyVelocity(Span<byte> ram, int x, int y)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).VelocityXLow = cpu.Slot(y).VelocityXLow;
            cpu.Slot(x).VelocityXHigh = cpu.Slot(y).VelocityXHigh;
            cpu.Slot(x).VelocityYLow = cpu.Slot(y).VelocityYLow;
            cpu.Slot(x).VelocityYHigh = cpu.Slot(y).VelocityYHigh;
        }

    }
}
