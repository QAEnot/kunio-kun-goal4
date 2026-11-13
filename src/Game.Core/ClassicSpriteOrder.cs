using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:EB8C (exported as 0x01EB9C): appends object X to the sprite priority list
    /// $00A1+$F4, called after each object in the object step. Presentation data, ported
    /// literally because the step is compared on all RAM.
    /// <list type="bullet">
    /// <item>Screens other than $58 = 0/1/3: X is appended unless animation $74+X is $7F.</item>
    /// <item>Otherwise an airborne object (Z high byte negative) adds X | $40 first; a visible
    /// object adds X | $1D, where the ball (X = 12) may set $1D = $80 via 07:EBED; a player
    /// state with bit 7 set adds X | $20 when nothing was added for height.</item>
    /// </list>
    /// Scratch $1C/$1D (and $2C/$2D in one EBED path) are part of the contract. A list
    /// entry that would land in the CPU stack page is rejected.
    /// </summary>
    public static class ClassicSpriteOrder
    {
        private const int List = 0xA1;
        private const int Count = 0xF4;

        public static void Append(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if ((uint)x > 0xFF) throw new ArgumentOutOfRangeException(nameof(x));
            ram[0x1C] = 0;
            ram[0x1D] = 0;
            int y = ram[Count];
            int screen = ram[0x58];
            if (screen != 0 && screen != 1 && screen != 3)
            {
                if ((ram[0x74 + x] & 0x7F) == 0x7F) return;
                Store(ram, y, x);                                  // EBE7
                ram[Count]++;
                return;
            }

            if ((ram[0x399 + x] & 0x80) != 0)                      // EBAD: BPL/BEQ
            {
                Store(ram, y, x | 0x40);
                y = (y + 1) & 0xFF;
                ram[Count]++;
                ram[0x1C]++;
            }

            if ((ram[0x74 + x] & 0x7F) != 0x7F)                    // EBBF
            {
                if (x == 0x0C) BallMask(ram, x, rom);
                Store(ram, y, x | ram[0x1D]);
                ram[Count]++;
            }

            // EBD6
            if (ram[0x1C] != 0 || x >= 0x0D || (ram[0x486 + x] & 0x80) == 0) return;
            y = (y + 1) & 0xFF;
            Store(ram, y, x | 0x20);
            ram[Count]++;
        }

        private static void Store(Span<byte> ram, int y, int value)
        {
            int address = List + y;
            if (address >= 0x100)
                throw new NotSupportedException($"Sprite list write ${address:X4} reached the CPU stack page, whose contents are not modelled.");
            ram[address] = (byte)value;
        }

        // 07:EBED: X = ball. Sets $1D = $80 and/or increments $1C by position windows.
        private static void BallMask(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int flag = ram[0x50E];
            int px = ram[0x314 + x] | ram[0x327 + x] << 8;
            int py = ram[0x34D + x] | ram[0x360 + x] << 8;
            if (flag == 0)
            {
                if (Negative(px, Word(rom, 0xEC85)) || !Negative(px, Word(rom, 0xEC87))) Behind(ram);
                return;
            }

            if ((flag & 0x80) != 0 || (flag & 0x01) != 0) return;  // EC13
            if ((flag & 0x02) == 0) { ram[0x1C]++; return; }       // EC82

            if (py >= Word(rom, 0xEC8D)) return;                   // BCS
            int lifted = (py - (ram[0x386 + x] | ram[0x399 + x] << 8)) & 0xFFFF;
            ram[0x2C] = (byte)lifted;
            ram[0x2D] = (byte)(lifted >> 8);
            if (!Negative(lifted, Word(rom, 0xEC89)))
            {
                if (!Negative(lifted, Word(rom, 0xEC8B))) return;
                Behind(ram);
                return;
            }

            // EC5D
            if (Negative(py, Word(rom, 0xEC89))) return;
            if (!Negative(py, Word(rom, 0xEC8D))) return;
            ram[0x1C]++;
        }

        private static void Behind(Span<byte> ram)
        {
            ram[0x1D] = 0x80;                                      // EC7E
            ram[0x1C]++;                                           // EC82
        }

        /// <summary>N flag of the high byte of a 16-bit SEC/SBC pair.</summary>
        private static bool Negative(int a, int b) => (((a - b) >> 8) & 0x80) != 0;

        private static int Word(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address)) |
            rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(address + 1))) << 8;
    }
}
