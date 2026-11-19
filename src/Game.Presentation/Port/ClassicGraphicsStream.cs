using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicGraphicsStream
    {
        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address, int bank) =>
            ClassicCpuSpace.Read(ram, rom, address, bank);

        private static byte Indirect(Span<byte> ram, ClassicPrgRom rom, int pointer, int y, int bank) =>
            Read(ram, rom, (ram[pointer] | ram[pointer + 1] << 8) + y, bank);

        private static void Pointer(Span<byte> ram, ClassicPrgRom rom, int source, int y, int destination, int bank)
        {
            ram[destination] = Indirect(ram, rom, source, y, bank);
            ram[destination + 1] = Indirect(ram, rom, source, (y + 1) & 0xFF, bank);
        }

        // 07:E15B-E16F: consume the selected puddle bit; preserve both scratch bytes.
        private static void PuddleBit(Span<byte> ram, int y)
        {
            ram[0x28] = 0; // E15B-E15D
            ram[0x29] = ram[0x5F1]; // E15F-E162
            bool carry;
            do
            {
                carry = (ram[0x29] & 1) != 0; // E164
                ram[0x29] >>= 1;
                y = (y - 1) & 0xFF; // E166
            } while (y < 0x80); // E167
            if (carry) ram[0x28] = 0x10; // E169-E16D
        }

        /// <summary>07:DE47: update HUD and scroll tile/attribute buffers, temporarily mapping the field PRG bank.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            int restoreBank = rom.ReadByte(ClassicRomAddress.Source(6, 0xBFFF)); // DE47-DE4A: called with banks 12/13
            int bank = ram[0x5F3]; // DE4B
            if (bank > 6)
                throw new NotSupportedException("07:DE4E: field source bank must be 0..6; other values are not modelled by EED3.");
            ClassicBanks.SwitchPrg(ram, bus, bank); // DE4E
            if (ram[0x59] == 2 || ram[0x59] == 6) // DE51-DE5B
            {
                ram[0x5AA] = Read(ram, rom, 0xE153 + (ram[0x5FE] >> 5), bank); // DE5E-DE6A
                if (ram[0x5FD] != 0) // DE6D-DE70
                    ram[0x5A9] = (byte)(ram[0x5FD] + 0x8F); // DE72-DE75
                else
                {
                    ram[0x5A9] = 0x0F; ram[0x5AA] = 0x0F; // DE7B-DE80
                }
                if ((ram[0x5C1] | ram[0x5C0] | ram[0x5BF]) == 0 &&
                    (ram[0x5C2] | ram[0x5C3] | ram[0x5C4] | ram[0x5C5]) != 0) // DE83-DE9A
                {
                    ram[0x5A8] = 0x4D; ram[0x5A7] = 0x80; // DE9C-DEA3
                    ram[0x5A6] = 0x4E; ram[0x5A5] = 0x4E; // DEA6-DEAD
                }
                else
                {
                    ram[0x5A8] = (byte)(ram[0x5C1] + 0x80); // DEB3-DEB9
                    ram[0x5A7] = 0x4F; // DEBC-DEBE
                    ram[0x5A6] = (byte)(ram[0x5C0] + 0x80); // DEC1-DEC7
                    ram[0x5A5] = (byte)(ram[0x5BF] + 0x80); // DECA-DED0
                }
            }
            int low = ram[0xEC] - ram[0xF0]; // DED3-DED7
            ram[0x1D] = (byte)(ram[0xED] - ram[0xF1] - (low < 0 ? 1 : 0)); // DEDA-DEE0
            if (ram[0x1D] < 0x80) // DEE2
            {
                ram[0x27] = (byte)(ram[0xEC] & 0xF8); // DEE4-DEE9
                if ((((ram[0xF0] | 7) - ram[0x27]) & 0x80) == 0) goto Restore; // DEEB-DEF5
                int sum = ram[0xF0] + 8; // DF12-DF16
                ram[0x1E] = (byte)sum; // DF18
                ram[0x1F] = (byte)(ram[0xF1] + (sum >> 8)); // DF1A-DF1F
            }
            else
            {
                ram[0x27] = (byte)(((ram[0xF0] - 1) & 0xFF) & 0xF8); // DEF8-DF00
                if ((((((ram[0xEC] - 1) & 0xFF) | 7) - ram[0x27]) & 0x80) == 0) goto Restore; // DF02-DF0F
                int sum = ram[0xF0] + 0xFF; // DF24-DF28: ADC, not SBC
                ram[0x1E] = (byte)sum; // DF2A
                ram[0x1F] = (byte)(ram[0xF1] + (sum >> 8)); // DF2C-DF31
            }
            ram[0x58E] = (byte)(ram[0x1E] >> 3); // DF33-DF38
            ram[0x1E] = ram[0x58E]; // DF3B
            ram[0x58D] = (byte)(ram[0x1E] + 0x80); // DF3D-DF40
            PuddleBit(ram, ram[0x1F]); // DF43-DF45
            Pointer(ram, rom, 0x40, ((ram[0x1F] << 1) + ram[0x28]) & 0xFF, 0x2C, bank); // DF48-DF56
            for (int x = 0; x < 0x1A; x++) // DF58-DF73
            {
                Pointer(ram, rom, 0x2C, (x + 4) << 1, 0x2E, bank); // DF5A-DF67
                ram[0x142 + x] = Indirect(ram, rom, 0x2E, ram[0x1E], bank); // DF69-DF6D
            }
            ram[0x1F] = (byte)(ram[0x1F] + 4); // DF75-DF7A
            PuddleBit(ram, ram[0x1F]); // DF7C-DF7E
            Pointer(ram, rom, 0x40, ((ram[0x1F] << 1) + ram[0x28]) & 0xFF, 0x2C, bank); // DF81-DF8F
            for (int x = 0; x < 0x10; x++) // DF91-DFA9
            {
                Pointer(ram, rom, 0x2C, x << 1, 0x2E, bank); // DF93-DF9D
                ram[0x15C + x] = Indirect(ram, rom, 0x2E, ram[0x1E], bank); // DF9F-DFA3
            }
            ram[0x5AB] |= 0x80; // DFAB-DFB0
            if ((ram[0x58D] & 1) == 0) goto Restore; // DFB3-DFBA
            if (ram[0x1D] < 0x80) // DFBD-DFBF
            {
                ram[0x1E] = ram[0xF0]; // DFC1-DFC4
                ram[0x1F] = ram[0xF1]; ram[0x21] = ram[0xF1]; // DFC6-DFCB
                ram[0x1E] >>= 5; // DFCD-DFD4
                ram[0x20] = ram[0x1E]; ram[0x22] = ram[0x1E]; // DFD6-DFD8
                if ((ram[0x58D] & 2) != 0) ram[0x1F]++; // DFDA-DFE4
            }
            else
            {
                ram[0x27] = (byte)(ram[0xF0] - 1); // DFE9-DFEF
                ram[0x1F] = (byte)(ram[0xF1] - (ram[0xF0] == 0 ? 1 : 0)); // DFF1-DFF6
                ram[0x21] = ram[0x1F]; // DFF8
                ram[0x1E] = (byte)(ram[0x27] >> 5); // DFFA-E001
                ram[0x20] = ram[0x1E]; ram[0x22] = ram[0x1E]; // E003-E005
                if ((ram[0x58D] & 2) != 0) ram[0x1F]++; // E007-E013
                ram[0x21]++; // E00E / E015
            }
            if ((ram[0x58D] & 2) == 0) // E01A-E01F
            {
                ram[0x23] = 0xCC; ram[0x24] = 0x33; // E021-E027
            }
            else
            {
                ram[0x23] = 0x33; ram[0x24] = 0xCC; // E02C-E032
            }
            int y = (ram[0x5E5] << 1) & 0xFF; // E034-E038
            ram[0x2C] = Read(ram, rom, 0x801C + y, bank); // E039-E03C
            ram[0x2D] = Read(ram, rom, 0x801D + y, bank); // E03E-E041
            AttributePointer(ram, rom, bank, 0x1F); // E043-E056
            ram[0x26] = ram[0x1E]; // E058-E05C
            for (int x = 0; x < 7; x++) // E05E-E071
            {
                ram[0x26] += 8; // E05E-E063
                ram[0x59A + x] = (byte)(Indirect(ram, rom, 0x2E, ram[0x26], bank) & ram[0x23]); // E065-E06B
            }
            ram[0x1F] += 4; // E073-E078
            AttributePointer(ram, rom, bank, 0x1F); // E07A-E08C
            ram[0x26] = ram[0x1E]; // E08E-E092
            for (int x = 0; x < 4; x++) // E094-E0A7
            {
                ram[0x5A1 + x] = (byte)(Indirect(ram, rom, 0x2E, ram[0x26], bank) & ram[0x23]); // E094-E09A
                ram[0x26] += 8; // E09D-E0A2
            }
            AttributePointer(ram, rom, bank, 0x21); // E0A9-E0BC
            ram[0x26] = ram[0x1E]; // E0BE-E0C2
            for (int x = 0; x < 7; x++) // E0C4-E0DA
            {
                ram[0x26] += 8; // E0C4-E0C9
                ram[0x59A + x] = (byte)((Indirect(ram, rom, 0x2E, ram[0x26], bank) & ram[0x24]) | ram[0x59A + x]); // E0CB-E0D4
            }
            ram[0x21] += 4; // E0DC-E0E1
            AttributePointer(ram, rom, bank, 0x21); // E0E3-E0F6
            ram[0x26] = ram[0x1E]; // E0F8-E0FC
            for (int x = 0; x < 4; x++) // E0FE-E114
            {
                ram[0x5A1 + x] = (byte)((Indirect(ram, rom, 0x2E, ram[0x26], bank) & ram[0x24]) | ram[0x5A1 + x]); // E0FE-E107
                ram[0x26] += 8; // E10A-E10F
            }
            ram[0x25] = (byte)(ram[0x22] + 0xC8); // E116-E11B
            for (int x = 0; x < 7; x++) // E11D-E12C
            {
                ram[0x58F + x] = ram[0x25]; // E11F-E121
                ram[0x25] += 8; // E124-E127
            }
            ram[0x25] = (byte)(ram[0x22] + 0xC0); // E12E-E133
            for (int x = 0; x < 4; x++) // E135-E144
            {
                ram[0x596 + x] = ram[0x25]; // E137-E139
                ram[0x25] += 8; // E13C-E13F
            }
            ram[0x5AB] |= 0x40; // E146-E14B
        Restore:
            ClassicBanks.SwitchPrg(ram, bus, restoreBank); // E14E-E152
        }

        private static void AttributePointer(Span<byte> ram, ClassicPrgRom rom, int bank, int page)
        {
            PuddleBit(ram, ram[page]);
            Pointer(ram, rom, 0x2C, ((ram[page] << 1) + ram[0x28]) & 0xFF, 0x2E, bank);
        }
    }
}
