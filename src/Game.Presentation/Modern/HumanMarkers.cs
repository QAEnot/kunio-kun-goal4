using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// E6.h: which human number the presentation shows over each footballer (research/notes/TWELVE_PLAYERS.md §3.7). With the four-pad
    /// line-up the humans are the pads' (`$0568+pad` with <c>MatchStart.PadHumans</c>); with <see cref="HumanControl"/> every human's
    /// object, whether or not the human sits in a RAM slot. (The ROM's own markers still follow the four slots.)
    /// </summary>
    public static class HumanMarkers
    {
        /// <summary>The human number (1-12, 0 = the AI's) of each object 0-$0B into <paramref name="byObject"/> (12 entries).</summary>
        public static void Fill(ReadOnlySpan<byte> ram, HumanControl? humans, ReadOnlySpan<byte> padHumans, Span<int> byObject)
        {
            if (byObject.Length < HumanControl.LastObject + 1) throw new ArgumentException("Twelve entries are required.", nameof(byObject));
            byObject.Slice(0, HumanControl.LastObject + 1).Clear();
            if (humans != null)
            {
                for (int h = 1; h <= HumanControl.Humans; h++)
                {
                    byte obj = humans.Object(h);
                    if (obj <= HumanControl.LastObject) byObject[obj] = h;
                }

                return;
            }

            for (int pad = 0; pad < padHumans.Length && pad < 4; pad++)
            {
                int obj = ram[0x568 + pad];
                if (obj <= HumanControl.LastObject && padHumans[pad] != 0) byObject[obj] = padHumans[pad];
            }
        }

        /// <summary>The human whose input RAM pad slot <paramref name="pad"/> carries (the pause owner, <see cref="PauseFlow.Owner"/>); 0: none.</summary>
        public static int PadHuman(ReadOnlySpan<byte> ram, HumanControl? humans, ReadOnlySpan<byte> padHumans, int pad)
        {
            if ((uint)pad >= 4) throw new ArgumentOutOfRangeException(nameof(pad));
            if (humans != null) return HumanWindow.Resident(ram, humans, pad);
            return pad < padHumans.Length ? padHumans[pad] : 0;
        }
    }
}
