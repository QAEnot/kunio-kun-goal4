using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Players 0..11 whose movement number ($0459, low 7 bits) is $14 are linked to the
    /// object index in $04CA+X. What movement $14 means in play is not established;
    /// these ports only reproduce the data flow.
    /// <list type="bullet">
    /// <item>06:ABB3 (start of the object step): the linked object receives X's new angle
    /// $04B0 and action $0479, X takes the linked object's direction $04A3, and X's
    /// action becomes $FF.</item>
    /// <item>06:ABDE (end of the object step): bit 0 of every player state $0486 is cleared;
    /// then for each linked X both states get the linked object's state | 1, and X takes
    /// the linked object's position, Z + $20 and X/Y velocity.</item>
    /// </list>
    /// Both loops ignore the incoming X register. Writes run in ROM order, so a link to
    /// itself or to an earlier/later player behaves as in the original.
    /// </summary>
    public static class ClassicLinkedPlayers
    {
        private const int Players = 12;
        private const int LinkedMovement = 0x14;

        /// <summary>06:ABB3.</summary>
        public static void CopyCommands(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            for (int x = 0; x < Players; x++)
            {
                if ((ram[0x459 + x] & 0x7F) != LinkedMovement) continue;
                int y = ram[0x4CA + x];
                ram[0x4B0 + y] = ram[0x4B0 + x];
                ram[0x479 + y] = ram[0x479 + x];
                ram[0x4A3 + x] = ram[0x4A3 + y];
                ram[0x479 + x] = 0xFF;
            }
        }

        /// <summary>06:ABDE.</summary>
        public static void SyncPositions(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            for (int x = 0; x < Players; x++) ram[0x486 + x] &= 0xFE;

            for (int x = 0; x < Players; x++)
            {
                if ((ram[0x459 + x] & 0x7F) != LinkedMovement) continue;
                int y = ram[0x4CA + x];
                byte state = (byte)(ram[0x486 + y] | 0x01);
                ram[0x486 + x] = state;
                ram[0x486 + y] = state;
                ram[0x314 + x] = ram[0x314 + y];
                ram[0x327 + x] = ram[0x327 + y];
                ram[0x34D + x] = ram[0x34D + y];
                ram[0x360 + x] = ram[0x360 + y];
                int zLow = ram[0x386 + y] + 0x20;
                ram[0x386 + x] = (byte)zLow;
                ram[0x399 + x] = (byte)(ram[0x399 + y] + (zLow >> 8));
                ram[0x3E8 + x] = ram[0x3E8 + y];
                ram[0x3F6 + x] = ram[0x3F6 + y];
                ram[0x404 + x] = ram[0x404 + y];
                ram[0x412 + x] = ram[0x412 + y];
            }
        }
    }
}
