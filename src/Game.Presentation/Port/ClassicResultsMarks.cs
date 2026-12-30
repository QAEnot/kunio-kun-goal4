using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// The direct PPU writes of 05:8953 (menu 2 setup 8731 and menu 9) and 05:8947 (8953 without the marks): the
    /// marks of the twelve teams, then the three numbers <c>$0558</c>, <c>$0557</c>, <c>$0555</c> (8A11 + 8A34). The
    /// password that follows goes through EFAD and is drawn by <see cref="ClassicVramDispatch"/>. The RAM effects are
    /// Core's (ClassicMenuScreen9); this runs on a copy of the RAM.
    /// </summary>
    public static class ClassicResultsMarks
    {
        private const int Bank = 5;

        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, bool marks)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            if (marks)
            {
                for (int x = 0; x < 0x0C; x++)                                      // 895C..899C
                {
                    int y = Rom(rom, 0x89FA + x * 2);
                    scratch[0x1C] = game.LeagueResult(y);
                    int n = scratch[0x1C] & 3;
                    if (n == 0) continue;
                    scratch[0x1D] = (byte)n;
                    bus.Read(0x2002);
                    bus.Write(0x2006, Rom(rom, 0x89E2 + x * 2));
                    bus.Write(0x2006, Rom(rom, 0x89E1 + x * 2));
                    for (int i = 0; i < n; i++)
                    {
                        bus.Write(0x2007, (byte)(scratch[0x1C] >= 0x80 ? 0x16 : 0x17));
                        scratch[0x1C] <<= 1;
                    }
                }
            }
            Number(ram, rom, bus, game.LeagueWins, 0);                              // 899E..89BC
            Number(ram, rom, bus, game.LeagueLosses, 2);
            Number(ram, rom, bus, game.LeaguePoints, 4);
        }

        // 8A11: units/tens/hundreds by repeated subtraction; 8A34: hundreds, tens, units to the PPU address
        // 05:8A67[Y], leading zeros as tile 2, digits | $80.
        private static void Number(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, byte value, int y)
        {
            var scratch = new ClassicImage(ram).Scratch;
            scratch[0x30] = value;
            scratch[0x31] = scratch[0x32] = 0;
            while (scratch[0x30] >= 10)
            {
                scratch[0x30] -= 10;
                if (++scratch[0x31] == 10) { scratch[0x31] = 0; scratch[0x32]++; }
            }
            bus.Read(0x2002);
            bus.Write(0x2006, Rom(rom, 0x8A68 + y));
            bus.Write(0x2006, Rom(rom, 0x8A67 + y));
            scratch[0x21] = 0;
            scratch[0x30] |= 0x80;
            for (int d = 2; d >= 0; d--)
            {
                byte a = scratch[0x30 + d];
                if (a != 0) { scratch[0x21]--; a |= 0x80; }
                else if (scratch[0x21] >= 0x80) a |= 0x80;
                else a = 0x02;
                bus.Write(0x2007, a);
            }
        }

        private static byte Rom(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(Bank, (ushort)address));
    }
}
