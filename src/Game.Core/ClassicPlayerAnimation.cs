using System;

namespace Kunio.Game.Core
{
    /// <summary>06:A1F7 subtype selection and animation scripts for player movements 01/20/09/0A.</summary>
    public static class ClassicPlayerAnimation
    {
        public static void SelectSubtype(Span<byte> ram, int objectIndex, byte variant, byte incomingY, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, kind = variant & 3;
            ram[0x44] = incomingY;
            int target = rom.ReadWord(ClassicRomAddress.Source(6, (ushort)(0xA1FE + kind * 2)));
            ram[0x0C] = unchecked((byte)target); ram[0x0D] = (byte)(target >> 8);
            if (kind == 1)
            {
                if (ram[0x4B0 + x] != 0xFF) AssignSubtype(ram, x, Read(rom, 0xA287 + (ram[0x4B0 + x] >> 5)));
                return;
            }
            if (kind == 2)
            {
                int y = (ram[0x486 + x] & 0x20) != 0 ? 3 : incomingY;
                int difference = (Word(ram, 0x392, 0x3A5) - Word(ram, 0x386 + x, 0x399 + x)) & 0xFFFF;
                ram[0x1C] = unchecked((byte)difference);
                if ((difference & 0x8000) != 0 || ram[0x1C] >= Read(rom, 0xA2CD + y)) return;
                ram[0x46C + x] = unchecked((byte)(ram[0x46C + x] + 1));
                int side = ((Word(ram, 0x314 + x, 0x327 + x) - Word(ram, 0x320, 0x333)) & 0xFFFF) >> 8;
                if (((side ^ ram[0x4A3 + x]) & 0x80) == 0)
                    ram[0x46C + x] = unchecked((byte)(ram[0x46C + x] + 1));
                return;
            }
            int script = ram[0x5C];
            bool scriptContext = (script & 0x40) != 0 && (script & 0x20) == 0 &&
                ((script & 0x0F) == 0 ? ram[0x559] != 0 : (script & 2) != 0);
            if (scriptContext)
            {
                int team = x & 1;
                if ((ram[0x52A + team] & 1) != 0) { AssignSubtype(ram, x, 4); return; }
                if ((ram[0x52C + team] & 0x0F) != 0x0F)
                { AssignSubtype(ram, x, Read(rom, 0xA242 + (x >> 1))); return; }
            }
            if (x >= 10 && ram[0x67C + x] < 0x80 && (script & 0x40) == 0)
            { AssignSubtype(ram, x, 1); return; }
            int state = ram[0x486 + x] & 0x11;
            AssignSubtype(ram, x, state == 0 ? 0 : (state & 1) != 0 ? 2 : 3);
        }

        /// <summary>
        /// 06:A5A7 -> 07:CEBD, restricted to movement 01/20 animation streams.
        /// Other script commands require their own gameplay/audio consumers.
        /// </summary>
        public static void AdvanceIdleOrMove(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int movement = ram[0x459 + objectIndex] & 0x7F;
            if (movement != 1 && movement != 0x20) throw new NotSupportedException("Only idle/move animation streams are supported by this entry.");
            Advance(ram, objectIndex, rom);
        }

        /// <summary>06:A5A7 for player actions 09/0A, including their F0/F1 effects.</summary>
        public static void AdvanceBallAction(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int movement = ram[0x459 + objectIndex] & 0x7F;
            if (movement != 9 && movement != 0x0A) throw new NotSupportedException("Only player action streams 09/0A are supported by this entry.");
            Advance(ram, objectIndex, rom);
        }

        private static void Advance(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            for (int i = 0; i < 4; i++) ram[0x30 + i] = Read(rom, 0xA5C2 + i);
            int pointer = ReadWord(rom, Word(ram, 0x30, 0x31) + ((ram[0x459 + x] << 1) & 0xFF));
            Set(ram, 0x2C, pointer); Set(ram, 0x2E, pointer);
            if (Read(rom, pointer) == 0xFD)
            {
                int subtypeOffset = (ram[0x46C + x] << 1) & 0xFF;
                ram[0x2C] = Read(rom, pointer + ((subtypeOffset + 1) & 0xFF));
                ram[0x2D] = Read(rom, pointer + ((subtypeOffset + 2) & 0xFF));
            }
            pointer = Word(ram, 0x2C, 0x2D);
            for (int iterations = 0; iterations < 1024; iterations++)
            {
                int y = (ram[0x94 + x] << 1) & 0xFF;
                byte duration = Read(rom, pointer + y);
                if (duration == 0xF0)
                {
                    if ((ram[0x486 + x] & 0x40) != 0)
                        ram[0x485] = Read(rom, pointer + ((y + 1) & 0xFF));
                    ram[0x94 + x] = unchecked((byte)(ram[0x94 + x] + 1));
                    continue;
                }
                if (duration == 0xF1)
                {
                    ClassicSoundEffects.Request(ram, Read(rom, pointer + ((y + 1) & 0xFF)), rom);
                    ram[0x94 + x] = unchecked((byte)(ram[0x94 + x] + 1));
                    continue;
                }
                if (duration == 0)
                { ram[0x74 + x] = Read(rom, pointer + ((y + 1) & 0xFF)); return; }
                if (duration == 0xFE)
                { ram[0x94 + x] = ram[0x87 + x] = 0; continue; }
                if (duration == 0xFF)
                {
                    ram[0x44] = (byte)y;
                    EndMovement(ram, x, rom);
                    ram[0x74 + x] = Read(rom, pointer + ((ram[0x44] - 1) & 0xFF));
                    return;
                }
                if (duration >= 0xF0) throw new NotSupportedException($"Animation command ${duration:X2} is outside the idle/move subset.");
                ram[0x1C] = duration;
                ram[0x87 + x] = unchecked((byte)(ram[0x87 + x] + 1));
                if (ram[0x87 + x] <= duration)
                { ram[0x74 + x] = Read(rom, pointer + ((y + 1) & 0xFF)); return; }
                ram[0x94 + x] = unchecked((byte)(ram[0x94 + x] + 1));
                ram[0x87 + x] = 0;
            }
            throw new InvalidOperationException("Animation stream did not reach a frame in 1024 commands.");
        }

        private static void EndMovement(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int value = Read(rom, 0x8BD5 + (ram[0x459 + x] & 0x7F));
            if (value >= 0x80)
            {
                int index;
                if (value == 0x80)
                    index = (ram[0x486 + x] & 0x10) != 0 || ram[0x399 + x] >= 0x80 || ram[0x386 + x] == 0 ? 0 : 1;
                else if (value == 0x81) index = (ram[0x486 + x] & 8) == 0 ? 2 : 3;
                else index = (value == 0x82 ? 4 : 6) + ((ram[0x486 + x] & 0x40) == 0 ? 0 : 1);
                value = Read(rom, 0x8BCD + index);
            }
            ram[0x459 + x] = (byte)value;
            ram[0x94 + x] = ram[0x87 + x] = ram[0x46C + x] = 0;
        }

        private static void AssignSubtype(Span<byte> ram, int x, int value)
        { if (value < 0x80) ram[0x46C + x] = (byte)value; }
        private static int Word(Span<byte> ram, int low, int high) => ram[low] | ram[high] << 8;
        private static void Set(Span<byte> ram, int low, int word)
        { ram[low] = unchecked((byte)word); ram[low + 1] = unchecked((byte)(word >> 8)); }
        private static byte Read(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(address >= 0xC000 ? 7 : 6, (ushort)address));
        private static int ReadWord(ClassicPrgRom rom, int address) => Read(rom, address) | Read(rom, address + 1) << 8;
    }
}
