using System;

namespace Kunio.Game.Core
{
    /// <summary>Literal fixed-bank arithmetic helpers and their RAM scratch contracts.</summary>
    public static class ClassicUnsignedMath
    {
        /// <summary>07:F5E4. Scratch 24-bit multiplicand $1C..$1E times 16-bit $26/$27.</summary>
        public static void Multiply24By16(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x23] = ram[0x1C]; ram[0x24] = ram[0x1D]; ram[0x25] = ram[0x1E];
            ram[0x20] = ram[0x21] = ram[0x22] = 0;
            while ((ram[0x26] | ram[0x27]) != 0)
            {
                int factor = ram[0x26] | ram[0x27] << 8;
                ram[0x26] = (byte)(factor >> 1); ram[0x27] = (byte)(factor >> 9);
                if ((factor & 1) != 0)
                {
                    int value = (ram[0x20] | ram[0x21] << 8 | ram[0x22] << 16) +
                        (ram[0x23] | ram[0x24] << 8 | ram[0x25] << 16);
                    ram[0x20] = (byte)value; ram[0x21] = (byte)(value >> 8); ram[0x22] = (byte)(value >> 16);
                    if (value > 0xFFFFFF) return;
                }
                int carry = 0;
                Rotate24(ram, 0x23, ref carry);
                if (carry != 0) return;
            }
        }

        /// <summary>07:F4C1. Unsigned 24-bit dividend $1C..$1E, 16-bit divisor $2C/$2D.</summary>
        public static void Divide24By16(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x1F] = ram[0x20] = ram[0x21] = 0;
            int divisor = ram[0x2C] | ram[0x2D] << 8;
            if (divisor == 0) { ram[0x1C] = ram[0x1D] = ram[0x1E] = 0; return; }
            int remaining = 24, carry = 0;
            while (true)
            {
                Rotate24(ram, 0x1C, ref carry);
                if (--remaining == 0) return;
                if (carry == 0) continue;
                ram[0x1C] |= 1;
                ram[0x2B] = (byte)(remaining + 1);
                break;
            }
            while (true)
            {
                Rotate24(ram, 0x1F, ref carry);
                ram[0x22] = ram[0x1F]; ram[0x23] = ram[0x20]; ram[0x24] = ram[0x21];
                int remainder = (ram[0x1F] | ram[0x20] << 8 | ram[0x21] << 16) - divisor;
                ram[0x1F] = unchecked((byte)remainder);
                ram[0x20] = unchecked((byte)(remainder >> 8)); ram[0x21] = unchecked((byte)(remainder >> 16));
                if (remainder < 0)
                {
                    ram[0x1F] = ram[0x22]; ram[0x20] = ram[0x23]; ram[0x21] = ram[0x24];
                    ram[0x1C] = unchecked((byte)(ram[0x1C] - 1));
                }
                ram[0x2B]--;
                if (ram[0x2B] == 0) return;
                carry = 1;
                Rotate24(ram, 0x1C, ref carry);
            }
        }

        private static void Rotate24(Span<byte> ram, int low, ref int carry)
        {
            int value = ram[low] | ram[low + 1] << 8 | ram[low + 2] << 16;
            int shifted = (value << 1) | carry;
            carry = (shifted >> 24) & 1;
            ram[low] = (byte)shifted; ram[low + 1] = (byte)(shifted >> 8); ram[low + 2] = (byte)(shifted >> 16);
        }
    }
}
