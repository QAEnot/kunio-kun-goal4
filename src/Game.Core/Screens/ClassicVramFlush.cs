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
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Screen == 0 && cpu.Subscreen != 0)
            {
                int s = cpu.Subscreen;
                if (s < 5 || s == 6 || ((s == 5 || s == 8 || s == 0x0A) && menu.CrowdUpdate != 0))
                    throw new NotSupportedException($"07:EFAD for menu sub-screen ${s:X2} (special VRAM paths) is not ported.");
            }
            Buffer(cpu, menu.First);
            Buffer(cpu, menu.Second);
            Buffer(cpu, menu.Third);
        }

        private static void Buffer(ClassicImage cpu, ClassicVramBuffer buffer)
        {
            if (buffer.AddressHigh >= 0x80) return;
            cpu.ControlShadow = (byte)((cpu.ControlShadow & 0xFB) | buffer.Increment);
            buffer.Increment = 0;
            if (buffer.Length >= 0x21)
                throw new NotSupportedException($"07:EFAD loops forever on buffer ${buffer.BaseAddress:X4} with length ${buffer.Length:X2}.");
            buffer.AddressHigh = 0xFF;
        }
    }
}
