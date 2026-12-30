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
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            var quotient = cpu.ScratchWord(0x2C);
            var divisor = cpu.ScratchWord(0x2E);
            var remainder = cpu.ScratchWord(0x30);
            remainder.Low = remainder.High = 0;
            if (divisor.Value == 0) { quotient.Low = quotient.High = 0; return; }
            int x = 0x10;
            bool carry = false;
            while (true)
            {
                carry = Rol16(quotient, carry);
                x--;
                if (x == 0) return;
                if (carry) break;
            }
            quotient.Low |= 1;
            x++;
            cpu.Scratch[0x1C] = (byte)x;
            bool first = true;
            do
            {
                if (!first) carry = Rol16(quotient, true);
                first = false;
                Rol16(remainder, carry);
                int difference = remainder.Value - divisor.Value;
                if (difference >= 0) remainder.Write(difference);
                else quotient.Low--;
                cpu.Scratch[0x1C]--;
            } while (cpu.Scratch[0x1C] != 0);
        }

        /// <summary>07:F564: $2C:$2D × $2E:$2F → $30:$31. Returns the original carry: true on 16-bit overflow.</summary>
        public static bool Multiply16(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            var multiplier = cpu.ScratchWord(0x2C);
            var multiplicand = cpu.ScratchWord(0x2E);
            var product = cpu.ScratchWord(0x30);
            product.Low = product.High = 0;
            while (multiplier.Value != 0)
            {
                if (Lsr16(multiplier))
                {
                    int sum = product.Value + multiplicand.Value;
                    product.Write(sum);
                    if (sum > 0xFFFF) return true;
                }
                int shifted = multiplicand.Value << 1;
                multiplicand.Write(shifted);
                if (shifted > 0xFFFF) return true;
            }
            return false;
        }

        /// <summary>07:F59B: $1C:$1D:$1E × $1F → $20:$21:$22 (multiplicand copied to $23..$25). Returns the original carry: true on overflow.</summary>
        public static bool Multiply24By8(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x23] = cpu.Scratch[0x1C]; cpu.Scratch[0x24] = cpu.Scratch[0x1D]; cpu.Scratch[0x25] = cpu.Scratch[0x1E];
            cpu.Scratch[0x20] = cpu.Scratch[0x21] = cpu.Scratch[0x22] = 0;
            while (cpu.Scratch[0x1F] != 0)
            {
                bool bit = (cpu.Scratch[0x1F] & 1) != 0;
                cpu.Scratch[0x1F] >>= 1;
                if (bit)
                {
                    int sum = (cpu.Scratch[0x20] | cpu.Scratch[0x21] << 8 | cpu.Scratch[0x22] << 16) + (cpu.Scratch[0x23] | cpu.Scratch[0x24] << 8 | cpu.Scratch[0x25] << 16);
                    cpu.Scratch[0x20] = (byte)sum; cpu.Scratch[0x21] = (byte)(sum >> 8); cpu.Scratch[0x22] = (byte)(sum >> 16);
                    if (sum > 0xFFFFFF) return true;
                }
                int shifted = (cpu.Scratch[0x23] | cpu.Scratch[0x24] << 8 | cpu.Scratch[0x25] << 16) << 1;
                cpu.Scratch[0x23] = (byte)shifted; cpu.Scratch[0x24] = (byte)(shifted >> 8); cpu.Scratch[0x25] = (byte)(shifted >> 16);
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
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            var from = cpu.Slot(x);
            var to = cpu.Slot(y);
            if (!Axis(to.X - from.X, ref cpu.Scratch[0x24]) || !Axis(to.Y - from.Y, ref cpu.Scratch[0x25]))
                return cpu.Scratch[0x24] = 0xFF;
            if (cpu.Scratch[0x24] < cpu.Scratch[0x25])
            {
                cpu.Scratch[0x26] = cpu.Scratch[0x24]; cpu.Scratch[0x24] = cpu.Scratch[0x25]; cpu.Scratch[0x25] = cpu.Scratch[0x26];
            }
            cpu.Scratch[0x26] = (byte)((cpu.Scratch[0x24] - cpu.Scratch[0x25]) >> 5);
            int a = cpu.Scratch[0x24];
            do { a >>= 1; cpu.Scratch[0x26]--; } while (cpu.Scratch[0x26] < 0x80);
            a += cpu.Scratch[0x24];
            return cpu.Scratch[0x24] = (byte)(a > 0xFF ? 0xFF : a);
        }

        /// <summary>
        /// 07:F9DE: the $27 nearest objects to object $22 among $23, $23+$29, … up to $28, as
        /// (object, distance) pairs at $2C.. sorted by distance (a new object goes before equal
        /// distances). Unused entries are $FF. When the nearest object has state bit 0 set and is
        /// lower (Z) than the second, the first two pairs are swapped through $28/$29.
        /// </summary>
        public static void Nearest(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            int count2 = (cpu.Scratch[0x27] << 1) & 0xFF;
            for (int y = (count2 - 1) & 0xFF; ; )
            {
                // Absolute,Y can cross the zero page (count 0 starts with Y = $FF).
                cpu.AiCandidateByte(y) = 0xFF;
                y = (y - 1) & 0xFF;
                if (y >= 0x80) break;
            }
            int x = cpu.Scratch[0x22];
            int candidate = cpu.Scratch[0x23];
            for (int guard = 0; ; guard++)
            {
                if (guard > 256) throw new InvalidOperationException("Nearest-object search did not terminate.");
                byte distance = Distance(ram, x, candidate);
                cpu.Scratch[0x2A] = (byte)candidate;
                for (int y = (count2 - 2) & 0xFF; y < 0x80; y = (y - 2) & 0xFF)
                {
                    if (distance > cpu.Scratch[0x2D + y]) break;
                    cpu.Scratch[0x2E + y] = cpu.Scratch[0x2C + y]; cpu.Scratch[0x2F + y] = cpu.Scratch[0x2D + y];
                    cpu.Scratch[0x2D + y] = distance; cpu.Scratch[0x2C + y] = cpu.Scratch[0x2A];
                }
                candidate = (cpu.Scratch[0x2A] + cpu.Scratch[0x29]) & 0xFF;
                if (candidate > cpu.Scratch[0x28]) break;
            }
            int first = cpu.Scratch[0x2C];
            if ((cpu.Slot(first).StateFlags & 1) == 0) return;
            int second = cpu.Scratch[0x2E];
            int dz = (cpu.Slot(first).Z - cpu.Slot(second).Z) & 0xFFFF;
            if (dz < 0x8000) return;
            cpu.Scratch[0x28] = cpu.Scratch[0x2C]; cpu.Scratch[0x29] = cpu.Scratch[0x2D];
            cpu.Scratch[0x2C] = cpu.Scratch[0x2E]; cpu.Scratch[0x2D] = cpu.Scratch[0x2F];
            cpu.Scratch[0x2E] = cpu.Scratch[0x28]; cpu.Scratch[0x2F] = cpu.Scratch[0x29];
        }

        /// <summary>One FA6D axis: $target = |low-byte difference| when the high difference is 0 or $FF.</summary>
        private static bool Axis(int difference, ref byte target)
        {
            target = (byte)(difference & 0xFF);
            int high = (difference >> 8) & 0xFF;
            if (high == 0) return true;
            if (high != 0xFF) return false;
            target = target == 0 ? (byte)0xFF : (byte)((target ^ 0xFF) + 1);
            return true;
        }

        private static bool Rol16(ClassicWord value, bool carry)
        {
            carry = Rol(ref value.Low, carry);
            return Rol(ref value.High, carry);
        }

        private static bool Rol(ref byte value, bool carry)
        {
            bool outBit = (value & 0x80) != 0;
            value = (byte)((value << 1) | (carry ? 1 : 0));
            return outBit;
        }

        private static bool Lsr16(ClassicWord value)
        {
            bool outBit = (value.Low & 1) != 0;
            value.Write(value.Value >> 1);
            return outBit;
        }
    }
}
