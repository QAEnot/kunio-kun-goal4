using System;

namespace Kunio.Game.Core
{
    /// <summary>Match reset and initial rain parameter, 05:BB47..BB79.</summary>
    public static class ClassicStartReset
    {
        /// <summary>
        /// Resets scores, half, side counters and puddles. Mode high nibble zero
        /// or bit 7 selects fresh environment; other modes keep current weather.
        /// The menu may invoke this more than once before kickoff.
        /// </summary>
        public static void Initialize(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            cpu.Puddles = 0;
            cpu.Team(0).Score = 0;
            cpu.Team(1).Score = 0;
            cpu.HalfIndex = 0;
            cpu.Team(0).SideFlags = 0;
            cpu.Team(1).SideFlags = 0;
            int mode = cpu.Mode & 0xF0;
            if (mode == 0 || mode >= 0x80) ClassicStartEnvironment.Initialize(ram, rom);
            int index = (cpu.WeatherOptions & 15) << 1;
            if (NesRandom.Next(ram) >= 0x80) index++;
            cpu.WeatherBias = rom.ReadByte(ClassicRomAddress.Source(5, (ushort)(0xBB7A + index)));
        }
    }
}
