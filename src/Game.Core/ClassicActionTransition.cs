using System;

namespace Kunio.Game.Core
{
    /// <summary>Literal player/ball action and state transitions. Not a match step or action handler.</summary>
    public static class ClassicActionTransition
    {
        /// <summary>06:AB0B..AB51, including the weather/surface prefix before AB2A.</summary>
        public static void ApplyBallRequestWithWeather(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            Validate(ram, objectIndex);
            if ((ram[0x466] & 0x7F) == 1)
            {
                // 06:9856 resets power/super state independently of request acceptance.
                ram[0x4F0] = ram[0x4C9] = ram[0x510] = 0;
                ram[0x50F] = 0x80;
                ClassicStepState.CurrentPasses?.Reset();                  // E17.c: the hack's 9856 also clears $078F
                if (ram[0x492] < 0x80 && ram[0x130 + objectIndex] > 0 && ram[0x130 + objectIndex] < 3)
                    ram[0x525] = 0xFF;
            }
            ApplyBallRequest(ram, objectIndex, rom);
        }

        /// <summary>06:AB52..ABB2: reconstruct ball state and propagate owner/team possession flags.</summary>
        public static void UpdateBallState(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            Validate(ram, objectIndex);
            ram[0x52A] &= 0x7F; ram[0x52B] &= 0x7F;
            ram[0x1C] = (byte)(ram[0x399 + objectIndex] >= 0x80 ? 0x20 : 0);
            int movement = ram[0x459 + objectIndex] & 0x7F;
            ram[0x492] = (byte)(Read(rom, 0xAC4D + movement) | ram[0x1C]);
            int owner = ram[0x4D6];
            if ((ram[0x492] & 0x40) != 0)
            {
                ram[0x486 + owner] |= 0x40;
                ram[0x492] |= (byte)(ram[0x486 + owner] & 0x80);
                ram[0x52A + (owner & 1)] |= 0x80;
            }
            if ((ram[0x492] & 0x10) != 0) ram[0x486 + owner] |= 0x10;
        }

        /// <summary>
        /// 06:AB2A..AB51: consumes $0485 using the fixed ball-state nibble
        /// and AC4D priorities. Distinct from AA14's generic ball rules;
        /// the AB0B weather/surface prefix is not included here.
        /// </summary>
        public static void ApplyBallRequest(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            Validate(ram, objectIndex);
            int request = ram[0x485];
            if (request >= 0x80) return;
            ram[0x1C] = (byte)(Read(rom, 0xAC4D + request) & 0x0F);
            if ((ram[0x492] & 0x0F) <= ram[0x1C]) ram[0x459 + objectIndex] = (byte)request;
            ram[0x485] = 0xFF;
        }

        public static void ApplyPending(Span<byte> ram, int objectIndex, ClassicPrgRom rom, bool ballRules = false)
        {
            Validate(ram, objectIndex);
            int x = objectIndex;
            int table = SetTable(ram, rom, ballRules);
            if ((ram[0x466] & 0x7F) == 1 && ram[0x486 + x] < 0x80 &&
                (ram[0x4F1 + x] & 1) == 0 && ram[0x130 + x] > 0 && ram[0x130 + x] < 3)
                ram[0x479 + x] = 6;
            int action = ram[0x479 + x];
            if (action >= 0x80 || ram[0x459 + x] < 0x80) return;
            int state = ram[0x486 + x];
            byte flags = Read(rom, table + ((action << 1) & 0xFF));
            bool rejected = ((state & 0x40) == 0 && (flags & 0x40) != 0) ||
                ((state & 0x20) != 0 && (flags & 0x20) == 0) ||
                ((state & 0x80) != 0 && (flags & 0x80) == 0);
            if (!rejected)
            {
                int currentPriority = Read(rom, table + ((ram[0x459 + x] << 1) & 0xFF) + 1);
                if (currentPriority == 0)
                {
                    if ((ram[0x459 + x] & 0x7F) != action) ram[0x459 + x] = (byte)action;
                }
                else
                {
                    ram[0x1C] = (byte)currentPriority;
                    int nextPriority = Read(rom, table + (action << 1) + 1);
                    if (nextPriority > currentPriority && (ram[0x459 + x] & 0x7F) != action)
                        ram[0x459 + x] = (byte)action;
                }
            }
            ram[0x479 + x] = 0xFF;
        }

        public static void UpdateState(Span<byte> ram, int objectIndex, ClassicPrgRom rom, bool ballRules = false)
        {
            Validate(ram, objectIndex);
            int x = objectIndex;
            int table = SetTable(ram, rom, ballRules);
            ram[0x1C] = (byte)(ram[0x399 + x] >= 0x80 && ram[0x386 + x] < 0xF8 ? 0x20 : 0);
            ram[0x1D] = (byte)(ram[0x486 + x] & 8);
            byte flags = Read(rom, table + ((ram[0x459 + x] << 1) & 0xFF));
            ram[0x1D] = (byte)((((flags & 4) << 1) & ram[0x1D]) ^ ram[0x1D]);
            ram[0x486 + x] = (byte)((flags & 0x89) | ram[0x1C] | ram[0x1D]);
        }

        /// <summary>06:802D through indirect JMP, without executing the selected handler.</summary>
        public static ushort ResolveHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            Validate(ram, objectIndex);
            int address = 0x803F + ((ram[0x459 + objectIndex] << 1) & 0xFF);
            ram[0x2C] = Read(rom, address);
            ram[0x2D] = Read(rom, address + 1);
            return (ushort)(ram[0x2C] | ram[0x2D] << 8);
        }

        /// <summary>06:9927: mark initialization and reset the three animation counters.</summary>
        public static void InitializeMovement(Span<byte> ram, int objectIndex, byte movement)
        {
            Validate(ram, objectIndex);
            ram[0x459 + objectIndex] = (byte)(movement | 0x80);
            ram[0x87 + objectIndex] = 0;
            ram[0x94 + objectIndex] = 0;
            ram[0x46C + objectIndex] = 0;
        }

        private static int SetTable(Span<byte> ram, ClassicPrgRom rom, bool ball)
        {
            int address = ball ? 0xAC67 : 0xAC65;
            ram[0x2C] = Read(rom, address);
            ram[0x2D] = Read(rom, address + 1);
            return ram[0x2C] | ram[0x2D] << 8;
        }

        private static byte Read(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));

        internal static void Validate(Span<byte> ram, int x)
        {
            if (ram.Length != 0x800) throw new ArgumentException("Classic RAM must contain 2048 bytes.", nameof(ram));
            if ((uint)x > 12) throw new ArgumentOutOfRangeException(nameof(x));
        }
    }
}
