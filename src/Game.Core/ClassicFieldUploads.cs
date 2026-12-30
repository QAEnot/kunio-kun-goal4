using System;

namespace Kunio.Game.Core
{
    // RAM-only parts of the field uploads that can delay the footprint queue.
    internal static class ClassicFieldUploads
    {
        // 07:DED3..DF0F. The sign of the high difference selects the leading edge.
        internal static bool ColumnPending(ReadOnlySpan<byte> ram, out byte direction, out byte edge)
        {
            var cpu = ClassicImage.From(ram);
            direction = unchecked((byte)(cpu.Camera.ScrollXHigh - cpu.Camera.ProjectionXHigh - (cpu.Camera.ScrollXLow < cpu.Camera.ProjectionXLow ? 1 : 0)));
            if (direction < 0x80)
            {
                edge = (byte)(cpu.Camera.ScrollXLow & 0xF8);
                return (((cpu.Camera.ProjectionXLow | 7) - edge) & 0x80) != 0;
            }
            edge = (byte)((cpu.Camera.ProjectionXLow - 1) & 0xF8);
            return ((((cpu.Camera.ScrollXLow - 1) | 7) - edge) & 0x80) != 0;
        }

        internal static void CompleteStatus(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            cpu.HudMode &= 0x7F;                                                  // E1DC-E1E1
            if (cpu.HudMode == 1 || cpu.HudMode == 2)                               // E1E4-E1EA
            {
                cpu.HudUpload = 0;                                                 // E1EF-E1F1
                cpu.HudDelay = 0;                                           // E1F4
            }
        }

        // 07:F3A5
        internal static void QueueHud(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.HudUpload >= 0x80) return; // F3A5-F3A8
            if (cpu.HudUpload != 7) // F3AA-F3AC
            {
                cpu.Tile(0) = 0xAA; // F3AE-F3B0
                cpu.Tile(1) = 0xFF; // F3B3-F3B5
                cpu.TileCount = 2; // F3B8-F3BA
                cpu.TileAddressLow = (byte)(cpu.HudUpload + 0xF0); // F3BD-F3C3
                cpu.TileControl = 0; // F3C6-F3C8
                cpu.TileAddressHigh = 0x2B; // F3CB-F3CD
                cpu.HudUpload++; // F3D0
                return;
            }
            if ((cpu.Frame & 1) == 0) cpu.HudDelay++; // F3D4-F3DB
            if (cpu.HudDelay != 0xFF) return; // F3DE-F3E3
            cpu.HudDelay = 0xFE; // F3E5-F3E7
            if (cpu.HudUpload != 7) return; // F3EA-F3EF
            cpu.HudUpload = 0; // F3F1-F3F3
        }
    }
}
