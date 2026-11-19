using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicWeatherD
    {
        private static byte Read(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));

        /// <summary>07:DCB1: initialise or animate weather effects 5/6 and write twelve OAM sprites.</summary>
        public static void DCB1(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int effect = ram[0x466] & 0x7F; // DCB1-DCB4
            if (effect != 5 && effect != 6) return; // DCB6-DCBE
            if (ram[0x466] >= 0x80) // DCBF-DCC2
            {
                int carry = 1; // DCCB: CMP #5; effect 5 starts with no borrow
                for (int y = 11; y >= 0; y--) // DCC4, DCE7-DCE8 / DD0F-DD10
                {
                    int a = Read(rom, 0xDDDB + y); // DCCF / DCF2
                    if (effect == 6) // DCC6-DCCD
                    {
                        a = (a ^ 0xFF) - 7; // DCF5-DCF8: SEC before SBC
                        carry = a >= 0 ? 1 : 0;
                    }
                    ram[0x100 + y] = (byte)a; // DCD2 / DCFA
                    a = Read(rom, 0xDDE7 + y) - ram[0xEE] - (1 - carry); // DCD5-DCD8 / DCFD-DD00
                    carry = a >= 0 ? 1 : 0; // effect 5 propagates this borrow into the next particle
                    ram[0x10C + y] = (byte)a; // DCDB / DD03
                    ram[0x118 + y] = (byte)a; // DCDE / DD06
                    ram[0x124 + y] = Read(rom, 0xDDF3 + y); // DCE1-DCE4 / DD09-DD0C
                }
                ram[0x466] = (byte)effect; // DCEA-DCEC / DD12-DD14
                ram[0x13F] = 0; // DD17-DD19
            }
            if (ram[0x5C] < 0x80) // DD1C-DD20
            {
                ram[0x13F]++; // DD23
                ram[0x0C] = (byte)(ram[0x13F] & 3); // DD26-DD2B
                for (int y = 0; y < 12; y++) // DD2D, DD8C-DD8F
                {
                    ram[0x0D] = (byte)(y & 3); // DD2F-DD32
                    if (ram[0x0D] >= ram[0x0C]) // DD34-DD36
                    {
                        int a = ram[0x100 + y];
                        if (effect == 5) // DD38-DD3F
                        {
                            a += 2; // DD41-DD45
                            if (a > 0xFF) a = 0xFF; // DD47-DD49
                        }
                        else
                        {
                            a -= 2; // DD51-DD55
                            if (a < 0) a = 0; // DD57-DD59
                        }
                        ram[0x100 + y] = (byte)a; // DD4B / DD5B
                    }
                    if (ram[0x0D] == ram[0x0C]) // DD5E-DD62
                    {
                        ram[0x124 + y]--; // DD64-DD6A
                        ram[0x10C + y] = (byte)(ram[0x10C + y] - ram[0x124 + y]); // DD6D-DD74
                    }
                    ram[0x118 + y]--; // DD77-DD7D
                    if (ram[0x118 + y] >= 0x80) // DD80
                    {
                        ram[0x124 + y] = 5; // DD82-DD84
                        ram[0x118 + y] = 0x70; // DD87-DD89
                    }
                }
            }
            for (int y = 0; y < 12; y++) // DD91-DD93, DDC5-DDCC
            {
                int x = y << 2;
                ram[0x200 + x] = ram[0x10C + y]; // DD95-DD98
                ram[0x203 + x] = ram[0x100 + y]; // DD9B-DD9E
                int a = ram[0x202 + x];
                if (y < 9 && (ram[0x118 + y] & 7) == 0) // DDA1-DDAA
                    a = (a + 0x40) & 0xFF; // DDAC-DDB2
                else
                    a &= 0xC1; // DDB5-DDB8
                ram[0x202 + x] = (byte)(a | 1); // DDBA-DDBC
                ram[0x201 + x] = Read(rom, 0xDDFF + y); // DDBF-DDC2
            }
            if (ram[0x13F] >= 0x38) ram[0x466] = 0; // DDCE-DDD7
        }
    }
}
