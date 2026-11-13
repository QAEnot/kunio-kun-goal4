using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Far call $15 (07:C344 table → 04:800F → 04:B316), called once per play step:
    /// <list type="bullet">
    /// <item>wind level $05FC = number of thresholds in 04:B48E.. below the wind strength $05FD;</item>
    /// <item>wind velocity $05FF/$0600 (X, hi/lo) and $0601/$0602 (Y): the direction vector from
    /// 04:B492 + (($05FE &amp; $E0) &gt;&gt; 3) is summed for every set strength bit, the vector being
    /// halved (arithmetic shift) after each bit from the top;</item>
    /// <item>with weather effect $0466 exactly 3, every object 0..12 closer than $80
    /// (07:FA6D distance to object 13) gets a pull toward object 13 added to its X/Y velocity,
    /// from 04:B44E by distance class, ball and state bit 7.</item>
    /// </list>
    /// Applying the wind velocity to objects is done elsewhere. The far-call wrapper's RAM
    /// effects are applied by the caller. Scratch $1C, $24..$26 (FA6D) and $2C..$2F.
    /// </summary>
    public static class ClassicWind
    {
        private const int Weather = 13;

        public static void Update(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));

            // B316: level
            int y = 0;
            ram[0x5FC] = 0;
            while (true)
            {
                if (y > 0xFF) throw new InvalidOperationException("Wind level lookup did not terminate.");
                if (ram[0x5FD] <= Bank04(rom, 0xB48E + y)) break;
                ram[0x5FC]++;
                y++;
            }

            // B32C: direction vector
            y = (ram[0x5FE] & 0xE0) >> 3;
            ram[0x2C] = Bank04(rom, 0xB492 + y);
            ram[0x2D] = Bank04(rom, 0xB493 + y);
            ram[0x2E] = Bank04(rom, 0xB494 + y);
            ram[0x2F] = Bank04(rom, 0xB495 + y);
            ram[0x600] = ram[0x5FF] = ram[0x602] = ram[0x601] = 0;
            if (ram[0x5FD] != 0)
            {
                ram[0x1C] = ram[0x5FD];
                do
                {
                    bool bit = (ram[0x1C] & 0x80) != 0;
                    ram[0x1C] = (byte)(ram[0x1C] << 1);
                    if (bit)
                    {
                        Add(ram, 0x600, 0x5FF, ram[0x2C] | ram[0x2D] << 8);
                        Add(ram, 0x602, 0x601, ram[0x2E] | ram[0x2F] << 8);
                    }

                    Halve(ram, 0x2C, 0x2D);
                    Halve(ram, 0x2E, 0x2F);
                } while (ram[0x1C] != 0);
            }

            // B396: tornado pull
            if (ram[0x466] != 0x03) return;
            for (int x = 0; x < 0x0D; x++)
            {
                int distance = ClassicAiMath.Distance(ram, x, Weather);
                if (distance >= 0x80) continue;
                int index = (distance >> 3) & 0x0C;
                ram[0x1C] = (byte)index;
                if (x == 0x0C) index += 2;
                if ((ram[0x486 + x] & 0x80) != 0) index++;
                index = (index << 1) & 0xFF;
                ram[0x2C] = ram[0x2E] = Bank04(rom, 0xB44E + index);
                ram[0x2D] = ram[0x2F] = Bank04(rom, 0xB44F + index);

                int side = Compare(ram[0x327 + x], ram[0x314 + x], ram[0x327 + Weather], ram[0x314 + Weather]);
                if (side != 0)
                {
                    if (side > 0) Negate(ram, 0x2C, 0x2D);
                    Add(ram, 0x3E8 + x, 0x3F6 + x, ram[0x2C] | ram[0x2D] << 8);
                }

                side = Compare(ram[0x360 + x], ram[0x34D + x], ram[0x360 + Weather], ram[0x34D + Weather]);
                if (side != 0)
                {
                    if (side > 0) Negate(ram, 0x2E, 0x2F);
                    Add(ram, 0x404 + x, 0x412 + x, ram[0x2E] | ram[0x2F] << 8);
                }
            }
        }

        /// <summary>High bytes first, then low bytes; sign of (object - weather).</summary>
        private static int Compare(int hi, int lo, int otherHi, int otherLo)
        {
            if (hi != otherHi) return hi < otherHi ? -1 : 1;
            return lo == otherLo ? 0 : lo < otherLo ? -1 : 1;
        }

        private static void Add(Span<byte> ram, int lo, int hi, int value)
        {
            int v = (ram[lo] | ram[hi] << 8) + value;
            ram[lo] = (byte)v;
            ram[hi] = (byte)(v >> 8);
        }

        private static void Halve(Span<byte> ram, int lo, int hi)
        {
            int h = ram[hi];
            ram[hi] = (byte)((h >> 1) | (h & 0x80));
            ram[lo] = (byte)((ram[lo] >> 1) | ((h & 1) << 7));
        }

        private static void Negate(Span<byte> ram, int lo, int hi)
        {
            int v = (-(ram[lo] | ram[hi] << 8)) & 0xFFFF;
            ram[lo] = (byte)v;
            ram[hi] = (byte)(v >> 8);
        }

        private static byte Bank04(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(4, (ushort)address));
    }
}
