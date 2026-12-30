using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E6.d: the RAM's control bytes for a match with <see cref="HumanControl"/> (research/notes/TWELVE_PLAYERS.md §3.3). The original
    /// rewrites them for its four pads at every kickoff (00:BB13: `$0568..$056B` from 00:BDB9) and at every half (05:BB84: `$0650` bit 7
    /// from 05:BD02's list); with humans this runs after both, and after <see cref="MatchStarter.Start"/>:
    /// <list type="bullet">
    /// <item>`$0650+x` bit 7 clear for the objects humans drive, set for the others (the AI);</item>
    /// <item>`$068C/$068D` (the keepers' saved bit, restored after a set piece) from `$065A/$065B`, as 05:BBF4 does;</item>
    /// <item>the resident slots: `$0568/$0569` = the captains' objects (<see cref="HumanWindow.Resident"/>: without a captain the side's
    /// lowest-numbered human; `$FF`: a side without humans), `$056A/$056B` = the objects of the
    /// humans whose records <see cref="HumanWindow"/> keeps in slots 2/3 between routings (`$FF`: none). The window lends slots 2/3 to the
    /// other humans; with the four-pad line-up as humans this is the original's 0, 1, $0A, $0B.</item>
    /// </list>
    /// Not in a shootout (`$57` bit 5: <see cref="Penalties"/> assigns the kicker and keeper itself, E6.f).
    /// </summary>
    public static class HumanSetup
    {
        public static void Apply(Span<byte> ram, HumanControl humans)
        {
            var window = new ClassicPadWindow(ram);
            if (humans is null) throw new ArgumentNullException(nameof(humans));
            for (int x = 0; x <= HumanControl.LastObject; x++)
                window.SetCpu(x, humans.HumanOf(x) == 0);
            window.SaveKeepers();
            for (int slot = 0; slot < ClassicPadPoll.PadCount; slot++)
            {
                int h = HumanWindow.Resident(ram, humans, slot);
                window.Assignments[slot] = h == 0 ? HumanControl.None : humans.Object(h);
            }
        }

        /// <summary>The hook after 00:BB13 and 05:BB84: <see cref="Apply"/> when the running step's match has humans, outside a shootout.</summary>
        internal static void AfterSetup(Span<byte> ram)
        {
            if (ClassicStepState.Current?.Humans is { } humans && !new ClassicFieldState(ram).Shootout) Apply(ram, humans);
        }
    }
}
