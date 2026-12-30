using System;

namespace Kunio.Game.Core
{
    /// <summary>Complete player handlers 06:8296 (09) and 06:82B0 (0A), not ball handlers.</summary>
    public static class ClassicPlayerBallAction
    {
        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, movement = cpu.Slot(x).Movement & 0x7F;
            if (movement != 9 && movement != 0x0A)
                throw new NotSupportedException("Only player handlers 09/0A are ported.");
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicPlayerAnimation.SelectSubtype(ram, x, 2, 0, rom);
                if (movement == 9) SetTeamFacing(ram, x, rom);
                else SetCommandFacing(ram, x);
                ClassicVerticalMotion.Stop(ram, x);
            }
            ClassicPlanarMotion.ApplyFriction(ram, x, 3, rom);
            ClassicTerrain.UpdateSurface(ram, x, rom);
            ClassicFieldMotion.PrepareHeight(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicFieldMotion.AttachHeight(ram, x, rom);
            ClassicTerrain.Land(ram, x, rom);
            ClassicFieldMotion.FindBounds(ram, x, rom);
            ClassicFieldMotion.ApplyBounds(ram, x);
            ClassicPlayerAnimation.AdvanceBallAction(ram, x, rom);
            ClassicFieldMotion.FlipAnimation(ram, x);
        }

        /// <summary>06:A00C.</summary>
        public static void SetTeamFacing(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int team = (cpu.Mode & 0x20) != 0 ? 0 : objectIndex & 1;
            cpu.Slot(objectIndex).Facing = rom.ReadByte(ClassicRomAddress.Source(6, (ushort)(0xA01F + team)));
        }

        /// <summary>06:8C47. The command low nibble is used literally, including 12..15.</summary>
        public static void SetCommandFacing(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (cpu.Slot(x).Control < 0x80) return;
            int command = cpu.Team((x & 1)).Request;
            if ((command & 0x10) == 0) return;
            int target = command & 0x0F;
            int delta = ((cpu.Slot(x).X) -
                (cpu.Slot(target).X)) & 0xFFFF;
            cpu.Slot(x).Facing = (byte)(((delta >> 8) & 0x80) ^ 0x80);
        }
    }

    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R8296 = Add(0x8296, ClassicPlayerBallAction.RunHandler);
        private static readonly bool R82B0 = Add(0x82B0, ClassicPlayerBallAction.RunHandler);
    }
}
