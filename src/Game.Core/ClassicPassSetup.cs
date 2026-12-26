using System;

namespace Kunio.Game.Core
{
    /// <summary>06:A2FA..A41A: pass target selection and original launch arithmetic.</summary>
    public static class ClassicPassSetup
    {
        public static void Initialize(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, owner = ram[0x4D6], team = owner & 1;
            // E17.c: in the new modes the T358 hack's passes (Flow.T358Passes).
            var passes = ClassicStepState.CurrentPasses;
            bool fallback = false;
            if (passes?.Human(ram, owner) ?? ram[0x650 + owner] < 0x80)
            {
                if (passes == null || !passes.SetPiece)                       // 0D:A302: while $072C runs the stored command stays
                {
                    int angle = ram[0x4B0 + owner];
                    if (angle == 0xFF) angle = ram[0x4A3 + owner] | 0x40;
                    ram[0x4B0 + x] = (byte)(angle & 0xE0);
                    ram[0x67E + team] = ram[0x4B0 + x];
                }
                fallback = (ram[0x57] & 0x20) != 0;
            }
            int target = 0xFF;
            if (!fallback)
            {
                int command = ram[0x67E + team];
                if ((command & 0x10) != 0) target = command & 0x0F;
                else
                {
                    ram[0x28] = (byte)(team | 0x0A); ram[0x29] = 2;
                    ram[0x2B] = 0x20; ram[0x2A] = (byte)(command & 0xE0);
                    target = ClassicTargetGeometry.FindTarget(ram, x, (byte)team, rom);
                    passes?.Searched(target);
                    fallback = target == 0xFF;
                }
            }
            if (x == 12 && ClassicStepState.Current is { } state && state.Passes.RestartCall != 0)
            {
                target = Flow.RestartCalls.Target(ram, state, owner, target);
                passes?.Searched(target);
                fallback = target == 0xFF;
            }
            byte incomingY;
            if (fallback)
            {
                int index = (((ram[0x67E + team] & 0xE0) >> 1) | ram[0x4A3 + x]) >> 2;
                Set(ram, 0x2E, (ram[0x314 + x] | ram[0x327 + x] << 8) + Signed(TableWord(rom, 0xA41B + index)));
                Set(ram, 0x30, (ram[0x34D + x] | ram[0x360 + x] << 8) + Signed(TableWord(rom, 0xA41D + index)));
                incomingY = (byte)index;
            }
            else
            {
                ram[0x668 + target] = 0x22;
                Set(ram, 0x2E, ram[0x314 + target] | ram[0x327 + target] << 8);
                Set(ram, 0x30, ram[0x34D + target] | ram[0x360 + target] << 8);
                incomingY = (byte)target;
                if (ram[0x6FC] >= 0x80 && (ram[0x486 + target] & 8) != 0)
                {
                    incomingY = (byte)team;
                    if (Read(rom, 0xA45B + team) != ram[0x2F])
                    {
                        int delta = ((ram[0x314 + x] | ram[0x327 + x] << 8) - Word(ram, 0x2E)) & 0xFFFF;
                        ram[0x1C] = (byte)delta;
                        if ((delta >> 8) == 0 || (delta >> 8) == 0xFF)
                        {
                            if ((delta >> 8) == 0xFF) ram[0x1C] = unchecked((byte)-ram[0x1C]);
                            int magnitude = ram[0x1C] >= 0x80 ? 0x7F : ram[0x1C];
                            int index = ((magnitude >> 2) & 0xFC) + team * 2;
                            incomingY = (byte)index;
                            Set(ram, 0x2E, Word(ram, 0x2E) + TableWord(rom, 0xA45D + index));
                        }
                    }
                }
            }
            ram[0x4B0 + x] = ClassicTargetGeometry.DirectionToPoint(ram, x, incomingY, rom);
            if (passes != null) passes.Profile(ram, x, rom);
            else ClassicBallMotion.SelectPassProfile(ram, x, rom);
            ClassicBallMotion.ScalePlanarVelocity(ram, x);
            // E42.o: 00:BB13 puts the centre restart in sub-screen 1 with $5C bit 0
            // (04:B850), unlike a free kick ($20). Keep the selected target and planar
            // speed. Profile $10 makes 06:A4D8 and 06:8E8F take the existing rolling path.
            if ((passes != null || ClassicStepState.Current?.ClassicCareerGroundPass == true) &&
                x == 12 && ram[0x59] == 1 && (ram[0x5C] & 1) != 0 && (ram[0x57] & 0x20) == 0)
                ram[0x2B] = 0x10;
            ClassicBallMotion.SetPassVerticalVelocity(ram, x, rom);
            if (ram[0x2B] != 0x10) ClassicBallMotion.PredictFlightTimer(ram, x);
        }

        private static byte Read(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));
        private static int TableWord(ClassicPrgRom rom, int address) => Read(rom, address) | Read(rom, address + 1) << 8;
        private static int Signed(int word) => word >= 0x8000 ? word - 0x10000 : word;
        private static int Word(Span<byte> ram, int low) => ram[low] | ram[low + 1] << 8;
        private static void Set(Span<byte> ram, int low, int value)
        { ram[low] = unchecked((byte)value); ram[low + 1] = unchecked((byte)(value >> 8)); }
    }
}
