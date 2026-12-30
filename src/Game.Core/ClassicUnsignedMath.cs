using System;

namespace Kunio.Game.Core
{
    /// <summary>Literal fixed-bank arithmetic helpers and their RAM scratch contracts.</summary>
    public static class ClassicUnsignedMath
    {
        /// <summary>07:F5E4. Scratch 24-bit multiplicand $1C..$1E times 16-bit $26/$27.</summary>
        public static void Multiply24By16(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x23] = cpu.Scratch[0x1C]; cpu.Scratch[0x24] = cpu.Scratch[0x1D]; cpu.Scratch[0x25] = cpu.Scratch[0x1E];
            cpu.Scratch[0x20] = cpu.Scratch[0x21] = cpu.Scratch[0x22] = 0;
            while ((cpu.Scratch[0x26] | cpu.Scratch[0x27]) != 0)
            {
                int factor = cpu.Scratch[0x26] | cpu.Scratch[0x27] << 8;
                cpu.Scratch[0x26] = (byte)(factor >> 1); cpu.Scratch[0x27] = (byte)(factor >> 9);
                if ((factor & 1) != 0)
                {
                    int value = (cpu.Scratch[0x20] | cpu.Scratch[0x21] << 8 | cpu.Scratch[0x22] << 16) +
                        (cpu.Scratch[0x23] | cpu.Scratch[0x24] << 8 | cpu.Scratch[0x25] << 16);
                    cpu.Scratch[0x20] = (byte)value; cpu.Scratch[0x21] = (byte)(value >> 8); cpu.Scratch[0x22] = (byte)(value >> 16);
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
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x1F] = cpu.Scratch[0x20] = cpu.Scratch[0x21] = 0;
            int divisor = cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8;
            if (divisor == 0) { cpu.Scratch[0x1C] = cpu.Scratch[0x1D] = cpu.Scratch[0x1E] = 0; return; }
            int remaining = 24, carry = 0;
            while (true)
            {
                Rotate24(ram, 0x1C, ref carry);
                if (--remaining == 0) return;
                if (carry == 0) continue;
                cpu.Scratch[0x1C] |= 1;
                cpu.Scratch[0x2B] = (byte)(remaining + 1);
                break;
            }
            while (true)
            {
                Rotate24(ram, 0x1F, ref carry);
                cpu.Scratch[0x22] = cpu.Scratch[0x1F]; cpu.Scratch[0x23] = cpu.Scratch[0x20]; cpu.Scratch[0x24] = cpu.Scratch[0x21];
                int remainder = cpu.Scratch.Read24(0x1F) - divisor;
                cpu.Scratch.Write24(0x1F, remainder);
                if (remainder < 0)
                {
                    cpu.Scratch[0x1F] = cpu.Scratch[0x22]; cpu.Scratch[0x20] = cpu.Scratch[0x23]; cpu.Scratch[0x21] = cpu.Scratch[0x24];
                    cpu.Scratch[0x1C] = unchecked((byte)(cpu.Scratch[0x1C] - 1));
                }
                cpu.Scratch[0x2B]--;
                if (cpu.Scratch[0x2B] == 0) return;
                carry = 1;
                Rotate24(ram, 0x1C, ref carry);
            }
        }

        private static void Rotate24(Span<byte> ram, int low, ref int carry)
        {
            var cpu = ClassicImage.From(ram);
            int value = cpu.Scratch.Read24(low);
            int shifted = (value << 1) | carry;
            carry = (shifted >> 24) & 1;
            cpu.Scratch.Write24(low, shifted);
        }
    }
}
