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
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            byte movement = ram[0x459 + x];
            switch (movement & 0x7F)
            {
                case 8:
                    Bounce(ram, x, movement, rom);
                    break;
                case 1:
                    if (movement < 0x80) StartGrounded(ram, x, movement, clearAnimation: false);
                    if (ram[0x130 + x] >= 2) { ClassicBallMotion.Stop(ram, x); Tail(ram, x, rom); }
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
                    if (ram[0x399 + x] >= 0x80) ClassicBallPass.UpdateSurface(ram, x, rom);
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
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            ram[0x1E] = a;
            bool carry = false;
            int sum = ClassicCpuSpace.Adc((a << 1) & 0xFF, ram[0x1E], ref carry);
            sum = ClassicCpuSpace.Adc(sum, ram[0x13C], ref carry);
            ram[0x1E] = (byte)sum;
            ram[0x2C] = ram[0x2E] = ram[0x30] = ram[0x31] = ram[0x32] = ram[0x33] = 0;
            ram[0x2D] = ram[0x3F6 + x];
            if (ram[0x2D] >= 0x80) ram[0x2C] = 0xFF;
            ram[0x1C] = ram[0x3E8 + x];
            ram[0x2F] = ram[0x412 + x];
            if (ram[0x2F] >= 0x80) ram[0x2E] = 0xFF;
            ram[0x1D] = ram[0x404 + x];
            int y = (ram[0x1E] << 1) & 0xFF;
            if (ram[0x50D] >= 0x80) y++;
            ram[0x1E] = ClassicCpuSpace.Bank06(rom, 0x95EB + y);
            while (ram[0x1E] != 0)
            {
                bool bit = (ram[0x1E] & 1) != 0;
                ram[0x1E] >>= 1;
                if (bit)
                {
                    int fx = (ram[0x30] | ram[0x31] << 8) + (ram[0x2D] | ram[0x2C] << 8);
                    ram[0x30] = (byte)fx; ram[0x31] = (byte)(fx >> 8);
                    int fy = (ram[0x32] | ram[0x33] << 8) + (ram[0x2F] | ram[0x2E] << 8);
                    ram[0x32] = (byte)fy; ram[0x33] = (byte)(fy >> 8);
                }
                int sx = (ram[0x1C] | ram[0x2D] << 8 | ram[0x2C] << 16) << 1;
                ram[0x1C] = (byte)sx; ram[0x2D] = (byte)(sx >> 8); ram[0x2C] = (byte)(sx >> 16);
                int sy = (ram[0x1D] | ram[0x2F] << 8 | ram[0x2E] << 16) << 1;
                ram[0x1D] = (byte)sy; ram[0x2F] = (byte)(sy >> 8); ram[0x2E] = (byte)(sy >> 16);
            }
            Reduce(ram, 0x3E8 + x, 0x3F6 + x, ram[0x30] | ram[0x31] << 8);
            Reduce(ram, 0x404 + x, 0x412 + x, ram[0x32] | ram[0x33] << 8);
        }

        /// <summary>954E..959B / 959C..95E9 for one component.</summary>
        private static void Reduce(Span<byte> ram, int lo, int hi, int amount)
        {
            int v = ram[lo] | ram[hi] << 8;
            if (ram[hi] == 0)
            {
                v = (v - 0x10) & 0xFFFF;
                if (v >= 0x8000) v = 0;
            }
            else if (ram[hi] == 0xFF)
            {
                v = (v + 0x10) & 0xFFFF;
                if (v < 0x8000) v = 0;
            }
            else v = (v - amount) & 0xFFFF;
            ram[lo] = (byte)v; ram[hi] = (byte)(v >> 8);
        }

        /// <summary>Initialization prefix of 8FC8/8FEE.</summary>
        private static void StartGrounded(Span<byte> ram, int x, byte movement, bool clearAnimation)
        {
            ClassicActionTransition.InitializeMovement(ram, x, movement);
            ClassicBallMotion.ResetPower(ram);
            if (clearAnimation) ram[0x74 + x] &= 0x83;
            ram[0x42E + x] = ram[0x420 + x] = ram[0x44A + x] = ram[0x43C + x] = 0;
        }

        /// <summary>900F: an extra friction pass when both velocity high bytes are 0 or $FF.</summary>
        private static void Roll(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int vx = ram[0x3F6 + x], vy = ram[0x412 + x];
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
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                ClassicSoundEffects.Request(ram, 0x3D, rom);
                ApplyFriction(ram, x, 1, rom);
            }
            int y = (ram[0x13C] << 2) & 0xFF;
            if (ram[0x50D] >= 0x80) { ram[0x74 + x] = 6; y = (y + 2) & 0xFF; }
            int hi = ram[0x42E + x], lo = ram[0x420 + x];
            int newHi = (hi >> 1) | 0x80, newLo = (lo >> 1) | ((hi & 1) << 7);   // SEC, ROR, ROR
            int low = (newLo ^ 0xFF) - ClassicCpuSpace.Bank06(rom, 0x90CA + y);
            int borrow = low < 0 ? 1 : 0;
            ram[0x420 + x] = (byte)low;
            int high = (newHi ^ 0xFF) - ClassicCpuSpace.Bank06(rom, 0x90CB + y) - borrow;
            ram[0x42E + x] = (byte)high;
            if (high < 0)
            {
                ram[0x420 + x] = ram[0x42E + x] = 0;
                ram[0x459 + x] = 7;
            }
            else if (ram[0x459 + x] >= 0x80)
            {
                ClassicBallMotion.PredictFlightTimer(ram, x);
                ClassicMotionIntegrator.Integrate(ram, x);
                ClassicBallMotion.ResetPower(ram);
                ram[0x459 + x] = 6;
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
