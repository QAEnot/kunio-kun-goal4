using System;

namespace Kunio.Game.Core
{
    /// <summary>Normal confirmation transition 05:929B..92AD, before menu display.</summary>
    public static class ClassicStartTransition
    {
        /// <summary>
        /// Updates conditions, field/control state and team stats, then leaves
        /// screen 0/sub 0 before kickoff setup. This is not the 05:97C3 options exit.
        /// Roster, formations, human count and environment must already be initialized.
        /// </summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, bool japanCareer = false)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ClassicHalfTimeCondition.Run(ram, rom);
            ram[0x5CC] = 0;
            ram[0x58] = 0;
            ram[0x59] = 0;
            ClassicSecondHalfSetup.Run(ram, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1F);
            ClassicTeamStats.Run(ram, rom, japanCareer);
        }
    }
}
