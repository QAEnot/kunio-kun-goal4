using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicFieldNameTables
    {
        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address, int bank) =>
            ClassicCpuSpace.Read(ram, rom, address, bank);

        private static byte Indirect(Span<byte> ram, ClassicPrgRom rom, int pointer, int y, int bank) =>
            Read(ram, rom, (ram[pointer] | ram[pointer + 1] << 8) + y, bank);

        /// <summary>07:E3D9: upload the field name tables, attributes and HUD with rendering already off.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            bus.Source = NameTableSource.FullUpload;
            int restoreBank = rom.ReadByte(ClassicRomAddress.Source(6, 0xBFFF)); // E3D9-E3DC: source bank 06 entry
            int bank = ram[0x5F3]; // E3DD
            if (bank > 6) throw new NotSupportedException("07:E3E0: field source banks outside 0..6 are not modelled.");
            ClassicBanks.SwitchPrg(ram, bus, bank); // E3E0
            ram[0x4C] &= 0xFB; bus.Write(0x2000, ram[0x4C]); // E3E3-E3E9
            int y = (ram[0x5E5] << 1) & 0xFF; // E3EC-E3F0
            ram[0x2C] = Read(ram, rom, 0x8014 + y, bank); // E3F1-E3F4
            ram[0x2D] = Read(ram, rom, 0x8015 + y, bank); // E3F6-E3F9
            ram[0x1C] = (byte)(ram[0xEC] >> 3); ram[0x1F] = ram[0x1C]; // E3FB-E403
            E481(ram, rom, bank, ram[0xED]); // E405-E408
            ram[0x1D] = 0x1E; ram[0x20] = 0x20; // E40B-E411
            E4AF(ram, rom, bus, bank); // E413-E415
            E481(ram, rom, bank, (ram[0xED] + 4) & 0xFF); // E418-E41E
            ram[0x1D] = 0x10; ram[0x20] = 0x28; // E421-E427
            ram[0x1F] = ram[0x1C]; // E429-E42B
            E4AF(ram, rom, bus, bank); // E42D-E42F
            y = (ram[0x5E5] << 1) & 0xFF; // E432-E436
            ram[0x2C] = Read(ram, rom, 0x801C + y, bank); // E437-E43A
            ram[0x2D] = Read(ram, rom, 0x801D + y, bank); // E43C-E43F
            ram[0x1C] = (byte)((ram[0xEC] >> 5) + 0xC0); ram[0x1F] = ram[0x1C]; // E441-E44E
            E481(ram, rom, bank, ram[0xED]); // E450-E453
            ram[0x1D] = 8; ram[0x20] = 0x23; // E456-E45C
            E538(ram, rom, bus, bank); // E45E
            E481(ram, rom, bank, (ram[0xED] + 4) & 0xFF); // E461-E467
            ram[0x1D] = 4; ram[0x20] = 0x2B; // E46A-E470
            ram[0x1F] = ram[0x1C]; // E472-E474
            E538(ram, rom, bus, bank); // E476
            E5A1(ram, rom, bus, bank); // E479
            ClassicBanks.SwitchPrg(ram, bus, restoreBank); // E47C-E480
            bus.Source = NameTableSource.Other;
        }

        // 07:E15B: final shifted-out puddle bit and scratch state.
        private static void E15B(Span<byte> ram, int y)
        {
            ram[0x28] = 0; // E15B-E15D
            ram[0x29] = ram[0x5F1]; // E15F-E162
            bool carry;
            do
            {
                carry = (ram[0x29] & 1) != 0; ram[0x29] >>= 1; // E164
                y = (y - 1) & 0xFF; // E166
            } while (y < 0x80); // E167
            if (carry) ram[0x28] = 0x10; // E169-E16D
        }

        // 07:E481: select two adjacent field pages, including puddle variants.
        private static void E481(Span<byte> ram, ClassicPrgRom rom, int bank, int a)
        {
            ram[0x22] = (byte)a; // E481
            E15B(ram, a); // E483-E484
            int y = ((ram[0x22] << 1) + ram[0x28]) & 0xFF; // E487-E48D
            ram[0x2E] = Indirect(ram, rom, 0x2C, y, bank); // E48E-E490
            ram[0x2F] = Indirect(ram, rom, 0x2C, (y + 1) & 0xFF, bank); // E492-E495
            ram[0x22]++; // E497
            E15B(ram, ram[0x22]); // E499-E49B
            y = ((ram[0x22] << 1) + ram[0x28]) & 0xFF; // E49E-E4A4
            ram[0x30] = Indirect(ram, rom, 0x2C, y, bank); // E4A5-E4A7
            ram[0x31] = Indirect(ram, rom, 0x2C, (y + 1) & 0xFF, bank); // E4A9-E4AC
        }

        // 07:E4AF: upload 32 tiles per row, splitting each row across adjacent pages.
        private static void E4AF(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int bank)
        {
            ram[0x1E] = 0; // E4AF-E4B1
            while (true)
            {
                E52A(ram, bus); // E4B3
                ram[0x21] = 0; // E4B6-E4B8
                ram[0x32] = ram[0x2E]; ram[0x33] = ram[0x2F]; // E4BA-E4C0
                while (true)
                {
                    int y = (ram[0x1E] << 1) & 0xFF; // E4C2-E4C5
                    ram[0x34] = Indirect(ram, rom, 0x32, y, bank); // E4C6-E4C8
                    ram[0x35] = Indirect(ram, rom, 0x32, (y + 1) & 0xFF, bank); // E4CA-E4CD
                    bus.Write(0x2007, Indirect(ram, rom, 0x34, ram[0x1F] & 0x1F, bank)); // E4CF-E4D6
                    ram[0x21]++; // E4D9
                    if (ram[0x21] == 0x20) break; // E4DB-E4DF
                    ram[0x1F]++; // E4E1
                    if ((ram[0x1F] & 0x1F) != 0) continue; // E4E3-E4E9
                    ram[0x1F] -= 0x20; // E4EB-E4F0
                    E52A(ram, bus); // E4F2
                    ram[0x32] = ram[0x30]; ram[0x33] = ram[0x31]; // E4F5-E4FB
                }
                ram[0x1F]++; // E500
                if ((ram[0x1F] & 0x1F) == 0) ram[0x1F] -= 0x20; // E502-E50F
                ram[0x1E]++; // E511
                if (ram[0x1E] == ram[0x1D]) return; // E513-E517
                int sum = ram[0x1F] + 0x20; // E519-E51C
                ram[0x1F] = (byte)sum; // E51E
                ram[0x20] = (byte)(ram[0x20] + (sum >> 8)); // E520-E524
            }
        }

        // 07:E52A: reset the PPU address latch and set the current destination address.
        private static void E52A(Span<byte> ram, PpuBus bus)
        {
            bus.Read(0x2002); // E52A
            bus.Write(0x2006, ram[0x20]); // E52D-E52F
            bus.Write(0x2006, ram[0x1F]); // E532-E534
        }

        // 07:E538: upload eight attribute bytes per row, switching page at column wrap.
        private static void E538(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int bank)
        {
            ram[0x1E] = 0; // E538-E53A
            while (true)
            {
                E52A(ram, bus); // E53C
                ram[0x21] = 0; // E53F-E541
                ram[0x32] = ram[0x2E]; ram[0x33] = ram[0x2F]; // E543-E549
                while (true)
                {
                    bus.Write(0x2007, Indirect(ram, rom, 0x32, (ram[0x1F] - 0xC0) & 0xFF, bank)); // E54B-E553
                    ram[0x21]++; // E556
                    if (ram[0x21] == 8) break; // E558-E55C
                    ram[0x1F]++; // E55E
                    if ((ram[0x1F] & 7) != 0) continue; // E560-E566
                    ram[0x1F] -= 8; // E568-E56D
                    E52A(ram, bus); // E56F
                    ram[0x32] = ram[0x30]; ram[0x33] = ram[0x31]; // E572-E578
                }
                ram[0x1F]++; // E57D
                if ((ram[0x1F] & 7) == 0) ram[0x1F] -= 8; // E57F-E58C
                ram[0x1E]++; // E58E
                if (ram[0x1E] == ram[0x1D]) return; // E590-E594
                ram[0x1F] += 8; // E596-E59B
            }
        }

        // 07:E5A1: HUD tiles at $2A00/$2AE0 and attributes at $2BE0.
        private static void E5A1(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int bank)
        {
            bus.Read(0x2002); bus.Write(0x2006, 0x2A); bus.Write(0x2006, 0); // E5A1-E5AB
            for (int y = 0; y < 0xE0; y++) bus.Write(0x2007, Read(ram, rom, 0xE610 + y, bank)); // E5AE-E5B9
            bus.Read(0x2002); bus.Write(0x2006, 0x2A); bus.Write(0x2006, 0xE0); // E5BB-E5C5
            for (int y = 0; y < 0xE0; y++) bus.Write(0x2007, 0x0F); // E5C8-E5D2
            bus.Read(0x2002); bus.Write(0x2006, 0x2B); bus.Write(0x2006, 0xE0); // E5D4-E5DE
            for (int y = 0; y < 0x20; y++) bus.Write(0x2007, 0xAA); // E5E1-E5EB
            bus.Read(0x2002); bus.Write(0x2006, 0x2B); bus.Write(0x2006, 0xE0); // E5ED-E5F7
            for (int y = 0; y < 8; y++) bus.Write(0x2007, Read(ram, rom, 0xE608 + y, bank)); // E5FA-E605
        }
    }
}
