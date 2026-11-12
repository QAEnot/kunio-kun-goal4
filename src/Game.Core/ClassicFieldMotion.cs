using System;

namespace Kunio.Game.Core
{
    /// <summary>Bank-06 field boundaries and height helpers; literal Classic RAM contracts.</summary>
    public static class ClassicFieldMotion
    {
        /// <summary>06:B7BA. Writes the boundary mask and candidate coordinates to scratch only.</summary>
        public static void FindBounds(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            ram[0x1C] = 0;
            if (ram[0x58] != 0) return;
            int table = x == 12 ? 2 : 0;
            ram[0x1D] = (byte)table;
            int y = Word(ram, 0x34D + x, 0x360 + x);
            Set(ram, 0x30, y);
            int delta = (y - TableWord(rom, 0xB89C + table)) & 0xFFFF;
            Set(ram, 0x2C, delta);
            int boundary = table;
            if ((delta & 0x8000) != 0)
            {
                Set(ram, 0x2C, 0);
                boundary = table;
                Set(ram, 0x30, TableWord(rom, 0xB89C + boundary));
                ram[0x1C]++;
            }
            else if (((y - TableWord(rom, 0xB8A0 + table)) & 0x8000) == 0)
            {
                boundary = table | 4;
                Set(ram, 0x30, TableWord(rom, 0xB89C + boundary));
                ram[0x1C]++;
            }
            delta = Word(ram, 0x2C, 0x2D) >> 3;
            Set(ram, 0x2C, delta);
            int lower = (TableWord(rom, 0xB8A4 + table) - delta) & 0xFFFF;
            Set(ram, 0x2E, lower);
            int position = Word(ram, 0x314 + x, 0x327 + x);
            Set(ram, 0x32, position);
            if (((position - lower) & 0x8000) != 0)
            {
                delta = (-delta) & 0xFFFF;
                Set(ram, 0x2C, delta);
                Set(ram, 0x32, TableWord(rom, 0xB8A4 + table) + delta);
                ram[0x1C] += 2;
            }
            else
            {
                int upper = (TableWord(rom, 0xB8A8 + table) + delta) & 0xFFFF;
                Set(ram, 0x2E, upper);
                if (((position - upper) & 0x8000) == 0)
                {
                    Set(ram, 0x32, TableWord(rom, 0xB8A4 + (table | 4)) + delta);
                    ram[0x1C] += 2;
                }
            }
            if ((ram[0x5C] & 0x0C) != 0 && x == ram[0x4D6] && (ram[0x57] & 0x20) == 0)
                ram[0x1C] = 0;
        }

        /// <summary>06:B8AC. Applies candidates without touching fractional position or velocity.</summary>
        public static void ApplyBounds(Span<byte> ram, int objectIndex)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            if (ram[0x1C] == 0) return;
            ram[0x34D + objectIndex] = ram[0x30];
            ram[0x360 + objectIndex] = ram[0x31];
            ram[0x314 + objectIndex] = ram[0x32];
            ram[0x327 + objectIndex] = ram[0x33];
        }

        /// <summary>06:9F9B. State bit $10 attaches player height to the ball.</summary>
        public static void AttachHeight(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if ((ram[0x486 + x] & 0x10) == 0) return;
            ram[0x130 + x] = 0;
            int offset = (ram[0x465] & 0x7F) == 0x12 ? 2 : 0;
            int height = Word(ram, 0x392, 0x3A5) + TableWord(rom, 0x9FD6 + offset);
            ram[0x386 + x] = unchecked((byte)height);
            ram[0x399 + x] = unchecked((byte)(height >> 8));
            ram[0x42E + x] = ram[0x420 + x] = ram[0x44A + x] = ram[0x43C + x] = 0;
        }

        /// <summary>07:CDCB. Chooses gravity/vertical velocity before integration.</summary>
        public static void PrepareHeight(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (ram[0x399 + x] < 0x80 && (ram[0x399 + x] | ram[0x386 + x]) != 0)
            {
                ram[0x43C + x] = 0x80; ram[0x44A + x] = 0;
                return;
            }
            if (ram[0x130 + x] < 2)
            {
                ram[0x373 + x] = ram[0x386 + x] = ram[0x399 + x] = 0;
                return;
            }
            int index;
            if ((ram[0x5C] & 0x40) != 0) index = 12;
            else
            {
                int selector = ((ram[0x459 + x] << 1) & 0xFF) + (ram[0x130 + x] & 1);
                byte value = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xCE40 + selector)));
                if (value >= 0x80) { ram[0x420 + x] = ram[0x42E + x] = 0; return; }
                index = (value << 1) & 0xFF;
            }
            ram[0x420 + x] = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xCE30 + index)));
            ram[0x42E + x] = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xCE31 + index)));
            if (ram[0x42E + x] < 0x80 && ram[0x399 + x] < 0x80)
                ram[0x420 + x] = ram[0x42E + x] = 0;
        }

        /// <summary>06:9D29. XORs, rather than assigns, the animation's horizontal flip.</summary>
        public static void FlipAnimation(Span<byte> ram, int objectIndex)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            int state = ram[0x486 + x];
            int flip = ram[0x4A3 + x] & 0x80;
            if ((state & 0x40) != 0 && (state >= 0x80 || (state & 8) == 0) &&
                (ram[0x465] & 0x7F) == 9)
                flip = ((Word(ram, 0x320, 0x333) - Word(ram, 0x314 + x, 0x327 + x)) & 0x8000) != 0 ? 0x80 : 0;
            ram[0x74 + x] ^= (byte)flip;
        }

        private static int Word(Span<byte> ram, int low, int high) => ram[low] | ram[high] << 8;
        private static void Set(Span<byte> ram, int low, int value)
        {
            ram[low] = unchecked((byte)value); ram[low + 1] = unchecked((byte)(value >> 8));
        }
        private static int TableWord(ClassicPrgRom rom, int address) =>
            rom.ReadWord(ClassicRomAddress.Source(6, (ushort)address));
    }
}
