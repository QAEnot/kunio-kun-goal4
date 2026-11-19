using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicWeatherC
    {
        /// <summary>07:DA81: initialise or animate weather effect 4 and optionally emit twelve OAM sprites.</summary>
        public static void DA81(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            if (ram[0x466] == 0x84) // DA81-DA8F
            {
                ram[0x0C] = ram[0x45]; // DA91-DA94
                int x = ram[0x45] & 7; // DA96-DA98
                ram[0x0D] = ram[0x46]; // DA99-DA9C
                int y = 11; // DA8F
                while (true)
                {
                    ram[0x100 + x] = ram[0x0C]; // DA9E-DAA0
                    ram[0x118 + x] = (byte)(ram[0x0C] ^ ram[0x0D]); // DAA3-DAA5
                    ram[0x10C + x] = (byte)(y << 4); // DAA8-DAAD
                    ram[0x0D] = (byte)(ram[0x0C] ^ ram[0x0D]); // DAB0-DAB4
                    ram[0x0C] = (byte)(ram[0x0D] + ram[0x0C]); // DAB6-DAB8: fourth ASL left carry zero for Y=0..11
                    x--; // DABA
                    if (x < 0) x = 11; // DABB-DABD
                    y -= 2; // DABF-DAC0
                    if (y >= 0) continue; // DAC1
                    if (y == -2) break; // DAC3-DAC5: second pass ends at $FE
                    y = 10; // DAC7-DAC9: first pass ended at $FF
                }
                ram[0x466] = 4; // DACC-DACE: falls through to animation
            }
            if (ram[0x466] != 4) return; // DA88-DA8C
            ram[0x0C] = ram[0x140]; // DAD1-DAD4
            ram[0x0D] = ram[0x141]; // DAD6-DAD9
            for (int x = 11; x >= 0; x--) // DADB, DB33-DB34
            {
                int a = (ram[0x100 + x] + ram[0x0C]) & 0xFF; // DADD-DAE1
                ram[0x100 + x] = (byte)(a + 0x80); // DAE3-DAE6: independent CLC
                ram[0x10C + x] = (byte)(ram[0x10C + x] + ram[0x0D]); // DAE9-DAEF
                if ((ram[0x118 + x] & 0x40) != 0) // DAF2-DAF7
                {
                    ram[0x100 + x] = (byte)(ram[0x100 + x] + ram[0x140]); // DAF9-DB00
                    ram[0x10C + x] = (byte)(ram[0x10C + x] + ram[0x141]); // DB03-DB0A
                }
                int carry = ram[0x10C + x] >= 0xB2 ? 1 : 0; // DB0D-DB12: CMP carry survives both wrap branches
                if (carry != 0)
                {
                    if (ram[0x141] < 0x80) // DB14-DB17
                        ram[0x10C + x] = (byte)(ram[0x118 + x] & 7); // DB19-DB1E
                    else
                        ram[0x10C + x] = (byte)((ram[0x118 + x] & 3) | 0xB0); // DB21-DB28
                }
                ram[0x118 + x] = (byte)(ram[0x118 + x] + 1 + carry); // DB2B-DB30
            }
            if (ram[0x5E3] == 0) return; // DB36-DB3D
            for (int y = 0; y < 12; y++) // DB38-DB39, DB66-DB74
            {
                int x = y << 2;
                ram[0x200 + x] = y < ram[0x3AC] ? ram[0x10C + y] : (byte)0xF9; // DB3F-DB4E
                ram[0x201 + x] = 7; // DB51-DB53
                ram[0x202 + x] = (byte)((ram[0x118 + y] & 0xC0) | 1); // DB56-DB5D
                ram[0x203 + x] = ram[0x100 + y]; // DB60-DB63
                if (y + 1 == ram[0x5E3]) break; // DB6B-DB6E
            }
        }
    }
}
