using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Screen fade, literal ports. The flag $05B2 (bit 7 = finished, bit 6 = fading out) gates
    /// the match schedule: sub-screen 1 waits for bit 7 before kickoff, the cut-scenes wait for
    /// bits 7+6 before the next sub-screen. So the fade is part of the simulation schedule even
    /// though its output (brightness $05B4, palette buffer) is for the renderer.
    /// <list type="bullet">
    /// <item><c>07:D047</c>: start fading out ($05B2 = $40); <c>07:D04F</c>: start fading in
    /// ($05B2 = 0); both set speed $05B3 = 2 and clear the timer $05B5 and the level $05B6.</item>
    /// <item><c>07:D073</c>: unless finished, brightness $05B4 = 07:D0CB[level] (in) or
    /// 07:D0D0[level] (out); on timer 0 the palette buffer is rebuilt (07:D0D5) and queued
    /// ($0690 = 0, $06D9 = $3F); every $05B3 calls the level advances; after level 5 the
    /// fade is finished.</item>
    /// </list>
    /// </summary>
    public static class ClassicFade
    {
        /// <summary>07:D047.</summary>
        public static void StartOut(Span<byte> ram) { ClassicRam.Validate(ram); ram[0x5B2] = 0x40; Reset(ram); }

        /// <summary>07:D04F.</summary>
        public static void StartIn(Span<byte> ram) { ClassicRam.Validate(ram); ram[0x5B2] = 0; Reset(ram); }

        private static void Reset(Span<byte> ram)
        {
            ram[0x5B3] = 2;
            ram[0x5B6] = 0;
            ram[0x5B5] = 0;
        }

        /// <summary>07:D073. Returns X as left by 07:D0D5 when it ran, otherwise -1 (X unchanged).</summary>
        public static int Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int flag = ram[0x5B2];
            if ((flag & 0x80) != 0) return -1;
            int table = (flag & 0x40) != 0 ? 0xD0D0 : 0xD0CB;
            ram[0x5B4] = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(table + ram[0x5B6])));
            int x = -1;
            if (ram[0x5B5] == 0)
            {
                x = ClassicSpritePalette.BuildBuffer(ram, rom);
                ram[0x690] = 0;
                ram[0x6D9] = 0x3F;
            }
            ram[0x5B5]++;
            if (ram[0x5B5] < ram[0x5B3]) return x;
            ram[0x5B5] = 0;
            ram[0x5B6]++;
            if (ram[0x5B6] < 5) return x;
            ram[0x5B6] = 0;
            ram[0x5B2] |= 0x80;
            return x;
        }
    }
}
