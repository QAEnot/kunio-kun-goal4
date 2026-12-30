using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>Local career only. The first pad follows the captain or the keeper.
    /// The assignment itself records which one, including across a pause.</summary>
    internal static class SoloCareerControl
    {
        private const byte Captain = 0, Keeper = 10, Select = 0x20;

        private static bool Enabled(ReadOnlySpan<byte> ram) =>
            ClassicStepState.Current is { PlayableCareer: true, Rules: null, Humans: null } &&
            ClassicImage.From(ram).PadCount == 1 && !new ClassicFieldState(ram).Shootout;

        // Kickoff setup rebuilds the pad map but the CPU flags can survive a goal.
        internal static void AfterSetup(Span<byte> ram)
        {
            if (Enabled(ram)) Assign(new ClassicPadWindow(ram), Captain);
        }

        internal static void Poll(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (!Enabled(ram) || cpu.MatchFlags != 0) return;
            var pads = new ClassicPadWindow(ram);
            if ((pads.Presses[0] & Select) == 0) return;
            byte current = pads.Assignments[0];
            if (current == Captain || current == Keeper)
                Assign(pads, current == Captain ? Keeper : Captain);
        }

        private static void Assign(ClassicPadWindow pads, byte player)
        {
            pads.Assignments[0] = player;
            pads.SetCpu(Captain, player != Captain);
            pads.SetCpu(Keeper, player != Keeper);
            pads.SaveKeepers(); // Animation $F2 restores these bits after a set piece.
        }
    }
}
