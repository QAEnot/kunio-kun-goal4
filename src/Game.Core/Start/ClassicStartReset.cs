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
            ram[0x5F1] = 0;
            ram[0x52E] = 0;
            ram[0x52F] = 0;
            ram[0x559] = 0;
            ram[0x52A] = 0;
            ram[0x52B] = 0;
            int mode = ram[0x57] & 0xF0;
            if (mode == 0 || mode >= 0x80) ClassicStartEnvironment.Initialize(ram, rom);
            int index = (ram[0x494] & 15) << 1;
            if (NesRandom.Next(ram) >= 0x80) index++;
            ram[0x603] = rom.ReadByte(ClassicRomAddress.Source(5, (ushort)(0xBB7A + index)));
        }
    }
}
