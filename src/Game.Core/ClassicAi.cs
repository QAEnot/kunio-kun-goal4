using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Bank-03 computer/team logic reached through 07:C344 far calls. Entry points are ported
    /// literally; the gameplay meaning of the RAM they write is recorded only where confirmed.
    /// </summary>
    public static class ClassicAi
    {
        /// <summary>
        /// Far call $02 = 03:B999 for object X. For the team's controlled player (or player 0 when
        /// $052C+team is negative) and for the team's pass target ($067A low nibble), a movement in
        /// one of five groups selects a cue byte from the team's table using the low bits of RNG
        /// state $45 (without advancing it): stored at $0680/$0682+team with $0684+team = $20.
        /// The meaning of the cue is not established.
        /// </summary>
        public static void PlayerCue(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if ((cpu.Mode & 0x20) != 0 || cpu.MovementAt(x) >= 0x80) return;
            int team = x & 1;
            var side = cpu.Team(team);
            cpu.Scratch[0x1D] = (byte)team;
            bool controlled;
            if (side.Identity >= 0x80) controlled = x == 0;
            else { cpu.Scratch[0x1E] = cpu.Assignment(team); controlled = x == cpu.Scratch[0x1E]; }
            if (controlled)
            {
                byte cue = Cue(ram, x, team, rom);
                if (cue != 0) { side.Cue = cue; side.CueTimer = 0x20; return; }
            }
            cpu.Scratch[0x1E] = (byte)(side.PassDirection & 0x0F);
            if (x != cpu.Scratch[0x1E]) return;
            byte targetCue = Cue(ram, x, team, rom);
            if (targetCue == 0) return;
            side.TargetCue = targetCue; side.CueTimer = 0x20;
        }

        /// <summary>03:B9EE. Returns 0 or a cue with bit 7 set.</summary>
        private static byte Cue(Span<byte> ram, int x, int team, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int movement = cpu.Slot(x).Movement;
            if (movement >= 0x80) return 0;
            int group = Group(movement);
            if (group < 0) return 0;
            cpu.Scratch[0x1C] = (byte)group;
            int y = TeamRecord.Current(team) is { } record ? record.AiGroup << 1 : (cpu.Team(team).Identity & 0x0C) >> 1;   // E7.i
            cpu.Scratch[0x2C] = B3(rom, 0xBAA1 + y); cpu.Scratch[0x2D] = B3(rom, 0xBAA2 + y);
            y = (cpu.RandomLow & 3) | cpu.Scratch[0x1C];
            return (byte)(ClassicCpuSpace.Read(ram, rom, (cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8) + y, 3) | 0x80);
        }

        /// <summary>
        /// Movement groups of B9F6..BA66 in their original comparison order. $3A is compared at
        /// BA3E without a branch, so it falls through to the later tests and gets no group.
        /// </summary>
        private static int Group(int m)
        {
            switch (m)
            {
                case 0x09: case 0x07: case 0x31: case 0x32: case 0x46: case 0x33: case 0x34:
                case 0x37: case 0x38: case 0x49: case 0x4B: case 0x4D: case 0x4F: return 0;
                case 0x0A: case 0x08: case 0x35: case 0x39: case 0x36: return 4;
                case 0x22: case 0x3B: return 8;
                case 0x23: case 0x42: return 0x0C;
                case 0x2D: case 0x2E: case 0x3C: case 0x3D: case 0x59: case 0x5A: return 0x10;
                default: return -1;
            }
        }

        private static byte B3(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(3, (ushort)address));
    }
}
