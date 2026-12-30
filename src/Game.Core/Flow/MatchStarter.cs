using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>The state of the first match step and the pads that play it.</summary>
    public sealed class MatchStart
    {
        private readonly byte[] _ram, _padHumans;
        private readonly byte[]? _humans;

        internal MatchStart(byte[] ram, byte[] padHumans, HumanControl? humans, TeamRecord[] teams)
        {
            _ram = ram;
            Teams = teams;
            _padHumans = padHumans;
            if (humans != null)
            {
                _humans = new byte[HumanControl.Size];
                humans.Save(_humans);
            }
        }

        /// <summary>RAM at the first match step ($58 = $59 = 0, before the kickoff setup).</summary>
        public ReadOnlySpan<byte> Ram => _ram;

        /// <summary>Human number (1-12) of each of the four engine pads, 0 = none (all 0 when <see cref="Extended"/>). Human numbers do not
        /// depend on the host side.</summary>
        public ReadOnlySpan<byte> PadHumans => _padHumans;

        /// <summary>E7.i: the team records of the two sides (0 left, 1 right) the setup read and the match reads
        /// (<see cref="ClassicMatch.Teams"/>).</summary>
        public TeamRecord[] Teams { get; }

        /// <summary>E6.d: the line-up is not the four pads' (<see cref="Humans"/>): the match steps with 12 pad bytes by human number.</summary>
        public bool Extended => _humans != null;

        /// <summary>A new <see cref="HumanControl"/> for the match (<see cref="ClassicMatch.Humans"/>) when <see cref="Extended"/>, else null.</summary>
        public HumanControl? Humans()
        {
            if (_humans == null) return null;
            var humans = new HumanControl();
            humans.Load(_humans);
            return humans;
        }

        /// <summary>The match of this start (<paramref name="rules"/>: <see cref="ClassicMatch.Rules"/>), its humans set when <see cref="Extended"/>.</summary>
        public ClassicMatch Match(ClassicPrgRom rom, MatchRules? rules) => new ClassicMatch(rom, _ram) { Rules = rules, Humans = Humans(), Teams = Teams };
    }

    /// <summary>
    /// E13.b: builds the first match step from a <see cref="MatchConfig"/> without the original menus: power-on RAM, the
    /// family $40 (team against team) bytes the menus would have set, then the ROM's own setup routines (05:BB47,
    /// 05:929B with BB84 and far $1F). Config → bytes: research/notes/T358.md (E12.b).
    /// What the four-pad engine or the research does not cover yet is rejected with <see cref="NotSupportedException"/>.
    /// </summary>
    public static class MatchStarter
    {
        /// <summary>Family $40 with difficulty 2, the mode byte of the T358 matches (run, E13.b); the AI reads bits 0-1.</summary>
        public const byte Mode = 0x42;

        /// <summary>The mode byte of the PK tournament and PK training (T358, research/notes/T358-PENALTIES.md): bit 5 is the shootout from the
        /// first kickoff on.</summary>
        public const byte TournamentMode = 0x62, TrainingMode = 0x22;

        /// <param name="seed">RNG state ($45 low, $46 high) before the setup; 0 is a fixed point of the generator.</param>
        public static MatchStart Start(MatchConfig config, ClassicPrgRom rom, ushort seed) => Start(config, rom, seed, Records(config, rom));

        /// <summary>E7.i: <paramref name="teams"/> null: the setup reads the original's tables (tests compare both ways).</summary>
        public static MatchStart Start(MatchConfig config, ClassicPrgRom rom, ushort seed, TeamRecord[]? teams, JapanSquad? squad = null) =>
            Build(config, rom, seed, teams, squad, botPads: false);

        /// <summary>Interactive setup. The original Start entry point remains available for CPU traces.</summary>
        public static MatchStart StartPlayable(MatchConfig config, ClassicPrgRom rom, ushort seed, TeamRecord[]? teams = null, JapanSquad? squad = null) =>
            Build(config, rom, seed, teams, squad, botPads: true);

        private static MatchStart Build(MatchConfig config, ClassicPrgRom rom, ushort seed, TeamRecord[]? teams, JapanSquad? squad, bool botPads)
        {
            using var scope = ClassicStepState.Enter(new ClassicStepState { Teams = teams });   // E7.i: the setup reads the records
            byte[] ram = Prepare(config, rom, seed, botPads, out byte[] pads, out HumanControl? humans);
            var cpu = ClassicImage.From(ram);
            if (squad != null)
            {
                if (config.HostTeam != 0 || config.Team(0) != Teams.Japan1 || config.Humans(1) != 0)
                    throw new ArgumentException("Expected Japan against the computer.");
                squad.Apply(ram, config.Lineup(0).Characters);
            }
            ClassicStartTransition.Run(ram, rom, squad != null);
            cpu.FieldTune = ClassicHalfTimeMenu.Read(ram, rom, 0xA6D1 + cpu.Continent);
            MenuRemains(ram);
            cpu.Slot(0).MovementAngle = 0x40;                                                  // the last direction of object 0, from the menus
            SetClock(ram, config.HalfSeconds);                                  // a PK mode's first kickoff sets the kick's
            if (humans != null)
            {
                using var bots = botPads ? new BotControls(humans, config.HostTeam, new ClassicFieldState(ram).Shootout) : default;
                HumanSetup.Apply(ram, humans);
            }
            return new MatchStart(ram, pads, humans, teams ?? Records(config, rom));
        }

        /// <summary>
        /// E14.m: the original's versus screen (menu sub-screen 02/03, <see cref="ClassicMenuScreen3"/>: both emblems, one team walks to the
        /// other) for <paramref name="config"/>'s teams. The RAM is what the team choice leaves when it ends (05:8885: the match reset BB47,
        /// then <c>$59</c> := 3, screen 2): run it with the main loop until <see cref="VersusOver"/>; it plays no part in the match, which
        /// starts from <see cref="Start"/>.
        /// </summary>
        public static byte[] Versus(MatchConfig config, ClassicPrgRom rom, ushort seed)
        {
            byte[] ram = Prepare(config, rom, seed, botPads: true, out _, out _);
            var cpu = ClassicImage.From(ram);
            cpu.Screen = 2;
            cpu.Subscreen = 3;
            return ram;
        }

        /// <summary>The versus screen has ended: its fade-out is done and the original would open the half-time menu (<c>$59</c> = 4).</summary>
        public static bool VersusOver(ReadOnlySpan<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            return cpu.Screen != 2 || (cpu.Subscreen & 0x7F) != 3;
        }

        // Power-on, the family $40 bytes, the teams and the weather, the match reset (05:BB47): the state at the end of the team choice.
        private static byte[] Prepare(MatchConfig config, ClassicPrgRom rom, ushort seed, bool botPads, out byte[] pads, out HumanControl? humans)
        {
            if (config is null) throw new ArgumentNullException(nameof(config));
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (seed == 0) throw new ArgumentOutOfRangeException(nameof(seed), "The RNG never leaves state 0.");
            if (!botPads) Supported(config);
            // Engine team 0 (even objects) plays on the left. The host swaps the teams, not the human numbers.
            int left = config.HostTeam, right = left ^ 1;
            humans = !botPads && Classic(config, left, right) ? null : Humans(config, left, right);
            int count = ExtendedPads;
            pads = humans == null ? Pads(config, left, right, out count) : new byte[ClassicPadPoll.PadCount];

            var ram = new byte[ClassicMatch.StateSize];
            var cpu = ClassicImage.From(ram);
            ClassicPowerOn.Run(ram, rom);
            cpu.RandomLow = (byte)seed;
            cpu.RandomHigh = (byte)(seed >> 8);
            cpu.Mode = ModeByte(config.Mode);
            cpu.PadCount = (byte)count;
            ClassicStartDefaults.Initialize(ram);
            // Bit 7: computer-controlled; 05:BC81 then loads the team's own formation and tactics (05:BD18).
            for (int side = 0; side < 2; side++)
            {
                int team = side == 0 ? left : right;
                TeamLineup lineup = config.Lineup(team);
                bool stock = !botPads && config.Humans(team) == 0;
                new ClassicTeamEditor(ram, side).Initialize(config.Team(team), stock, lineup);
            }

            Environment(ram, config);
            ClassicStartReset.Initialize(ram, rom);
            return ram;
        }

        /// <summary>E7.i: the records of the sides (the host's team on the left, as <see cref="Prepare"/>).</summary>
        public static TeamRecord[] Records(MatchConfig config, ClassicPrgRom rom)
        {
            if (config is null) throw new ArgumentNullException(nameof(config));
            int left = config.HostTeam;
            return new[] { TeamRecord.FromClassic(rom, Teams.EngineTeam(config.Team(left))),
                           TeamRecord.FromClassic(rom, Teams.EngineTeam(config.Team(left ^ 1))) };
        }

        /// <summary>$57 at the start of a match in <paramref name="mode"/>.</summary>
        public static byte ModeByte(MatchMode mode) => mode switch
        {
            MatchMode.Minibattle => Mode,
            MatchMode.PenaltyTournament => TournamentMode,
            MatchMode.PenaltyTraining => TrainingMode,
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };

        /// <summary>The clock $05BE-$05C1 at the start of a half. 05:BB84 sets 2:00 for every half;
        /// <see cref="MatchRules"/> sets the later ones.</summary>
        public static void SetClock(Span<byte> ram, int seconds)
        {
            ClassicRam.Validate(ram);
            if (seconds < 1 || seconds > 600) throw new ArgumentOutOfRangeException(nameof(seconds));
            var clock = ClassicScoreboard.EditRegulation(ram);
            clock.Fraction = 0;
            clock.Units = (byte)(seconds % 10);
            clock.Tens = (byte)(seconds % 60 / 10);
            clock.Minutes = (byte)(seconds / 60);
        }

        /// <summary>What the original's menus leave and the kickoff does not reset (found by comparing matches, E13.b): their two figures,
        /// objects 1 and 3, marked visible (read by the first terrain sample). The frame counter $0300 is the time spent in the menus there;
        /// here it starts at 0.</summary>
        internal static void MenuRemains(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(1).Visibility = cpu.Slot(3).Visibility = 1;
        }

        private static void Environment(Span<byte> ram, MatchConfig c)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Continent = 0;                                                     // the original's region row; not a T358 setting
            cpu.Surface = (byte)(c.Humidity / 20 << 4 | (int)c.Surface);
            cpu.WeatherOptions = (byte)(c.Wind << 4 | c.Rain);
            // Bits 0-1, 03:BBB2: 0 = always one side, 2 = always the other, 1 = random each time (developer: both ways).
            cpu.WeatherDirection = (byte)(1 | c.Lightning << 2 | c.Tornado << 4);
        }

        /// <summary>`$5D` (the pad count) of an extended match: the four slots of 00:BDB9 and 05:BD02 (more would run their loops past the
        /// tables and the marker objects); <see cref="HumanSetup"/> rewrites what they set.</summary>
        private const int ExtendedPads = 4;

        // The four-pad line-up of today's path (E13.b): each team's humans on TeamLineup.Default's positions, at most 2 a side, the left
        // side one more or as many.
        private static bool Classic(MatchConfig c, int left, int right)
        {
            int a = c.Humans(left), b = c.Humans(right);
            if (a + b == 0 || a > 2 || b > 2 || a - b < 0 || a - b > 1) return false;
            for (int t = 0; t < 2; t++)
                if (!c.Lineup(t).Controllers.SequenceEqual(TeamLineup.Default(t, c.Humans(t)).Controllers)) return false;
            return true;
        }

        // E6.d: every human position's object (engine side + 2 · position; position 5 is the keeper, $0A/$0B) and the captains.
        private static HumanControl Humans(MatchConfig c, int left, int right)
        {
            var humans = new HumanControl();
            for (int side = 0; side < 2; side++)
            {
                TeamLineup lineup = c.Lineup(side == 0 ? left : right);
                for (int i = 0; i < TeamLineup.Positions; i++)
                    if (lineup.Controllers[i] != TeamLineup.Ai) humans.SetObject(lineup.Controllers[i], (byte)(side + 2 * i));
                humans.SetCaptain(side, lineup.Captain);
            }

            return humans;
        }

        // 05:BD04 / 00:BDB9 for family $40: pads 0-3 drive objects 0, 1, $0A, $0B: position 0 of the left and right team, then the
        // goalkeepers (E12.e).
        private static byte[] Pads(MatchConfig c, int left, int right, out int count)
        {
            var pads = new byte[ClassicPadPoll.PadCount];
            int a = c.Humans(left), b = c.Humans(right);
            count = a + b;
            if (count == 0 || a > 2 || b > 2 || a - b < 0 || a - b > 1)
                throw new NotSupportedException($"{a} against {b} humans (left, right) is not a four-pad line-up (E6).");
            for (int i = 0; i < count; i++) pads[i] = TeamLineup.HumanNumber((i & 1) == 0 ? left : right, i >> 1);
            return pads;
        }

        private static void Supported(MatchConfig c)
        {
            for (int t = 0; t < 2; t++)
            {
                TeamLineup lineup = c.Lineup(t);
                if (c.Humans(t) == 0 && lineup.Formation != Formation.F212)
                    throw new NotSupportedException("A computer team plays its own formation (05:BD18).");
            }
        }
    }
}
