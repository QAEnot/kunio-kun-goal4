using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicGraphicsStream
    {
        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address, int bank) =>
            ClassicCpuSpace.Read(ram, rom, address, bank);

        private static byte Indirect(Span<byte> ram, ClassicPrgRom rom, int pointer, int y, int bank)
        {
            var scratch = new ClassicImage(ram).Scratch;
            return Read(ram, rom, (scratch[pointer] | scratch[pointer + 1] << 8) + y, bank);
        }

        private static void Pointer(Span<byte> ram, ClassicPrgRom rom, int source, int y, int destination, int bank)
        {
            var scratch = new ClassicImage(ram).Scratch;
            scratch[destination] = Indirect(ram, rom, source, y, bank);
            scratch[destination + 1] = Indirect(ram, rom, source, (y + 1) & 0xFF, bank);
        }

        // 07:E15B-E16F: consume the selected puddle bit; preserve both scratch bytes.
        internal static void PuddleBit(Span<byte> ram, int y)
        {
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            scratch[0x28] = 0; // E15B-E15D
            scratch[0x29] = game.Puddles; // E15F-E162
            bool carry;
            do
            {
                carry = (scratch[0x29] & 1) != 0; // E164
                scratch[0x29] >>= 1;
                y = (y - 1) & 0xFF; // E166
            } while (y < 0x80); // E167
            if (carry) scratch[0x28] = 0x10; // E169-E16D
        }

        /// <summary>07:DE47: update HUD and scroll tile/attribute buffers, temporarily mapping the field PRG bank.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            var video = new ClassicVideoState(ram);
            var scratch = game.Scratch;
            int restoreBank = rom.ReadByte(ClassicRomAddress.Source(6, 0xBFFF)); // DE47-DE4A: called with banks 12/13
            int bank = game.FieldBank; // DE4B
            if (bank > 6)
                throw new NotSupportedException("07:DE4E: field source bank must be 0..6; other values are not modelled by EED3.");
            ClassicBanks.SwitchPrg(ram, bus, bank); // DE4E
            if (game.Subscreen == 2 || game.Subscreen == 6) // DE51-DE5B
            {
                game.HudTile(5) = Read(ram, rom, 0xE153 + (game.WindDirection >> 5), bank); // DE5E-DE6A
                if (game.WindStrength != 0) // DE6D-DE70
                    game.HudTile(4) = (byte)(game.WindStrength + 0x8F); // DE72-DE75
                else
                {
                    game.HudTile(4) = 0x0F; game.HudTile(5) = 0x0F; // DE7B-DE80
                }
                var scoreboard = new ClassicScoreboard(ram);
                var clock = scoreboard.Regulation;
                if (clock.Expired && (!scoreboard.Stoppage.Expired || scoreboard.Stoppage.Fraction != 0)) // DE83-DE9A
                {
                    game.HudTile(3) = 0x4D; game.HudTile(2) = 0x80; // DE9C-DEA3
                    game.HudTile(1) = 0x4E; game.HudTile(0) = 0x4E; // DEA6-DEAD
                }
                else
                {
                    game.HudTile(3) = (byte)(clock.Minutes + 0x80); // DEB3-DEB9
                    game.HudTile(2) = 0x4F; // DEBC-DEBE
                    game.HudTile(1) = (byte)(clock.Tens + 0x80); // DEC1-DEC7
                    game.HudTile(0) = (byte)(clock.Units + 0x80); // DECA-DED0
                }
            }
            bool column = ClassicFieldUploads.ColumnPending(ram, out byte direction, out byte edge);
            scratch[0x1D] = direction;
            scratch[0x27] = edge;
            if (!column) goto Restore;
            if (direction < 0x80)
            {
                int sum = game.Camera.ProjectionXLow + 8; // DF12-DF16
                scratch[0x1E] = (byte)sum; // DF18
                scratch[0x1F] = (byte)(game.Camera.ProjectionXHigh + (sum >> 8)); // DF1A-DF1F
            }
            else
            {
                int sum = game.Camera.ProjectionXLow + 0xFF; // DF24-DF28: ADC, not SBC
                scratch[0x1E] = (byte)sum; // DF2A
                scratch[0x1F] = (byte)(game.Camera.ProjectionXHigh + (sum >> 8)); // DF2C-DF31
            }
            video.SecondColumnLow = (byte)(scratch[0x1E] >> 3); // DF33-DF38
            scratch[0x1E] = video.SecondColumnLow; // DF3B
            video.FirstColumnLow = (byte)(scratch[0x1E] + 0x80); // DF3D-DF40
            PuddleBit(ram, scratch[0x1F]); // DF43-DF45
            Pointer(ram, rom, 0x40, ((scratch[0x1F] << 1) + scratch[0x28]) & 0xFF, 0x2C, bank); // DF48-DF56
            for (int x = 0; x < 0x1A; x++) // DF58-DF73
            {
                Pointer(ram, rom, 0x2C, (x + 4) << 1, 0x2E, bank); // DF5A-DF67
                video.FirstColumn[x] = Indirect(ram, rom, 0x2E, scratch[0x1E], bank); // DF69-DF6D
            }
            scratch[0x1F] = (byte)(scratch[0x1F] + 4); // DF75-DF7A
            PuddleBit(ram, scratch[0x1F]); // DF7C-DF7E
            Pointer(ram, rom, 0x40, ((scratch[0x1F] << 1) + scratch[0x28]) & 0xFF, 0x2C, bank); // DF81-DF8F
            for (int x = 0; x < 0x10; x++) // DF91-DFA9
            {
                Pointer(ram, rom, 0x2C, x << 1, 0x2E, bank); // DF93-DF9D
                video.SecondColumn[x] = Indirect(ram, rom, 0x2E, scratch[0x1E], bank); // DF9F-DFA3
            }
            game.UploadFlags |= 0x80; // DFAB-DFB0
            if ((video.FirstColumnLow & 1) == 0) goto Restore; // DFB3-DFBA
            if (scratch[0x1D] < 0x80) // DFBD-DFBF
            {
                scratch[0x1E] = game.Camera.ProjectionXLow; // DFC1-DFC4
                scratch[0x1F] = game.Camera.ProjectionXHigh; scratch[0x21] = game.Camera.ProjectionXHigh; // DFC6-DFCB
                scratch[0x1E] >>= 5; // DFCD-DFD4
                scratch[0x20] = scratch[0x1E]; scratch[0x22] = scratch[0x1E]; // DFD6-DFD8
                if ((video.FirstColumnLow & 2) != 0) scratch[0x1F]++; // DFDA-DFE4
            }
            else
            {
                scratch[0x27] = (byte)(game.Camera.ProjectionXLow - 1); // DFE9-DFEF
                scratch[0x1F] = (byte)(game.Camera.ProjectionXHigh - (game.Camera.ProjectionXLow == 0 ? 1 : 0)); // DFF1-DFF6
                scratch[0x21] = scratch[0x1F]; // DFF8
                scratch[0x1E] = (byte)(scratch[0x27] >> 5); // DFFA-E001
                scratch[0x20] = scratch[0x1E]; scratch[0x22] = scratch[0x1E]; // E003-E005
                if ((video.FirstColumnLow & 2) != 0) scratch[0x1F]++; // E007-E013
                scratch[0x21]++; // E00E / E015
            }
            if ((video.FirstColumnLow & 2) == 0) // E01A-E01F
            {
                scratch[0x23] = 0xCC; scratch[0x24] = 0x33; // E021-E027
            }
            else
            {
                scratch[0x23] = 0x33; scratch[0x24] = 0xCC; // E02C-E032
            }
            int y = (game.FieldVariant << 1) & 0xFF; // E034-E038
            scratch[0x2C] = Read(ram, rom, 0x801C + y, bank); // E039-E03C
            scratch[0x2D] = Read(ram, rom, 0x801D + y, bank); // E03E-E041
            AttributePointer(ram, rom, bank, 0x1F); // E043-E056
            scratch[0x26] = scratch[0x1E]; // E058-E05C
            for (int x = 0; x < 7; x++) // E05E-E071
            {
                scratch[0x26] += 8; // E05E-E063
                video.FirstAttributes[x] = (byte)(Indirect(ram, rom, 0x2E, scratch[0x26], bank) & scratch[0x23]); // E065-E06B
            }
            scratch[0x1F] += 4; // E073-E078
            AttributePointer(ram, rom, bank, 0x1F); // E07A-E08C
            scratch[0x26] = scratch[0x1E]; // E08E-E092
            for (int x = 0; x < 4; x++) // E094-E0A7
            {
                video.SecondAttributes[x] = (byte)(Indirect(ram, rom, 0x2E, scratch[0x26], bank) & scratch[0x23]); // E094-E09A
                scratch[0x26] += 8; // E09D-E0A2
            }
            AttributePointer(ram, rom, bank, 0x21); // E0A9-E0BC
            scratch[0x26] = scratch[0x1E]; // E0BE-E0C2
            for (int x = 0; x < 7; x++) // E0C4-E0DA
            {
                scratch[0x26] += 8; // E0C4-E0C9
                video.FirstAttributes[x] = (byte)((Indirect(ram, rom, 0x2E, scratch[0x26], bank) & scratch[0x24]) | video.FirstAttributes[x]); // E0CB-E0D4
            }
            scratch[0x21] += 4; // E0DC-E0E1
            AttributePointer(ram, rom, bank, 0x21); // E0E3-E0F6
            scratch[0x26] = scratch[0x1E]; // E0F8-E0FC
            for (int x = 0; x < 4; x++) // E0FE-E114
            {
                video.SecondAttributes[x] = (byte)((Indirect(ram, rom, 0x2E, scratch[0x26], bank) & scratch[0x24]) | video.SecondAttributes[x]); // E0FE-E107
                scratch[0x26] += 8; // E10A-E10F
            }
            scratch[0x25] = (byte)(scratch[0x22] + 0xC8); // E116-E11B
            for (int x = 0; x < 7; x++) // E11D-E12C
            {
                video.FirstAttributeAddresses[x] = scratch[0x25]; // E11F-E121
                scratch[0x25] += 8; // E124-E127
            }
            scratch[0x25] = (byte)(scratch[0x22] + 0xC0); // E12E-E133
            for (int x = 0; x < 4; x++) // E135-E144
            {
                video.SecondAttributeAddresses[x] = scratch[0x25]; // E137-E139
                scratch[0x25] += 8; // E13C-E13F
            }
            game.UploadFlags |= 0x40; // E146-E14B
        Restore:
            ClassicBanks.SwitchPrg(ram, bus, restoreBank); // E14E-E152
        }

        private static void AttributePointer(Span<byte> ram, ClassicPrgRom rom, int bank, int page)
        {
            var scratch = new ClassicImage(ram).Scratch;
            PuddleBit(ram, scratch[page]);
            Pointer(ram, rom, 0x2C, ((scratch[page] << 1) + scratch[0x28]) & 0xFF, 0x2E, bank);
        }
    }
}
