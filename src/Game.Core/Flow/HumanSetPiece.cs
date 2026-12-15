using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E6.e: set pieces in a match with <see cref="HumanControl"/> (research/notes/TWELVE_PLAYERS.md §3.4; developer 2026-12-08: the AI
    /// takes them for the human). The original's taker table 01:BF7E names only objects 2-9 and the keepers, which its four pads never
    /// drive outside the keepers, whose bit 7 01:BE88 sets itself (restored by animation $F2 from `$068C/$068D`). A human taker's action
    /// $30 never ends the set piece (E6.a probe: `$59` = 6, `$5C` = $44 forever), so:
    /// <list type="bullet">
    /// <item><see cref="Take"/>, after 01:BE88: an outfield taker (`$04D6` &lt; $0A) driven by a human gets `$0650` bit 7 (the AI);</item>
    /// <item><see cref="GiveBack"/>, when the match leaves sub-screen 6 (07:C7D0 back to play, or any other way): every outfield object a
    /// human drives gets bit 7 cleared again, from <see cref="HumanControl"/>. No other state: the RAM bit and the humans' objects say it
    /// all, so snapshots need nothing more. The keepers stay the ROM's.</item>
    /// </list>
    /// </summary>
    public static class HumanSetPiece
    {
        private const int Keeper = 0x0A;

        public static void Take(Span<byte> ram, HumanControl humans)
        {
            if (humans is null) throw new ArgumentNullException(nameof(humans));
            int taker = ram[0x4D6];
            if (taker < Keeper && humans.HumanOf(taker) != 0) ram[0x650 + taker] |= 0x80;
        }

        /// <summary>E25.g (developer 2026-12-15, not the ROM; a match with rules): after 01:BE88 the keepers take back their control bit
        /// from `$068C/$068D` (as animation command $F2 does when the set piece ends), except the keeper who takes it (`$04D6`).</summary>
        public static void KeepersStay(Span<byte> ram)
        {
            int taker = ram[0x4D6];
            if (taker != Keeper) ram[0x650 + Keeper] = (byte)((ram[0x650 + Keeper] & 0x7F) | ram[0x68C]);
            if (taker != Keeper + 1) ram[0x650 + Keeper + 1] = (byte)((ram[0x650 + Keeper + 1] & 0x7F) | ram[0x68D]);
        }

        public static void GiveBack(Span<byte> ram, HumanControl humans)
        {
            if (humans is null) throw new ArgumentNullException(nameof(humans));
            for (int x = 0; x < Keeper; x++)
                if (humans.HumanOf(x) != 0) ram[0x650 + x] &= 0x7F;
        }
    }
}
