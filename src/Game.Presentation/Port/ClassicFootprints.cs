using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// 01:B0B9..B4D1 (target of far call <c>$04</c>, used by 07:EFAD): when <c>$05E8</c> = 1 writes the next two
    /// 18-byte vertical columns of a menu picture to the name table (PPUCTRL +32); for any other non-zero
    /// <c>$05E8</c> writes eight 2×2 blocks of tiles from <c>$0620</c> (PPUCTRL +1). Does nothing while
    /// <c>$5C</c> is negative or <c>$05E8</c> = 0.
    /// </summary>
    public static class ClassicFootprints
    {
        private const int Bank = 1;

        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            var video = new ClassicVideoState(ram);
            if (game.MatchFlags >= 0x80) return;                                    // B0B9-B0BB
            int mode = video.FootprintMode;                                         // B0BD
            if (mode == 0) return;                                                  // B0C0
            if (mode == 1) Columns(ram, rom, bus);                                  // B0C2-B0C4 -> B0CA
            else Blocks(ram, rom, bus);                                             // B0C6 -> B430
        }

        // B0CA-B17F
        private static void Columns(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            var game = new ClassicImage(ram);
            var video = new ClassicVideoState(ram);
            var scratch = game.Scratch;
            game.ControlShadow = (byte)(game.ControlShadow | 0x04);                 // B0CA-B0CE
            bus.Write(0x2000, game.ControlShadow);                                  // B0D0
            do
            {
                int y = (video.FootprintPicture & 0x01) << 1;                       // B0D3-B0D9
                scratch[0x40] = Rom(rom, 0xB180 + y);                               // B0DA-B0DD
                scratch[0x41] = Rom(rom, 0xB181 + y);                               // B0DF-B0E2
                int table = scratch[0x40] | scratch[0x41] << 8;
                y = (video.FootprintIndex << 1) & 0xFF;                             // B0E4-B0E8
                scratch[0x0C] = ClassicCpuSpace.Read(ram, rom, table + y, Bank);    // B0E9-B0EB
                scratch[0x0D] = ClassicCpuSpace.Read(ram, rom, table + y + 1, Bank);// B0ED-B0F0
                int last = 0x11;                                                    // B0F2
                if (video.FootprintAddressHigh == 0x24 && video.FootprintAddressLow >= 0x04 && video.FootprintAddressLow < 0x1C)
                    last = 0x03;                                                    // B0F4-B106
                bus.Read(0x2002);                                                   // B108
                bus.Write(0x2006, video.FootprintAddressHigh);                      // B10B-B10E
                bus.Write(0x2006, video.FootprintAddressLow);                       // B111-B114
                int source = scratch[0x0C] | scratch[0x0D] << 8;
                for (int i = 0; i <= last; i++)                                     // B117-B120
                    bus.Write(0x2007, ClassicCpuSpace.Read(ram, rom, source + i, Bank));
                video.FootprintIndex++;                                             // B122
                video.FootprintAddressLow++;                                        // B125
            }
            while ((video.FootprintAddressLow & 0x01) != 0);                        // B128-B12D

            if (video.FootprintAddressLow >= 0x20)                                  // B12F-B134
            {
                video.FootprintAddressLow = 0;                                      // B136-B138
                video.FootprintAddressHigh = (byte)(video.FootprintAddressHigh == 0x20 ? 0x24 : 0x20);  // B13B-B149
            }
            if (video.FootprintIndex < 0x12) return;                                // B14C-B151
            video.FootprintIndex = 0;                                               // B153-B155
            video.FootprintPicture++;                                               // B158
            int column = video.FootprintAddressLow - 0x14;                          // B15B-B15F
            if (column >= 0)                                                        // B161
            {
                video.FootprintAddressLow = (byte)column;                           // B174
                return;                                                             // B177
            }
            video.FootprintAddressLow = (byte)(column & 0x1F);                      // B163-B165
            video.FootprintAddressHigh = (byte)(video.FootprintAddressHigh == 0x20 ? 0x24 : 0x20); // B168-B17C
        }

        // B430-B4D1
        private static void Blocks(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            var game = new ClassicImage(ram);
            var video = new ClassicVideoState(ram);
            var scratch = game.Scratch;
            game.ControlShadow = (byte)(game.ControlShadow & 0xFB);                 // B430-B434
            bus.Write(0x2000, game.ControlShadow);                                  // B436
            int entry = (video.FootprintIndex & 0x7F) << 1;                         // B439-B43F
            scratch[0x0C] = Rom(rom, 0xB4D2 + entry);                               // B440-B443
            scratch[0x0D] = Rom(rom, 0xB4D3 + entry);                               // B445-B448
            int pointer = scratch[0x0C] | scratch[0x0D] << 8;
            int y = 0;                                                              // B44A
            do
            {
                int x = video.FootprintIndex >= 0x80 ? 8 : 0;                       // B44C-B453
                video.FootprintAddressHigh = Rom(rom, 0xB4EC + y);                  // B455-B458
                int value = ClassicCpuSpace.Read(ram, rom, pointer + y, Bank);  // B45B
                if ((((value >> 5) ^ value) & 0x02) != 0) x += 4;                   // B45D-B46B
                video.FootprintAddressLow = (byte)value;                            // B46C-B46E
                y++;                                                                // B471
                bus.Read(0x2002);                                                   // B472
                bus.Write(0x2006, video.FootprintAddressHigh);                      // B475-B478
                bus.Write(0x2006, video.FootprintAddressLow);                       // B47B-B47E
                bus.Write(0x2007, video.FootprintTiles[x]);                         // B481-B484
                bus.Write(0x2007, video.FootprintTiles[x + 1]);                     // B487-B48A
                video.FootprintAddressLow = (byte)(video.FootprintAddressLow + 0x20); // B48D-B493
                bus.Read(0x2002);                                                   // B496
                bus.Write(0x2006, video.FootprintAddressHigh);                      // B499-B49C
                bus.Write(0x2006, video.FootprintAddressLow);                       // B49F-B4A2
                bus.Write(0x2007, video.FootprintTiles[x + 2]);                     // B4A5-B4A8
                bus.Write(0x2007, video.FootprintTiles[x + 3]);                     // B4AB-B4AE
            }
            while (y < 8);                                                          // B4B1-B4B3

            video.FootprintIndex++;                                                 // B4B5
            if ((video.FootprintIndex & 0x7F) >= 0x0D) video.FootprintIndex &= 0x80; // B4B8-B4C6
            video.FootprintIndex ^= 0x80;                                           // B4C9-B4CE
        }

        private static byte Rom(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(Bank, (ushort)address));
    }
}
