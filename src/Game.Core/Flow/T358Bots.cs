using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E28.a: the bot levels of a match with <see cref="MatchRules"/>, T358's bot speed <c>$070B</c> (research/notes/T358.md, "Bot speed").
    /// <see cref="BotSpeed.Normal"/> is the original AI (developer, 2026-12-01); Medium and Hard are the hack's speeds 1 and 2, which change
    /// two things and nothing else:
    /// <list type="bullet">
    /// <item>06:99FC (the planar vector, <see cref="ClassicPlanarMotion"/>) calls 16:9C20: a player whose <c>$0650+X</c> has bit 7 (a bot) takes
    /// the vector table 06:9A57 with the integer part of each non-zero component one pixel larger (speed 2, and at speed 1 the taker
    /// <c>$04D6</c> of a set piece, <c>$59</c> = 6) or three larger (speed 1);</item>
    /// <item>03:8D9E and 03:98CC, where the AI stores its next action <c>$0479+X</c>, call 07:A985: at speed 2 the action $21 becomes $1D
    /// (movement 06:8437, a run at profile 5), for field players and for keepers whose <c>$067C+X</c> is not 0, never for the taker of a
    /// set piece.</item>
    /// </list>
    /// The hack's bots move one pixel faster at speed 0 as well; that one stays the original (the developer's Normal).
    /// </summary>
    internal static class T358Bots
    {
        /// <summary>The level of the step running on this thread; Normal outside a match with rules.</summary>
        // Prime uses player inputs. Forced CPU actions such as set pieces keep the original speed.
        internal static BotSpeed ForSide(int side) => ClassicStepState.Current?.Rules?.BotForSide(side) switch
        {
            BotSpeed.Medium => BotSpeed.Medium,
            BotSpeed.Hard => BotSpeed.Hard,
            BotSpeed.R5 => BotSpeed.R5,
            _ => BotSpeed.Normal
        };

        // The extra E28.c-e interventions belong only to Medium and Hard.
        internal static BotSpeed Coaching(int side)
        {
            BotSpeed level = ForSide(side);
            return level == BotSpeed.R5 ? BotSpeed.Normal : level;
        }

        /// <summary>16:9C20: pixels added to each non-zero component of the vector of object <paramref name="x"/> (0: the original's table).</summary>
        internal static int VectorBoost(ReadOnlySpan<byte> ram, int x, BotSpeed level)
        {
            if (level == BotSpeed.Normal || ram[0x650 + x] < 0x80) return 0;
            if (SetPieceTaker(ram, x)) return 1;
            return level == BotSpeed.Medium ? 3 : 1;
        }

        /// <summary>16:9C57 for a boosted table: the original's entry with <paramref name="boost"/> pixels more on each non-zero word, away from 0.</summary>
        internal static void Boost(Span<byte> ram, int low, int boost)
        {
            int word = ram[low] | ram[low + 1] << 8;
            if (word == 0) return;
            word = word < 0x8000 ? word + (boost << 8) : word - (boost << 8);
            ram[low] = (byte)word;
            ram[low + 1] = (byte)(word >> 8);
        }

        /// <summary>07:A985: the action the AI stores in <c>$0479+X</c> at <paramref name="level"/>.</summary>
        internal static byte Action(ReadOnlySpan<byte> ram, int x, byte action, BotSpeed level)
        {
            if (x >= 0x0A && ram[0x67C + x] == 0) return action;
            if ((level != BotSpeed.Hard && level != BotSpeed.R5) || action != 0x21 || SetPieceTaker(ram, x)) return action;
            return 0x1D;
        }

        private static bool SetPieceTaker(ReadOnlySpan<byte> ram, int x) => ram[0x59] == 6 && x == ram[0x4D6];
    }
}
