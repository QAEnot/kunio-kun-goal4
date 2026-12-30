using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R9226 = Add(0x9226, Ball9226.Run9226);
        private static readonly bool R924C = Add(0x924C, Ball9226.Run924C);
    }

    /// <summary>Ball handlers 06:9226 ($0E) and 06:924C ($0A), sharing the tail 925F.</summary>
    internal static class Ball9226
    {
        /// <summary>06:9226 (no fresh check): 9927 with A = $0A (the ball continues as a started
        /// movement $0A), planar velocity copied from the owner, 94B2 gravity, then 925F.</summary>
        internal static void Run9226(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            ClassicActionTransition.InitializeMovement(ram, x, 0x0A);
            int y = cpu.LastOwner;
            cpu.Slot(x).VelocityXHigh = cpu.Slot(y).VelocityXHigh;
            cpu.Slot(x).VelocityXLow = cpu.Slot(y).VelocityXLow;
            cpu.Slot(x).VelocityYHigh = cpu.Slot(y).VelocityYHigh;
            cpu.Slot(x).VelocityYLow = cpu.Slot(y).VelocityYLow;
            cpu.Slot(x).GravityLow = ClassicCpuSpace.Bank06(rom, 0x94D7);   // 94B2
            cpu.Slot(x).GravityHigh = ClassicCpuSpace.Bank06(rom, 0x94D8);
            Tail(ram, x, rom);
        }

        /// <summary>06:924C: on entry 9927, 9CC9, 949C profile 1, 98D3; then 925F.</summary>
        internal static void Run924C(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicBallMotion.Stop(ram, x);
                ClassicBallMotion.SetVerticalProfile(ram, x, 1, rom);
                ClassicBallMotion.PredictFlightTimer(ram, x);
            }
            Tail(ram, x, rom);
        }

        // 925F: 9642, 9B95, B1D3, 8F97.
        private static void Tail(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicBallCollision.FindContact(ram, x, rom);
            ClassicBallPass.Land(ram, x, rom);
        }
    }
}
