using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Player movement handlers from the 06:803F table that reach the shared tail 06:810F,
    /// literal ports:
    /// <list type="bullet">
    /// <item><c>8200</c> (movements $04, $05): on entry 9927, 9FDA (the ball is released when
    /// the player's state has bit 6) and 9B34; tail with friction 6.</item>
    /// <item><c>827C</c> ($08): on entry 9927, A1F7 (variant 2, Y = 1), 8C47 and 9B34; tail
    /// with friction 3. It is 8296 with Y = 1 and the command facing instead of the team facing.</item>
    /// </list>
    /// Tail 810F: 9A7A friction, A021 surface, CDDB, 9B95, 9F9B, CD3F, B7BA, B8AC, A5A7, 9D29.
    /// Gameplay names of the movements are working hypotheses (seen after goals and set pieces).
    /// </summary>
    public static class ClassicPlayerHandlers
    {
        public static bool Handles(ushort handler) => handler == 0x8200 || handler == 0x827C;

        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, raw = ram[0x459 + x], movement = raw & 0x7F;
            bool fresh = raw < 0x80;
            switch (movement)
            {
                case 0x04: case 0x05:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, ram[0x459 + x]);
                        if ((ram[0x486 + x] & 0x40) != 0) ClassicBallCarry.Release(ram);
                        ClassicVerticalMotion.Stop(ram, x);
                    }
                    Tail(ram, x, 6, rom);
                    break;
                case 0x08:
                    if (fresh)
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, ram[0x459 + x]);
                        ClassicPlayerAnimation.SelectSubtype(ram, x, 2, 1, rom);
                        ClassicPlayerBallAction.SetCommandFacing(ram, x);
                        ClassicVerticalMotion.Stop(ram, x);
                    }
                    Tail(ram, x, 3, rom);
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
}
