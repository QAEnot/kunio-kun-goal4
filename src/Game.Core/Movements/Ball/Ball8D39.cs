using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R8D39 = Add(0x8D39, Ball8D39.Run8D39);
        private static readonly bool R903B = Add(0x903B, Ball8D39.Run903B);
    }

    /// <summary>Ball handlers 06:8D39 ($0F) and 06:903B ($18).</summary>
    internal static class Ball8D39
    {
        /// <summary>06:8D39: movement byte := 2 (fresh), $0525 := 0, then falls into 8D43
        /// (movement 2, <see cref="ClassicBallCarry.RunHandler"/>), whose fresh check now sees 2.</summary>
        internal static void Run8D39(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            cpu.Slot(x).Movement = 2;
            cpu.ElectricTimer = 0;
            ClassicBallCarry.RunHandler(ram, x, rom);
        }

        /// <summary>06:903B: 9927 when fresh; every step angle $04B0 := 0, 9CC9, 93D1 with A = 8,
        /// 9B95, 9642, B1D3 contact search, then the ball movement byte $0465 := 7.</summary>
        internal static void Run903B(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80) ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
            cpu.Slot(x).NewAngle = 0;
            ClassicBallMotion.Stop(ram, x);
            ClassicBallCarry.AngleVelocity(ram, x, 8, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicBallCollision.FindContact(ram, x, rom);
            cpu.Ball.Movement = 7;
        }
    }
}
