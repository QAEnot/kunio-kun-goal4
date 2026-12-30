using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Player movement handlers from the 06:803F table that reach the shared tail 06:810F,
    /// literal ports:
    /// <list type="bullet">
    /// <item><c>8200</c> (movements $04, $05): on entry 9927, 9FDA (the ball is released when
    /// the player's state has bit 6) and 9B34; tail with friction 6.</item>
    /// <item><c>81A7</c> ($02): on entry 9927, 9B34, 9CE4; tail with friction 3.</item>
    /// <item><c>838D</c> ($16): on entry 9927, 9B34; facing $04A3 from three RORs of
    /// (X high &amp; 2) with carry 0 (the ASL in the 802D dispatch of a fresh movement), subtype
    /// = Y high &amp; 1, team command $067E+(X &amp; 1) = 06:83BF[subtype]; tail with friction 3.</item>
    /// <item><c>81BA</c> ($2D) / <c>81EA</c> ($2E): on entry 9927, 9B34, angle (facing, turned
    /// round for $2D) | $40, planar velocity 0, 9FDA, profile 6; tail with friction 5.</item>
    /// <item><c>82CA</c> ($0C): on entry 9927, A1F7 variant 2 with Y = 0, 9B34, the ball's planar velocity
    /// while its action timer runs, facing by team side ($80 in the $57 bit-5 mode); tail with friction 3.</item>
    /// <item><c>8310</c> ($0B): on entry 9927, A1F7 variant 2 with Y = 0; tail with friction 3, then 8B6C
    /// unless the ball is in movement 9.</item>
    /// <item><c>834C</c> ($0D): on entry 9927, A1F7 variant 2 with Y = 2; every step 9B34; tail with friction 3.</item>
    /// <item><c>8363</c> ($10): on entry 9927, A1F7 variant 0 with the dispatch Y, 9B34, sound $3B; tail with friction 3.</item>
    /// <item><c>8215</c> ($03): on entry 9927, 9B34; tail with friction 1.</item>
    /// <item><c>825F</c> ($07): on entry 8C8B (state bit 0: movement $43 and abort), 9927, A1F7 variant 2
    /// with Y = 1, A00C team facing, 9B34; tail with friction 3.</item>
    /// <item><c>827C</c> ($08): on entry 9927, A1F7 (variant 2, Y = 1), 8C47 and 9B34; tail
    /// with friction 3. It is 8296 with Y = 1 and the command facing instead of the team facing.</item>
    /// </list>
    /// Tail 810F: 9A7A friction, A021 surface, CDDB, 9B95, 9F9B, CD3F, B7BA, B8AC, A5A7, 9D29.
    /// Gameplay names of the movements are working hypotheses (seen after goals and set pieces).
    /// </summary>
    public static class ClassicPlayerHandlers
    {
        public static bool Handles(ushort handler) =>
            handler == 0x8200 || handler == 0x827C || handler == 0x81A7 || handler == 0x838D ||
            handler == 0x81BA || handler == 0x81EA || handler == 0x8215 || handler == 0x825F ||
            handler == 0x82CA || handler == 0x8310 || handler == 0x834C || handler == 0x8363;

        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, raw = cpu.Slot(x).Movement, movement = raw & 0x7F;
            bool fresh = raw < 0x80;
            switch (movement)
            {
                case 0x02:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicVerticalMotion.Stop(ram, x);
                        ClassicPlanarMotion.UpdateFacing(ram, x);
                    }
                    Tail(ram, x, 3, rom);
                    break;
                case 0x16:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicVerticalMotion.Stop(ram, x);
                        int a = cpu.Slot(x).XHigh & 0x02, carry = 0;                 // 839B..839F
                        for (int i = 0; i < 3; i++) { int c = a & 1; a = (a >> 1) | (carry << 7); carry = c; }
                        cpu.Slot(x).Facing = (byte)a;
                        int subtype = cpu.Slot(x).YHigh & 0x01;
                        cpu.Slot(x).AnimationDirection = (byte)subtype;
                        cpu.Scratch[0x1C] = rom.ReadByte(ClassicRomAddress.Source(6, (ushort)(0x83BF + subtype)));
                        cpu.Team((x & 1)).Request = cpu.Scratch[0x1C];
                    }
                    Tail(ram, x, 3, rom);
                    break;
                case 0x04: case 0x05:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        if ((cpu.Slot(x).StateFlags & 0x40) != 0) ClassicBallCarry.Release(ram);
                        ClassicVerticalMotion.Stop(ram, x);
                    }
                    Tail(ram, x, 6, rom);
                    break;
                case 0x08:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicPlayerAnimation.SelectSubtype(ram, x, 2, 1, rom);
                        ClassicPlayerBallAction.SetCommandFacing(ram, x);
                        ClassicVerticalMotion.Stop(ram, x);
                    }
                    Tail(ram, x, 3, rom);
                    break;
                case 0x2D: case 0x2E:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicVerticalMotion.Stop(ram, x);
                        int facing = movement == 0x2D ? cpu.Slot(x).Facing ^ 0x80 : cpu.Slot(x).Facing;
                        cpu.Slot(x).MovementAngle = (byte)(facing | 0x40);
                        cpu.Slot(x).VelocityXHigh = cpu.Slot(x).VelocityXLow = cpu.Slot(x).VelocityYHigh = cpu.Slot(x).VelocityYLow = 0;   // 81CF
                        if ((cpu.Slot(x).StateFlags & 0x40) != 0) ClassicBallCarry.Release(ram);      // 9FDA
                        ClassicPlanarMotion.SetProfileVelocity(ram, x, 6, rom);
                    }
                    Tail(ram, x, 5, rom);
                    break;
                case 0x07:
                    if (fresh)
                    {
                        if ((cpu.Slot(x).StateFlags & 0x01) != 0) { cpu.Slot(x).Movement = 0x43; return; }   // 8C8B: PLA PLA
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicPlayerAnimation.SelectSubtype(ram, x, 2, 1, rom);
                        ClassicPlayerBallAction.SetTeamFacing(ram, x, rom);             // A00C
                        ClassicVerticalMotion.Stop(ram, x);
                    }
                    Tail(ram, x, 3, rom);
                    break;
                case 0x10:
                    if (fresh)                                                   // 8363
                    {
                        byte y = unchecked((byte)(cpu.Slot(x).Movement << 1));
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicPlayerAnimation.SelectSubtype(ram, x, 0, y, rom);
                        ClassicVerticalMotion.Stop(ram, x);
                        ClassicSoundEffects.Request(ram, 0x3B, rom);
                    }
                    Tail(ram, x, 3, rom);
                    break;
                case 0x0B:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicPlayerAnimation.SelectSubtype(ram, x, 2, 0, rom);
                    }
                    Tail(ram, x, 3, rom);
                    if ((cpu.Ball.Movement & 0x7F) != 0x09) ClassicPlayerAnimation.EndMovement(ram, x, rom);   // 8B6C
                    break;
                case 0x0C:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicPlayerAnimation.SelectSubtype(ram, x, 2, 0, rom);
                        ClassicVerticalMotion.Stop(ram, x);
                        if (cpu.Ball.ActionTimer != 0)
                        {
                            cpu.Slot(x).VelocityXHigh = cpu.Ball.VelocityXHigh; cpu.Slot(x).VelocityXLow = cpu.Ball.VelocityXLow;
                            cpu.Slot(x).VelocityYHigh = cpu.Ball.VelocityYHigh; cpu.Slot(x).VelocityYLow = cpu.Ball.VelocityYLow;
                        }
                        cpu.Slot(x).Facing = (cpu.Mode & 0x20) != 0 ? (byte)0x80 : (byte)((x & 1) << 7);   // TXA ROR ROR AND #$80
                    }
                    Tail(ram, x, 3, rom);
                    break;
                case 0x0D:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicPlayerAnimation.SelectSubtype(ram, x, 2, 2, rom);
                    }
                    ClassicVerticalMotion.Stop(ram, x);
                    Tail(ram, x, 3, rom);
                    break;
                case 0x03:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                        ClassicVerticalMotion.Stop(ram, x);
                    }
                    Tail(ram, x, 1, rom);
                    break;
                default:
                    throw new NotSupportedException($"Movement ${movement:X2} is not handled by {nameof(ClassicPlayerHandlers)}.");
            }
        }

        /// <summary>06:810F with A = friction.</summary>
        internal static void Tail(Span<byte> ram, int x, byte friction, ClassicPrgRom rom)
        {
            ClassicPlanarMotion.ApplyFriction(ram, x, friction, rom);
            ClassicTerrain.UpdateSurface(ram, x, rom);
            ClassicFieldMotion.PrepareHeight(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicFieldMotion.AttachHeight(ram, x, rom);
            ClassicTerrain.Land(ram, x, rom);
            ClassicFieldMotion.FindBounds(ram, x, rom);
            ClassicFieldMotion.ApplyBounds(ram, x);
            ClassicPlayerAnimation.AdvanceAny(ram, x, rom);
            ClassicFieldMotion.FlipAnimation(ram, x);
        }
    }

    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R8200 = Add(0x8200, ClassicPlayerHandlers.RunHandler);
        private static readonly bool R827C = Add(0x827C, ClassicPlayerHandlers.RunHandler);
        private static readonly bool R81A7 = Add(0x81A7, ClassicPlayerHandlers.RunHandler);
        private static readonly bool R838D = Add(0x838D, ClassicPlayerHandlers.RunHandler);
        private static readonly bool R81BA = Add(0x81BA, ClassicPlayerHandlers.RunHandler);
        private static readonly bool R81EA = Add(0x81EA, ClassicPlayerHandlers.RunHandler);
        private static readonly bool R8215 = Add(0x8215, ClassicPlayerHandlers.RunHandler);
        private static readonly bool R825F = Add(0x825F, ClassicPlayerHandlers.RunHandler);
        private static readonly bool R82CA = Add(0x82CA, ClassicPlayerHandlers.RunHandler);
        private static readonly bool R8310 = Add(0x8310, ClassicPlayerHandlers.RunHandler);
        private static readonly bool R834C = Add(0x834C, ClassicPlayerHandlers.RunHandler);
        private static readonly bool R8363 = Add(0x8363, ClassicPlayerHandlers.RunHandler);
    }
}
