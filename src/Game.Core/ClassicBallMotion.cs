using System;

namespace Kunio.Game.Core
{
    /// <summary>Literal bank-06 ball launch/flight helpers. No targeting, collision search or match scheduler.</summary>
    public static class ClassicBallMotion
    {
        /// <summary>06:9CC9.</summary>
        public static void Stop(Span<byte> ram, int objectIndex)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            ram[0x3E8 + x] = ram[0x3F6 + x] = ram[0x404 + x] = ram[0x412 + x] =
                ram[0x420 + x] = ram[0x42E + x] = ram[0x43C + x] = ram[0x44A + x] = 0;
        }

        /// <summary>06:9856: clear ball power, action timer and super subtype; mark no super.</summary>
        public static void ResetPower(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x4F0] = ram[0x4C9] = ram[0x510] = 0;
            ram[0x50F] = 0x80;
            ClassicStepState.CurrentPasses?.Reset();                      // E17.c: the hack's 9856 also clears $078F
        }

        /// <summary>06:9475. The original clamps positive remaining power up to ten.</summary>
        public static void DecayPower(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            if ((ram[0x510] | ram[0x50F]) == 0 || (ram[0x300] & 3) != 0) return;
            int power = ram[0x4F0] - 1;
            ram[0x4F0] = (byte)(power < 0 ? 0 : power < 10 ? 10 : power);
        }

        /// <summary>06:949C..94BE. Profile indexing wraps as an 8-bit ASL twice.</summary>
        public static void SetVerticalProfile(Span<byte> ram, int objectIndex, byte profile, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int index = ((profile << 2) + (ram[0x50D] >= 0x80 ? 2 : 0)) & 0xFF;
            ram[0x420 + objectIndex] = Read(rom, 0x94BF + index);
            ram[0x42E + objectIndex] = Read(rom, 0x94C0 + index);
            ram[0x43C + objectIndex] = Read(rom, 0x94D7);
            ram[0x44A + objectIndex] = Read(rom, 0x94D8);
        }

        /// <summary>06:9867. Multiplies scratch $2C/$2D by signed vectors, retaining 24-bit intermediates.</summary>
        public static void ScalePlanarVelocity(Span<byte> ram, int objectIndex)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            ram[0x1D] = ram[0x2F] >= 0x80 ? (byte)0xFF : (byte)0;
            ram[0x1E] = ram[0x31] >= 0x80 ? (byte)0xFF : (byte)0;
            ram[0x1F] = ram[0x20] = 0;
            ram[0x3E8 + x] = ram[0x3F6 + x] = ram[0x404 + x] = ram[0x412 + x] = 0;
            while (Word(ram, 0x2C) != 0)
            {
                int factor = Word(ram, 0x2C);
                Set(ram, 0x2C, factor >> 1);
                if ((factor & 1) != 0)
                {
                    int vx = ram[0x1F] | ram[0x3E8 + x] << 8 | ram[0x3F6 + x] << 16;
                    vx = (vx + Word(ram, 0x2E) + (ram[0x1D] << 16)) & 0xFFFFFF;
                    ram[0x1F] = (byte)vx; ram[0x3E8 + x] = (byte)(vx >> 8); ram[0x3F6 + x] = (byte)(vx >> 16);
                    int vy = ram[0x20] | ram[0x404 + x] << 8 | ram[0x412 + x] << 16;
                    vy = (vy + Word(ram, 0x30) + (ram[0x1E] << 16)) & 0xFFFFFF;
                    ram[0x20] = (byte)vy; ram[0x404 + x] = (byte)(vy >> 8); ram[0x412 + x] = (byte)(vy >> 16);
                }
                int sx = (Word(ram, 0x2E) | ram[0x1D] << 16) << 1;
                Set(ram, 0x2E, sx); ram[0x1D] = (byte)(sx >> 16);
                int sy = (Word(ram, 0x30) | ram[0x1E] << 16) << 1;
                Set(ram, 0x30, sy); ram[0x1E] = (byte)(sy >> 16);
            }
        }

        /// <summary>06:A47D. Chooses the pass multiplier, including low-byte-only distance addition.</summary>
        public static void SelectPassProfile(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            Set(ram, 0x34, Word(ram, 0x38) >> 4);
            Set(ram, 0x36, Word(ram, 0x3A) >> 4);
            int sum = (ram[0x34] + ram[0x36]) & 0xFF;
            int index = (sum < 14 ? sum : 14) & 14;
            if (index < 5 && ram[0x492] < 0x80 && (ram[0x386 + objectIndex] == 0 || ram[0x386 + objectIndex] >= 0x80))
                index = 0x10;
            ram[0x2B] = (byte)index;
            ram[0x2C] = Read(rom, 0xA4C6 + index); ram[0x2D] = Read(rom, 0xA4C7 + index);
        }

        /// <summary>06:A4D8. Derives vertical launch velocity from the selected planar axis.</summary>
        public static void SetPassVerticalVelocity(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (ram[0x2B] == 0x10) { ram[0x420 + x] = ram[0x42E + x] = 0; return; }
            int vx = ram[0x3E8 + x] | ram[0x3F6 + x] << 8;
            int vy = ram[0x404 + x] | ram[0x412 + x] << 8;
            if ((vx & 0x8000) != 0) vx = (-vx) & 0xFFFF;
            if ((vy & 0x8000) != 0) vy = (-vy) & 0xFFFF;
            Set(ram, 0x2E, vx); Set(ram, 0x30, vy);
            ram[0x1C] = 0;
            int axis = vy >= vx ? 2 : 0;
            Set(ram, 0x2C, Word(ram, 0x2E + axis));
            ram[0x1D] = ram[0x38 + axis]; ram[0x1E] = ram[0x39 + axis];
            ClassicUnsignedMath.Divide24By16(ram);
            Set(ram, 0x2C, (ram[0x1C] << 8) >> 2);
            Set(ram, 0x2E, Word(ram, 0x2C));
            ram[0x420 + x] = ram[0x2C];
            int high = ram[0x2D], maximum = Read(rom, 0xA5A6);
            if (high >= maximum) { ram[0x420 + x] = 0; high = maximum; }
            ram[0x42E + x] = (byte)high;
            ram[0x1C] = (byte)(ram[0x386 + x] >> 4);
            ram[0x42E + x] = unchecked((byte)(ram[0x42E + x] - ram[0x1C]));
            ram[0x43C + x] = 0x80; ram[0x44A + x] = 0;
        }

        /// <summary>06:98D3. Original wrapped countdown prediction; bounded guard rejects nonterminating states.</summary>
        public static void PredictFlightTimer(Span<byte> ram, int objectIndex)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, velocity = ram[0x420 + x] | ram[0x42E + x] << 8;
            if (velocity == 0) return;
            Set(ram, 0x2E, velocity); Set(ram, 0x2C, velocity << 2);
            ram[0x524] = ram[0x2D];
            Set(ram, 0x30, ram[0x373 + x] | ram[0x386 + x] << 8);
            for (int i = 0; i < 65536; i++)
            {
                if (ram[0x31] == 0 || ram[0x31] >= 0x80) return;
                ram[0x524] = unchecked((byte)(ram[0x524] + 1));
                Set(ram, 0x30, Word(ram, 0x30) - Word(ram, 0x2E));
                Set(ram, 0x2E, Word(ram, 0x2E) + (ram[0x43C + x] | ram[0x44A + x] << 8));
            }
            throw new InvalidOperationException("Original flight timer loop did not terminate within 65536 iterations.");
        }

        /// <summary>
        /// 06:9609, ball object step. While the electric-ball timer $0525 runs: in field state
        /// $5C bit 6 it is cleared; otherwise the wet-ball timer $050D is cleared and on odd step
        /// counts ($0300 bit 0) the timer decrements and animation $74+X becomes 7 | direction.
        /// Afterwards an animation number 7 (low 7 bits) is replaced by 3 | direction.
        /// 06:9642 (<see cref="AnimateRoll"/>) is a separate entry, not reached from here.
        /// </summary>
        public static void UpdateElectricTimer(Span<byte> ram, int objectIndex)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (ram[0x525] != 0)
            {
                if ((ram[0x5C] & 0x40) != 0) ram[0x525] = 0;
                else
                {
                    ram[0x50D] = 0;
                    if ((ram[0x300] & 0x01) != 0)
                    {
                        ram[0x525]--;
                        ram[0x74 + x] = (byte)(0x07 | ram[0x4A3 + x]);
                        return;
                    }
                }
            }

            if ((ram[0x74 + x] & 0x7F) != 0x07) return;
            ram[0x74 + x] = (byte)(0x03 | ram[0x4A3 + x]);
        }

        /// <summary>06:9642. Uses absolute velocity high bytes, not total vector magnitude.</summary>
        public static void AnimateRoll(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            ram[0x1D] = ram[0x4A3 + x]; ram[0x74 + x] = (byte)(ram[0x94 + x] & 3);
            int vx = ram[0x3E8 + x] | ram[0x3F6 + x] << 8;
            int vy = ram[0x404 + x] | ram[0x412 + x] << 8;
            if ((vx | vy | ram[0x420 + x] | ram[0x42E + x]) != 0)
            {
                ram[0x1D] = (byte)((ram[0x3F6 + x] & 0x80) ^ 0x80);
                if ((vx & 0x8000) != 0) vx = (-vx) & 0xFFFF;
                if ((vy & 0x8000) != 0) vy = (-vy) & 0xFFFF;
                ram[0x1C] = (byte)(vx >> 8);
                int speed = ((vy >> 8) + ram[0x1C]) & 0xFF;
                int index = 0;
                while (speed < Read(rom, 0x96D0 + index))
                    if (++index >= 256) throw new InvalidOperationException("Ball animation threshold lookup did not terminate.");
                ram[0x87 + x] = unchecked((byte)(ram[0x87 + x] + 1));
                if (ram[0x87 + x] >= Read(rom, 0x96D5 + index))
                {
                    ram[0x87 + x] = 0;
                    ram[0x94 + x] = (byte)(((ram[0x94 + x] & 3) + 1) & 3);
                    ram[0x74 + x] = ram[0x94 + x];
                }
            }
            ram[0x74 + x] |= ram[0x1D];
        }

        private static byte Read(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));
        private static int Word(Span<byte> ram, int low) => ram[low] | ram[low + 1] << 8;
        private static void Set(Span<byte> ram, int low, int value)
        { ram[low] = unchecked((byte)value); ram[low + 1] = unchecked((byte)(value >> 8)); }
    }
}
