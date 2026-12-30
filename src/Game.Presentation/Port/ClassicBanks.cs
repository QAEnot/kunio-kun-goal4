using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// The fixed-bank MMC3 helpers every ported routine uses. Each one makes exactly the ROM's
    /// register writes (through <see cref="PpuBus"/>, which ignores the PRG registers) and RAM
    /// writes ($4E is the shadow of the last $8000 value). Shared by all E4.3 leaves: call these,
    /// never re-implement them.
    /// </summary>
    public static class ClassicBanks
    {
        /// <summary>
        /// 07:EED3: maps source bank <paramref name="sourceBank"/> (0..6, 16 KiB) at $8000-$BFFF:
        /// $8000 := 7, $8001 := bank*2+1, $8000 := 6, $8001 := bank*2; $4E ends at 6. The ROM then
        /// checks the bank id byte at $BFFF and hangs on a mismatch, which cannot happen for 0..6.
        /// </summary>
        public static void SwitchPrg(Span<byte> ram, PpuBus bus, int sourceBank)
        {
            ClassicRam.Validate(ram);
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            if ((uint)sourceBank > 6) throw new ArgumentOutOfRangeException(nameof(sourceBank), "07:EED3 maps source banks 0..6 only.");
            var game = new ClassicImage(ram);
            game.BankSelect = 7; bus.Write(0x8000, 7); bus.Write(0x8001, (byte)((sourceBank << 1) | 1));
            game.BankSelect = 6; bus.Write(0x8000, 6); bus.Write(0x8001, (byte)(sourceBank << 1));
        }

        /// <summary>07:EE7D: background CHR R0 := $05BC, R1 := $05BD; $4E ends at 1.</summary>
        public static void BackgroundChr(Span<byte> ram, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            for (int r = 0; r < 2; r++) { game.BankSelect = (byte)r; bus.Write(0x8000, (byte)r); bus.Write(0x8001, game.BackgroundBank(r)); }
        }

        /// <summary>07:EE9A: sprite CHR R2..R5 := $05B8..$05BB; $4E ends at 5.</summary>
        public static void SpriteChr(Span<byte> ram, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            for (int r = 2; r < 6; r++) { game.BankSelect = (byte)r; bus.Write(0x8000, (byte)r); bus.Write(0x8001, game.SpriteBank(r - 2)); }
        }
    }
}
