using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen 8 of far $12 (05:A0E0), opened from the half-time menu (05:92BF options 3/4
    /// with $57 bit 7 set → 8). An information screen: on entry it copies parts of the freshly loaded
    /// name table (05:BE34, text rows from CHR banks $74/$75 through $0696) and writes texts chosen by $0603 bits 5..7,
    /// $0494 bits 4..6 and $0495 bits 0..5. States $05C9 (05:A0F0): 0 fade-in, 1 any of A/B/Select/Start
    /// of the team's pad → sound $33 and back to the half-time menu (A15F: fade out, $59 := 4).
    /// One figure (object 0, movement 8) is shown. Gameplay meaning (match/weather info) is a hypothesis.
    /// </summary>
    public static class ClassicMenuScreen8
    {
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0x59] < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                Setup(ram, rom);                                                // A0F4
            }
            if (ram[0x5C9] > 1)
                throw new NotSupportedException($"Menu 8 state $05C9 = {ram[0x5C9]:X2} is outside the 05:A0F0 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xA0F0, ram[0x5C9]);
            if (ram[0x5C9] == 0)
            {
                if (ram[0x5B2] >= 0x80) ram[0x5C9]++;                           // A134
                ClassicFade.Step(ram, rom);
            }
            else if ((ram[0x08 + ram[0x5CC]] & 0xF0) != 0)                      // A142
            {
                ClassicSoundEffects.Request(ram, 0x33, rom);
                ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);                     // A15F
                ram[0x59] = 4;
            }
            ClassicHalfTimeMenu.Figure(ram, rom, 0);                            // A153: 9194
            ClassicSpriteOrder.Append(ram, 0, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8014
            ClassicSpriteVisibility.Update(ram);
        }

        // A0F4
        private static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x61] = 5;
            ram[0x459] = 8;
            ram[0x5AE] = ram[0x5AF] = 1;
            ram[0x5B8] = 0x26;
            ram[0x5B9] = 0x27;
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            ram[0x314] = 0x28;
            ram[0x34D] = 0xB8;
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // C011 -> ECA9: ECBA..ECBC (E4.11)
            ram[0x4C] &= 0x7F;                                                  // C011 -> ECA9
            ram[0x4C] &= 0x7F;                                                  // C017 -> EE71
            ram[0x4D] &= 0xE7;                                                  // C01D -> ECC1
            Draw(ram, rom);                                               // A16A
            ram[0x4D] |= 0x18;                                                  // C01A -> ECCB
            ram[0x4C] |= 0x80;                                                  // C014 -> EE65
            ClassicSoundEffects.Request(ram, 0x02, rom);
        }

        // A16A
        private static void Draw(Span<byte> ram, ClassicPrgRom rom)
        {
            CopyTeamName(ram, rom);                                       // BF65
            CopyBlock(ram, rom);                                          // BF2A
            int y = (ram[0x603] & 0xE0) >> 4;
            ram[0x696] = Rd(ram, rom, 0xA23B + y);
            ram[0x697] = Rd(ram, rom, 0xA23C + y);
            ram[0x695] = ram[0x6B8] = 2;
            ram[0x694] = 0x19;
            ram[0x693] = 0x22;
            y = (ram[0x495] & 3) << 1;
            ram[0x6B9] = Rd(ram, rom, 0xA24B + y);
            ram[0x6BA] = Rd(ram, rom, 0xA24C + y);
            ram[0x6B7] = 0x5A;
            ram[0x6B6] = 0x22;
            ClassicVramFlush.Run(ram);                                          // C06B -> EFAD
            y = (ram[0x494] & 0x70) >> 1;
            for (int x = 0; x < 4; x++, y++)
            {
                ram[0x696 + x] = Rd(ram, rom, 0xA251 + y);
                ram[0x6B9 + x] = Rd(ram, rom, 0xA255 + y);
            }
            ram[0x695] = ram[0x6B8] = 4;
            ram[0x694] = 0x78;
            ram[0x6B7] = 0x98;
            ram[0x693] = ram[0x6B6] = ram[0x2D] = 0x22;
            ram[0x2C] = 0xD8;
            ClassicVramFlush.Run(ram);
            if ((ram[0x495] & 0x0C) != 0)
            {
                Line(ram, rom, 0);                                              // A21C
                int a = (ram[0x2C] | ram[0x2D] << 8) + 0x40;
                ram[0x2C] = (byte)a;
                ram[0x2D] = (byte)(a >> 8);
            }
            if ((ram[0x495] & 0x30) != 0) Line(ram, rom, 4);
        }

        // A21C: four tiles of 05:A279 + Y at $2C/$2D.
        private static void Line(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            for (int x = 0; x < 4; x++) ram[0x696 + x] = Rd(ram, rom, 0xA279 + y + x);
            ram[0x695] = 4;
            ram[0x694] = ram[0x2C];
            ram[0x693] = ram[0x2D];
            ClassicVramFlush.Run(ram);
        }

        // BF65: 2 rows x 14 bytes from 05:BFA2[team entry] to $20AA.
        private static void CopyTeamName(Span<byte> ram, ClassicPrgRom rom)
        {
            int y;
            if (ram[0x57] < 0x80) y = (ram[0x529] << 1) & 0xFF;
            else if (ram[0x54A] < 0x80) y = 8;
            else y = (((ram[0x52D] & 0x0F) + 4) << 1) & 0xFF;
            ram[0x2C] = Rd(ram, rom, 0xBFA2 + y);
            ram[0x2D] = Rd(ram, rom, 0xBFA3 + y);
            ram[0x2E] = 0xAA; ram[0x2F] = 0x20; ram[0x30] = 0x0E; ram[0x31] = 0x02;
            Copy(ram, rom);                                                    // BE34
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
        }

        // BF2A: 3 rows x 18 bytes from 05:BF55[$0603 bits 5..7] to $2127.
        private static void CopyBlock(Span<byte> ram, ClassicPrgRom rom)
        {
            int y = (ram[0x603] & 0xE0) >> 4;
            ram[0x2C] = Rd(ram, rom, 0xBF55 + y);
            ram[0x2D] = Rd(ram, rom, 0xBF56 + y);
            ram[0x2E] = 0x27; ram[0x2F] = 0x21; ram[0x30] = 0x12; ram[0x31] = 0x03;
            Copy(ram, rom);
            ClassicNmi.SpriteBanks(ram);                                        // BF51 C00B -> EE9A
        }

        /// <summary>05:BE34: maps CHR banks $74/$75 at PPU $0000 (MMC3 R0 := $74, R1 := $75), then copies
        /// $31 rows of $30 bytes from pattern memory ($2C/$2D, rows $30 apart: text stored in CHR ROM)
        /// through $0696 to the name table ($2E/$2F, rows $20 apart).</summary>
        internal static void Copy(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicNmi.PpuRoutine(ram, 5, 0xBE34);                              // PPU and mapper writes: presentation
            int x = 0;
            do
            {
                int source = ram[0x2C] | ram[0x2D] << 8, target = ram[0x2E] | ram[0x2F] << 8;
                int y = 0;
                do { ram[0x696 + y] = Text(rom, source + y); y = (y + 1) & 0xFF; } while (y < ram[0x30]);
                source = (source + ram[0x30]) & 0xFFFF;
                target = (target + 0x20) & 0xFFFF;
                ram[0x2C] = (byte)source; ram[0x2D] = (byte)(source >> 8);
                ram[0x2E] = (byte)target; ram[0x2F] = (byte)(target >> 8);
                x++;
            } while (x < ram[0x31]);
        }

        // PPU read with R0 = $74 (1 KiB banks $74/$75 at $0000-$07FF) and R1 = $75 (banks $74/$75 at $0800).
        private static byte Text(ClassicPrgRom rom, int address)
        {
            address &= 0x3FFF;
            if (address >= 0x1000)
                throw new NotSupportedException($"05:BE34 source ${address:X4} is outside the text banks $74/$75.");
            return rom.ReadChr(0x74 | ((address >> 10) & 1), address);
        }

        // LDA table,Y: CPU space with bank 05 at $8000 (an index past $BFFF reads the fixed bank).
        private static byte Rd(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicHalfTimeMenu.Read(ram, rom, address);
    }
}
