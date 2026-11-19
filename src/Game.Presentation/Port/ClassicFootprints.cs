using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// 01:B0B9..B4D1 (target of far call <c>$04</c>, used by 07:EFAD): when <c>$05E8</c> = 1 writes the next two
    /// 18-byte vertical columns of a menu picture to the name table (PPUCTRL +32); for any other non-zero
    /// <c>$05E8</c> writes eight 2×2 blocks of tiles from <c>$0620</c> (PPUCTRL +1). Does nothing while
    /// <c>$5C</c> is negative or <c>$05E8</c> = 0.
    /// </summary>
    public static class ClassicFootprints
    {
        private const int Bank = 1;
        private const int Script = 0x5C;            // game_script
        private const int Control = 0x4C;           // для_2000
        private const int Mode = 0x5E8;             // footprint_ppu_hi
        private const int Index = 0x5E9;
        private const int AddressLo = 0x5EA;
        private const int AddressHi = 0x5EB;
        private const int Picture = 0x5ED;

        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            if (ram[Script] >= 0x80) return;                                    // B0B9-B0BB
            int mode = ram[Mode];                                               // B0BD
            if (mode == 0) return;                                              // B0C0
            if (mode == 1) Columns(ram, rom, bus);                              // B0C2-B0C4 -> B0CA
            else Blocks(ram, rom, bus);                                         // B0C6 -> B430
        }

        // B0CA-B17F
        private static void Columns(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ram[Control] = (byte)(ram[Control] | 0x04);                         // B0CA-B0CE
            bus.Write(0x2000, ram[Control]);                                    // B0D0
            do
            {
                int y = (ram[Picture] & 0x01) << 1;                             // B0D3-B0D9
                ram[0x40] = Rom(rom, 0xB180 + y);                               // B0DA-B0DD
                ram[0x41] = Rom(rom, 0xB181 + y);                               // B0DF-B0E2
                int table = ram[0x40] | ram[0x41] << 8;
                y = (ram[Index] << 1) & 0xFF;                                   // B0E4-B0E8
                ram[0x0C] = ClassicCpuSpace.Read(ram, rom, table + y, Bank);    // B0E9-B0EB
                ram[0x0D] = ClassicCpuSpace.Read(ram, rom, table + y + 1, Bank);// B0ED-B0F0
                int last = 0x11;                                                // B0F2
                if (ram[AddressHi] == 0x24 && ram[AddressLo] >= 0x04 && ram[AddressLo] < 0x1C)
                    last = 0x03;                                                // B0F4-B106
                bus.Read(0x2002);                                               // B108
                bus.Write(0x2006, ram[AddressHi]);                              // B10B-B10E
                bus.Write(0x2006, ram[AddressLo]);                              // B111-B114
                int source = ram[0x0C] | ram[0x0D] << 8;
                for (int i = 0; i <= last; i++)                                 // B117-B120
                    bus.Write(0x2007, ClassicCpuSpace.Read(ram, rom, source + i, Bank));
                ram[Index]++;                                                   // B122
                ram[AddressLo]++;                                               // B125
            }
            while ((ram[AddressLo] & 0x01) != 0);                               // B128-B12D

            if (ram[AddressLo] >= 0x20)                                         // B12F-B134
            {
                ram[AddressLo] = 0;                                             // B136-B138
                ram[AddressHi] = (byte)(ram[AddressHi] == 0x20 ? 0x24 : 0x20);  // B13B-B149
            }
            if (ram[Index] < 0x12) return;                                      // B14C-B151
            ram[Index] = 0;                                                     // B153-B155
            ram[Picture]++;                                                     // B158
            int column = ram[AddressLo] - 0x14;                                 // B15B-B15F
            if (column >= 0)                                                    // B161
            {
                ram[AddressLo] = (byte)column;                                  // B174
                return;                                                         // B177
            }
            ram[AddressLo] = (byte)(column & 0x1F);                             // B163-B165
            ram[AddressHi] = (byte)(ram[AddressHi] == 0x20 ? 0x24 : 0x20);      // B168-B17C
        }

        // B430-B4D1
        private static void Blocks(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ram[Control] = (byte)(ram[Control] & 0xFB);                         // B430-B434
            bus.Write(0x2000, ram[Control]);                                    // B436
            int entry = (ram[Index] & 0x7F) << 1;                               // B439-B43F
            ram[0x0C] = Rom(rom, 0xB4D2 + entry);                               // B440-B443
            ram[0x0D] = Rom(rom, 0xB4D3 + entry);                               // B445-B448
            int pointer = ram[0x0C] | ram[0x0D] << 8;
            int y = 0;                                                          // B44A
            do
            {
                int x = ram[Index] >= 0x80 ? 8 : 0;                             // B44C-B453
                ram[AddressHi] = Rom(rom, 0xB4EC + y);                          // B455-B458
                int value = ClassicCpuSpace.Read(ram, rom, pointer + y, Bank);  // B45B
                if ((((value >> 5) ^ value) & 0x02) != 0) x += 4;               // B45D-B46B
                ram[AddressLo] = (byte)value;                                   // B46C-B46E
                y++;                                                            // B471
                bus.Read(0x2002);                                               // B472
                bus.Write(0x2006, ram[AddressHi]);                              // B475-B478
                bus.Write(0x2006, ram[AddressLo]);                              // B47B-B47E
                bus.Write(0x2007, ram[0x620 + x]);                              // B481-B484
                bus.Write(0x2007, ram[0x621 + x]);                              // B487-B48A
                ram[AddressLo] = (byte)(ram[AddressLo] + 0x20);                 // B48D-B493
                bus.Read(0x2002);                                               // B496
                bus.Write(0x2006, ram[AddressHi]);                              // B499-B49C
                bus.Write(0x2006, ram[AddressLo]);                              // B49F-B4A2
                bus.Write(0x2007, ram[0x622 + x]);                              // B4A5-B4A8
                bus.Write(0x2007, ram[0x623 + x]);                              // B4AB-B4AE
            }
            while (y < 8);                                                      // B4B1-B4B3

            ram[Index]++;                                                       // B4B5
            if ((ram[Index] & 0x7F) >= 0x0D) ram[Index] &= 0x80;                // B4B8-B4C6
            ram[Index] ^= 0x80;                                                 // B4C9-B4CE
        }

        private static byte Rom(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(Bank, (ushort)address));
    }
}
