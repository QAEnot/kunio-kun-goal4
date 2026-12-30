using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R80F9 = Add(0x80F9, Movement80F9.Run80F9);
        private static readonly bool R812E = Add(0x812E, Movement80F9.Run812E);
        private static readonly bool R817F = Add(0x817F, Movement80F9.Run817F);
    }

    /// <summary>Player handlers 06:80F9 ($00/$13/$17/$18/$1E/$1F/$2C), 06:812E ($14), 06:817F ($1A).</summary>
    internal static class Movement80F9
    {
        /// <summary>06:80F9 is a bare RTS: the object does nothing in these movements.</summary>
        internal static void Run80F9(Span<byte> ram, int x, ClassicPrgRom rom) { }

        /// <summary>
        /// 06:812E: 9927 on entry. Every step: 8C72 copies the planar velocity of the linked object
        /// Y = $04CA,X. If $5C bit 6 is set → movement $30. Otherwise by the linked object's movement:
        /// $01/$21/$1D/$20/$0F/$11 → A5A7 and 9D29 (keep following); $07/$22/$43 → movement $47;
        /// anything else → movement $30.
        /// </summary>
        internal static void Run812E(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80) ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
            int linked = cpu.Slot(x).Partner;
            Movement879F.CopyVelocity(ram, x, linked);
            if ((cpu.MatchFlags & 0x40) != 0) { cpu.Slot(x).Movement = 0x30; return; }
            int m = cpu.Slot(linked).Movement & 0x7F;
            if (m == 0x01 || m == 0x21 || m == 0x1D || m == 0x20 || m == 0x0F || m == 0x11)
            {
                ClassicPlayerAnimation.AdvanceAny(ram, x, rom);
                ClassicFieldMotion.FlipAnimation(ram, x);
            }
            else cpu.Slot(x).Movement = (byte)(m == 0x07 || m == 0x22 || m == 0x43 ? 0x47 : 0x30);
        }

        /// <summary>06:817F: on entry 9927, 9B34, facing $04A3 := 06:81A5[$0327 != 0 ? 1 : 0],
        /// $03AD &amp;= $7F. Every step the 810F tail with friction 3.</summary>
        internal static void Run817F(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicVerticalMotion.Stop(ram, x);
                cpu.Slot(x).Facing = ClassicCpuSpace.Bank06(rom, 0x81A5 + (cpu.Slot(x).XHigh != 0 ? 1 : 0));
                cpu.CameraTarget &= 0x7F;
            }
            ClassicPlayerHandlers.Tail(ram, x, 3, rom);
        }
    }
}
