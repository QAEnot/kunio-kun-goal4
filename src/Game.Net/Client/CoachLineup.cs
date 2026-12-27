using System;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Net.Client
{
    /// <summary>Locker-room decisions for a six-pad team. Only the visible player cards enter the ratings.
    /// These are coaching preferences, independent of the simulator's shot and collision calculations.</summary>
    public static class CoachLineup
    {
        private const int Size = TeamLineup.Positions;

        /// <summary>The same fields as PlayerCards.Read, using the actual match roster (including custom teams).</summary>
        public static PlayerCard Card(TeamRecord record, int teamId, int character)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));
            int row = Teams.Number(teamId, character) - 1;
            int contact = record.Roster(row, 2);
            return new PlayerCard(record.Roster(row, 0), 20 - 4 * (contact & 3), record.Roster(row, 1) & 3, contact >> 6);
        }

        // 01:BD00 and the tactics screen, research/notes/T358-LINEUP.md.
        public static string Role(Formation formation, int position)
        {
            if ((byte)formation > (byte)Formation.F221) throw new ArgumentOutOfRangeException(nameof(formation));
            return position switch
            {
                0 => "MF",
                1 => "FW",
                2 => formation == Formation.F221 ? "MF" : "FW",
                3 => formation == Formation.F122 ? "MF" : "DF",
                4 => "DF",
                TeamLineup.Goalkeeper => "GK",
                _ => throw new ArgumentOutOfRangeException(nameof(position))
            };
        }

        // Reference conditions for pairing and selection: running on plain terrain without the ball.
        // 06:99BC row 0 minus 06:99E0 gives A an 8-unit advantage over B/C/D, which tie.
        // Other terrain and carrying can change this order (ClassicPlanarMotion.SetVelocity).
        private static int Pace(PlayerCard card) => card.Speed == 0 ? 8 : 0;

        /// <summary>Common scale across line-ups and strategies. The AI behaviour icon is irrelevant to a human pad.</summary>
        public static int Strength(TeamRecord record, int teamId)
        {
            int score = 0;
            for (int c = 0; c < Size; c++)
            {
                PlayerCard card = Card(record, teamId, c);
                score += card.Hp + card.Strength + Pace(card);
            }
            return score;
        }

        /// <summary>Pick the highest-rated permutation for a defensive (-1), balanced (0) or attacking (+1) shape.
        /// Side is the MatchConfig team index, before any HostTeam swap.</summary>
        public static TeamLineup Pick(TeamRecord record, int teamId, int side, int strategy, bool roles = false)
        {
            if ((uint)side > 1) throw new ArgumentOutOfRangeException(nameof(side));
            Formation formation = strategy switch
            {
                -1 => Formation.F221,
                0 => Formation.F212,
                1 => Formation.F122,
                _ => throw new ArgumentOutOfRangeException(nameof(strategy))
            };
            var ratings = new int[Size, Size];
            for (int c = 0; c < Size; c++)
            {
                PlayerCard card = Card(record, teamId, c);
                // HP contributes to shot power (ClassicShot) and to duels with contact strength
                // (06:AF63). Prioritize the keeper in duels, pace in midfield and power up front.
                int duel = card.Hp + card.Strength;
                for (int slot = 0; slot < Size; slot++)
                {
                    ratings[slot, c] = roles ? slot switch
                    {
                        1 => 3 * card.Hp + 2 * Pace(card) + card.Strength,
                        3 => duel + 2 * card.Strength + Pace(card),
                        4 => 2 * duel + card.Strength + (strategy < 0 ? 2 * Pace(card) : 0),
                        TeamLineup.Goalkeeper => 5 * duel,
                        _ => duel + 3 * Pace(card) + (strategy > 0 ? card.Hp : 0)
                    } : Role(formation, slot) switch
                    {
                        "GK" => 3 * duel,
                        "DF" => duel + card.Strength,
                        "MF" => duel + 2 * Pace(card),
                        "FW" => 2 * card.Hp + Pace(card),
                        _ => throw new InvalidOperationException()
                    };
                }
            }

            var best = new byte[Size];
            var order = new byte[Size];
            int high = int.MinValue;
            Search(0, 0, 0);
            TeamLineup pads = TeamLineup.Default(side, Size);
            return new TeamLineup(formation, best, pads.Controllers, pads.Captain);

            // Just 6! assignments. Ascending character order gives stable ties for identical cards.
            void Search(int slot, int used, int score)
            {
                if (slot == Size)
                {
                    if (score <= high) return;
                    high = score;
                    order.CopyTo(best, 0);
                    return;
                }
                for (byte c = 0; c < Size; c++)
                {
                    if ((used & (1 << c)) != 0) continue;
                    order[slot] = c;
                    Search(slot + 1, used | (1 << c), score + ratings[slot, c]);
                }
            }
        }
    }
}
