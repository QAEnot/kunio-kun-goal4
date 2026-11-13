using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:C91A, literal port: after a fade-out, clears the status bar $05F8, the wind
    /// ($05FD, $05FF..$0602), sets $05F5 = $05FA = $FF and chooses the next screen by
    /// sub-screen $59:
    /// <list type="bullet">
    /// <item>3 (cut-scene): in the $57 bit-5 mode $05CC++ and 4 when $5C bit 1, else 0;
    /// otherwise 0 when $5C bit 5, 4 when ($5C &amp; $0F) ≠ 0 (goal), 7 at the first half end
    /// ($0559 = 0), 9 when the scores differ, $0B on a draw.</item>
    /// <item>5 → 0; 8 → screen 2 / sub-screen 4 with $0559++; $0C → 0 with $57 |= $20.</item>
    /// <item>$0A: without $57 bit 7 → screen 2 / 1; otherwise by $054A and the possession flag
    /// $052A: screen 3 / 0 with result $061F, or screen 2 / $0E with $5B = 3 ($054A++ first
    /// on one path).</item>
    /// <item>Paths through C9FA copy, with $57 bit 7, the control low nibble $0650+2i of the
    /// six slots to $05D5 + player number $0532+2i.</item>
    /// </list>
    /// Gameplay names are working hypotheses (the screens after a draw and the result codes
    /// need recordings).
    /// </summary>
    public static class ClassicMatchFlow
    {
        /// <summary>07:C91A.</summary>
        public static void NextSubScreen(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x5F8] = 0;
            ram[0x5FD] = 0;
            ram[0x5FF] = ram[0x600] = ram[0x601] = ram[0x602] = 0;
            ram[0x5F5] = 0xFF;
            ram[0x5FA] = 0xFF;
            switch (ram[0x59])
            {
                case 0x03:
                    if ((ram[0x57] & 0x20) != 0)
                    {
                        ram[0x5CC]++;
                        ram[0x59] = (ram[0x5C] & 0x02) != 0 ? (byte)4 : (byte)0;
                    }
                    else if ((ram[0x5C] & 0x20) != 0) ram[0x59] = 0;
                    else if ((ram[0x5C] & 0x0F) != 0) ram[0x59] = 4;
                    else if (ram[0x559] == 0) ram[0x59] = 7;
                    else ram[0x59] = ram[0x52E] != ram[0x52F] ? (byte)9 : (byte)0x0B;
                    return;
                case 0x05:
                    ram[0x59] = 0;
                    return;
                case 0x08:
                    ram[0x58] = 2;
                    ram[0x59] = 4;
                    ram[0x559]++;
                    CopyControl(ram);
                    return;
                case 0x0A:
                    if (ram[0x57] < 0x80) { ram[0x58] = 2; ram[0x59] = 1; return; }
                    int state = ram[0x54A];
                    if (state < 0x80)
                    {
                        int result;
                        if (state == 0x03) result = (ram[0x52A] & 0x01) != 0 ? 0 : 1;
                        else if ((ram[0x52A] & 0x01) == 0) result = 2;
                        else { ram[0x54A]++; result = -1; }
                        if (result >= 0)
                        {
                            ram[0x61F] = (byte)result;
                            ram[0x58] = 3;
                            ram[0x59] = 0;
                            return;
                        }
                    }
                    ram[0x58] = 2;                                         // C9EE
                    ram[0x59] = 0x0E;
                    ram[0x5B] = 3;
                    CopyControl(ram);
                    return;
                case 0x0C:
                    ram[0x57] |= 0x20;
                    ram[0x59] = 0;
                    return;
            }
        }

        // C9FA
        private static void CopyControl(Span<byte> ram)
        {
            if (ram[0x57] < 0x80) return;
            for (int x = 0; x < 0x0C; x += 2)
                ram[0x5D5 + ram[0x532 + x]] = (byte)(ram[0x650 + x] & 0x0F);
        }
    }
}
