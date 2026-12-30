using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// far $1F = 01:BC12, literal port: base player parameters for both teams (X = team 0, 1;
    /// slots X, X+2, …, $0A; $43 = team).
    /// <list type="number">
    /// <item>Roster table 01:BD18[team type] (team type = $052C+team &amp; $0F), 4 bytes per player
    /// number $0532+slot: HP $04E4, speed type $04D7, defence behaviour $04FD, skill $04F1.</item>
    /// <item>Control byte $0650+slot: low nibble 8; in the $57 bit-7 mode for team 0 when its type
    /// is 0 the low nibble is the player's condition $05D5+number &amp; $0F, and the condition's high
    /// nibble ($1C) modifies the player: bit 7 → speed type | $80, bit 6 → skill | 1, bits 4..5 →
    /// HP + 01:BCFC[n] (0, $14, $0F, $0A).</item>
    /// <item>Team 1 gets HP + $10 while $054A is not negative.</item>
    /// <item>Role bits 4..5 of the control bytes from 01:BD00[$0530+team &amp; 3] (one byte per slot).</item>
    /// </list>
    /// Field names follow the source listing labels; meanings are working hypotheses.
    /// </summary>
    public static class ClassicTeamStats
    {
        public static void Run(Span<byte> ram, ClassicPrgRom rom, bool japanCareer = false)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            for (int team = 0; team < 2; team++)
            {
                cpu.Scratch[0x43] = (byte)team;
                Team(ram, rom, team, japanCareer);
            }
        }

        // BC1F
        private static void Team(Span<byte> ram, ClassicPrgRom rom, int team, bool japanCareer)
        {
            var cpu = ClassicImage.From(ram);
            int y = (cpu.Team(team).Identity & 0x0F) << 1;
            TeamRecord? record = TeamRecord.Current(team);                      // E7.i
            cpu.Scratch[0x2C] = record != null ? (byte)record.RosterPointer : Bank01(rom, 0xBD18 + y);
            cpu.Scratch[0x2D] = record != null ? (byte)(record.RosterPointer >> 8) : Bank01(rom, 0xBD19 + y);
            int roster = cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8;
            for (int x = team; x < 0x0C; x += 2)
            {
                cpu.Scratch[0x1C] = 0;
                int control;
                if ((japanCareer || cpu.Mode >= 0x80) && (x & 1) == 0 && (cpu.Team(0).Identity & 0x0F) == 0)
                {
                    int number = cpu.Roster(x);
                    cpu.Scratch[0x1D] = (byte)(cpu.Condition(number) & 0x0F);
                    cpu.Scratch[0x1C] = (byte)(cpu.Condition(number) & 0xF0);
                    control = (cpu.Slot(x).Control & 0xF0) | cpu.Scratch[0x1D];
                }
                else control = (cpu.Slot(x).Control & 0xF0) | 0x08;
                cpu.Slot(x).Control = (byte)control;
                int p = (cpu.Roster(x) << 2) & 0xFF;
                if (record != null)
                {
                    cpu.Slot(x).Health = record.Roster(p >> 2, 0);
                    cpu.Slot(x).SpeedType = record.Roster(p >> 2, 1);
                    cpu.Slot(x).Behavior = record.Roster(p >> 2, 2);
                    cpu.Slot(x).Skill = record.Roster(p >> 2, 3);
                }
                else
                {
                    cpu.Slot(x).Health = Read(ram, rom, roster + p);
                    cpu.Slot(x).SpeedType = Read(ram, rom, roster + p + 1);
                    cpu.Slot(x).Behavior = Read(ram, rom, roster + p + 2);
                    cpu.Slot(x).Skill = Read(ram, rom, roster + p + 3);
                }
                Modify(ram, rom, x);
            }
            int f = (cpu.Team(team).Formation & 0x03) << 1;
            cpu.Scratch[0x2C] = Bank01(rom, 0xBD00 + f);
            cpu.Scratch[0x2D] = Bank01(rom, 0xBD01 + f);
            int roles = cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8;
            for (int x = team, i = 0; x < 0x0C; x += 2, i++)
                cpu.Slot(x).Control = (byte)((cpu.Slot(x).Control & 0xCF) | Read(ram, rom, roles + i));
        }

        // BCBA
        private static void Modify(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.CupRound < 0x80 && (x & 1) != 0) cpu.Slot(x).Health += 0x10;
            int c = cpu.Scratch[0x1C];
            if (c == 0) return;
            if (c >= 0x80) cpu.Slot(x).SpeedType |= 0x80;
            if ((c & 0x40) != 0 && ClassicStepState.CurrentSkills == null) cpu.Slot(x).Skill |= 0x01;   // E32.c: T358 never sets it (T5)
            cpu.Slot(x).Health += EquipmentHp(rom, c);
        }

        internal static byte EquipmentHp(ClassicPrgRom rom, int flags) =>
            Bank01(rom, 0xBCFC + ((flags >> 4) & 3));

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address)
        {
            var cpu = ClassicImage.From(ram);
            address &= 0xFFFF;
            if (address < 0x2000) return cpu.Mirrored(address);
            if (address >= 0x8000 && address < 0xC000) return Bank01(rom, address);
            if (address >= 0xC000) return rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
            throw new NotSupportedException($"Read of ${address:X4} (PPU/APU/PRG-RAM) is not modelled.");
        }

        private static byte Bank01(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(1, (ushort)address));
    }
}
