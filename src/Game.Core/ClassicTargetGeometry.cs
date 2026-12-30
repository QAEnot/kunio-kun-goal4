using System;

namespace Kunio.Game.Core
{
    /// <summary>Fixed-bank integer direction/vector and directional target search.</summary>
    public static class ClassicTargetGeometry
    {
        /// <summary>07:F67D. Loads an object's integer coordinates before F691.</summary>
        public static byte DirectionToObject(Span<byte> ram, int objectIndex, byte target, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            var destination = cpu.Slot(target);
            cpu.Scratch.Write16(0x2E, destination.X);
            cpu.Scratch.Write16(0x30, destination.Y);
            return DirectionToPoint(ram, objectIndex, target, rom);
        }

        /// <summary>07:F691. Returns the angle, and preserves the original vector/scratch side effects. The original's X is
        /// any byte: 03:A59B passes a stale list entry when no player of the team is free, and the reads stay in RAM.</summary>
        public static byte DirectionToPoint(Span<byte> ram, int objectIndex, byte incomingY, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            ClassicRam.Validate(ram);
            if ((uint)objectIndex > 255) throw new ArgumentOutOfRangeException(nameof(objectIndex));
            var origin = cpu.Slot(objectIndex);
            scratch[0x1C] = 0;
            int dx = (scratch.Read16(0x2E) - origin.X) & 0xFFFF;
            int dy = (scratch.Read16(0x30) - origin.Y) & 0xFFFF;
            scratch.Write16(0x34, dx); scratch.Write16(0x36, dy);
            int ax = dx >= 0x8000 ? (-dx) & 0xFFFF : dx;
            int ay = dy >= 0x8000 ? (-dy) & 0xFFFF : dy;
            scratch.Write16(0x38, ax); scratch.Write16(0x3A, ay);
            byte savedA = scratch[0x2A], savedB = scratch[0x2B];
            bool left = dx >= 0x8000, up = dy >= 0x8000;
            int angle;
            if (ax == ay)
            {
                scratch.Write16(0x2E, left ? 0xFF4D : 0x00B3);
                scratch.Write16(0x30, up ? 0xFF4D : 0x00B3);
                // F741 is LDA $69, rather than LDA #$69, in this quadrant.
                scratch.Write16(0x32, !left && up ? 0x0100 | cpu.Slot(8).SpriteSet : 0x0169);
                angle = left ? up ? 0xE0 : 0xA0 : up ? 0x20 : 0x60;
            }
            else
            {
                bool xMajor = ax > ay;
                int ratio = Ratio(ram, xMajor, incomingY, rom);
                if (left) scratch.Write16(0x2E, -scratch.Read16(0x2E));
                if (up) scratch.Write16(0x30, -scratch.Read16(0x30));
                if (!left && !up)
                {
                    if (xMajor) angle = ratio + 0x40;
                    else { scratch[0x23] = (byte)ratio; angle = 0x80 - ratio; }
                }
                else if (!left) angle = xMajor ? 0x40 - ratio : ratio;
                else if (!up) angle = xMajor ? 0xC0 - ratio : ratio + 0x80;
                else angle = xMajor ? ratio + 0xC0 : -ratio;
            }
            scratch[0x42] = unchecked((byte)angle);
            scratch[0x2A] = savedA; scratch[0x2B] = savedB;
            return scratch[0x42];
        }

        /// <summary>07:F96A. Original angular-window search, including tie replacement and wrapped distance comparisons.</summary>
        public static byte FindTarget(Span<byte> ram, int objectIndex, byte first, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            ClassicActionTransition.Validate(ram, objectIndex);
            scratch[0x3C] = scratch[0x3E] = 0xFF; scratch[0x3D] = 0x7F;
            byte target = first;
            for (int budget = 0; budget < 256; budget++)
            {
                if (target != cpu.LastOwner)
                {
                    byte angle = DirectionToObject(ram, objectIndex, target, rom);
                    int difference = (angle - scratch[0x2A]) & 0xFF;
                    if (difference >= 0x80) difference = (-difference) & 0xFF;
                    if (difference <= scratch[0x2B])
                    {
                        if (scratch.Read16(0x38) < scratch.Read16(0x3A)) scratch.Write16(0x38, scratch.Read16(0x3A));
                        scratch[0x1C] = scratch[0x38]; scratch[0x1D] = scratch[0x39]; scratch[0x1E] = 0;
                        scratch[0x26] = scratch[0x32]; scratch[0x27] = scratch[0x33];
                        ClassicUnsignedMath.Multiply24By16(ram);
                        int distance = scratch[0x21] | scratch[0x22] << 8;
                        if (((scratch.Read16(0x3C) - distance) & 0x8000) == 0)
                        { scratch.Write16(0x3C, distance); scratch[0x3E] = target; }
                    }
                }
                int next = (target + scratch[0x29]) & 0xFF;
                if (next > scratch[0x28]) return scratch[0x3E];
                target = (byte)next;
            }
            throw new InvalidOperationException("Original target search did not terminate within 256 candidates.");
        }

        private static int Ratio(Span<byte> ram, bool xMajor, byte incomingY, ClassicPrgRom rom)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            // F813/F86B: lower byte $1C is the zero set by F691.
            int numerator = scratch.Read16(xMajor ? 0x3A : 0x38);
            scratch[0x1D] = (byte)numerator; scratch[0x1E] = (byte)(numerator >> 8);
            scratch.Write16(0x2C, scratch.Read16(xMajor ? 0x38 : 0x3A));
            ClassicUnsignedMath.Divide24By16(ram);
            int rounded = scratch[0x1C] + 3;
            int index = (rounded > 255 ? 255 : rounded) >> 3;
            scratch[0x2B] = incomingY;
            scratch[0x2A] = Read(rom, 0xF8E7 + index);
            scratch.Write16(0x2E, 0); scratch.Write16(0x30, 0); scratch[0x33] = 1;
            index = scratch[0x2A];
            if (index != 0)
            {
                scratch[xMajor ? 0x30 : 0x2E] = Read(rom, 0xF907 + index);
                scratch[xMajor ? 0x2E : 0x30] = Read(rom, 0xF928 + index);
                scratch[0x32] = Read(rom, 0xF949 + index);
            }
            else { scratch[xMajor ? 0x2F : 0x31] = 1; scratch[0x32] = 0; }
            return scratch[0x2A];
        }
        private static byte Read(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
    }
}
