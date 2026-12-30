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
            var game = new ClassicImage(ram);
            game.BackgroundBank(0) = game.FieldChr; // DE0B-DE0E
            int offset = game.Camera.ScrollXHigh < 2 ? 4 : 2; // DE11-DE16
            byte bank = (byte)(game.FieldChr + offset); // DE18-DE1E / DE2F-DE35
            if (bank == game.BackgroundBank(1)) return; // DE21 / DE38
            game.BackgroundBank(1) = bank; // DE23-DE29 / DE3A-DE40
            ClassicBanks.BackgroundChr(ram, bus); // DE43
        }
    }
}
