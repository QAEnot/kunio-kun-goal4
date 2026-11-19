using System;

namespace Kunio.Game.Core
{
    /// <summary>Terminal confirmation-menu display 05:90A9..90C6.</summary>
    public static class ClassicStartMenuTail
    {
        /// <summary>
        /// Preserves the cursor/figure animation and visibility writes made after
        /// the screen has changed. The menu tables and figure states are inputs.
        /// Far $12 return and main-loop NMI timing are outside this routine.
        /// </summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ClassicHalfTimeMenu.Cursor(ram, rom, 0);
            ClassicHalfTimeMenu.Blink(ram, 0, 0);
            ClassicSpriteOrder.Append(ram, 0, rom);
            for (int x = 1; x < 4; x += 2)
            {
                ClassicHalfTimeMenu.Figure(ram, rom, x);
                ClassicSpriteOrder.Append(ram, x, rom);
            }
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);
            ClassicSpriteVisibility.Update(ram);
        }
    }
}
