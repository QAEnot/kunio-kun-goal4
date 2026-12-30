using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicSetupText
    {
        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address) =>
            ClassicCpuSpace.Read(ram, rom, address, 3);

        private static byte Indirect(Span<byte> ram, ClassicPrgRom rom, int pointer, int y)
        {
            var scratch = new ClassicImage(ram).Scratch;
            return Read(ram, rom, (scratch[pointer] | scratch[pointer + 1] << 8) + y);
        }

        /// <summary>03:A995: upload the two sides' field setup text directly to PPU name tables.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            game.ControlShadow &= 0xFB; // A995-A999
            bus.Write(0x2000, game.ControlShadow); // A99B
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
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            Aadc(ram, rom, x); // A9A9
            int a;
            if ((game.Mode & 0x20) != 0) // A9AC-A9B1
                a = ((x ^ game.ShootoutCounter) & 1) != 0 ? game.Roster(10 + x) : (game.ShootoutCounter & 0x7F) >> 1; // A9B3-A9C7
            else a = game.Roster(x); // A9CA
            scratch[0x2B] = (byte)a; // A9CD
            int sum = scratch[0x2E] + Read(ram, rom, 0xAB4B + a); // A9CF-A9D3
            scratch[0x2E] = (byte)sum; // A9D6
            scratch[0x2F] = (byte)(scratch[0x2F] + (sum >> 8)); // A9D8-A9DC
            scratch[0x2B] = (byte)(scratch[0x2B] << 1); // A9DE-A9E1
            sum = scratch[0x32] + scratch[0x2B]; // A9E3-A9E6
            scratch[0x32] = (byte)sum; // A9E8
            scratch[0x33] = (byte)(scratch[0x33] + (sum >> 8)); // A9EA-A9EE
            Ab01(ram, rom); // A9F0
            Address(ram, rom, bus, 0xAB57, x); // A9F3-A9FE
            int y = 0; // AA01
            for (; y < 5; y++) bus.Write(0x2007, scratch[0x1C + y]); // AA03-AA0C
            Address(ram, rom, bus, 0xAB59, x); // AA0E-AA19
            for (; y < 10; y++) bus.Write(0x2007, scratch[0x1C + y]); // AA1C-AA25
            Address(ram, rom, bus, 0xAB5B, x); // AA27-AA32
            if ((game.Mode & 0x20) != 0) a = 0xFF; // AA35-AA48
            else if (game.Team(x).Identity >= 0x80) a = 0x4C; // AA3C-AA43
            else a = x + 0x3E; // AA4B-AA4D
            bus.Write(0x2007, (byte)a); // AA4F
            for (; y < 12; y++) bus.Write(0x2007, scratch[0x1C + y]); // AA52-AA5B
            Address(ram, rom, bus, 0xAB5D, x); // AA5D-AA68
            bus.Write(0x2007, scratch[0x1C + y]); // AA6B-AA6E
            Address(ram, rom, bus, 0xAB5F, x); // AA71-AA7C
            if ((game.Mode & 0x20) != 0) // AA7F-AA84
            {
                y = ((x ^ game.ShootoutCounter) & 1) != 0 ? x + 10 : game.ShootoutCounter & 0x7F; // AA86-AA9A
                a = game.Slot(y).Control; // AA9B
            }
            else a = game.Slot(x).Control; // AAA1
            y = (a & 0x30) >> 3; // AAA4-AAA9
            bus.Write(0x2007, Read(ram, rom, 0xAB80 + y)); // AAAA-AAAD
            y++; // AAB0
            bus.Write(0x2007, Read(ram, rom, 0xAB80 + y)); // AAB1-AAB4
            if ((game.Mode & 0x20) == 0) bus.Write(0x2007, 0xDC); // AAB7-AAC0
            Address(ram, rom, bus, 0xAB61, x); // AAC3-AACE
            bus.Write(0x2007, 0x0C); bus.Write(0x2007, 0x0D); // AAD1-AAD8
        }

        // 03:AADC: team name and player metadata pointers.
        private static void Aadc(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            scratch[0x32] = Read(ram, rom, 0xC000); // AADC-AADF
            scratch[0x33] = Read(ram, rom, 0xC001); // AAE1-AAE4
            int y = (game.Team(x).Identity & 0x0F) << 1; // AAE6-AAEC
            scratch[0x2E] = Indirect(ram, rom, 0x32, y); // AAED-AAEF
            y++; // AAF1
            scratch[0x2F] = Indirect(ram, rom, 0x32, y); // AAF2-AAF4
            scratch[0x32] = Read(ram, rom, 0xAD4E + y); // AAF6-AAF9
            scratch[0x33] = Read(ram, rom, 0xAD4F + y); // AAFB-AAFE
        }

        // 03:AB01: split five encoded name bytes into upper/lower tiles, followed by metadata.
        private static void Ab01(Span<byte> ram, ClassicPrgRom rom)
        {
            var scratch = new ClassicImage(ram).Scratch;
            for (int y = 4; y >= 0; y--) scratch[0x1C + y] = 0xFA; // AB01-AB09
            for (int y = 0; y < 5; y++) // AB0B-AB38
            {
                int a = Indirect(ram, rom, 0x2E, y); // AB0D
                if (a < 0x50) // AB0F-AB11
                {
                    scratch[0x2B] = (byte)(a + 0x80); // AB1C-AB1F
                    scratch[0x1C + y] = 0xFB; // AB21-AB2D
                }
                else if (a < 0x80) // AB13-AB15
                {
                    scratch[0x2B] = (byte)(a + 0x50); // AB26-AB29
                    scratch[0x1C + y] = 0xFC; // AB2B-AB2D
                }
                else scratch[0x2B] = (byte)a; // AB17
                scratch[0x21 + y] = scratch[0x2B]; // AB30-AB32
            }
            scratch[0x26] = Indirect(ram, rom, 0x32, 0); // AB3A-AB3E
            scratch[0x27] = (byte)(scratch[0x26] + 1); // AB40-AB43
            scratch[0x28] = Indirect(ram, rom, 0x32, 1); // AB45-AB48
        }
    }
}
