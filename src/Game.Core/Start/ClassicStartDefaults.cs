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
            ram[0x52A] = 0;
            ram[0x52B] = 0;
            for (int number = 0, slot = 0; slot < 12; number++)
            {
                ram[0x532 + slot] = (byte)number;
                slot++;
                ram[0x532 + slot] = (byte)number;
                slot++;
            }
            if (ram[0x57] >= 0x80)
            {
                ram[0x53A] = 3;
                ram[0x538] = 4;
            }
            ram[0x54A] = 0xFF;
            for (int slot = 0; slot < 12; slot++)
            {
                ram[0x5D5 + slot] = 8;
                ram[0x650 + slot] = 8;
            }
            ram[0x5D3] = 0x55;
            ram[0x5D4] = 0x55;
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
            int family = 0;
            int mode = ram[0x57];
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
            ram[0x58] = rom.ReadByte(ClassicRomAddress.Source(5, (ushort)(0x8712 + row)));
            ram[0x59] = rom.ReadByte(ClassicRomAddress.Source(5, (ushort)(0x8713 + row)));
        }
    }
}
