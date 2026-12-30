using System;

namespace Kunio.Game.Core
{
    /// <summary>06:A2FA..A41A: pass target selection and original launch arithmetic.</summary>
    public static class ClassicPassSetup
    {
        public static void Initialize(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, owner = cpu.LastOwner, team = owner & 1;
            // E17.c: in the new modes the T358 hack's passes (Flow.T358Passes).
            var passes = ClassicStepState.CurrentPasses;
            bool fallback = false;
            if (passes?.Human(ram, owner) ?? cpu.Slot(owner).Control < 0x80)
            {
                if (passes == null || !passes.SetPiece)                       // 0D:A302: while $072C runs the stored command stays
                {
                    int angle = cpu.Slot(owner).NewAngle;
                    if (angle == 0xFF) angle = cpu.Slot(owner).Facing | 0x40;
                    cpu.Slot(x).NewAngle = (byte)(angle & 0xE0);
                    cpu.Team(team).Request = cpu.Slot(x).NewAngle;
                }
                fallback = (cpu.Mode & 0x20) != 0;
            }
            int target = 0xFF;
            if (!fallback)
            {
                int command = cpu.Team(team).Request;
                if ((command & 0x10) != 0) target = command & 0x0F;
                else
                {
                    cpu.Scratch[0x28] = (byte)(team | 0x0A); cpu.Scratch[0x29] = 2;
                    cpu.Scratch[0x2B] = 0x20; cpu.Scratch[0x2A] = (byte)(command & 0xE0);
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
                int index = (((cpu.Team(team).Request & 0xE0) >> 1) | cpu.Slot(x).Facing) >> 2;
                cpu.ScratchWord(0x2E).Write((cpu.Slot(x).X) + Signed(TableWord(rom, 0xA41B + index)));
                cpu.ScratchWord(0x30).Write((cpu.Slot(x).Y) + Signed(TableWord(rom, 0xA41D + index)));
                incomingY = (byte)index;
            }
            else
            {
                cpu.Slot(target).AiTimer = 0x22;
                cpu.ScratchWord(0x2E).Write(cpu.Slot(target).X);
                cpu.ScratchWord(0x30).Write(cpu.Slot(target).Y);
                incomingY = (byte)target;
                if (cpu.PassMode >= 0x80 && (cpu.Slot(target).StateFlags & 8) != 0)
                {
                    incomingY = (byte)team;
                    if (Read(rom, 0xA45B + team) != cpu.Scratch[0x2F])
                    {
                        int delta = ((cpu.Slot(x).X) - cpu.ScratchWord(0x2E).Value) & 0xFFFF;
                        cpu.Scratch[0x1C] = (byte)delta;
                        if ((delta >> 8) == 0 || (delta >> 8) == 0xFF)
                        {
                            if ((delta >> 8) == 0xFF) cpu.Scratch[0x1C] = unchecked((byte)-cpu.Scratch[0x1C]);
                            int magnitude = cpu.Scratch[0x1C] >= 0x80 ? 0x7F : cpu.Scratch[0x1C];
                            int index = ((magnitude >> 2) & 0xFC) + team * 2;
                            incomingY = (byte)index;
                            cpu.ScratchWord(0x2E).Write(cpu.ScratchWord(0x2E).Value + TableWord(rom, 0xA45D + index));
                        }
                    }
                }
            }
            cpu.Slot(x).NewAngle = ClassicTargetGeometry.DirectionToPoint(ram, x, incomingY, rom);
            if (passes != null) passes.Profile(ram, x, rom);
            else ClassicBallMotion.SelectPassProfile(ram, x, rom);
            ClassicBallMotion.ScalePlanarVelocity(ram, x);
            // E42.o: 00:BB13 puts the centre restart in sub-screen 1 with $5C bit 0
            // (04:B850), unlike a free kick ($20). Keep the selected target and planar
            // speed. Profile $10 makes 06:A4D8 and 06:8E8F take the existing rolling path.
            if ((passes != null || ClassicStepState.Current?.ClassicCareerGroundPass == true) &&
                x == 12 && cpu.Subscreen == 1 && (cpu.MatchFlags & 1) != 0 && (cpu.Mode & 0x20) == 0)
                cpu.Scratch[0x2B] = 0x10;
            ClassicBallMotion.SetPassVerticalVelocity(ram, x, rom);
            if (cpu.Scratch[0x2B] != 0x10) ClassicBallMotion.PredictFlightTimer(ram, x);
        }

        private static byte Read(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));
        private static int TableWord(ClassicPrgRom rom, int address) => Read(rom, address) | Read(rom, address + 1) << 8;
        private static int Signed(int word) => word >= 0x8000 ? word - 0x10000 : word;
    }
}
