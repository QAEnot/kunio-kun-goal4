using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Literal complete handlers 06:80FA (01) and 06:83F3 (20), using their
    /// original call order. Not an all-object match scheduler or other movements.
    /// </summary>
    public static class ClassicGroundMovement
    {
        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, movement = ram[0x459 + x] & 0x7F;
            if (movement != 1 && movement != 0x20)
                throw new NotSupportedException("Only movement handlers 01 and 20 are ported.");
            byte dispatchY = unchecked((byte)(ram[0x459 + x] << 1));
            if (ram[0x459 + x] < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, ram[0x459 + x]);
                if (movement == 1) ClassicVerticalMotion.Stop(ram, x);
            }
            ClassicPlayerAnimation.SelectSubtype(ram, x, 0, dispatchY, rom);
            if (movement == 1)
            {
                ClassicPlanarMotion.UpdateAnimationFacing(ram, x);
                ClassicPlanarMotion.ApplyFriction(ram, x, 4, rom);
            }
            else
            {
                ClassicPlanarMotion.UpdateAngle(ram, x);
                ClassicPlanarMotion.SetVelocity(ram, x, rom);
                ClassicPlanarMotion.UpdateAnimationFacing(ram, x);
            }
            ClassicTerrain.UpdateSurface(ram, x, rom);
            ClassicFieldMotion.PrepareHeight(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicFieldMotion.AttachHeight(ram, x, rom);
            ClassicTerrain.Land(ram, x, rom);
            ClassicFieldMotion.FindBounds(ram, x, rom);
            // The original shared tail also handles movement $21; the public
            // contract deliberately exposes only 01/20 until $21 is recovered.
            if (movement == 0x20 && ram[0x1C] != 0 && (ram[0x459 + x] & 0x7F) == 0x21)
                ram[0x459 + x] = 1;
            ClassicFieldMotion.ApplyBounds(ram, x);
            ClassicPlayerAnimation.AdvanceIdleOrMove(ram, x, rom);
            ClassicFieldMotion.FlipAnimation(ram, x);
        }
    }
}
