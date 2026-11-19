using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:EFAD (vector C06B), the VRAM update of the three PPU buffers outside the NMI. For $58 != 0
    /// (and the menu sub-screens that are not special-cased) it copies the buffers at $0693, $06B6 and
    /// $06D9 to the PPU. RAM effects only: for each buffer whose first byte (address high) is not
    /// negative, $4C = ($4C &amp; $FB) | $0690/$0691/$0692 (increment mode), that byte := 0, and the
    /// buffer's first byte := $FF. A length ≥ $21 makes the original loop forever.
    /// </summary>
    public static class ClassicVramFlush
    {
        public static void Run(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ClassicNmi.Upload(ram);
            Effects(ram);
        }

        /// <summary>The RAM effects only (also used by the NMI waits that Core models as the flush, see <see cref="ClassicNmi"/>).</summary>
        internal static void Effects(Span<byte> ram)
        {
            if (ram[0x58] == 0 && ram[0x59] != 0)
            {
                int s = ram[0x59];
                if (s < 5 || s == 6 || ((s == 5 || s == 8 || s == 0x0A) && ram[0x5E8] != 0))
                    throw new NotSupportedException($"07:EFAD for menu sub-screen ${s:X2} (special VRAM paths) is not ported.");
            }
            Buffer(ram, 0x693, 0x695, 0x690);
            Buffer(ram, 0x6B6, 0x6B8, 0x691);
            Buffer(ram, 0x6D9, 0x6DB, 0x692);
        }

        private static void Buffer(Span<byte> ram, int head, int length, int increment)
        {
            if (ram[head] >= 0x80) return;
            ram[0x4C] = (byte)((ram[0x4C] & 0xFB) | ram[increment]);
            ram[increment] = 0;
            if (ram[length] >= 0x21)
                throw new NotSupportedException($"07:EFAD loops forever on buffer ${head:X4} with length ${ram[length]:X2}.");
            ram[head] = 0xFF;
        }
    }
}
