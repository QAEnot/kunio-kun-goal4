using Kunio.Game.Core;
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
        /// <summary>The visible number of an object in a configured match. Original and co-op careers retain their labels.</summary>
        public static int Number(int obj, MatchRules? rules, int fallback) =>
            rules is { JapanCareer: false } && (uint)obj <= HumanControl.LastObject
                ? TeamLineup.PositionNumber((obj & 1) ^ rules.HostTeam, obj >> 1) : fallback;

        /// <summary>Human IDs by object (0 for AI), or visible numbers when given the match rules.
        /// Leave rules null for input ownership and network name lookups.</summary>
        public static void Fill(ReadOnlySpan<byte> ram, HumanControl? humans, ReadOnlySpan<byte> padHumans, Span<int> byObject,
            MatchRules? rules = null)
        {
            if (byObject.Length < HumanControl.LastObject + 1) throw new ArgumentException("Twelve entries are required.", nameof(byObject));
            byObject.Slice(0, HumanControl.LastObject + 1).Clear();
            var image = new ClassicMatchState(ram);
            if (humans != null)
            {
                // In a shootout a captain can temporarily keep goal. The RAM slots point at the
                // current kicker and keeper while HumanControl retains their normal positions.
                if (rules is { JapanCareer: false } && image.Shootout)
                {
                    for (int pad = 0; pad < 2; pad++)
                    {
                        int obj = image.AssignedObject(pad);
                        if (obj <= HumanControl.LastObject) byObject[obj] = Number(obj, rules, 0);
                    }
                    return;
                }
                for (int h = 1; h <= HumanControl.Humans; h++)
                {
                    if (humans.IsBotPad(h)) continue;
                    byte obj = humans.Object(h);
                    if (obj <= HumanControl.LastObject) byObject[obj] = Number(obj, rules, h);
                }

                return;
            }

            for (int pad = 0; pad < padHumans.Length && pad < 4; pad++)
            {
                int obj = image.AssignedObject(pad);
                if (obj <= HumanControl.LastObject && padHumans[pad] != 0) byObject[obj] = Number(obj, rules, padHumans[pad]);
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
