using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicWeatherA
    {
        private static byte Read(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));

        /// <summary>07:D993: initialise or animate weather effect 1 and its twelve OAM sprites.</summary>
        public static void D993(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ram[0x466] == 0x81) // D993-D99F
            {
                ram[0x0C] = 0; // D9A1
                do
                {
                    int y = ram[0x0C], x = y << 2; // D9A3-D9A8
                    byte a = Read(rom, 0xDA5E + y); // D9A9
                    ram[0x200 + x] = a; // D9AC
                    ram[0x10C + y] = a; // D9AF
                    ram[0x201 + x] = Read(rom, 0xDA6A + y); // D9B2-D9B5
                    ram[0x202 + x] = 1; // D9B8-D9BA
                    a = (byte)(Read(rom, 0xDA46 + y) + ram[0x13D]); // D9BD-D9C1
                    ram[0x203 + x] = a; // D9C4
                    ram[0x100 + y] = a; // D9C7
                    ram[0x0C]++; // D9CA
                } while (ram[0x0C] != 12); // D9CC-D9D0
                ram[0x466] = 1; // D9D2-D9D7
                return;
            }
            if (ram[0x466] != 1) return; // D99A-D99E
            for (int x = 0; x < 12; x++) // D9D8, DA15-DA18
            {
                ram[0x3AE]++; // D9DA
                if (ram[0x3AE] >= 11) ram[0x3AE] = 0; // D9DD-D9E6
                int y = ram[0x3AE]; // D9E9
                int a = (ram[0x10C + x] + 0x40) & 0xFF; // D9EC-D9F0
                if (a >= 0xBD) a -= 0xBD; // D9F2-D9F7
                ram[0x10C + x] = (byte)a; // D9F9
                a = ram[x == 0 ? 0x10B : 0xFF + x]; // D9FC-DA08: wrap predecessor to particle 11
                a = (a + Read(rom, 0xDA52 + x)) & 0xFF; // DA0A-DA0B
                ram[0x100 + x] = (byte)(a + Read(rom, 0xDA76 + y)); // DA0E-DA12
            }
            for (int y = 0; y < 12; y++) // DA1A-DA1D, DA3F-DA43
            {
                int x = y << 2;
                byte a = ram[0x10C + y]; // DA1E
                if (a >= ram[0x13E]) a = 0xF8; // DA21-DA26
                ram[0x200 + x] = a; // DA28
                ram[0x201 + x] = Read(rom, 0xDA6A + y); // DA2C-DA2F
                ram[0x202 + x] = 0; // DA33-DA35
                ram[0x203 + x] = ram[0x100 + y]; // DA39-DA3C
            }
        }

        /// <summary>07:D891: initialise or animate weather effect 2, optionally writing twelve OAM sprites.</summary>
        public static void D891(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ram[0x466] == 0x82) // D891-D89D
            {
                for (int y = 0; y < 12; y++) // D89D-D89F, D8BB-D8BE
                {
                    ram[0x10C + y] = (byte)(y >> 1); // D8A0-D8A1
                    ram[0x100 + y] = (byte)((Read(rom, 0xD899 + y) << 1) | (y & 1)); // D8A4-D8A8: carry from LSR
                    int a = Read(rom, 0xD8A1 + y) & 0x3F; // D8AB-D8AE
                    if (a >= 0x2F) a = 0; // D8B0-D8B4
                    ram[0x118 + y] = (byte)(a | 0x80); // D8B6-D8B8
                }
                ram[0x466] = 2; // D8C0-D8C2: falls through to animation
            }
            if (ram[0x466] != 2) return; // D898-D89C
            int wind = ram[0x140]; // D8C5
            if (wind >= 3 && wind < 0x80) // D8C8-D8CE
            {
                ram[0x0C] = 0x74; ram[0x0D] = 0x41; // D8D0-D8D8
            }
            else if (wind >= 0x80 && wind < 0xFE) // D8CA, D8DB-D8DD
            {
                ram[0x0C] = 0x74; ram[0x0D] = 1; // D8DF-D8E7
            }
            else
            {
                ram[0x0C] = 0x73; ram[0x0D] = 1; // D8EA-D8F0
            }
            for (int y = 0; y < 12; y++) // D8F2, D947-D94A
            {
                ram[0x100 + y] = (byte)(ram[0x100 + y] + 0x80); // D8F4-D8FA
                ram[0x118 + y]--; // D8FD-D903
                int a = ram[0x118 + y];
                if (a >= 0x80) // D906
                {
                    ram[0x10C + y] = (byte)(ram[0x10C + y] + 4); // D908-D90E
                    ram[0x100 + y] = (byte)(ram[0x100 + y] + ram[0x140]); // D911-D918
                }
                else if (a < 0x77) // D91E-D920
                {
                    ram[0x5E4]++; // D922
                    a = Read(rom, 0xD891 + ram[0x5E4]) & 0x3C; // D925-D92C: code bytes used as a table
                    if (a >= 0x2F) a = 0; // D92E-D932
                    ram[0x118 + y] = (byte)(a | 0x80); // D934-D936
                    ram[0x10C + y] = 0; // D939-D93B
                    ram[0x100 + y] = (byte)(ram[0x100 + y] + 0x58); // D93E-D944
                }
            }
            if (ram[0x5E3] == 0) return; // D94C-D94F
            for (int y = 0; y < 12; y++) // D951-D954, D981-D98F
            {
                int x = y << 2;
                ram[0x200 + x] = y < ram[0x3AC] ? ram[0x10C + y] : (byte)0xF9; // D955-D964
                ram[0x201 + x] = ram[0x118 + y] >= 0x80 ? ram[0x0C] : (byte)0x76; // D967-D973
                ram[0x202 + x] = ram[0x0D]; // D976-D978
                ram[0x203 + x] = ram[0x100 + y]; // D97B-D97E
                if (y + 1 == ram[0x5E3]) break; // D98A-D98D
            }
        }
    }
}
