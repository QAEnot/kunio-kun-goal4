using System;

namespace Kunio.Game.Core
{
    /// <summary>Initial field and weather selection, 05:B9C4..BA8D.</summary>
    public static class ClassicStartEnvironment
    {
        public static void Initialize(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            TeamRecord? right = TeamRecord.Current(1);                          // E7.n
            ram[0x529] = right?.Stadium ?? Read(rom, 0xBA8E + ((ram[0x52D] & 15) >> 2));
            ram[0x1C] = (byte)(NesRandom.Next(ram) & 3);
            int team = (ram[0x54A] < 0x80 ? 11 : ram[0x52D]) & 15;
            ram[0x1D] = (byte)(team << 2);
            int row = ram[0x54A] >= 0x80 && right != null ? right.WeatherRow : Read(rom, 0xBA92 + team);
            int index = (ram[0x1C] | row) & 15;
            ram[0x5FB] = (byte)(Read(rom, 0xBAA2 + index) & 3);
            ram[0x494] = 0;
            ram[0x495] = 0;
            for (int x = 0; x < 5; x++)
            {
                int y = SelectWeather(ram, rom, x);
                int destination = x < 2 ? 0x494 : 0x495;
                int table = x < 2 ? 0xBB29 : 0xBB2A;
                ram[destination] |= (byte)(Read(rom, table + y) & Read(rom, 0xBAB2 + x));
            }
            if (ram[0x5FB] == 2)
            {
                ram[0x494] &= 0xF0;
                return;
            }
            ram[0x1C] = (byte)((ram[0x494] & 15) << 2);
            index = (NesRandom.Next(ram) & 3) | ram[0x1C];
            ram[0x5FB] |= (byte)(Read(rom, 0xBB33 + index) & 0x70);
        }

        private static int SelectWeather(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            // BA60 is LDA $C005, not JSR $C005. It must not advance RNG.
            ram[0x1C] = rom.ReadByte(ClassicRomAddress.Source(7, 0xC005));
            int y = x == 4 ? 0 : Read(rom, 0xBAB7 + ((x & 3) | ram[0x1D])) << 1;
            ram[0x2C] = Read(rom, 0xBAF7 + y);
            ram[0x2D] = Read(rom, 0xBAF8 + y);
            int offset = ram[0x1C] >= 0x80 ? 0 : ram[0x1C] & 7;
            int address = (ram[0x2C] | ram[0x2D] << 8) + offset;
            return (Read(rom, address) << 1) & 0xFF;
        }

        private static byte Read(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
