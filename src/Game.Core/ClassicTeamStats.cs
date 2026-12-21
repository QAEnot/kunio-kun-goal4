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
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            for (int team = 0; team < 2; team++)
            {
                ram[0x43] = (byte)team;
                Team(ram, rom, team, japanCareer);
            }
        }

        // BC1F
        private static void Team(Span<byte> ram, ClassicPrgRom rom, int team, bool japanCareer)
        {
            int y = (ram[0x52C + team] & 0x0F) << 1;
            TeamRecord? record = TeamRecord.Current(team);                      // E7.i
            ram[0x2C] = record != null ? (byte)record.RosterPointer : Bank01(rom, 0xBD18 + y);
            ram[0x2D] = record != null ? (byte)(record.RosterPointer >> 8) : Bank01(rom, 0xBD19 + y);
            int roster = ram[0x2C] | ram[0x2D] << 8;
            for (int x = team; x < 0x0C; x += 2)
            {
                ram[0x1C] = 0;
                int control;
                if ((japanCareer || ram[0x57] >= 0x80) && (x & 1) == 0 && (ram[0x52C] & 0x0F) == 0)
                {
                    int number = ram[0x532 + x];
                    ram[0x1D] = (byte)(ram[0x5D5 + number] & 0x0F);
                    ram[0x1C] = (byte)(ram[0x5D5 + number] & 0xF0);
                    control = (ram[0x650 + x] & 0xF0) | ram[0x1D];
                }
                else control = (ram[0x650 + x] & 0xF0) | 0x08;
                ram[0x650 + x] = (byte)control;
                int p = (ram[0x532 + x] << 2) & 0xFF;
                if (record != null)
                {
                    ram[0x4E4 + x] = record.Roster(p >> 2, 0);
                    ram[0x4D7 + x] = record.Roster(p >> 2, 1);
                    ram[0x4FD + x] = record.Roster(p >> 2, 2);
                    ram[0x4F1 + x] = record.Roster(p >> 2, 3);
                }
                else
                {
                    ram[0x4E4 + x] = Read(ram, rom, roster + p);
                    ram[0x4D7 + x] = Read(ram, rom, roster + p + 1);
                    ram[0x4FD + x] = Read(ram, rom, roster + p + 2);
                    ram[0x4F1 + x] = Read(ram, rom, roster + p + 3);
                }
                Modify(ram, rom, x);
            }
            int f = (ram[0x530 + team] & 0x03) << 1;
            ram[0x2C] = Bank01(rom, 0xBD00 + f);
            ram[0x2D] = Bank01(rom, 0xBD01 + f);
            int roles = ram[0x2C] | ram[0x2D] << 8;
            for (int x = team, i = 0; x < 0x0C; x += 2, i++)
                ram[0x650 + x] = (byte)((ram[0x650 + x] & 0xCF) | Read(ram, rom, roles + i));
        }

        // BCBA
        private static void Modify(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            if (ram[0x54A] < 0x80 && (x & 1) != 0) ram[0x4E4 + x] += 0x10;
            int c = ram[0x1C];
            if (c == 0) return;
            if (c >= 0x80) ram[0x4D7 + x] |= 0x80;
            if ((c & 0x40) != 0 && ClassicStepState.CurrentSkills == null) ram[0x4F1 + x] |= 0x01;   // E32.c: T358 never sets it (T5)
            ram[0x4E4 + x] += EquipmentHp(rom, c);
        }

        internal static byte EquipmentHp(ClassicPrgRom rom, int flags) =>
            Bank01(rom, 0xBCFC + ((flags >> 4) & 3));

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address)
        {
            address &= 0xFFFF;
            if (address < 0x2000) return ram[address & 0x7FF];
            if (address >= 0x8000 && address < 0xC000) return Bank01(rom, address);
            if (address >= 0xC000) return rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
            throw new NotSupportedException($"Read of ${address:X4} (PPU/APU/PRG-RAM) is not modelled.");
        }

        private static byte Bank01(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(1, (ushort)address));
    }
}
