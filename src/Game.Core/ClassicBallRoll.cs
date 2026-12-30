using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Ball movements 01 (06:8FC8), 06 (06:8F7B) and 07 (06:8FEE), which share the
    /// friction/surface/integration/contact tail at 06:900F..903A, and the ball
    /// friction routine 06:94D9; ball movement 08 (06:905F): a bounce that halves the Z
    /// velocity with the sign forced (SEC/ROR), reflects it minus 06:90CA[surface * 4 (+2 wet)],
    /// stops on borrow (movement 7) or else predicts the flight (98D3), integrates and returns to
    /// movement 6; then the contact search B1D3.
    /// </summary>
    public static class ClassicBallRoll
    {
        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            byte movement = cpu.Slot(x).Movement;
            switch (movement & 0x7F)
            {
                case 8:
                    Bounce(ram, x, movement, rom);
                    break;
                case 1:
                    if (movement < 0x80) StartGrounded(ram, x, movement, clearAnimation: false);
                    if (cpu.Slot(x).Surface >= 2) { ClassicBallMotion.Stop(ram, x); Tail(ram, x, rom); }
                    else Roll(ram, x, rom);
                    break;
                case 7:
                    if (movement < 0x80) StartGrounded(ram, x, movement, clearAnimation: true);
                    Roll(ram, x, rom);
                    break;
                case 6:
                    if (movement < 0x80) ClassicActionTransition.InitializeMovement(ram, x, movement);
                    ClassicBallMotion.AnimateRoll(ram, x, rom);
                    ClassicMotionIntegrator.Integrate(ram, x);
                    ClassicBallMotion.DecayPower(ram);
                    ClassicBallCollision.FindContact(ram, x, rom);
                    if (cpu.Slot(x).ZHigh >= 0x80) ClassicBallPass.UpdateSurface(ram, x, rom);
                    ClassicBallPass.Land(ram, x, rom);
                    break;
                default:
                    throw new NotSupportedException($"Ball movement ${movement & 0x7F:X2} is not a rolling handler.");
            }
        }

        /// <summary>
        /// 06:94D9. Friction scaled by the table entry for (A*3 + ball surface), with a wet-ball column;
        /// near-zero components are nudged by $10 toward zero and then clamped.
        /// </summary>
        public static void ApplyFriction(Span<byte> ram, int objectIndex, byte a, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            cpu.Scratch[0x1E] = a;
            bool carry = false;
            int sum = ClassicCpuSpace.Adc((a << 1) & 0xFF, cpu.Scratch[0x1E], ref carry);
            sum = ClassicCpuSpace.Adc(sum, cpu.Ball.Surface, ref carry);
            cpu.Scratch[0x1E] = (byte)sum;
            cpu.Scratch[0x2C] = cpu.Scratch[0x2E] = cpu.Scratch[0x30] = cpu.Scratch[0x31] = cpu.Scratch[0x32] = cpu.Scratch[0x33] = 0;
            cpu.Scratch[0x2D] = cpu.Slot(x).VelocityXHigh;
            if (cpu.Scratch[0x2D] >= 0x80) cpu.Scratch[0x2C] = 0xFF;
            cpu.Scratch[0x1C] = cpu.Slot(x).VelocityXLow;
            cpu.Scratch[0x2F] = cpu.Slot(x).VelocityYHigh;
            if (cpu.Scratch[0x2F] >= 0x80) cpu.Scratch[0x2E] = 0xFF;
            cpu.Scratch[0x1D] = cpu.Slot(x).VelocityYLow;
            int y = (cpu.Scratch[0x1E] << 1) & 0xFF;
            if (cpu.WetTimer >= 0x80) y++;
            cpu.Scratch[0x1E] = ClassicCpuSpace.Bank06(rom, 0x95EB + y);
            while (cpu.Scratch[0x1E] != 0)
            {
                bool bit = (cpu.Scratch[0x1E] & 1) != 0;
                cpu.Scratch[0x1E] >>= 1;
                if (bit)
                {
                    int fx = (cpu.Scratch[0x30] | cpu.Scratch[0x31] << 8) + (cpu.Scratch[0x2D] | cpu.Scratch[0x2C] << 8);
                    cpu.Scratch[0x30] = (byte)fx; cpu.Scratch[0x31] = (byte)(fx >> 8);
                    int fy = (cpu.Scratch[0x32] | cpu.Scratch[0x33] << 8) + (cpu.Scratch[0x2F] | cpu.Scratch[0x2E] << 8);
                    cpu.Scratch[0x32] = (byte)fy; cpu.Scratch[0x33] = (byte)(fy >> 8);
                }
                int sx = (cpu.Scratch[0x1C] | cpu.Scratch[0x2D] << 8 | cpu.Scratch[0x2C] << 16) << 1;
                cpu.Scratch[0x1C] = (byte)sx; cpu.Scratch[0x2D] = (byte)(sx >> 8); cpu.Scratch[0x2C] = (byte)(sx >> 16);
                int sy = (cpu.Scratch[0x1D] | cpu.Scratch[0x2F] << 8 | cpu.Scratch[0x2E] << 16) << 1;
                cpu.Scratch[0x1D] = (byte)sy; cpu.Scratch[0x2F] = (byte)(sy >> 8); cpu.Scratch[0x2E] = (byte)(sy >> 16);
            }
            Reduce(cpu.Slot(x).VelocityXWord, cpu.Scratch[0x30] | cpu.Scratch[0x31] << 8);
            Reduce(cpu.Slot(x).VelocityYWord, cpu.Scratch[0x32] | cpu.Scratch[0x33] << 8);
        }

        /// <summary>954E..959B / 959C..95E9 for one component.</summary>
        private static void Reduce(ClassicWord velocity, int amount)
        {
            int v = velocity.Value;
            if (velocity.High == 0)
            {
                v = (v - 0x10) & 0xFFFF;
                if (v >= 0x8000) v = 0;
            }
            else if (velocity.High == 0xFF)
            {
                v = (v + 0x10) & 0xFFFF;
                if (v < 0x8000) v = 0;
            }
            else v = (v - amount) & 0xFFFF;
            velocity.Low = (byte)v; velocity.High = (byte)(v >> 8);
        }

        /// <summary>Initialization prefix of 8FC8/8FEE.</summary>
        private static void StartGrounded(Span<byte> ram, int x, byte movement, bool clearAnimation)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.InitializeMovement(ram, x, movement);
            ClassicBallMotion.ResetPower(ram);
            if (clearAnimation) cpu.Slot(x).Animation &= 0x83;
            cpu.Slot(x).VelocityZHigh = cpu.Slot(x).VelocityZLow = cpu.Slot(x).GravityHigh = cpu.Slot(x).GravityLow = 0;
        }

        /// <summary>900F: an extra friction pass when both velocity high bytes are 0 or $FF.</summary>
        private static void Roll(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int vx = cpu.Slot(x).VelocityXHigh, vy = cpu.Slot(x).VelocityYHigh;
            if (vx >= 0x80) vx ^= 0xFF;
            if (vx == 0)
            {
                if (vy >= 0x80) vy ^= 0xFF;
                if (vy == 0) ApplyFriction(ram, x, 0, rom);
            }
            Tail(ram, x, rom);
        }

        /// <summary>9026..903A.</summary>
        private static void Tail(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicBallPass.UpdateSurface(ram, x, rom);
            ClassicBallPass.UpdateWetTimer(ram, x);
            ApplyFriction(ram, x, 0, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicBallCollision.FindContact(ram, x, rom);
        }

        // 905F
        private static void Bounce(Span<byte> ram, int x, byte movement, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                ClassicSoundEffects.Request(ram, 0x3D, rom);
                ApplyFriction(ram, x, 1, rom);
            }
            int y = (cpu.Ball.Surface << 2) & 0xFF;
            if (cpu.WetTimer >= 0x80) { cpu.Slot(x).Animation = 6; y = (y + 2) & 0xFF; }
            int hi = cpu.Slot(x).VelocityZHigh, lo = cpu.Slot(x).VelocityZLow;
            int newHi = (hi >> 1) | 0x80, newLo = (lo >> 1) | ((hi & 1) << 7);   // SEC, ROR, ROR
            int low = (newLo ^ 0xFF) - ClassicCpuSpace.Bank06(rom, 0x90CA + y);
            int borrow = low < 0 ? 1 : 0;
            cpu.Slot(x).VelocityZLow = (byte)low;
            int high = (newHi ^ 0xFF) - ClassicCpuSpace.Bank06(rom, 0x90CB + y) - borrow;
            cpu.Slot(x).VelocityZHigh = (byte)high;
            if (high < 0)
            {
                cpu.Slot(x).VelocityZLow = cpu.Slot(x).VelocityZHigh = 0;
                cpu.Slot(x).Movement = 7;
            }
            else if (cpu.Slot(x).Movement >= 0x80)
            {
                ClassicBallMotion.PredictFlightTimer(ram, x);
                ClassicMotionIntegrator.Integrate(ram, x);
                ClassicBallMotion.ResetPower(ram);
                cpu.Slot(x).Movement = 6;
            }
            ClassicBallCollision.FindContact(ram, x, rom);                        // B1D3
        }
    }

    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R8F7B = Add(0x8F7B, ClassicBallRoll.RunHandler);
        private static readonly bool R8FEE = Add(0x8FEE, ClassicBallRoll.RunHandler);
        private static readonly bool R8FC8 = Add(0x8FC8, ClassicBallRoll.RunHandler);
        private static readonly bool R905F = Add(0x905F, ClassicBallRoll.RunHandler);
    }
}
