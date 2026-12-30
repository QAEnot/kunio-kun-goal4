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
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                cpu.Ball.ActionTimer = 0x40;
                ClassicBallMotion.SetVerticalProfile(ram, x, 5, rom);
            }
            if (cpu.Slot(x).VelocityZHigh < 0x80)
            {
                cpu.Slot(x).NewAngle = (byte)(cpu.Slot(x).NewAngle + (cpu.Ball.ActionTimer & 0xFC));
                ClassicBallCarry.AngleVelocity(ram, x, 2, rom);
                cpu.Slot(x).VelocityXWord.Add(cpu.Slot(13).VelocityX);
                cpu.Slot(x).VelocityYWord.Add(cpu.Slot(13).VelocityY);
            }
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicBallPass.Land(ram, x, rom);
        }

    }
}
