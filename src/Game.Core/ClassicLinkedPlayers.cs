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
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            for (int x = 0; x < Players; x++)
            {
                if ((cpu.MovementAt(x) & 0x7F) != LinkedMovement) continue;
                int y = cpu.Slot(x).Partner;
                cpu.Slot(y).NewAngle = cpu.Slot(x).NewAngle;
                cpu.Slot(y).QueuedAction = cpu.Slot(x).QueuedAction;
                cpu.Slot(x).Facing = cpu.Slot(y).Facing;
                cpu.Slot(x).QueuedAction = 0xFF;
            }
        }

        /// <summary>06:ABDE.</summary>
        public static void SyncPositions(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            for (int x = 0; x < Players; x++) cpu.Slot(x).StateFlags &= 0xFE;

            for (int x = 0; x < Players; x++)
            {
                if ((cpu.MovementAt(x) & 0x7F) != LinkedMovement) continue;
                int y = cpu.Slot(x).Partner;
                byte state = (byte)(cpu.Slot(y).StateFlags | 0x01);
                cpu.Slot(x).StateFlags = state;
                cpu.Slot(y).StateFlags = state;
                cpu.Slot(x).XLow = cpu.Slot(y).XLow;
                cpu.Slot(x).XHigh = cpu.Slot(y).XHigh;
                cpu.Slot(x).YLow = cpu.Slot(y).YLow;
                cpu.Slot(x).YHigh = cpu.Slot(y).YHigh;
                int zLow = cpu.Slot(y).ZLow + 0x20;
                cpu.Slot(x).ZLow = (byte)zLow;
                cpu.Slot(x).ZHigh = (byte)(cpu.Slot(y).ZHigh + (zLow >> 8));
                cpu.Slot(x).VelocityXLow = cpu.Slot(y).VelocityXLow;
                cpu.Slot(x).VelocityXHigh = cpu.Slot(y).VelocityXHigh;
                cpu.Slot(x).VelocityYLow = cpu.Slot(y).VelocityYLow;
                cpu.Slot(x).VelocityYHigh = cpu.Slot(y).VelocityYHigh;
            }
        }
    }
}
