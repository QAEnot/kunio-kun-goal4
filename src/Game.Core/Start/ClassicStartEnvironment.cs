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
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            TeamRecord? right = TeamRecord.Current(1);                          // E7.n
            cpu.Continent = right?.Stadium ?? Read(rom, 0xBA8E + ((cpu.Team(1).Identity & 15) >> 2));
            scratch[0x1C] = (byte)(NesRandom.Next(ram) & 3);
            int team = (cpu.CupRound < 0x80 ? 11 : cpu.Team(1).Identity) & 15;
            scratch[0x1D] = (byte)(team << 2);
            int row = cpu.CupRound >= 0x80 && right != null ? right.WeatherRow : Read(rom, 0xBA92 + team);
            int index = (scratch[0x1C] | row) & 15;
            cpu.Surface = (byte)(Read(rom, 0xBAA2 + index) & 3);
            cpu.WeatherOptions = 0;
            cpu.WeatherDirection = 0;
            for (int x = 0; x < 5; x++)
            {
                int y = SelectWeather(ram, rom, x);
                ref byte destination = ref (x < 2 ? ref cpu.WeatherOptions : ref cpu.WeatherDirection);
                int table = x < 2 ? 0xBB29 : 0xBB2A;
                destination |= (byte)(Read(rom, table + y) & Read(rom, 0xBAB2 + x));
            }
            if (cpu.Surface == 2)
            {
                cpu.WeatherOptions &= 0xF0;
                return;
            }
            scratch[0x1C] = (byte)((cpu.WeatherOptions & 15) << 2);
            index = (NesRandom.Next(ram) & 3) | scratch[0x1C];
            cpu.Surface |= (byte)(Read(rom, 0xBB33 + index) & 0x70);
        }

        private static int SelectWeather(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            // BA60 is LDA $C005, not JSR $C005. It must not advance RNG.
            scratch[0x1C] = rom.ReadByte(ClassicRomAddress.Source(7, 0xC005));
            int y = x == 4 ? 0 : Read(rom, 0xBAB7 + ((x & 3) | scratch[0x1D])) << 1;
            scratch[0x2C] = Read(rom, 0xBAF7 + y);
            scratch[0x2D] = Read(rom, 0xBAF8 + y);
            int offset = scratch[0x1C] >= 0x80 ? 0 : scratch[0x1C] & 7;
            int address = (scratch[0x2C] | scratch[0x2D] << 8) + offset;
            return (Read(rom, address) << 1) & 0xFF;
        }

        private static byte Read(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
