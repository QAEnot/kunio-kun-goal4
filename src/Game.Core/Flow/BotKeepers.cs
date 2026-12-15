using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E28.c: the keepers of the bot levels (developer, 2026-12-15), not in the ROM or in T358. They apply to every keeper the AI plays
    /// ($0A/$0B with <c>$0650+X</c> bit 7) in a match with <see cref="MatchRules"/>:
    /// <list type="bullet">
    /// <item>Medium and Hard: the decision timer <c>$0668+X</c> runs out every team step (03:8015 caps a keeper at $22, a decision every
    /// second step unless it is nearest to the ball);</item>
    /// <item>Hard: the keeper tables indexed by class (<c>$04FD+X</c> bits 6-7) are read as class 3, the best keepers': the position spots
    /// 03:8901 (closer to the posts, further out), the dive gate 03:8AC4 ($FF: the dive is never skipped), the run-out distance 03:A597
    /// ($40); the reaction's random delay 03:A79E reads row 2 (mask 0).</item>
    /// </list>
    /// </summary>
    internal static class BotKeepers
    {
        /// <summary>Research only (BotKeeperTests): the keepers' level by side (index <c>X &amp; 1</c>) apart from the match's.</summary>
        [ThreadStatic] internal static BotSpeed[]? t_sides;

        /// <summary>The level of keeper <paramref name="x"/>: Normal for a field player, a keeper a human plays, or a match without rules.</summary>
        internal static BotSpeed Level(ReadOnlySpan<byte> ram, int x)
        {
            if (x < 0x0A || x > 0x0B || ram[0x650 + x] < 0x80) return BotSpeed.Normal;
            return t_sides is { } sides ? sides[x & 1] : T358Bots.Current;
        }

        /// <summary>03:8015 after the ranks: the keeper's decision timer of this step (Medium, Hard: low nibble 1, a decision every step).</summary>
        [ThreadStatic] internal static int t_mode;   // EXPERIMENT: 0 every step, 1 on a new ball movement, 2 never, 3 class only off

        internal static void Decisions(Span<byte> ram)
        {
            if (t_mode == 2) return;
            if (t_mode == 1 && ram[0x459 + 0x0C] >= 0x80) return;
            for (int x = 0x0A; x <= 0x0B; x++)
                if (Level(ram, x) != BotSpeed.Normal) ram[0x668 + x] = (byte)((ram[0x668 + x] & 0xF0) | 1);
        }

        /// <summary>The class row keeper <paramref name="x"/> reads in a keeper table (Hard: 3).</summary>
        internal static int Class(ReadOnlySpan<byte> ram, int x, int original) => t_mode != 3 && Level(ram, x) == BotSpeed.Hard ? 3 : original;

        /// <summary>03:A79E: the row of the reaction's random mask for keeper <paramref name="x"/> (Hard: 2, mask 0).</summary>
        internal static int ReactionRow(ReadOnlySpan<byte> ram, int x, int original) => t_mode != 3 && Level(ram, x) == BotSpeed.Hard ? 2 : original;
    }
}
