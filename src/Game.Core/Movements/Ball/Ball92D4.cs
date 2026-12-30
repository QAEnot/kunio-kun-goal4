using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R92D4 = Add(0x92D4, Ball92D4.Run92D4);
        private static readonly bool R93D1 = Add(0x93D1, Ball92D4.Run93D1);
    }

    /// <summary>Ball handlers 06:92D4 ($10) and 06:93D1 ($0D).</summary>
    internal static class Ball92D4
    {
        /// <summary>
        /// 06:92D4. On entry like 929F (9927, 9856, owner's facing, angle = facing | $40, 9CC9, 93D1 A = 2)
        /// but 949C with A = 1, then 98D3 and a velocity correction from d = $034D,ball - $034D,owner:
        /// v = (d &lt;&lt; 8) shifted right arithmetically twice (word $2C/$2D); Y velocity += v; v is negated
        /// when its sign equals the X velocity's high byte sign; X velocity += v · 2. Then the 92C8 tail.
        /// </summary>
        internal static void Run92D4(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicBallMotion.ResetPower(ram);
                int owner = cpu.LastOwner;
                cpu.Slot(x).Facing = cpu.Slot(owner).Facing;
                cpu.Slot(x).NewAngle = (byte)(cpu.Slot(x).Facing | 0x40);
                ClassicBallMotion.Stop(ram, x);
                ClassicBallCarry.AngleVelocity(ram, x, 2, rom);
                ClassicBallMotion.SetVerticalProfile(ram, x, 1, rom);
                ClassicBallMotion.PredictFlightTimer(ram, x);

                owner = cpu.LastOwner;
                int d = (cpu.Slot(x).YLow - cpu.Slot(owner).YLow) & 0xFF;   // SEC / SBC
                int v = d << 8;                                           // $2D = d, $2C = 0
                for (int i = 0; i < 2; i++) v = ((v >> 1) | (v & 0x8000)) & 0xFFFF; // ASL A / ROR $2D / ROR $2C
                cpu.Scratch[0x2C] = (byte)v; cpu.Scratch[0x2D] = (byte)(v >> 8);
                cpu.Slot(x).VelocityYWord.Add(v);
                if (((cpu.Scratch[0x2D] ^ cpu.Slot(x).VelocityXHigh) & 0x80) == 0) v = (-v) & 0xFFFF;
                v = (v << 1) & 0xFFFF;
                cpu.Scratch[0x2C] = (byte)v; cpu.Scratch[0x2D] = (byte)(v >> 8);
                cpu.Slot(x).VelocityXWord.Add(v);
            }
            Ball926B.Tail(ram, x, rom);
        }

        /// <summary>06:93D1 entered from the 8C9D dispatcher: A is the handler's high byte $93, so it
        /// only sets the velocity from the angle with factor $93 (no 9927, the movement stays fresh).</summary>
        internal static void Run93D1(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, x);
            ClassicBallCarry.AngleVelocity(ram, x, 0x93, rom);
        }

    }
}
