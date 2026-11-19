using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicSetupText
    {
        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address) =>
            ClassicCpuSpace.Read(ram, rom, address, 3);

        private static byte Indirect(Span<byte> ram, ClassicPrgRom rom, int pointer, int y) =>
            Read(ram, rom, (ram[pointer] | ram[pointer + 1] << 8) + y);

        /// <summary>03:A995: upload the two sides' field setup text directly to PPU name tables.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            ram[0x4C] &= 0xFB; // A995-A999
            bus.Write(0x2000, ram[0x4C]); // A99B
            for (int x = 0; x < 2; x++) A9A9(ram, rom, bus, x); // A99E-A9A6
        }

        private static void Address(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int table, int x)
        {
            bus.Read(0x2002);
            bus.Write(0x2006, 0x2A);
            bus.Write(0x2006, Read(ram, rom, table + x));
        }

        // 03:A9A9: select the side's player, build the text and upload its six blocks.
        private static void A9A9(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int x)
        {
            Aadc(ram, rom, x); // A9A9
            int a;
            if ((ram[0x57] & 0x20) != 0) // A9AC-A9B1
                a = ((x ^ ram[0x5CC]) & 1) != 0 ? ram[0x53C + x] : (ram[0x5CC] & 0x7F) >> 1; // A9B3-A9C7
            else a = ram[0x532 + x]; // A9CA
            ram[0x2B] = (byte)a; // A9CD
            int sum = ram[0x2E] + Read(ram, rom, 0xAB4B + a); // A9CF-A9D3
            ram[0x2E] = (byte)sum; // A9D6
            ram[0x2F] = (byte)(ram[0x2F] + (sum >> 8)); // A9D8-A9DC
            ram[0x2B] = (byte)(ram[0x2B] << 1); // A9DE-A9E1
            sum = ram[0x32] + ram[0x2B]; // A9E3-A9E6
            ram[0x32] = (byte)sum; // A9E8
            ram[0x33] = (byte)(ram[0x33] + (sum >> 8)); // A9EA-A9EE
            Ab01(ram, rom); // A9F0
            Address(ram, rom, bus, 0xAB57, x); // A9F3-A9FE
            int y = 0; // AA01
            for (; y < 5; y++) bus.Write(0x2007, ram[0x1C + y]); // AA03-AA0C
            Address(ram, rom, bus, 0xAB59, x); // AA0E-AA19
            for (; y < 10; y++) bus.Write(0x2007, ram[0x1C + y]); // AA1C-AA25
            Address(ram, rom, bus, 0xAB5B, x); // AA27-AA32
            if ((ram[0x57] & 0x20) != 0) a = 0xFF; // AA35-AA48
            else if (ram[0x52C + x] >= 0x80) a = 0x4C; // AA3C-AA43
            else a = x + 0x3E; // AA4B-AA4D
            bus.Write(0x2007, (byte)a); // AA4F
            for (; y < 12; y++) bus.Write(0x2007, ram[0x1C + y]); // AA52-AA5B
            Address(ram, rom, bus, 0xAB5D, x); // AA5D-AA68
            bus.Write(0x2007, ram[0x1C + y]); // AA6B-AA6E
            Address(ram, rom, bus, 0xAB5F, x); // AA71-AA7C
            if ((ram[0x57] & 0x20) != 0) // AA7F-AA84
            {
                y = ((x ^ ram[0x5CC]) & 1) != 0 ? x + 10 : ram[0x5CC] & 0x7F; // AA86-AA9A
                a = ram[0x650 + y]; // AA9B
            }
            else a = ram[0x650 + x]; // AAA1
            y = (a & 0x30) >> 3; // AAA4-AAA9
            bus.Write(0x2007, Read(ram, rom, 0xAB80 + y)); // AAAA-AAAD
            y++; // AAB0
            bus.Write(0x2007, Read(ram, rom, 0xAB80 + y)); // AAB1-AAB4
            if ((ram[0x57] & 0x20) == 0) bus.Write(0x2007, 0xDC); // AAB7-AAC0
            Address(ram, rom, bus, 0xAB61, x); // AAC3-AACE
            bus.Write(0x2007, 0x0C); bus.Write(0x2007, 0x0D); // AAD1-AAD8
        }

        // 03:AADC: team name and player metadata pointers.
        private static void Aadc(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            ram[0x32] = Read(ram, rom, 0xC000); // AADC-AADF
            ram[0x33] = Read(ram, rom, 0xC001); // AAE1-AAE4
            int y = (ram[0x52C + x] & 0x0F) << 1; // AAE6-AAEC
            ram[0x2E] = Indirect(ram, rom, 0x32, y); // AAED-AAEF
            y++; // AAF1
            ram[0x2F] = Indirect(ram, rom, 0x32, y); // AAF2-AAF4
            ram[0x32] = Read(ram, rom, 0xAD4E + y); // AAF6-AAF9
            ram[0x33] = Read(ram, rom, 0xAD4F + y); // AAFB-AAFE
        }

        // 03:AB01: split five encoded name bytes into upper/lower tiles, followed by metadata.
        private static void Ab01(Span<byte> ram, ClassicPrgRom rom)
        {
            for (int y = 4; y >= 0; y--) ram[0x1C + y] = 0xFA; // AB01-AB09
            for (int y = 0; y < 5; y++) // AB0B-AB38
            {
                int a = Indirect(ram, rom, 0x2E, y); // AB0D
                if (a < 0x50) // AB0F-AB11
                {
                    ram[0x2B] = (byte)(a + 0x80); // AB1C-AB1F
                    ram[0x1C + y] = 0xFB; // AB21-AB2D
                }
                else if (a < 0x80) // AB13-AB15
                {
                    ram[0x2B] = (byte)(a + 0x50); // AB26-AB29
                    ram[0x1C + y] = 0xFC; // AB2B-AB2D
                }
                else ram[0x2B] = (byte)a; // AB17
                ram[0x21 + y] = ram[0x2B]; // AB30-AB32
            }
            ram[0x26] = Indirect(ram, rom, 0x32, 0); // AB3A-AB3E
            ram[0x27] = (byte)(ram[0x26] + 1); // AB40-AB43
            ram[0x28] = Indirect(ram, rom, 0x32, 1); // AB45-AB48
        }
    }
}
