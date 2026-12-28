using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>Changes a match's RAM in place (E14.n: the half settings of a held break).</summary>
    public delegate void RamEdit(Span<byte> ram);

    /// <summary>
    /// The rules of a match that the original does not have (E13.d): length of the halves, overtime, what a level score leads to. Part of the
    /// match's setting like the view rule: the same for all peers, constant during the match, not in snapshots. A match without rules
    /// is the original's.
    /// <para>Halves are counted in $0559: 0 and 1, then 2 and 3 in overtime; overtime halves are played out (developer, 2026-12-01).
    /// Between halves the original's menu is replaced by its exit (05:929B) with no waiting step; <see cref="ClassicMatch.HalfBreak"/> tells the host,
    /// which may hold the match there. T358: research/notes/T358-MATCH.md.</para>
    /// <para>E14.n: with <see cref="HoldsBreaks"/> the break stops before that exit, where the original's 02/04 menu would open; the host
    /// shows its own half settings, writes their choices as 02/07 does (<see cref="WriteLineup"/>) and resumes with <see cref="EndBreak"/>.</para>
    /// </summary>
    public sealed class MatchRules
    {
        public MatchRules(int halfSeconds, bool overtime, int overtimeSeconds, bool penalties, MatchMode mode = MatchMode.Minibattle, bool holdsBreaks = false,
            ShotRule shotRule = ShotRule.Hack, BotSpeed botSpeed = BotSpeed.Normal, SkillRule skillRule = SkillRule.Hack, int simulationFps = 20)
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
            HoldsBreaks = holdsBreaks;
            if (shotRule != ShotRule.Original && shotRule != ShotRule.Hack) throw new ArgumentOutOfRangeException(nameof(shotRule));
            ShotRule = shotRule;
            if (botSpeed > BotSpeed.R5) throw new ArgumentOutOfRangeException(nameof(botSpeed));
            BotSpeed = botSpeed;
            _botSpeed1 = botSpeed;
            PrimeTeams = mode == MatchMode.Minibattle && botSpeed == BotSpeed.Prime ? 3 : 0;
            if (skillRule != SkillRule.Original && skillRule != SkillRule.Hack) throw new ArgumentOutOfRangeException(nameof(skillRule));
            SkillRule = skillRule;
            SimulationFps = MatchRate.Validate(simulationFps);
        }

        public MatchRules(MatchConfig config, bool holdsBreaks = false)
            : this((config ?? throw new ArgumentNullException(nameof(config))).HalfSeconds, config.Overtime, config.OvertimeSeconds, config.Penalties, config.Mode, holdsBreaks,
                config.ShotRule, config.BotSpeed, config.SkillRule, config.SimulationFps)
        {
            HostTeam = config.HostTeam;
            _botSpeed1 = config.BotSpeed1;
            PrimeTeams = config.PrimeTeams;
            GoalReplays = config.GoalReplays;
            ReplaySeconds = config.ReplaySeconds;
            ReplaySlowdown = config.ReplaySlowdown;
            _cpuOnly = config.Humans(0) == 0 && config.Humans(1) == 0;
        }

        /// <summary>Logical team on RAM side zero. Used to keep labels stable when the two sides swap.</summary>
        public int HostTeam { get; }
        public bool GoalReplays { get; }
        public int ReplaySeconds { get; } = GoalReplay.MaxSeconds;
        public int ReplaySlowdown { get; } = GoalReplay.MaxSlowdown;
        private readonly bool _cpuOnly;
        public bool LocalCpuVsCpu => _cpuOnly && !Netplay;

        /// <summary>Shared by the network simulation and the client's picture, including after a snapshot restore.</summary>
        public static MatchRules ForNetplay(MatchConfig config, bool japanCareer = false)
        {
            if (config is null) throw new ArgumentNullException(nameof(config));
            if (config.BotSpeed != config.BotSpeed1) throw new ArgumentException("Separate bot levels are local only.", nameof(config));
            return new MatchRules(config, holdsBreaks: config.Humans(0) + config.Humans(1) > 0 || config.UsesPrime)
                { Netplay = true, JapanCareer = japanCareer };
        }

        public bool Netplay { get; private set; }
        public bool JapanCareer { get; private set; }
        /// <summary>E32.n: the human ball carrier's controls take precedence over calls to teammates.</summary>
        public bool PrioritizeBallOwner => Netplay;

        /// <summary>E14.n: a break between halves waits for <see cref="EndBreak"/> (the captains' half settings); the RAM stays where the
        /// original's half-time menu would start (<c>$58</c> = 2, <c>$59</c> = 4, <c>$0559</c> the next half). A step there throws.</summary>
        public bool HoldsBreaks { get; }

        /// <summary>E23: the super shots (<see cref="Flow.ShotRule"/>; <see cref="T358Supers"/> for Hack).</summary>
        public ShotRule ShotRule { get; }

        /// <summary>E28.a: the bots' level (<see cref="T358Bots"/>); Normal is the original AI.</summary>
        public BotSpeed BotSpeed { get; }
        private readonly BotSpeed _botSpeed1;
        /// <summary>Side is the RAM object parity. The host can put either logical team on the left.</summary>
        public BotSpeed BotForSide(int side) => side == HostTeam ? BotSpeed : _botSpeed1;
        internal int PrimeTeams { get; }
        public bool UsesPrime => PrimeTeams != 0;

        /// <summary>E32.c: the character skills (<see cref="Flow.SkillRule"/>; <see cref="T358Skills"/> for Hack). The game setting: <see cref="MatchConfig.SkillRule"/> (E32.f).</summary>
        public SkillRule SkillRule { get; }
        public int SimulationFps { get; }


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
            if (!HoldsBreaks) Resume(ram, rom);
            return true;
        }

        /// <summary>The held break (<see cref="HoldsBreaks"/>) of <paramref name="state"/>'s match is waiting for <see cref="EndBreak"/>.</summary>
        public static bool Held(ClassicStepState state) =>
            (state ?? throw new ArgumentNullException(nameof(state))).HalfBreak && state.Rules is { HoldsBreaks: true };

        /// <summary>E14.n: the half settings of a held break are written; the match leaves the break as the original's menu does when both
        /// teams choose to play on (05:929B), and the next step is the kickoff setup.</summary>
        public void EndBreak(Span<byte> ram, ClassicPrgRom rom, ClassicStepState state)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (state is null) throw new ArgumentNullException(nameof(state));
            if (!Held(state) || state.Rules != this) throw new InvalidOperationException("No held break of these rules.");
            Resume(ram, rom);
            state.HalfBreak = false;
        }

        /// <summary>
        /// The bytes 02/07 (<see cref="ClassicMenuScreen7"/>) writes for engine side <paramref name="side"/> (0 left, 1 right): the formation
        /// <c>$0530</c> + side (9D39) and the character of each position, <c>$0532</c> + side + 2 × position (its swaps), as
        /// <paramref name="firstCharacter"/> + the line-up's character. The controllers and captain are not 02/07's.
        /// </summary>
        public static void WriteLineup(Span<byte> ram, int side, TeamLineup lineup, byte firstCharacter)
        {
            ClassicRam.Validate(ram);
            if (side != 0 && side != 1) throw new ArgumentOutOfRangeException(nameof(side));
            if (lineup is null) throw new ArgumentNullException(nameof(lineup));
            ram[0x530 + side] = (byte)lineup.Formation;
            for (int i = 0; i < TeamLineup.Positions; i++) ram[0x532 + side + 2 * i] = (byte)(firstCharacter + lineup.Characters[i]);
        }

        // 05:929B as the menu's exit, then what the rules set for the next half.
        private void Resume(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicStartTransition.Run(ram, rom, JapanCareer);
            MatchStarter.MenuRemains(ram);
            // The kickoff alternates (T358): bit 0 marks the team that does not kick off.
            bool left = (ram[0x559] & 1) == 0;
            ram[0x52A] = left ? (byte)0 : (byte)1;
            ram[0x52B] = left ? (byte)1 : (byte)0;
            MatchStarter.SetClock(ram, ram[0x559] < 2 ? HalfSeconds : OvertimeSeconds);
        }
    }
}
