using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicBackgroundBank
    {
        /// <summary>07:DE0B: select field background CHR banks according to camera X high.</summary>
        public static void Run(Span<byte> ram, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            ram[0x5BC] = ram[0x5F2]; // DE0B-DE0E
            int offset = ram[0xED] < 2 ? 4 : 2; // DE11-DE16
            byte bank = (byte)(ram[0x5F2] + offset); // DE18-DE1E / DE2F-DE35
            if (bank == ram[0x5BD]) return; // DE21 / DE38
            ram[0x5BD] = bank; // DE23-DE29 / DE3A-DE40
            ClassicBanks.BackgroundChr(ram, bus); // DE43
        }
    }
}
