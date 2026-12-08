using System;

namespace Kunio.Game.Core
{
    /// <summary>04:B4B2..B4C8: kickoff routing or the original four-pad loop.</summary>
    public static class ClassicInputDispatcher
    {
        /// <summary>Consumes post-sampling hold/press bytes. Not a match step.</summary>
        public static void Route(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ClassicStepState.Current?.Humans is { } humans) Flow.HumanWindow.Route(ram, humans, rom);   // E6.c: the pad window
            else if ((ram[0x5C] & 1) != 0) ClassicKickoffInput.Route(ram, rom);
            else
                for (int pad = 0; pad < 4; pad++) ClassicPadRouter.Route(ram, pad, rom);
        }
    }
}
