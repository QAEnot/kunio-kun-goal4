using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Fixed-bank helpers used by the bank-03 AI: 07:F469 (C020), 07:F564 (C029),
    /// 07:FA6D (C041) and 07:F9DE (C03E). Scratch use and corner cases are literal.
    /// </summary>
    public static class ClassicAiMath
    {
        /// <summary>07:F469: $2C:$2D / $2E:$2F → quotient $2C:$2D, remainder $30:$31; $1C is the loop counter.</summary>
        public static void Divide16(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x30] = ram[0x31] = 0;
            if ((ram[0x2E] | ram[0x2F]) == 0) { ram[0x2C] = ram[0x2D] = 0; return; }
            int x = 0x10;
            bool carry = false;
            while (true)
            {
                carry = Rol(ram, 0x2C, carry); carry = Rol(ram, 0x2D, carry);
                x--;
                if (x == 0) return;
                if (carry) break;
            }
            ram[0x2C] |= 1;
            x++;
            ram[0x1C] = (byte)x;
            bool first = true;
            do
            {
                if (!first)
                {
                    carry = Rol(ram, 0x2C, true); carry = Rol(ram, 0x2D, carry);
                }
                first = false;
                carry = Rol(ram, 0x30, carry); Rol(ram, 0x31, carry);
                int remainder = ram[0x30] | ram[0x31] << 8;
                int difference = remainder - (ram[0x2E] | ram[0x2F] << 8);
                if (difference >= 0) { ram[0x30] = (byte)difference; ram[0x31] = (byte)(difference >> 8); }
                else ram[0x2C]--;
                ram[0x1C]--;
            } while (ram[0x1C] != 0);
        }

        /// <summary>07:F564: $2C:$2D × $2E:$2F → $30:$31. Returns the original carry: true on 16-bit overflow.</summary>
        public static bool Multiply16(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x30] = ram[0x31] = 0;
            while ((ram[0x2C] | ram[0x2D]) != 0)
            {
                bool bit = Lsr16(ram, 0x2C);
                if (bit)
                {
                    int sum = (ram[0x30] | ram[0x31] << 8) + (ram[0x2E] | ram[0x2F] << 8);
                    ram[0x30] = (byte)sum; ram[0x31] = (byte)(sum >> 8);
                    if (sum > 0xFFFF) return true;
                }
                int shifted = (ram[0x2E] | ram[0x2F] << 8) << 1;
                ram[0x2E] = (byte)shifted; ram[0x2F] = (byte)(shifted >> 8);
                if (shifted > 0xFFFF) return true;
            }
            return false;
        }

        /// <summary>07:F59B: $1C:$1D:$1E × $1F → $20:$21:$22 (multiplicand copied to $23..$25). Returns the original carry: true on overflow.</summary>
        public static bool Multiply24By8(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x23] = ram[0x1C]; ram[0x24] = ram[0x1D]; ram[0x25] = ram[0x1E];
            ram[0x20] = ram[0x21] = ram[0x22] = 0;
            while (ram[0x1F] != 0)
            {
                bool bit = (ram[0x1F] & 1) != 0;
                ram[0x1F] >>= 1;
                if (bit)
                {
                    int sum = (ram[0x20] | ram[0x21] << 8 | ram[0x22] << 16) + (ram[0x23] | ram[0x24] << 8 | ram[0x25] << 16);
                    ram[0x20] = (byte)sum; ram[0x21] = (byte)(sum >> 8); ram[0x22] = (byte)(sum >> 16);
                    if (sum > 0xFFFFFF) return true;
                }
                int shifted = (ram[0x23] | ram[0x24] << 8 | ram[0x25] << 16) << 1;
                ram[0x23] = (byte)shifted; ram[0x24] = (byte)(shifted >> 8); ram[0x25] = (byte)(shifted >> 16);
                if (shifted > 0xFFFFFF) return true;
            }
            return false;
        }

        /// <summary>
        /// 07:FA6D: distance estimate from object X to object Y. Each axis uses the low/high
        /// position bytes; a difference beyond one byte gives $FF. With max/min of the axis
        /// distances the result is max + (max &gt;&gt; k), k = ((max - min) &gt;&gt; 5) + 1, saturated at $FF.
        /// Stored in $24 and returned (the original's A).
        /// </summary>
        public static byte Distance(Span<byte> ram, int x, int y)
        {
            ClassicRam.Validate(ram);
            if (!Axis(ram, 0x314, 0x327, x, y, 0x24) || !Axis(ram, 0x34D, 0x360, x, y, 0x25)) return ram[0x24] = 0xFF;
            if (ram[0x24] < ram[0x25])
            {
                ram[0x26] = ram[0x24]; ram[0x24] = ram[0x25]; ram[0x25] = ram[0x26];
            }
            ram[0x26] = (byte)((ram[0x24] - ram[0x25]) >> 5);
            int a = ram[0x24];
            do { a >>= 1; ram[0x26]--; } while (ram[0x26] < 0x80);
            a += ram[0x24];
            return ram[0x24] = (byte)(a > 0xFF ? 0xFF : a);
        }

        /// <summary>
        /// 07:F9DE: the $27 nearest objects to object $22 among $23, $23+$29, … up to $28, as
        /// (object, distance) pairs at $2C.. sorted by distance (a new object goes before equal
        /// distances). Unused entries are $FF. When the nearest object has state bit 0 set and is
        /// lower (Z) than the second, the first two pairs are swapped through $28/$29.
        /// </summary>
        public static void Nearest(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            int count2 = (ram[0x27] << 1) & 0xFF;
            for (int y = (count2 - 1) & 0xFF; ; )
            {
                ram[0x2C + y] = 0xFF;
                y = (y - 1) & 0xFF;
                if (y >= 0x80) break;
            }
            int x = ram[0x22];
            int candidate = ram[0x23];
            for (int guard = 0; ; guard++)
            {
                if (guard > 256) throw new InvalidOperationException("Nearest-object search did not terminate.");
                byte distance = Distance(ram, x, candidate);
                ram[0x2A] = (byte)candidate;
                for (int y = (count2 - 2) & 0xFF; y < 0x80; y = (y - 2) & 0xFF)
                {
                    if (distance > ram[0x2D + y]) break;
                    ram[0x2E + y] = ram[0x2C + y]; ram[0x2F + y] = ram[0x2D + y];
                    ram[0x2D + y] = distance; ram[0x2C + y] = ram[0x2A];
                }
                candidate = (ram[0x2A] + ram[0x29]) & 0xFF;
                if (candidate > ram[0x28]) break;
            }
            int first = ram[0x2C];
            if ((ram[0x486 + first] & 1) == 0) return;
            int second = ram[0x2E];
            int dz = ((ram[0x386 + first] | ram[0x399 + first] << 8) - (ram[0x386 + second] | ram[0x399 + second] << 8)) & 0xFFFF;
            if (dz < 0x8000) return;
            ram[0x28] = ram[0x2C]; ram[0x29] = ram[0x2D];
            ram[0x2C] = ram[0x2E]; ram[0x2D] = ram[0x2F];
            ram[0x2E] = ram[0x28]; ram[0x2F] = ram[0x29];
        }

        /// <summary>One FA6D axis: $target = |low-byte difference| when the high difference is 0 or $FF.</summary>
        private static bool Axis(Span<byte> ram, int lo, int hi, int x, int y, int target)
        {
            int d = ((ram[lo + y] | ram[hi + y] << 8) - (ram[lo + x] | ram[hi + x] << 8)) & 0xFFFF;
            ram[target] = (byte)d;
            int high = d >> 8;
            if (high == 0) return true;
            if (high != 0xFF) return false;
            ram[target] = ram[target] == 0 ? (byte)0xFF : (byte)((ram[target] ^ 0xFF) + 1);
            return true;
        }

        private static bool Rol(Span<byte> ram, int address, bool carry)
        {
            bool outBit = (ram[address] & 0x80) != 0;
            ram[address] = (byte)((ram[address] << 1) | (carry ? 1 : 0));
            return outBit;
        }

        private static bool Lsr16(Span<byte> ram, int low)
        {
            bool outBit = (ram[low] & 1) != 0;
            int v = (ram[low] | ram[low + 1] << 8) >> 1;
            ram[low] = (byte)v; ram[low + 1] = (byte)(v >> 8);
            return outBit;
        }
    }
}
