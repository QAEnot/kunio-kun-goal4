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
            _levels = config.BotLevels;
            // Shared R5 team orders apply if every field bot uses R5. Individual actions
            // and keeper orders always use the actor's own level.
            for (int team = 0; team < 2; team++)
            {
                bool allR5 = true;
                for (int p = 0; p < TeamLineup.Positions - 1; p++)
                    if (config.Lineup(team).Controllers[p] == 0 && config.BotAt(team, p) != BotSpeed.R5) allR5 = false;
                if (allR5) _r5Teams |= 1 << team;
            }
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

        // Raw constructors also serve the ROM comparison harness and the original CPU tests.
        // Playable matches consume twelve ordinary inputs, including during resimulation.
        public bool UsesBotPads { get; private set; }
        public static MatchRules ForPlay(MatchConfig config, bool holdsBreaks = false) =>
            new MatchRules(config, holdsBreaks) { UsesBotPads = true };

        /// <summary>Shared by the network simulation and the client's picture, including after a snapshot restore.</summary>
        public static MatchRules ForNetplay(MatchConfig config, bool japanCareer = false)
        {
            if (config is null) throw new ArgumentNullException(nameof(config));
            if (config.BotSpeed != config.BotSpeed1) throw new ArgumentException("Separate bot levels are local only.", nameof(config));
            return new MatchRules(config, holdsBreaks: true)
                { Netplay = true, JapanCareer = japanCareer, UsesBotPads = true };
        }

        /// <summary>Seeded CPU captures that exercise the network replay clock without a live input producer.</summary>
        public static MatchRules ForCpuReplay(MatchConfig config, bool japanCareer = false) =>
            new MatchRules(config, holdsBreaks: config.Humans(0) + config.Humans(1) > 0) { Netplay = true, JapanCareer = japanCareer };

        public bool Netplay { get; private set; }
        public bool JapanCareer { get; private set; }
        /// <summary>E32.n: the human ball carrier's controls take precedence over calls to teammates.</summary>
        public bool PrioritizeBallOwner => Netplay;

        /// <summary>E14.n: a break between halves waits for <see cref="EndBreak"/> (the captains' half settings); the RAM stays where the
        /// original's half-time menu would start (<c>$58</c> = 2, <c>$59</c> = 4, <c>$0559</c> the next half). A step there throws.</summary>
        public bool HoldsBreaks { get; }

        /// <summary>E23: the super shots (<see cref="Flow.ShotRule"/>; <see cref="T358Supers"/> for Hack).</summary>
        public ShotRule ShotRule { get; }

        /// <summary>Selected strategy, including when a human gives up a position.</summary>
        public BotSpeed BotSpeed { get; }
        private readonly BotSpeed _botSpeed1;
        /// <summary>Side is the RAM object parity. The host can put either logical team on the left.</summary>
        public BotSpeed BotForSide(int side) => side == HostTeam ? BotSpeed : _botSpeed1;
        private readonly BotLevels _levels;
        private readonly int _r5Teams;
        internal bool R5Team(int side) => !UsesBotPads && (_levels.Empty
            ? BotForSide(side) == BotSpeed.R5 : (_r5Teams & (1 << (side ^ HostTeam))) != 0);
        public BotSpeed BotForPlayer(int obj) => (uint)obj >= 12 || _levels.Empty ? BotForSide(obj & 1)
            : _levels.Resolve((obj & 1) ^ HostTeam, obj >> 1, BotForSide(obj & 1));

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
        public bool HalfContinues(ReadOnlySpan<byte> ram) => new ClassicScoreboard(ram).HalfIndex switch
        {
            0 => true,
            1 => Overtime && Level(ram),
            2 => true,
            _ => false,
        };

        /// <summary>The match is over: the original's main menu, which a match with rules never runs.</summary>
        public static bool IsOver(ReadOnlySpan<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            return cpu.Screen == 2 && cpu.Subscreen == 1;
        }

        internal static bool Level(ReadOnlySpan<byte> ram) => new ClassicScoreboard(ram).Tied;

        /// <summary>After 07:C91A left sub-screen <paramref name="previous"/>: the screens the rules choose instead. Returns true at a break
        /// between halves.</summary>
        internal bool AfterScreen(Span<byte> ram, ClassicPrgRom rom, byte previous)
        {
            var cpu = ClassicImage.From(ram);
            if (previous == 0x03 && cpu.Screen == 0 && (cpu.Subscreen == 0x07 || cpu.Subscreen == 0x09 || cpu.Subscreen == 0x0B))
            {
                // 7: the half-time scoreboard, 9: the winner, $0B: the scoreboard with the team names, then penalties or the end.
                cpu.Subscreen = HalfContinues(ram) ? (byte)0x07 : Level(ram) ? (byte)0x0B : (byte)0x09;
                return false;
            }

            if (previous == 0x0C && !Penalties)
            {
                cpu.Mode &= 0xDF;                                              // a draw: over, as $0A leaves it
                cpu.Screen = 2;
                cpu.Subscreen = 1;
                return false;
            }

            if (previous != 0x08 || cpu.Screen != 2 || cpu.Subscreen != 4) return false;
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
            new ClassicTeamEditor(ram, side).SetLineup(lineup, firstCharacter);
        }

        // 05:929B as the menu's exit, then what the rules set for the next half.
        private void Resume(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicStartTransition.Run(ram, rom, JapanCareer);
            MatchStarter.MenuRemains(ram);
            // The kickoff alternates (T358): bit 0 marks the team that does not kick off.
            int half = new ClassicScoreboard(ram).HalfIndex;
            bool left = (half & 1) == 0;
            cpu.Team(0).SideFlags = left ? (byte)0 : (byte)1;
            cpu.Team(1).SideFlags = left ? (byte)1 : (byte)0;
            MatchStarter.SetClock(ram, half < 2 ? HalfSeconds : OvertimeSeconds);
        }
    }
}
