using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen $0F of far $12 (05:B47C): the half-time option 9 opens it instead of 9 when
    /// $054A bit 7 is clear. A tournament bracket: six entries $054B..$0550 (team | $80 when out),
    /// winners $0551..$0554, round $054A. On entry (unless $5B = 4, i.e. opened from the half-time menu)
    /// 05:B4D6 advances the bracket from round $054A (05:B501): first-round seeds 05:B5D4 by $0555,
    /// matches decided at random by the frame counter (B5A6) or by a missing team (B588 → next match
    /// $052C/$052D). Then 05:B5E6 draws names (05:B744, AD91), marks the player's teams (B6EF) and
    /// the bracket lines (B6B5, vertical writes). States $05C9 (05:B494): 0 fade-in, 1 pad 1
    /// A/B/Select/Start → sound $33, D047/D062, $59 := $5B, $0529 := 4, $055A := 6; 2 RTS.
    /// </summary>
    public static class ClassicMenuScreen0F
    {
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0x59] < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                Setup(ram, rom);                                                // B4D6
                Draw(ram, rom);                                                 // B5E6
                ClassicSoundEffects.Request(ram, 0x02, rom);
            }
            if (ram[0x5C9] > 2)
                throw new NotSupportedException($"Menu $0F state $05C9 = {ram[0x5C9]:X2} is outside the 05:B494 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xB494, ram[0x5C9]);
            switch (ram[0x5C9])
            {
                case 0:                                                         // B498
                    if (ram[0x5B2] >= 0x80) ram[0x5C9]++;
                    ClassicFade.Step(ram, rom);
                    Show(ram, rom);
                    break;
                case 1:                                                         // B4AE
                    Show(ram, rom);
                    if ((ram[0x08] & 0xF0) == 0) break;
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);
                    ram[0x59] = ram[0x5B];
                    ram[0x529] = 4;
                    ram[0x55A] = 6;
                    break;
            }
        }

        private static void Show(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicSpriteOrder.Append(ram, 0x0C, rom);                          // EB8C (X = 12)
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8014
            ClassicSpriteVisibility.Update(ram);
        }

        // B4D6
        private static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x5BB] = 0x2F;
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            ram[0x6D] = 4;
            ram[0x80] = ram[0x5AE] = 7;
            ram[0x320] = 0xC8;
            ram[0x359] = 0xA0;
            if (ram[0x5B] == 4) return;
            AdvanceBracket(ram, rom);
        }

        // Also used by the localised career between matches, without the PPU setup.
        internal static void AdvanceBracket(Span<byte> ram, ClassicPrgRom rom)
        {
            int round = ram[0x54A];
            if (round > 3) throw new NotSupportedException($"Bracket round $054A = {round:X2} jumps outside the 05:B501 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xB501, round);
            if (round == 0)                                                     // B50A
            {
                int y = ram[0x555] < 0x5A ? 0 : ram[0x555] < 0x78 ? 6 : 0x0C;
                for (int x = 0; x < 6; x++, y++) ram[0x54B + x] = ClassicHalfTimeMenu.Bank05(rom, 0xB5D4 + y);
                if (Bye(ram, 4, 5)) return;
                ram[0x54A]++;
                round = 1;
            }
            if (round == 1)                                                     // B535
            {
                ram[0x551] = Winner(ram, 4, 5);
                if (Bye(ram, 1, 2) || Bye(ram, 3, 6)) return;
                ram[0x54A]++;
                round = 2;
            }
            if (round == 2)                                                     // B554
            {
                ram[0x553] = Winner(ram, 1, 2);
                ram[0x552] = Winner(ram, 3, 6);
                if (Bye(ram, 7, 8)) return;
                ram[0x54A]++;
            }
            ram[0x554] = Winner(ram, 8, 7);                                     // B574
            Bye(ram, 0, 9);
        }

        // B588: when one side of the match is empty, the other plays next ($052D = it | $80, $052C = 0).
        private static bool Bye(Span<byte> ram, int x, int y)
        {
            int a = ram[0x54B + x], b = ram[0x54B + y];
            int next;
            if (a == 0) next = b;
            else if (b == 0) next = a;
            else return false;
            ram[0x52D] = (byte)(next | 0x80);
            ram[0x52C] = 0;
            return true;
        }

        // B5A6: an empty side loses (marked $80, result 0); otherwise frame counter bit 0 picks the loser.
        private static byte Winner(Span<byte> ram, int x, int y)
        {
            if (ram[0x54B + x] == 0) { ram[0x54B + x] = 0x80; return 0; }
            if (ram[0x54B + y] == 0) { ram[0x54B + y] = 0x80; return 0; }
            if ((ram[0x300] & 1) != 0) x = y;
            ram[0x54B + x] |= 0x80;
            return (byte)(ram[0x54B + x] & 0x7F);
        }

        // B5E6
        private static void Draw(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // C011 -> ECA9: ECBA..ECBC (E4.11)
            ram[0x4C] &= 0x7F;                                                  // C011 -> ECA9
            ram[0x4C] &= 0x7F;                                                  // C017 -> EE71
            ram[0x4D] &= 0xE7;                                                  // C01D -> ECC1
            ram[0x32] = 0x25; ram[0x33] = 0x21;
            ram[0x1C] = ram[0x23] = 0xFF;
            ram[0x1D] = 0xDA; ram[0x1E] = 0xDB; ram[0x1F] = 8;
            for (int x = 0; x < 6; x++)
            {
                ram[0x20] = (byte)x;
                int a = ram[0x54B + x];
                int c = (a >> 5) & 1;                                           // carry of the third ASL
                int lo = ((a << 3) & 0xFF) + ClassicHalfTimeMenu.Bank05(rom, 0xB744) + c;
                ram[0x30] = (byte)lo;
                ram[0x31] = (byte)(ClassicHalfTimeMenu.Bank05(rom, 0xB745) + (lo >> 8));
                ram[0x695] = ram[0x6B8] = ram[0x1F];
                Name(ram, rom);                                                 // AD91
                ram[0x694] = ram[0x32];
                int v = ram[0x32] + 0x20;
                ram[0x6B7] = ram[0x32] = (byte)v;
                ram[0x693] = ram[0x33];
                ram[0x6B6] = ram[0x33] = (byte)(ram[0x33] + (v >> 8));
                v = ram[0x32] + 0x40;
                ram[0x32] = (byte)v;
                ram[0x33] = (byte)(ram[0x33] + (v >> 8));
                ClassicVramFlush.Run(ram);                                      // C06B -> EFAD
                ram[0x22] = (byte)(ram[0x54B + x] & 0x0F);
                for (int y = 1; y >= 0; y--)
                    if ((ram[0x52C + y] & 0x0F) == ram[0x22]) { Mark(ram, rom, x); break; }
            }
            for (ram[0x20] = 0; ram[0x20] < ram[0x54A]; ram[0x20]++)
            {
                for (int x = 0; x < 10; x++)
                {
                    ram[0x21] = (byte)x;
                    if (ram[0x54B + x] < 0x80) continue;
                    Lines(ram, rom, x);                                         // B6B5
                    ram[0x691] = 4;                                             // vertical (+32) writes
                    ClassicVramFlush.Run(ram);
                }
                Lines(ram, rom, (ram[0x54A] + 8) & 0xFF);
                ClassicVramFlush.Run(ram);
            }
            ram[0x4D] |= 0x18;                                                  // C01A -> ECCB
            ram[0x4C] |= 0x80;                                                  // C014 -> EE65
        }

        // AD91 with $1C/$1D/$1E/$1F (as in menu $0A).
        private static void Name(Span<byte> ram, ClassicPrgRom rom)
        {
            int source = ram[0x30] | ram[0x31] << 8, y = 0;
            do
            {
                int a = ClassicHalfTimeMenu.Read(ram, rom, source + y);
                byte upper;
                if (a >= 0x80 || a < 0x10) { ram[0x6B9 + y] = (byte)a; upper = ram[0x1C]; }
                else if (a < 0x50) { ram[0x6B9 + y] = (byte)(a | 0x80); upper = ram[0x1D]; }
                else { ram[0x6B9 + y] = (byte)(a + 0x50); upper = ram[0x1E]; }
                ram[0x696 + y] = upper;
                y = (y + 1) & 0xFF;
            } while (y < ram[0x1F]);
        }

        private static int Index6(Span<byte> ram, int a, int store)
        {
            ram[store] = (byte)a;                                               // STA $1C (B6B5) / STA $22 (B6EF)
            int t = ((a << 1) & 0xFF) + a + ((a >> 7) & 1);                     // ASL / ADC (ASL carry)
            return (t << 1) & 0xFF;
        }

        // B6B5: three 11-byte buffers from the six-byte pointer record 05:B7C6 + A · 6.
        private static void Lines(Span<byte> ram, ClassicPrgRom rom, int a)
        {
            int y = Index6(ram, a, 0x1C);
            for (int i = 0; i < 6; i++) ram[0x30 + i] = ClassicHalfTimeMenu.Read(ram, rom, 0xB7C6 + y + i);
            int p0 = ram[0x30] | ram[0x31] << 8, p1 = ram[0x32] | ram[0x33] << 8, p2 = ram[0x34] | ram[0x35] << 8;
            for (int i = 0x0A; i >= 0; i--)
            {
                ram[0x693 + i] = ClassicHalfTimeMenu.Read(ram, rom, p0 + i);
                ram[0x6B6 + i] = ClassicHalfTimeMenu.Read(ram, rom, p1 + i);
                ram[0x6D9 + i] = ClassicHalfTimeMenu.Read(ram, rom, p2 + i);
            }
        }

        // B6EF: marks entry A as one of this match's teams (05:B881 + A · 6); the second consecutive
        // mark uses tile $AA.
        private static void Mark(Span<byte> ram, ClassicPrgRom rom, int a)
        {
            int y = Index6(ram, a, 0x22);
            ram[0x693] = ClassicHalfTimeMenu.Read(ram, rom, 0xB881 + y);
            ram[0x694] = ClassicHalfTimeMenu.Read(ram, rom, 0xB882 + y);
            ram[0x696] = ram[0x697] = ClassicHalfTimeMenu.Read(ram, rom, 0xB883 + y);
            ram[0x6B6] = ClassicHalfTimeMenu.Read(ram, rom, 0xB884 + y);
            ram[0x6B7] = ClassicHalfTimeMenu.Read(ram, rom, 0xB885 + y);
            ram[0x6B9] = ram[0x6BA] = ClassicHalfTimeMenu.Read(ram, rom, 0xB886 + y);
            ram[0x695] = ram[0x6B8] = 2;
            if (ram[0x23] < 0x80)
            {
                ram[0x23]++;
                if (ram[0x23] == ram[0x22]) ram[0x696] = ram[0x697] = 0xAA;
            }
            ram[0x23] = ram[0x22];
            ClassicVramFlush.Run(ram);
        }
    }
}
