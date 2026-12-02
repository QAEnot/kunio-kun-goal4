using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// The 14 national teams of the new modes (E13.g) in T358's numbering, and the original's roster behind each: 12 teams of six
    /// and Japan's twelve players split into Japan 1 (players 1-6) and Japan 2 (7-12). The map was found by comparing the player
    /// values T358 shows for all 84 players with the original rosters (research/notes/T358-LINEUP.md).
    /// </summary>
    public static class Teams
    {
        public const int Japan1 = 0, Japan2 = 1;

        // Original ids 4, 8 and 12 repeat Japan's roster and are not teams of their own.
        private static readonly byte[] Engine = { 0, 0, 11, 9, 14, 13, 7, 15, 2, 3, 10, 5, 6, 1 };

        /// <summary>The original's team id (low nibble of $052C/$052D).</summary>
        public static byte EngineTeam(int team) => Engine[Check(team)];

        /// <summary>The team (T358 id) and its character 0-5 of an original team id (low nibble of $052C/$052D) and roster index
        /// ($0532 + object): Japan's characters 7-12 are Japan 2; the original ids 4, 8 and 12 are Japan's roster again (E16.c).</summary>
        public static (int Team, int Character) FromEngine(int engineTeam, int rosterIndex)
        {
            engineTeam &= 0x0F;
            if (rosterIndex < 0 || rosterIndex >= 2 * TeamLineup.Positions) throw new ArgumentOutOfRangeException(nameof(rosterIndex));
            if ((engineTeam & 3) == 0 && engineTeam != 0 && Array.IndexOf(Engine, (byte)engineTeam) < 0) engineTeam = 0;
            if (engineTeam == 0) return rosterIndex >= TeamLineup.Positions ? (Japan2, rosterIndex - TeamLineup.Positions) : (Japan1, rosterIndex);
            int team = Array.IndexOf(Engine, (byte)engineTeam);
            if (team < 0) throw new ArgumentOutOfRangeException(nameof(engineTeam));
            return (team, rosterIndex % TeamLineup.Positions);
        }

        /// <summary>Roster index of the team's first character.</summary>
        public static byte FirstCharacter(int team) => Check(team) == Japan2 ? (byte)TeamLineup.Positions : (byte)0;

        /// <summary>The shirt number shown: 1-6, for Japan 2 7-12.</summary>
        public static int Number(int team, int character)
        {
            if (character < 0 || character >= TeamLineup.Positions) throw new ArgumentOutOfRangeException(nameof(character));
            return FirstCharacter(team) + character + 1;
        }

        private static int Check(int team) =>
            team >= 0 && team < MatchConfig.TeamCount ? team : throw new ArgumentOutOfRangeException(nameof(team));
    }
}
