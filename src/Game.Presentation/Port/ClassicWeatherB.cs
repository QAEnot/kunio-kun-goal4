using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicWeatherB
    {
        /// <summary>07:DB78: initialise or animate weather effect 3 and write twelve OAM sprites.</summary>
        public static void DB78(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ram[0x466] == 0x83) // DB78-DB84
            {
                ram[0x13D] = 0x80; // DB86-DB88
                ram[0x13E] = 0x80; // DB8B
                ram[0x0C] = ram[0x45]; // DB8E-DB91
                ram[0x0D] = ram[0x46]; // DB93-DB96
                int carry = 1; // DB7B: CMP #$83 sets carry, preserved until DB9E
                for (int x = 11; x >= 0; x--) // DB84, DBB2-DBB3
                {
                    ram[0x0D] = (byte)(ram[0x0C] ^ ram[0x0D]); // DB98-DB9C
                    int sum = ram[0x0D] + ram[0x0C] + carry; // DB9E
                    ram[0x0C] = (byte)sum; // DBA0
                    carry = sum >> 8;
                    ram[0x124 + x] = 0; // DBA2-DBA4
                    ram[0x118 + x] = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xDCA5 + x))); // DBA7-DBAA
                    ram[0x100 + x] = ram[0x0C]; // DBAD-DBAF
                }
                ram[0x466] = 3; // DBB5-DBB7
            }
            if (ram[0x466] != 3) return; // DB7F-DB83
            if (ram[0x5C] < 0x80) // DBBA-DBBE: frozen state still emits OAM
            {
                for (int x = 11; x >= 0; x--) // DBC1, DC5E-DC61
                {
                    ram[0x118 + x]++; // DBC3
                    if (ram[0x118 + x] >= 0x6E) // DBC6-DBCB
                    {
                        ram[0x118 + x] = 0; // DBCD-DBCF
                        ram[0x124 + x] = 0; // DBD2
                        int offset = ((ram[0x45] & 0x1E) - 0x0F) & 0xFF; // DBD5-DBDB
                        ram[0x100 + x] = (byte)(offset + ram[0x13D]); // DBDD-DBE1
                    }
                    int height = ram[0x13E] - ram[0x118 + x]; // DBE4-DBE8
                    ram[0x10C + x] = height < 0 || height >= 0xC0 ? (byte)0xF9 : (byte)height; // DBEB-DBF6
                    int age = ram[0x118 + x]; // DBF9
                    if (age < 0x14) // DBFC-DBFE
                    {
                        ram[0x0D] = 0; ram[0x0C] = 0; // DC0D-DC11
                    }
                    else if (age < 0x28) // DC00-DC02
                    {
                        ram[0x0D] = 1; ram[0x0C] = 0; // DC16-DC1C
                    }
                    else
                    {
                        ram[0x0D] = 1; ram[0x0C] = 1; // DC04-DC08
                    }
                    if (((ram[0x13D] - ram[0x100 + x]) & 0x80) == 0) // DC1E-DC24: CMP negative flag, not signed comparison
                    {
                        ram[0x124 + x]++; // DC26-DC2C
                        if (ram[0x124 + x] < 0x80) // DC2F
                            ram[0x100 + x] = (byte)(ram[0x100 + x] - ram[0x0C]); // DC31-DC37
                    }
                    else
                    {
                        ram[0x124 + x]--; // DC3D-DC43
                        if (ram[0x124 + x] >= 0x80) // DC46-DC48
                            ram[0x100 + x] = (byte)(ram[0x100 + x] + ram[0x0D]); // DC4B-DC51
                    }
                    ram[0x100 + x] = (byte)(ram[0x100 + x] + ram[0x124 + x]); // DC54-DC5B
                }
            }
            for (int y = 0; y < 12; y++) // DC64-DC67, DC98-DCA1
            {
                int x = y << 2;
                byte height = 0xF9;
                if (y < ram[0x3AC] && ram[0x10C + y] < ram[0x56]) // DC68-DC76
                    height = ram[0x10C + y];
                ram[0x200 + x] = height; // DC79-DC7B
                ram[0x201 + x] = 7; // DC7E-DC80
                ram[0x202 + x] = ram[0x124 + y] < 0x80 ? (byte)1 : (byte)0x41; // DC83-DC8F
                ram[0x203 + x] = ram[0x100 + y]; // DC92-DC95
            }
        }
    }
}
