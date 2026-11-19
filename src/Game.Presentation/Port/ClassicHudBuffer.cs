using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicHudBuffer
    {
        /// <summary>07:F3A5: queue two HUD tiles or advance the stage-seven frame timer.</summary>
        public static void Run(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            if (ram[0x5FA] >= 0x80) return; // F3A5-F3A8
            if (ram[0x5FA] != 7) // F3AA-F3AC
            {
                ram[0x6B9] = 0xAA; // F3AE-F3B0
                ram[0x6BA] = 0xFF; // F3B3-F3B5
                ram[0x6B8] = 2; // F3B8-F3BA
                ram[0x6B7] = (byte)(ram[0x5FA] + 0xF0); // F3BD-F3C3
                ram[0x691] = 0; // F3C6-F3C8
                ram[0x6B6] = 0x2B; // F3CB-F3CD
                ram[0x5FA]++; // F3D0
                return;
            }
            if ((ram[0x300] & 1) == 0) ram[0x5F7]++; // F3D4-F3DB
            if (ram[0x5F7] != 0xFF) return; // F3DE-F3E3
            ram[0x5F7] = 0xFE; // F3E5-F3E7
            if (ram[0x5FA] != 7) return; // F3EA-F3EF
            ram[0x5FA] = 0; // F3F1-F3F3
        }
    }
}
