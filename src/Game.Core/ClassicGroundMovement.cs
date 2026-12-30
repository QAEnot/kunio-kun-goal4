using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Literal complete movement handlers 06:80FA (01), 06:83F3 (20), 06:844D (21) and
    /// 06:867F (0F), 06:84CB (12: only 9927), 06:83C1/83DB (1B/1C: angle backwards/forwards | $40 and profile 2/4 every step), 06:84D6 (26: 9927 and A1F7 variant 2 with Y = 0), each ending in the shared tail 06:8409 (or, for 0F, in 9B49's early
    /// return). Movement $21 recomputes the current angle from the new angle and switches
    /// to $0F when the result points against the facing; $0F brakes (9A7A with A = 2) and,
    /// once X/Y velocity is zero, picks the next movement through 8B6C and returns before
    /// the tail (9B49 pops its caller's return address). Gameplay names are not established.
    /// </summary>
    public static class ClassicGroundMovement
    {
        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, movement = cpu.Slot(x).Movement & 0x7F;
            if (movement != 1 && movement != 0x20 && movement != 0x21 && movement != 0x0F && movement != 0x12 && movement != 0x26 && movement != 0x1B && movement != 0x1C)
                throw new NotSupportedException("Only movement handlers 01, 0F, 12, 1B, 1C, 20, 21 and 26 are ported.");
            byte dispatchY = unchecked((byte)(cpu.Slot(x).Movement << 1));
            bool fresh = cpu.Slot(x).Movement < 0x80;
            switch (movement)
            {
                case 0x01:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicVerticalMotion.Stop(ram, x);
                    }
                    ClassicPlayerAnimation.SelectSubtype(ram, x, 0, dispatchY, rom);
                    ClassicPlanarMotion.UpdateAnimationFacing(ram, x);
                    ClassicPlanarMotion.ApplyFriction(ram, x, 4, rom);
                    break;
                case 0x20:
                    if (fresh) ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                    ClassicPlayerAnimation.SelectSubtype(ram, x, 0, dispatchY, rom);
                    if (ClassicStepState.Current is { Rules: { }, Teams: { } teams } step && step.Moves.Frame(teams, x) is { } phase)
                    {
                        step.Moves.Velocity(ram, x, phase, rom);
                        break;
                    }
                    ClassicPlanarMotion.UpdateAngle(ram, x);
                    ClassicPlanarMotion.SetVelocity(ram, x, rom);
                    ClassicPlanarMotion.UpdateAnimationFacing(ram, x);
                    break;
                case 0x1B: case 0x1C:                                            // 83C1 / 83DB
                    if (fresh) ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                    cpu.Slot(x).MovementAngle = (byte)((movement == 0x1B ? cpu.Slot(x).Facing ^ 0x80 : cpu.Slot(x).Facing) | 0x40);
                    ClassicPlanarMotion.SetProfileVelocity(ram, x, movement == 0x1B ? (byte)2 : (byte)4, rom);
                    break;
                case 0x12:                                                       // 84CB
                    if (fresh) ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                    break;
                case 0x26:                                                       // 84D6
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicPlayerAnimation.SelectSubtype(ram, x, 2, 0, rom);
                    }
                    break;
                case 0x21:
                    if (!Turn(ram, x, rom, fresh, dispatchY)) return;
                    break;
                case 0x0F:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicVerticalMotion.Stop(ram, x);
                    }
                    ClassicPlayerAnimation.SelectSubtype(ram, x, 0, dispatchY, rom);
                    ClassicPlanarMotion.ApplyFriction(ram, x, 2, rom);
                    if ((cpu.Slot(x).VelocityXHigh | cpu.Slot(x).VelocityXLow | cpu.Slot(x).VelocityYHigh | cpu.Slot(x).VelocityYLow) == 0)
                    {
                        ClassicPlayerAnimation.EndMovement(ram, x, rom); // 9B49: JSR 8B6C; PLA; PLA; RTS
                        return;
                    }
                    break;
            }
            Tail(ram, x, rom);
        }

        // 06:844D up to JMP 8409. Returns false when it ends with movement $0F (JMP 8436 RTS).
        private static bool Turn(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, byte dispatchY)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicPlanarMotion.UpdateFacing(ram, x);
            }
            ClassicPlayerAnimation.SelectSubtype(ram, x, 0, dispatchY, rom);
            int angle;
            if (cpu.Slot(x).NewAngle == 0xFF) angle = cpu.Slot(x).Facing | 0x40;
            else
            {
                int rotated = (cpu.Slot(x).NewAngle >> 1) | (cpu.Slot(x).Facing & 0x80);
                angle = ClassicCpuSpace.Bank06(rom, 0x8498 + (rotated >> 4));
            }
            cpu.Slot(x).MovementAngle = (byte)angle;
            if (((angle ^ cpu.Slot(x).Facing) & 0x80) != 0)
            {
                cpu.Slot(x).Movement = 0x0F;
                return false;
            }
            ClassicPlanarMotion.SetVelocity(ram, x, rom);
            ClassicPlanarMotion.UpdateFacing(ram, x);
            return true;
        }

        /// <summary>06:8409, the shared tail of the ground movement handlers.</summary>
        internal static void Tail(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicTerrain.UpdateSurface(ram, x, rom);
            ClassicFieldMotion.PrepareHeight(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicFieldMotion.AttachHeight(ram, x, rom);
            ClassicTerrain.Land(ram, x, rom);
            ClassicFieldMotion.FindBounds(ram, x, rom);
            if (cpu.Scratch[0x1C] != 0 && (cpu.Slot(x).Movement & 0x7F) == 0x21) cpu.Slot(x).Movement = 1;
            ClassicFieldMotion.ApplyBounds(ram, x);
            ClassicPlayerAnimation.AdvanceAny(ram, x, rom);
            ClassicFieldMotion.FlipAnimation(ram, x);
        }
    }

    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R80FA = Add(0x80FA, ClassicGroundMovement.RunHandler);
        private static readonly bool R83F3 = Add(0x83F3, ClassicGroundMovement.RunHandler);
        private static readonly bool R844D = Add(0x844D, ClassicGroundMovement.RunHandler);
        private static readonly bool R867F = Add(0x867F, ClassicGroundMovement.RunHandler);
        private static readonly bool R84CB = Add(0x84CB, ClassicGroundMovement.RunHandler);
        private static readonly bool R84D6 = Add(0x84D6, ClassicGroundMovement.RunHandler);
        private static readonly bool R83C1 = Add(0x83C1, ClassicGroundMovement.RunHandler);
        private static readonly bool R83DB = Add(0x83DB, ClassicGroundMovement.RunHandler);
    }
}
