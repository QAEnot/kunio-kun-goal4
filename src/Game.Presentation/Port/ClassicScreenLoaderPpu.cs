using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicScreenLoaderPpu
    {
        /// <summary>07:E828: load a full screen, including the wait NMI, compressed tiles and mapper writes.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, byte screen)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            int table = Read(rom, 0xEA18) | Read(rom, 0xEA19) << 8;
            if (screen >= (0xEB42 - table) / 8)
                throw new NotSupportedException("07:E828: screen index is outside the loader record table.");
            int record = table + (screen << 3); // E828-E846
            scratch[0x2C] = (byte)record; scratch[0x2D] = (byte)(record >> 8);
            scratch[0x1F] = Read(rom, record); scratch[0x20] = Read(rom, record + 1); // E84A-E851
            for (int i = 0; i < 4; i++) scratch[0x26 + i] = Read(rom, record + 3 + i); // E855-E86B
            // The last record byte belongs to $2B; $2A is decoder state, not a record field.
            scratch[0x2B] = Read(rom, record + 7);
            int y = (Read(rom, record + 2) << 1) & 0xFF; // E86D-E872
            scratch[0x2E] = Read(rom, 0xEA12 + y); scratch[0x2F] = Read(rom, 0xEA13 + y); // E873-E87B
            bool soundAccepted = (game.Attract & 0xC0) == 0; // C2E4-C2ED: sound zero suppressed in demo mode
            if (soundAccepted) ClassicBanks.SwitchPrg(ram, bus, 0); // C2FA
            ClassicSoundEffects.Request(ram, 0, rom); // E87F
            if (soundAccepted) ClassicBanks.SwitchPrg(ram, bus, 6); // C304
            game.ControlShadow |= 0x80; bus.Write(0x2000, game.ControlShadow); // ECA9-ECB7 ($4F restored by wait NMI)
            game.ControlShadow &= 0x7F; bus.Write(0x2000, game.ControlShadow); bus.Read(0x2002); // FBCB-FBD4
            game.ControlShadow &= 0x7F; bus.Write(0x2000, game.ControlShadow); // E885: EE71
            game.MaskShadow &= 0xE7; bus.Write(0x2001, game.MaskShadow); // E888: ECC1
            if ((scratch[0x1F] & 0x40) != 0) ClassicNameTableDecoder.E8E6(ram, rom, bus); // E88D-E895
            else
            {
                int bank = scratch[0x1F]; // E8BA (caller has source bank 06 mapped)
                if (bank > 6) throw new NotSupportedException("07:E8C0: invalid PRG bank would hang in EED3.");
                ClassicBanks.SwitchPrg(ram, bus, bank); // E8C0
                scratch[0x34] = rom.ReadByte(ClassicRomAddress.Source(bank, 0x800F)); // E8C3
                scratch[0x35] = rom.ReadByte(ClassicRomAddress.Source(bank, 0x8010)); // E8C8
                int pointer = scratch[0x34] | scratch[0x35] << 8;
                y = (scratch[0x20] << 1) & 0xFF; // E8CD-E8D0
                scratch[0x2C] = ClassicCpuSpace.Read(ram, rom, pointer + y, bank); // E8D1
                scratch[0x2D] = ClassicCpuSpace.Read(ram, rom, pointer + ((y + 1) & 0xFF), bank); // E8D5
                scratch[0x2A] = 0xFF; // E8DA
                ClassicNameTableDecoder.E941(ram, rom, bus, bank); // E8DE
                ClassicBanks.SwitchPrg(ram, bus, 6); // E8E2
            }
            if (scratch[0x2B] < 0x80) bus.Write(0xA000, scratch[0x2B]); // E898-E89C
            game.BackgroundBank(0) = scratch[0x26]; game.BackgroundBank(1) = scratch[0x27]; // E89F-E8A6
            game.BackgroundPalette(0) = scratch[0x28]; game.BackgroundPalette(1) = scratch[0x29]; // E8A9-E8B0
            game.MaskShadow |= 0x18; bus.Write(0x2001, game.MaskShadow); // E8B3: ECCB
            game.ControlShadow |= 0x80; bus.Write(0x2000, game.ControlShadow); // E8B6: EE65
        }

        private static byte Read(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
    }
}
