using System;

namespace Kunio.Game.Core
{
    /// <summary>04:B4B2..B4C8: kickoff routing or the original four-pad loop.</summary>
    public static class ClassicInputDispatcher
    {
        /// <summary>Consumes post-sampling hold/press bytes. Not a match step.</summary>
        public static void Route(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ClassicStepState.Current?.Humans is { } humans) Flow.HumanWindow.Route(ram, humans, rom);   // E6.c: the pad window
            else if ((cpu.MatchFlags & 1) != 0) ClassicKickoffInput.Route(ram, rom);
            else
                for (int pad = 0; pad < ClassicPadPoll.PadCount; pad++) ClassicPadRouter.Route(ram, pad, rom);
        }
    }
}
