using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen $0A of far $12 (05:A281), opened from the half-time menu (05:92BF option 10,
    /// $57 bit 7 set). It shows the player $05D1 (the team's selected player): three two-digit numbers
    /// and a letter from 05:A43C + 7·player, the name/face texts through 05:AD91, and the text writer
    /// (07:C317 → 00:AE86) runs text $05D1 + 1 while the screen is up. States $05C9 (05:A291):
    /// 0 fade-in; 1 when the fade is done: text writer step and, once it stops ($0605 bit 7 clear),
    /// the fade-out start (D047); when the fade-out is done ($05B2 bits 7 and 6) $59 := $5B.
    /// Hypothesis: the player profile screen.
    /// </summary>
    public static class ClassicMenuScreen0A
    {
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0x59] < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                Setup(ram, rom);                                                // A295
            }
            if (ram[0x5C9] > 1)
                throw new NotSupportedException($"Menu $0A state $05C9 = {ram[0x5C9]:X2} is outside the 05:A291 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xA291, ram[0x5C9]);
            if (ram[0x5C9] == 0)
            {
                if (ram[0x5B2] >= 0x80) ram[0x5C9]++;                           // A2C5
            }
            else if (ram[0x5B2] >= 0x80)                                        // A2D0
            {
                if ((ram[0x5B2] & 0x40) != 0) { ram[0x59] = ram[0x5B]; return; }  // A318
                ClassicTextWriter.Run(ram, rom);                                // C071 -> C317
                if (ram[0x605] < 0x80) ClassicFade.StartOut(ram);               // C044 -> D047
            }
            ClassicHalfTimeMenu.Figure(ram, rom, 0);                            // A2E8: 9194
            ClassicSpriteOrder.Append(ram, 0, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8014
            ClassicSpriteVisibility.Update(ram);
            ClassicFade.Step(ram, rom);                                         // C05C -> D073
        }

        // A295
        private static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x52C] = 0;
            ClassicKickoffSetup.Faces(ram, rom);                                // BD38
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            ram[0x55C] = ram[0x5D1];
            ram[0x5CA] = 0xFF;
            ram[0x74] = ram[0x61] = 0;                                          // A2F7
            ram[0x314] = ClassicHalfTimeMenu.Bank05(rom, 0xA316);
            ram[0x34D] = ClassicHalfTimeMenu.Bank05(rom, 0xA317);
            ram[0x459] = 9;
            Draw(ram, rom);                                                     // A31F
            ram[0x606] = (byte)(ram[0x5D1] + 1);
            ram[0x604] = 0x80;
            ClassicSoundEffects.Request(ram, 0x02, rom);
        }

        // A31F
        private static void Draw(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // C011 -> ECA9: ECBA..ECBC (E4.11)
            ram[0x4C] &= 0x7F;                                                  // C011 -> ECA9
            ram[0x4C] &= 0x7F;                                                  // C017 -> EE71
            ram[0x4D] &= 0xE7;                                                  // C01D -> ECC1
            int p = ram[0x5D1];
            int y = (((p << 3) & 0xFF) - p) & 0xFF;
            ram[0x2B] = (byte)y;
            Digits(ram, Rd(ram, rom, 0xA43C + y), 0x696);
            Digits(ram, Rd(ram, rom, 0xA43D + y), 0x6B9);
            Digits(ram, Rd(ram, rom, 0xA43E + y), 0x6DC);
            ram[0x695] = ram[0x6B8] = ram[0x6DB] = 2;
            ram[0x694] = 0xF9; ram[0x693] = 0x20;
            ram[0x6B7] = 0x39; ram[0x6DA] = 0x79;
            ram[0x6B6] = ram[0x6D9] = 0x21;
            ClassicVramFlush.Run(ram);                                          // C06B -> EFAD
            ram[0x6DC] = Rd(ram, rom, 0xA43F + ram[0x2B]);
            ram[0x6DB] = 1; ram[0x6DA] = 0xB9; ram[0x6D9] = 0x21;
            Name(ram, rom, ram[0x5D1]);                                         // B1FF
            ram[0x1F] = 5; ram[0x34] = 0xC4; ram[0x35] = 0x21;
            Text(ram, rom);                                                     // A40D
            ram[0x34] = 0xD2; ram[0x35] = 0x21;
            ram[0x2A] = 2;
            do
            {
                int a = Rd(ram, rom, 0xA440 + ram[0x2B]);
                if (a >= 0x80) break;
                int t = ((a << 1) & 0xFF) + a;                                  // ASL / ADC (carry 0: a < $80)
                t &= 0xFF;
                t = (t << 1) & 0xFF;
                int c = (t >> 7) & 1;                                           // carry of the second ASL
                t = (t << 1) & 0xFF;
                int lo = t + ClassicHalfTimeMenu.Bank05(rom, 0xA490) + c;
                ram[0x30] = (byte)lo;
                ram[0x31] = (byte)(ClassicHalfTimeMenu.Bank05(rom, 0xA491) + (lo >> 8));
                ram[0x1F] = 0x0C;
                Text(ram, rom);
                int v = ram[0x34] + 0x40;
                ram[0x34] = (byte)v;
                ram[0x35] = (byte)(ram[0x35] + (v >> 8));
                ram[0x2B]++;
            } while (--ram[0x2A] < 0x80);
            ram[0x4D] |= 0x18;                                                  // C01A -> ECCB
            ram[0x4C] |= 0x80;                                                  // C014 -> EE65
        }

        // 8A11 then the two low digits | $80 into the buffer.
        private static void Digits(Span<byte> ram, byte value, int buffer)
        {
            ram[0x30] = value;
            ram[0x31] = ram[0x32] = 0;
            while (ram[0x30] >= 10)
            {
                ram[0x30] -= 10;
                if (++ram[0x31] == 10) { ram[0x31] = 0; ram[0x32]++; }
            }
            ram[buffer] = (byte)(ram[0x31] | 0x80);
            ram[buffer + 1] = (byte)(ram[0x30] | 0x80);
        }

        // B1FF: $30/$31 = word at $C000 + player · 5 (the ASL carry included).
        private static void Name(Span<byte> ram, ClassicPrgRom rom, int p)
        {
            int c = (p >> 6) & 1;
            ram[0x1C] = (byte)(((p << 2) & 0xFF) + p + c);
            ram[0x32] = Rd(ram, rom, 0xC000);
            ram[0x33] = Rd(ram, rom, 0xC001);
            int table = ram[0x32] | ram[0x33] << 8;
            int lo = ram[0x1C] + Rd(ram, rom, table);
            ram[0x30] = (byte)lo;
            ram[0x31] = (byte)(Rd(ram, rom, table + 1) + (lo >> 8));
        }

        // A40D: AD91 converts $1F text bytes at ($30) into tile pairs ($1C/$1D/$1E for the upper tiles),
        // then both rows go to $34/$35 and $+$20 (EFAD).
        private static void Text(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x1C] = 0xFF; ram[0x1D] = 0xDA; ram[0x1E] = 0xDB;
            int source = ram[0x30] | ram[0x31] << 8;
            int y = 0;
            do
            {
                int a = Rd(ram, rom, source + y);
                byte upper;
                if (a >= 0x80 || a < 0x10) { ram[0x6B9 + y] = (byte)a; upper = ram[0x1C]; }
                else if (a < 0x50) { ram[0x6B9 + y] = (byte)(a | 0x80); upper = ram[0x1D]; }
                else { ram[0x6B9 + y] = (byte)(a + 0x50); upper = ram[0x1E]; }
                ram[0x696 + y] = upper;
                y = (y + 1) & 0xFF;
            } while (y < ram[0x1F]);
            ram[0x695] = ram[0x6B8] = ram[0x1F];
            ram[0x694] = ram[0x34];
            int lo = ram[0x34] + 0x20;
            ram[0x6B7] = (byte)lo;
            ram[0x693] = ram[0x35];
            ram[0x6B6] = (byte)(ram[0x35] + (lo >> 8));
            ClassicVramFlush.Run(ram);
        }

        private static byte Rd(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicHalfTimeMenu.Read(ram, rom, address);
    }
}
