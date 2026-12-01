using System;

namespace Kunio.Game.Core
{
    /// <summary>Fixed-bank integer direction/vector and directional target search.</summary>
    public static class ClassicTargetGeometry
    {
        /// <summary>07:F67D. Loads an object's integer coordinates before F691.</summary>
        public static byte DirectionToObject(Span<byte> ram, int objectIndex, byte target, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            ram[0x2E] = ram[0x314 + target]; ram[0x2F] = ram[0x327 + target];
            ram[0x30] = ram[0x34D + target]; ram[0x31] = ram[0x360 + target];
            return DirectionToPoint(ram, objectIndex, target, rom);
        }

        /// <summary>07:F691. Returns the angle, and preserves the original vector/scratch side effects. The original's X is
        /// any byte: 03:A59B passes a stale list entry when no player of the team is free, and the reads stay in RAM.</summary>
        public static byte DirectionToPoint(Span<byte> ram, int objectIndex, byte incomingY, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if ((uint)objectIndex > 255) throw new ArgumentOutOfRangeException(nameof(objectIndex));
            int x = objectIndex;
            ram[0x1C] = 0;
            int dx = (Word(ram, 0x2E) - (ram[0x314 + x] | ram[0x327 + x] << 8)) & 0xFFFF;
            int dy = (Word(ram, 0x30) - (ram[0x34D + x] | ram[0x360 + x] << 8)) & 0xFFFF;
            Set(ram, 0x34, dx); Set(ram, 0x36, dy);
            int ax = dx >= 0x8000 ? (-dx) & 0xFFFF : dx;
            int ay = dy >= 0x8000 ? (-dy) & 0xFFFF : dy;
            Set(ram, 0x38, ax); Set(ram, 0x3A, ay);
            byte savedA = ram[0x2A], savedB = ram[0x2B];
            bool left = dx >= 0x8000, up = dy >= 0x8000;
            int angle;
            if (ax == ay)
            {
                Set(ram, 0x2E, left ? 0xFF4D : 0x00B3);
                Set(ram, 0x30, up ? 0xFF4D : 0x00B3);
                // F741 is LDA $69, rather than LDA #$69, in this quadrant.
                Set(ram, 0x32, !left && up ? 0x0100 | ram[0x69] : 0x0169);
                angle = left ? up ? 0xE0 : 0xA0 : up ? 0x20 : 0x60;
            }
            else
            {
                bool xMajor = ax > ay;
                int ratio = Ratio(ram, xMajor, incomingY, rom);
                if (left) Set(ram, 0x2E, -Word(ram, 0x2E));
                if (up) Set(ram, 0x30, -Word(ram, 0x30));
                if (!left && !up)
                {
                    if (xMajor) angle = ratio + 0x40;
                    else { ram[0x23] = (byte)ratio; angle = 0x80 - ratio; }
                }
                else if (!left) angle = xMajor ? 0x40 - ratio : ratio;
                else if (!up) angle = xMajor ? 0xC0 - ratio : ratio + 0x80;
                else angle = xMajor ? ratio + 0xC0 : -ratio;
            }
            ram[0x42] = unchecked((byte)angle);
            ram[0x2A] = savedA; ram[0x2B] = savedB;
            return ram[0x42];
        }

        /// <summary>07:F96A. Original angular-window search, including tie replacement and wrapped distance comparisons.</summary>
        public static byte FindTarget(Span<byte> ram, int objectIndex, byte first, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            ram[0x3C] = ram[0x3E] = 0xFF; ram[0x3D] = 0x7F;
            byte target = first;
            for (int budget = 0; budget < 256; budget++)
            {
                if (target != ram[0x4D6])
                {
                    byte angle = DirectionToObject(ram, objectIndex, target, rom);
                    int difference = (angle - ram[0x2A]) & 0xFF;
                    if (difference >= 0x80) difference = (-difference) & 0xFF;
                    if (difference <= ram[0x2B])
                    {
                        if (Word(ram, 0x38) < Word(ram, 0x3A)) Set(ram, 0x38, Word(ram, 0x3A));
                        ram[0x1C] = ram[0x38]; ram[0x1D] = ram[0x39]; ram[0x1E] = 0;
                        ram[0x26] = ram[0x32]; ram[0x27] = ram[0x33];
                        ClassicUnsignedMath.Multiply24By16(ram);
                        int distance = ram[0x21] | ram[0x22] << 8;
                        if (((Word(ram, 0x3C) - distance) & 0x8000) == 0)
                        { Set(ram, 0x3C, distance); ram[0x3E] = target; }
                    }
                }
                int next = (target + ram[0x29]) & 0xFF;
                if (next > ram[0x28]) return ram[0x3E];
                target = (byte)next;
            }
            throw new InvalidOperationException("Original target search did not terminate within 256 candidates.");
        }

        private static int Ratio(Span<byte> ram, bool xMajor, byte incomingY, ClassicPrgRom rom)
        {
            // F813/F86B: lower byte $1C is the zero set by F691.
            int numerator = Word(ram, xMajor ? 0x3A : 0x38);
            ram[0x1D] = (byte)numerator; ram[0x1E] = (byte)(numerator >> 8);
            Set(ram, 0x2C, Word(ram, xMajor ? 0x38 : 0x3A));
            ClassicUnsignedMath.Divide24By16(ram);
            int rounded = ram[0x1C] + 3;
            int index = (rounded > 255 ? 255 : rounded) >> 3;
            ram[0x2B] = incomingY;
            ram[0x2A] = Read(rom, 0xF8E7 + index);
            Set(ram, 0x2E, 0); Set(ram, 0x30, 0); ram[0x33] = 1;
            index = ram[0x2A];
            if (index != 0)
            {
                ram[xMajor ? 0x30 : 0x2E] = Read(rom, 0xF907 + index);
                ram[xMajor ? 0x2E : 0x30] = Read(rom, 0xF928 + index);
                ram[0x32] = Read(rom, 0xF949 + index);
            }
            else { ram[xMajor ? 0x2F : 0x31] = 1; ram[0x32] = 0; }
            return ram[0x2A];
        }
        private static byte Read(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
        private static int Word(Span<byte> ram, int low) => ram[low] | ram[low + 1] << 8;
        private static void Set(Span<byte> ram, int low, int value)
        { ram[low] = unchecked((byte)value); ram[low + 1] = unchecked((byte)(value >> 8)); }
    }
}
