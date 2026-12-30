using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu startup defaults from 05:86B3..86F4. This initializes a roster and
    /// persistent conditions, not a complete match or kickoff state.
    /// </summary>
    public static class ClassicStartDefaults
    {
        /// <summary>
        /// Initializes side counters, both interleaved rosters, conditions,
        /// control bytes and tactics. Mode bit 7 changes team 0's roster order.
        /// Leaves the screen bytes unchanged; menu selection is a separate step.
        /// </summary>
        public static void Initialize(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            var cpu = ClassicImage.From(ram);
            cpu.Team(0).SideFlags = 0;
            cpu.Team(1).SideFlags = 0;
            for (int number = 0, slot = 0; slot < 12; number++)
            {
                cpu.Roster(slot) = (byte)number;
                slot++;
                cpu.Roster(slot) = (byte)number;
                slot++;
            }
            if (cpu.Mode >= 0x80)
            {
                cpu.Roster(8) = 3;
                cpu.Roster(6) = 4;
            }
            cpu.CupRound = 0xFF;
            for (int slot = 0; slot < 12; slot++)
            {
                cpu.Condition(slot) = 8;
                cpu.Slot(slot).Control = 8;
            }
            cpu.Team(0).Tactics = 0x55;
            cpu.Team(1).Tactics = 0x55;
        }

        /// <summary>
        /// 05:86F5..8711: selects the next menu through the ROM table at 05:8712,
        /// using the first set bit among mode bits 7, 6 and 5, or the last row.
        /// This writes menu screen/sub-screen $58/$59, not a match-ready screen.
        /// No table data is embedded in Core.
        /// </summary>
        public static void SelectInitialMenu(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            int family = 0;
            int mode = cpu.Mode;
            if (mode < 0x80)
            {
                family++;
                mode = (mode << 1) & 0xFF;
                if (mode < 0x80)
                {
                    family++;
                    mode = (mode << 1) & 0xFF;
                    if (mode < 0x80) family++;
                }
            }
            int row = family << 1;
            cpu.Screen = rom.ReadByte(ClassicRomAddress.Source(5, (ushort)(0x8712 + row)));
            cpu.Subscreen = rom.ReadByte(ClassicRomAddress.Source(5, (ushort)(0x8713 + row)));
        }
    }
}
