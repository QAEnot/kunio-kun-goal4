using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R8571 = Add(0x8571, Movement8571.Run8571);
        private static readonly bool R85DE = Add(0x85DE, Movement8571.Run85DE);
    }

    /// <summary>Player handlers 06:8571 ($24) and 06:85DE ($2F), ending in the 8521 tail.</summary>
    internal static class Movement8571
    {
        /// <summary>
        /// 06:8571. On entry: A03F skill check Y = 0 (skill bit 0 turns $24 into $2F and aborts), 9927,
        /// 9D19, 8608, A1F7 variant 1 with Y = 8608's index, 99EB profile 4, Y velocity negated.
        /// Running, at animation frame $0087 = 1: timer $0094 = 2 → 9CC9 and sound $3B; $0094 = 3 →
        /// 99EB profile 4 and X/Y velocity · 4. Then 8521.
        /// </summary>
        internal static void Run8571(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            byte raw = cpu.Slot(x).Movement;
            if (raw < 0x80)
            {
                if (ClassicAirMovement.Skill(ram, x, raw, 0, rom)) return;   // A03F: PLA PLA
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Scratch[0x1C]);
                ClassicPlanarMotion.UpdateAngle(ram, x);
                byte y = TableAngle(ram, x, rom);
                ClassicPlayerAnimation.SelectSubtype(ram, x, 1, y, rom);
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 4, rom);
                int vy = (-(cpu.Slot(x).VelocityY)) & 0xFFFF;
                cpu.Slot(x).VelocityYLow = (byte)vy; cpu.Slot(x).VelocityYHigh = (byte)(vy >> 8);
            }
            else if (cpu.Slot(x).AnimationTimer == 1)
            {
                if (cpu.Slot(x).AnimationFrame == 2)
                {
                    ClassicBallMotion.Stop(ram, x);
                    ClassicSoundEffects.Request(ram, 0x3B, rom);
                }
                else if (cpu.Slot(x).AnimationFrame == 3)
                {
                    ClassicPlanarMotion.SetProfileVelocity(ram, x, 4, rom);
                    for (int i = 0; i < 2; i++)
                    {
                        cpu.Slot(x).VelocityYWord.Write(cpu.Slot(x).VelocityY << 1);
                        cpu.Slot(x).VelocityXWord.Write(cpu.Slot(x).VelocityX << 1);
                    }
                }
            }
            ClassicAirMovement.Tail8521(ram, x, rom);
        }

        /// <summary>06:85DE: on entry 9927, sound $3C, 9D19, 8608, A1F7 variant 1, 99EB profile 3 and
        /// an arithmetic halving of the Y velocity; every step 8521.</summary>
        internal static void Run85DE(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            byte raw = cpu.Slot(x).Movement;
            if (raw < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, raw);
                ClassicSoundEffects.Request(ram, 0x3C, rom);
                ClassicPlanarMotion.UpdateAngle(ram, x);
                byte y = TableAngle(ram, x, rom);
                ClassicPlayerAnimation.SelectSubtype(ram, x, 1, y, rom);
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 3, rom);
                int hi = cpu.Slot(x).VelocityYHigh, lo = cpu.Slot(x).VelocityYLow;             // ASL A / ROR hi / ROR lo
                cpu.Slot(x).VelocityYHigh = (byte)((hi >> 1) | (hi & 0x80));
                cpu.Slot(x).VelocityYLow = (byte)((lo >> 1) | ((hi & 1) << 7));
            }
            ClassicAirMovement.Tail8521(ram, x, rom);
        }

        /// <summary>06:8608: $0496 := 06:861B[((($0496 >> 1) | $04A3) >> 4)]; returns that index (TAY).</summary>
        private static byte TableAngle(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int y = ((cpu.Slot(x).MovementAngle >> 1) | cpu.Slot(x).Facing) >> 4;
            cpu.Slot(x).MovementAngle = ClassicCpuSpace.Bank06(rom, 0x861B + y);
            return (byte)y;
        }

        // ASL lo / ROL hi
    }
}
