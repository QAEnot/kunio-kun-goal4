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
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                Setup(ram, rom);                                                // A0F4
            }
            if (menu.State > 1)
                throw new NotSupportedException($"Menu 8 state $05C9 = {menu.State:X2} is outside the 05:A0F0 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xA0F0, menu.State);
            if (menu.State == 0)
            {
                if (cpu.FadeFlags >= 0x80) menu.State++;                       // A134
                ClassicFade.Step(ram, rom);
            }
            else if ((cpu.PadPress(menu.Team) & 0xF0) != 0)                    // A142
            {
                ClassicSoundEffects.Request(ram, 0x33, rom);
                ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);                     // A15F
                cpu.Subscreen = 4;
            }
            ClassicHalfTimeMenu.Figure(ram, rom, 0);                            // A153: 9194
            ClassicSpriteOrder.Append(ram, 0, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8014
            ClassicSpriteVisibility.Update(ram);
        }

        // A0F4
        private static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(0).SpriteSet = 5;
            cpu.Slot(0).Movement = 8;
            cpu.SpritePalette(0) = cpu.SpritePalette(1) = 1;
            cpu.SpriteBank(0) = 0x26;
            cpu.SpriteBank(1) = 0x27;
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            cpu.Slot(0).XLow = 0x28;
            cpu.Slot(0).YLow = 0xB8;
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // C011 -> ECA9: ECBA..ECBC (E4.11)
            cpu.ControlShadow &= 0x7F;                                         // C011 -> ECA9
            cpu.ControlShadow &= 0x7F;                                         // C017 -> EE71
            cpu.MaskShadow &= 0xE7;                                            // C01D -> ECC1
            Draw(ram, rom);                                               // A16A
            cpu.MaskShadow |= 0x18;                                            // C01A -> ECCB
            cpu.ControlShadow |= 0x80;                                         // C014 -> EE65
            ClassicSoundEffects.Request(ram, 0x02, rom);
        }

        // A16A
        private static void Draw(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            CopyTeamName(ram, rom);                                       // BF65
            CopyBlock(ram, rom);                                          // BF2A
            int y = (cpu.WeatherBias & 0xE0) >> 4;
            menu.First.Tile(0) = Rd(ram, rom, 0xA23B + y);
            menu.First.Tile(1) = Rd(ram, rom, 0xA23C + y);
            menu.First.Length = menu.Second.Length = 2;
            menu.First.AddressLow = 0x19;
            menu.First.AddressHigh = 0x22;
            y = (cpu.WeatherDirection & 3) << 1;
            menu.Second.Tile(0) = Rd(ram, rom, 0xA24B + y);
            menu.Second.Tile(1) = Rd(ram, rom, 0xA24C + y);
            menu.Second.AddressLow = 0x5A;
            menu.Second.AddressHigh = 0x22;
            ClassicVramFlush.Run(ram);                                          // C06B -> EFAD
            y = (cpu.WeatherOptions & 0x70) >> 1;
            for (int x = 0; x < 4; x++, y++)
            {
                menu.First.Tile(x) = Rd(ram, rom, 0xA251 + y);
                menu.Second.Tile(x) = Rd(ram, rom, 0xA255 + y);
            }
            menu.First.Length = menu.Second.Length = 4;
            menu.First.AddressLow = 0x78;
            menu.Second.AddressLow = 0x98;
            menu.First.AddressHigh = menu.Second.AddressHigh = scratch[0x2D] = 0x22;
            scratch[0x2C] = 0xD8;
            ClassicVramFlush.Run(ram);
            if ((cpu.WeatherDirection & 0x0C) != 0)
            {
                Line(ram, rom, 0);                                              // A21C
                int a = (scratch[0x2C] | scratch[0x2D] << 8) + 0x40;
                scratch[0x2C] = (byte)a;
                scratch[0x2D] = (byte)(a >> 8);
            }
            if ((cpu.WeatherDirection & 0x30) != 0) Line(ram, rom, 4);
        }

        // A21C: four tiles of 05:A279 + Y at $2C/$2D.
        private static void Line(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            for (int x = 0; x < 4; x++) menu.First.Tile(x) = Rd(ram, rom, 0xA279 + y + x);
            menu.First.Length = 4;
            menu.First.AddressLow = scratch[0x2C];
            menu.First.AddressHigh = scratch[0x2D];
            ClassicVramFlush.Run(ram);
        }

        // BF65: 2 rows x 14 bytes from 05:BFA2[team entry] to $20AA.
        private static void CopyTeamName(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            int y;
            if (cpu.Mode < 0x80) y = (cpu.Continent << 1) & 0xFF;
            else if (cpu.CupRound < 0x80) y = 8;
            else y = (((cpu.Team(1).Identity & 0x0F) + 4) << 1) & 0xFF;
            scratch[0x2C] = Rd(ram, rom, 0xBFA2 + y);
            scratch[0x2D] = Rd(ram, rom, 0xBFA3 + y);
            scratch[0x2E] = 0xAA; scratch[0x2F] = 0x20; scratch[0x30] = 0x0E; scratch[0x31] = 0x02;
            Copy(ram, rom);                                                    // BE34
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
        }

        // BF2A: 3 rows x 18 bytes from 05:BF55[$0603 bits 5..7] to $2127.
        private static void CopyBlock(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            int y = (cpu.WeatherBias & 0xE0) >> 4;
            scratch[0x2C] = Rd(ram, rom, 0xBF55 + y);
            scratch[0x2D] = Rd(ram, rom, 0xBF56 + y);
            scratch[0x2E] = 0x27; scratch[0x2F] = 0x21; scratch[0x30] = 0x12; scratch[0x31] = 0x03;
            Copy(ram, rom);
            ClassicNmi.SpriteBanks(ram);                                        // BF51 C00B -> EE9A
        }

        /// <summary>05:BE34: maps CHR banks $74/$75 at PPU $0000 (MMC3 R0 := $74, R1 := $75), then copies
        /// $31 rows of $30 bytes from pattern memory ($2C/$2D, rows $30 apart: text stored in CHR ROM)
        /// through $0696 to the name table ($2E/$2F, rows $20 apart).</summary>
        internal static void Copy(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            ClassicNmi.PpuRoutine(ram, 5, 0xBE34);                              // PPU and mapper writes: presentation
            int x = 0;
            do
            {
                int source = scratch[0x2C] | scratch[0x2D] << 8, target = scratch[0x2E] | scratch[0x2F] << 8;
                int y = 0;
                do { menu.First.Tile(y) = Text(rom, source + y); y = (y + 1) & 0xFF; } while (y < scratch[0x30]);
                source = (source + scratch[0x30]) & 0xFFFF;
                target = (target + 0x20) & 0xFFFF;
                scratch[0x2C] = (byte)source; scratch[0x2D] = (byte)(source >> 8);
                scratch[0x2E] = (byte)target; scratch[0x2F] = (byte)(target >> 8);
                x++;
            } while (x < scratch[0x31]);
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
