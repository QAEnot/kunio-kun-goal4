using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// The rules of a match that the original does not have (E13.d): length of the halves, overtime, what a level score leads to. Part of the
    /// match's setting like the view rule: the same for all peers, constant during the match, not in snapshots. A match without rules
    /// is the original's.
    /// <para>Halves are counted in $0559: 0 and 1, then 2 and 3 in overtime; overtime halves are played out (developer, 2026-12-01).
    /// Between halves the original's menu is replaced by its exit (05:929B) with no waiting step; <see cref="ClassicMatch.HalfBreak"/> tells the host,
    /// which may hold the match there. T358: research/notes/T358-MATCH.md.</para>
    /// </summary>
    public sealed class MatchRules
    {
        public MatchRules(int halfSeconds, bool overtime, int overtimeSeconds, bool penalties, MatchMode mode = MatchMode.Minibattle)
        {
            if (mode != MatchMode.Minibattle && mode != MatchMode.PenaltyTournament && mode != MatchMode.PenaltyTraining)
                throw new ArgumentOutOfRangeException(nameof(mode));
            if (halfSeconds < MatchConfig.MinHalfSeconds || halfSeconds > MatchConfig.MaxHalfSeconds) throw new ArgumentOutOfRangeException(nameof(halfSeconds));
            if (overtimeSeconds < MatchConfig.MinOvertimeSeconds || overtimeSeconds > MatchConfig.MaxOvertimeSeconds) throw new ArgumentOutOfRangeException(nameof(overtimeSeconds));
            HalfSeconds = halfSeconds;
            Overtime = overtime;
            OvertimeSeconds = overtimeSeconds;
            Penalties = penalties;
            Mode = mode;
        }

        public MatchRules(MatchConfig config)
            : this((config ?? throw new ArgumentNullException(nameof(config))).HalfSeconds, config.Overtime, config.OvertimeSeconds, config.Penalties, config.Mode)
        {
        }

        public int HalfSeconds { get; }
        public bool Overtime { get; }
        public int OvertimeSeconds { get; }
        public bool Penalties { get; }

        /// <summary>A match, or one of the two PK modes (E13.e): they start with the shootout (<see cref="Flow.Penalties"/>).</summary>
        public MatchMode Mode { get; }

        /// <summary>PK training: the shootout never ends and a kick has 10 minutes.</summary>
        public bool EndlessShootout => Mode == MatchMode.PenaltyTraining;

        /// <summary>Half $0559 is followed by another one (its end shows no result).</summary>
        public bool HalfContinues(ReadOnlySpan<byte> ram) => ram[0x559] switch
        {
            0 => true,
            1 => Overtime && Level(ram),
            2 => true,
            _ => false,
        };

        /// <summary>The match is over: the original's main menu, which a match with rules never runs.</summary>
        public static bool IsOver(ReadOnlySpan<byte> ram) => ram[0x58] == 2 && ram[0x59] == 1;

        internal static bool Level(ReadOnlySpan<byte> ram) => ram[0x52E] == ram[0x52F];

        /// <summary>After 07:C91A left sub-screen <paramref name="previous"/>: the screens the rules choose instead. Returns true at a break
        /// between halves.</summary>
        internal bool AfterScreen(Span<byte> ram, ClassicPrgRom rom, byte previous)
        {
            if (previous == 0x03 && ram[0x58] == 0 && (ram[0x59] == 0x07 || ram[0x59] == 0x09 || ram[0x59] == 0x0B))
            {
                // 7: the half-time scoreboard, 9: the winner, $0B: the scoreboard with the team names, then penalties or the end.
                ram[0x59] = HalfContinues(ram) ? (byte)0x07 : Level(ram) ? (byte)0x0B : (byte)0x09;
                return false;
            }

            if (previous == 0x0C && !Penalties)
            {
                ram[0x57] &= 0xDF;                                              // a draw: over, as $0A leaves it
                ram[0x58] = 2;
                ram[0x59] = 1;
                return false;
            }

            if (previous != 0x08 || ram[0x58] != 2 || ram[0x59] != 4) return false;
            ClassicStartTransition.Run(ram, rom);
            MatchStarter.MenuRemains(ram);
            // The kickoff alternates (T358): bit 0 marks the team that does not kick off.
            bool left = (ram[0x559] & 1) == 0;
            ram[0x52A] = left ? (byte)0 : (byte)1;
            ram[0x52B] = left ? (byte)1 : (byte)0;
            MatchStarter.SetClock(ram, ram[0x559] < 2 ? HalfSeconds : OvertimeSeconds);
            return true;
        }
    }
}
