using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R926B = Add(0x926B, Ball926B.Run926B);
        private static readonly bool R929F = Add(0x929F, Ball926B.Run929F);
    }

    /// <summary>
    /// Ball handlers 06:926B ($17) and 06:929F ($0B); both end in the shared tail 06:92C8
    /// (9642 roll animation, 9B95 integrator, then movement byte = 6 without the started bit).
    /// <list type="bullet">
    /// <item>926B, on entry: 9927, 9856; the ball's facing $04A3 flips bit 7 and the angle $04B0 becomes
    /// ((frame counter $0300 &amp; 7) &lt;&lt; 4 | facing) &amp; $F0; 93D1 with A = 2, 949C with A = 4 and one
    /// extra 9B95 before the tail.</item>
    /// <item>929F, on entry: 9927, 9856; facing copied from the owner ($04D6), angle = facing | $40;
    /// 9CC9, 93D1 with A = 2, 949C with A = 2, 98D3.</item>
    /// </list>
    /// Gameplay meaning (deflections after a contact) is a hypothesis.
    /// </summary>
    internal static class Ball926B
    {
        internal static void Run926B(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            byte movement = cpu.Slot(x).Movement;
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                ClassicBallMotion.ResetPower(ram);
                cpu.Slot(x).Facing ^= 0x80;
                cpu.Slot(x).NewAngle = (byte)((((cpu.Frame & 7) << 4) | cpu.Slot(x).Facing) & 0xF0);
                ClassicBallCarry.AngleVelocity(ram, x, 2, rom);
                ClassicBallMotion.SetVerticalProfile(ram, x, 4, rom);
                ClassicMotionIntegrator.Integrate(ram, x);
            }
            Tail(ram, x, rom);
        }

        internal static void Run929F(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            byte movement = cpu.Slot(x).Movement;
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                ClassicBallMotion.ResetPower(ram);
                byte facing = cpu.Slot(cpu.LastOwner).Facing;
                cpu.Slot(x).Facing = facing;
                cpu.Slot(x).NewAngle = (byte)(facing | 0x40);
                ClassicBallMotion.Stop(ram, x);
                ClassicBallCarry.AngleVelocity(ram, x, 2, rom);
                ClassicBallMotion.SetVerticalProfile(ram, x, 2, rom);
                ClassicBallMotion.PredictFlightTimer(ram, x);
            }
            Tail(ram, x, rom);
        }

        // 06:92C8
        internal static void Tail(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            cpu.Slot(x).Movement = 6;
        }
    }
}
