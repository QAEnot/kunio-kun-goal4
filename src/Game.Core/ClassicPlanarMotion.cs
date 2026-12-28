using System;

namespace Kunio.Game.Core
{
    /// <summary>Literal planar movement helpers from source bank 06; no collision or action scheduling.</summary>
    public static class ClassicPlanarMotion
    {
        /// <summary>06:994C: choose speed profile, then execute the 99F3 shift/add vector calculation.</summary>
        public static void SetVelocity(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            int row;
            if ((ram[0x459 + x] & 0x7F) != 0x21)
            {
                // The ROM uses LDA #$1D / BEQ and LDA #$20 / BEQ here, not CMP.
                // Neither branch is taken, so every non-$21 movement reaches row 7.
                row = 7;
            }
            else if ((ram[0x486 + x] & 0x11) != 0)
                row = (ram[0x486 + x] & 0x10) != 0 ? 5 : 6;
            else
                row = ram[0x4D7 + x] >= 0x80 ? 0 : ram[0x130 + x] & 3;
            ram[0x1D] = (byte)row;
            ram[0x1E] = (byte)(ram[0x4D7 + x] & 3);
            ram[0x1C] = Read(rom, 0x99BC + (row << 2) + ram[0x1E]);
            if (row < 5 && Flow.T358Bots.ForSide(x & 1) == Flow.BotSpeed.R5 && ram[0x650 + x] >= 0x80)
            {
                // R5 0C:99A6, 3D:7540. Y remains the character index. SBC inherits
                // carry from CMP #6, or CPX against the taker on a set piece.
                if (ram[0x59] == 6 && x == ram[0x4D6]) ram[0x1C] = 0x40;
                else
                {
                    int borrow = (ram[0x59] == 6 ? x < ram[0x4D6] : ram[0x59] < 6) ? 1 : 0;
                    ram[0x1C] = unchecked((byte)(ram[0x1C] - Read(rom, 0x99E0 + ram[0x1E]) - borrow));
                }
            }
            else if (row < 5)
            {
                int penalty = ram[0x1E] + (ram[0x50D] >= 0x80 ? 4 : 0);
                ram[0x1C] = unchecked((byte)(ram[0x1C] - Read(rom, 0x99E0 + penalty)));
            }
            CalculateVector(ram, x, rom);
        }

        /// <summary>06:99EB, caller-supplied profile byte.</summary>
        public static void SetProfileVelocity(Span<byte> ram, int objectIndex, byte profile, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            ram[0x1C] = (byte)((profile & 0x0F) << 4);
            CalculateVector(ram, objectIndex, rom);
        }

        private static void CalculateVector(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int offset = (ram[0x496 + x] & 0xE0) >> 3;
            for (int i = 0; i < 4; i++) ram[0x2C + i] = Read(rom, 0x9A57 + offset + i);
            int boost = Flow.T358Bots.VectorBoost(ram, x, Flow.T358Bots.ForSide(x & 1));    // E28.a: T358's 16:9C20 for bots, not in the ROM
            if (boost != 0)
            {
                Flow.T358Bots.Boost(ram, 0x2C, boost);
                Flow.T358Bots.Boost(ram, 0x2E, boost);
            }
            SetWord(ram, 0x3E8 + x, 0x3F6 + x, 0);
            SetWord(ram, 0x404 + x, 0x412 + x, 0);
            do
            {
                bool carry = ram[0x1C] >= 0x80;
                ram[0x1C] = unchecked((byte)(ram[0x1C] << 1));
                if (carry)
                {
                    SetWord(ram, 0x3E8 + x, 0x3F6 + x,
                        Word(ram, 0x3E8 + x, 0x3F6 + x) + Word(ram, 0x2C, 0x2D));
                    SetWord(ram, 0x404 + x, 0x412 + x,
                        Word(ram, 0x404 + x, 0x412 + x) + Word(ram, 0x2E, 0x2F));
                }
                SetWord(ram, 0x2C, 0x2D, unchecked((short)Word(ram, 0x2C, 0x2D)) >> 1);
                SetWord(ram, 0x2E, 0x2F, unchecked((short)Word(ram, 0x2E, 0x2F)) >> 1);
            } while (ram[0x1C] != 0);
        }

        /// <summary>06:9A7A: signed, wrapping friction; zero on a result-sign change.</summary>
        public static void ApplyFriction(Span<byte> ram, int objectIndex, byte profile, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            int index = (profile & 7) << 2;
            if (ram[0x4D7 + x] < 0x80) index += ram[0x130 + x];
            index = (index << 1) & 0xFF;
            int amount = Read(rom, 0x9AFC + index) | Read(rom, 0x9AFD + index) << 8;
            FrictionAxis(ram, 0x3E8 + x, 0x3F6 + x, amount);
            FrictionAxis(ram, 0x404 + x, 0x412 + x, amount);
        }

        private static void FrictionAxis(Span<byte> ram, int low, int high, int amount)
        {
            int old = Word(ram, low, high);
            int next = (old >= 0x8000 ? old + amount : old - amount) & 0xFFFF;
            if (((old ^ next) & 0x8000) != 0) next = 0;
            SetWord(ram, low, high, next);
        }

        /// <summary>06:9CE4.</summary>
        public static void UpdateFacing(Span<byte> ram, int objectIndex)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int angle = ram[0x4B0 + objectIndex];
            if (angle != 0xFF && (angle & 0x7F) != 0) ram[0x4A3 + objectIndex] = (byte)(angle & 0x80);
        }

        /// <summary>06:9CF8.</summary>
        public static void UpdateAnimationFacing(Span<byte> ram, int objectIndex)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            if (ram[0x46C + objectIndex] != 1) UpdateFacing(ram, objectIndex);
            else ram[0x4A3 + objectIndex] = (byte)((ram[0x57] & 0x20) != 0 ? 0x80 : (objectIndex & 1) << 7);
        }

        /// <summary>06:9D19.</summary>
        public static void UpdateAngle(Span<byte> ram, int objectIndex)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            ram[0x496 + x] = ram[0x4B0 + x] == 0xFF ? (byte)(ram[0x4A3 + x] | 0x40) : ram[0x4B0 + x];
        }

        private static int Word(Span<byte> ram, int low, int high) => ram[low] | ram[high] << 8;
        private static void SetWord(Span<byte> ram, int low, int high, int value)
        {
            ram[low] = unchecked((byte)value);
            ram[high] = unchecked((byte)(value >> 8));
        }
        private static byte Read(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));
    }
}
