using System;

namespace Kunio.Game.Core.Flow
{
    public enum MatchMode : byte { Minibattle = 0, PenaltyTournament = 1, PenaltyTraining = 2 }

    /// <summary>Minibattle controller strategies. The numeric values are serialized at offset 9.
    /// Reference runs retain the original CPU and T358 routines.</summary>
    public enum BotSpeed : byte { Normal = 0, Medium = 1, Hard = 2, Prime = 3, R5 = 4 }

    /// <summary>The MatchConfig's own numbering; the mapping to the engine's ground byte belongs to E13.b.</summary>
    public enum FieldSurface : byte { Grass = 0, Ground = 1, Sand = 2 }

    /// <summary>Outfield shape (DF-MF-FW), goalkeeper excluded; the values are the engine's ($0530, E12.e).</summary>
    public enum Formation : byte { F212 = 0, F122 = 1, F221 = 2 }

    /// <summary>
    /// One team's line-up: for each of the six positions a character of the team and who controls it. Position n is the engine's slot
    /// n, object team + 2n; its role follows the formation and position <see cref="Goalkeeper"/> is always the goalkeeper (E12.e).
    /// </summary>
    public sealed class TeamLineup
    {
        public const int Positions = 6;

        /// <summary>The goalkeeper's position in every formation.</summary>
        public const int Goalkeeper = 5;

        // The original's four pads: position 0 and the goalkeeper. The order of the rest is ours.
        private static readonly byte[] HumanOrder = { 0, Goalkeeper, 1, 2, 3, 4 };
        internal static int PadPosition(int index) => HumanOrder[index];

        /// <summary>Controller value of a position played by the AI.</summary>
        public const byte Ai = 0;

        private readonly byte[] _characters, _controllers;

        /// <param name="characters">Character of each position, 0-5, all different.</param>
        /// <param name="controllers">Human number 1-12 of each position, or <see cref="Ai"/>.</param>
        /// <param name="captain">Human number of the captain; 0 for a CPU team.</param>
        public TeamLineup(Formation formation, ReadOnlySpan<byte> characters, ReadOnlySpan<byte> controllers, byte captain)
        {
            if (characters.Length != Positions) throw new ArgumentException("Six characters expected.", nameof(characters));
            if (controllers.Length != Positions) throw new ArgumentException("Six controllers expected.", nameof(controllers));
            Formation = formation;
            _characters = characters.ToArray();
            _controllers = controllers.ToArray();
            Captain = captain;
        }

        public Formation Formation { get; }
        public ReadOnlySpan<byte> Characters => _characters;
        public ReadOnlySpan<byte> Controllers => _controllers;
        public byte Captain { get; }

        /// <summary>Human number of the <paramref name="index"/>-th human (0-5): odd numbers are team 0, even numbers team 1.</summary>
        public static byte HumanNumber(int team, int index) => (byte)(2 * index + 1 + team);

        /// <summary>Number every position as in a full default lineup, including AI gaps.
        /// The keeper is second in this order (3/4), even after a controller switch.</summary>
        public static int PositionNumber(int team, int position)
        {
            if ((uint)position >= Positions) throw new ArgumentOutOfRangeException(nameof(position));
            return HumanNumber(team, Array.IndexOf(HumanOrder, (byte)position));
        }

        /// <summary>Characters in order; the first human at position 0, the second in goal (as the original's pads), the others
        /// at positions 1-4, the AI at the rest.</summary>
        public static TeamLineup Default(int team, int humans)
        {
            var characters = new byte[Positions];
            var controllers = new byte[Positions];
            for (int i = 0; i < Positions; i++) characters[i] = (byte)i;
            for (int i = 0; i < humans; i++) controllers[HumanOrder[i]] = HumanNumber(team, i);

            return new TeamLineup(Formation.F212, characters, controllers, humans > 0 ? HumanNumber(team, 0) : (byte)0);
        }

        internal string? Check(int team, int humans)
        {
            if ((byte)Formation > 2) return "formation";
            int seen = 0, present = 0;
            for (int i = 0; i < Positions; i++)
            {
                if (_characters[i] >= Positions || (seen >> _characters[i] & 1) != 0) return "characters";
                seen |= 1 << _characters[i];
                byte c = _controllers[i];
                if (c == Ai) continue;
                if (c < 1 + team || (c - 1 - team) % 2 != 0 || (c - 1 - team) / 2 >= humans || (present >> c & 1) != 0) return "controllers";
                present |= 1 << c;
            }

            for (int i = 0; i < humans; i++)
                if ((present >> HumanNumber(team, i) & 1) == 0) return "controllers";
            bool captainOk = humans == 0 ? Captain == 0 : Captain != 0 && (present >> Captain & 1) != 0;
            return captainOk ? null : "captain";
        }
    }

    /// <summary>
    /// The settings of a match or series as the new menus hold them (E13.a, developer's decisions in docs/EXECUTION_PLAN.md).
    /// Immutable. The binary form (<see cref="Write"/>, <see cref="Read"/>) has a fixed size and one encoding per config, so it can
    /// be hashed and sent in the lobby. It holds no engine addresses; E13.b maps it to a match.
    /// </summary>
    /// <remarks>
    /// Binary form, version 8 by default or 9 with per-position bot levels, <see cref="Size"/> bytes, multi-byte values little-endian:
    /// 0 version; 1-2 humans of team 0, 1; 3 mode; 4 flags (bit 0 overtime, 1 penalties, 2 host team on the left is team 1,
    /// 3 SELECT switch, 4 autoban, 5 captain may move a human without consent, 6 disable goal replays, 7 same team
    /// allowed); 5-6 overtime half seconds; 7-8 half seconds;
    /// 9 bot speed; 10 humidity percent; 11 rain; 12 wind; 13 surface; 14 lightning; 15 tornado; 16-17 team ids; 18 autoban
    /// count; then per team 14 bytes: formation, 6 characters, 6 controllers, captain; then replay seconds (0 for last shot) and slowdown, win target, simulation FPS (20/30/60), the view rule (<see cref="ClassicViewRule"/>:
    /// 0 Classic, 1 Wide, 2 Fill); then the shot rule (<see cref="ShotRule"/>: 0 Original, 1 Hack; version 3, E23); then the skill rule
    /// (<see cref="SkillRule"/>: 0 Original, 1 Hack; version 4, E32.f). Version 9 stores a bot code in the high nibble of each controller byte. Versions 1-7 are rejected.
    /// </remarks>
    public sealed class MatchConfig
    {
        public const byte Version = 9;
        public const int DefaultWinTarget = 5;
        private const int LineupSize = 2 + 2 * TeamLineup.Positions, LineupStart = 19, ReplayAt = LineupStart + 2 * LineupSize,
            TargetAt = ReplayAt + 2, RateAt = TargetAt + 1, ViewRuleAt = RateAt + 1,
            ShotRuleAt = ViewRuleAt + 1, SkillRuleAt = ShotRuleAt + 1;
        public const int Size = SkillRuleAt + 1;

        /// <summary>Twelve national teams of the original campaign, with Japan split in two: 12 + 2 (developer); see <see cref="Teams"/>.</summary>
        public const int TeamCount = 14;

        /// <summary>Most teams autoban removes (developer, 2026-12-01: 10 for now; it must always leave at least one).</summary>
        public const int MaxAutoban = 10;

        /// <summary>Limits of the lengths, in game seconds (developer, 2026-12-01): half 2-10 min, overtime half 30 s-10 min;
        /// E22.k: half from 1 min (developer, 2026-12-09; the clock $05BF-$05C1 holds 1:00 as any other length).</summary>
        public const int MinHalfSeconds = 60, MaxHalfSeconds = 600, MinOvertimeSeconds = 30, MaxOvertimeSeconds = 600;

        private readonly byte[] _humans, _teams;
        private readonly TeamLineup[] _lineups;

        public MatchConfig(
            int humans0 = 1, int humans1 = 1, MatchMode mode = MatchMode.Minibattle,
            bool overtime = true, int overtimeSeconds = 30, bool penalties = true, int hostTeam = 0, bool selectSwitch = false,
            int halfSeconds = 120, BotSpeed botSpeed = BotSpeed.Normal, int humidity = 0,
            int rain = 0, int wind = 0, FieldSurface surface = FieldSurface.Ground, int lightning = 0, int tornado = 0,
            int team0 = 0, int team1 = 1, bool autoban = false, int autobanCount = 0,
            bool captainMayMoveHumans = false, bool allowSameTeam = false, ClassicViewRule viewRule = ClassicViewRule.Wide,
            TeamLineup? lineup0 = null, TeamLineup? lineup1 = null, ShotRule shotRule = ShotRule.Hack, SkillRule skillRule = SkillRule.Hack, int simulationFps = 20, int winTarget = DefaultWinTarget, bool goalReplays = true,
            int replaySeconds = GoalReplay.MaxSeconds, int replaySlowdown = GoalReplay.MaxSlowdown, BotSpeed? botSpeed1 = null, BotLevels botLevels = default)
        {
            Range(winTarget, 1, Series.MaxWins, nameof(winTarget));
            WinTarget = winTarget;
            GoalReplays = goalReplays;
            if (!GoalReplay.ValidWindow(replaySeconds)) throw new ArgumentOutOfRangeException(nameof(replaySeconds));
            Range(replaySlowdown, GoalReplay.MinSlowdown, GoalReplay.MaxSlowdown, nameof(replaySlowdown));
            ReplaySeconds = replaySeconds;
            ReplaySlowdown = replaySlowdown;
            Range(humans0, 0, 6, nameof(humans0));
            Range(humans1, 0, 6, nameof(humans1));
            Range((int)mode, 0, 2, nameof(mode));
            Range(overtimeSeconds, MinOvertimeSeconds, MaxOvertimeSeconds, nameof(overtimeSeconds));
            Range(hostTeam, 0, 1, nameof(hostTeam));
            Range(halfSeconds, MinHalfSeconds, MaxHalfSeconds, nameof(halfSeconds));
            Range((int)botSpeed, 0, (int)BotSpeed.R5, nameof(botSpeed));
            Range(humidity, 0, 100, nameof(humidity));
            if (humidity % 20 != 0) throw new ArgumentOutOfRangeException(nameof(humidity));
            Range(rain, 0, 4, nameof(rain));
            Range(wind, 0, 4, nameof(wind));
            Range((int)surface, 0, 2, nameof(surface));
            Range(lightning, 0, 3, nameof(lightning));
            Range(tornado, 0, 3, nameof(tornado));
            Range(team0, 0, TeamCount - 1, nameof(team0));
            Range(team1, 0, TeamCount - 1, nameof(team1));
            if (team0 == team1 && !allowSameTeam) throw new ArgumentException("Both sides chose the same team.", nameof(team1));
            // The count is kept only with autoban on, so that equal configs have equal bytes.
            Range(autobanCount, autoban ? 1 : 0, autoban ? MaxAutoban : 0, nameof(autobanCount));
            Range((int)viewRule, 0, 2, nameof(viewRule));
            Range((int)shotRule, 0, 1, nameof(shotRule));
            Range((int)skillRule, 0, 1, nameof(skillRule));
            TeamLineup a = lineup0 ?? TeamLineup.Default(0, humans0), b = lineup1 ?? TeamLineup.Default(1, humans1);
            if (a.Check(0, humans0) is string e0) throw new ArgumentException($"Invalid line-up: {e0}.", nameof(lineup0));
            if (b.Check(1, humans1) is string e1) throw new ArgumentException($"Invalid line-up: {e1}.", nameof(lineup1));
            _humans = new[] { (byte)humans0, (byte)humans1 };
            _teams = new[] { (byte)team0, (byte)team1 };
            _lineups = new[] { a, b };
            Mode = mode;
            Overtime = overtime;
            OvertimeSeconds = overtimeSeconds;
            Penalties = penalties;
            HostTeam = hostTeam;
            SelectSwitch = selectSwitch;
            HalfSeconds = halfSeconds;
            if (!botLevels.Empty && mode != MatchMode.Minibattle)
                throw new ArgumentException("Individual levels require Minibattle.", nameof(botLevels));
            BotLevels = botLevels;
            BotSpeed = botSpeed;
            BotSpeed1 = botSpeed1 ?? botSpeed;
            Range((int)BotSpeed1, 0, (int)BotSpeed.R5, nameof(botSpeed1));
            if (BotSpeed1 != BotSpeed && !CpuDuel)
                throw new ArgumentException("Separate bot levels require a CPU vs CPU Minibattle.", nameof(botSpeed1));
            Humidity = humidity;
            Rain = rain;
            Wind = wind;
            Surface = surface;
            Lightning = lightning;
            Tornado = tornado;
            Autoban = autoban;
            AutobanCount = autobanCount;
            CaptainMayMoveHumans = captainMayMoveHumans;
            AllowSameTeam = allowSameTeam;
            ViewRule = viewRule;
            ShotRule = shotRule;
            SkillRule = skillRule;
            SimulationFps = MatchRate.Validate(simulationFps);
        }

        /// <summary>Copies the settings through the same validation as a new match. A change to a team's
        /// human count resets only that lineup unless a replacement is supplied. Local CPU duels may
        /// keep two defaults. Per-position overrides belong exclusively to Minibattle.</summary>
        public MatchConfig With(
            int? humans0 = null, int? humans1 = null, MatchMode? mode = null, bool? overtime = null,
            bool? penalties = null, int? hostTeam = null, bool? selectSwitch = null,
            int? team0 = null, int? team1 = null, int? autobanCount = null, bool? allowSameTeam = null,
            int? halfSeconds = null, BotSpeed? botSpeed = null, int? humidity = null, int? rain = null,
            int? wind = null, FieldSurface? surface = null, int? lightning = null, int? tornado = null,
            TeamLineup? lineup0 = null, TeamLineup? lineup1 = null, ClassicViewRule? viewRule = null,
            ShotRule? shotRule = null, SkillRule? skillRule = null, int? simulationFps = null, int? winTarget = null,
            bool? goalReplays = null, int? replaySeconds = null, int? replaySlowdown = null,
            BotSpeed? botSpeed1 = null, BotLevels? botLevels = null)
        {
            int first = humans0 ?? Humans(0), second = humans1 ?? Humans(1);
            MatchMode next = mode ?? Mode;
            bool duel = next == MatchMode.Minibattle && first == 0 && second == 0;
            int bans = autobanCount ?? AutobanCount;
            return new MatchConfig(
                humans0: first, humans1: second, mode: next, overtime: overtime ?? Overtime,
                overtimeSeconds: OvertimeSeconds, penalties: penalties ?? Penalties, hostTeam: hostTeam ?? HostTeam,
                selectSwitch: selectSwitch ?? SelectSwitch, halfSeconds: halfSeconds ?? HalfSeconds,
                botSpeed: botSpeed ?? BotSpeed, humidity: humidity ?? Humidity, rain: rain ?? Rain,
                wind: wind ?? Wind, surface: surface ?? Surface, lightning: lightning ?? Lightning,
                tornado: tornado ?? Tornado, team0: team0 ?? Team(0), team1: team1 ?? Team(1),
                autoban: bans > 0, autobanCount: bans, captainMayMoveHumans: CaptainMayMoveHumans,
                allowSameTeam: allowSameTeam ?? AllowSameTeam, viewRule: viewRule ?? ViewRule,
                lineup0: lineup0 ?? (first == Humans(0) ? Lineup(0) : null),
                lineup1: lineup1 ?? (second == Humans(1) ? Lineup(1) : null),
                shotRule: shotRule ?? ShotRule, skillRule: skillRule ?? SkillRule,
                simulationFps: simulationFps ?? SimulationFps, winTarget: winTarget ?? WinTarget,
                goalReplays: goalReplays ?? GoalReplays, replaySeconds: replaySeconds ?? ReplaySeconds,
                replaySlowdown: replaySlowdown ?? ReplaySlowdown,
                botSpeed1: duel ? botSpeed1 ?? botSpeed ?? BotSpeed1 : (BotSpeed?)null,
                botLevels: next == MatchMode.Minibattle ? botLevels ?? BotLevels : default);
        }

        public MatchMode Mode { get; }
        public int WinTarget { get; }
        public bool GoalReplays { get; }
        public int ReplaySeconds { get; }
        public int ReplaySlowdown { get; }

        public bool SeriesComplete(Series series) => Mode == MatchMode.Minibattle &&
            (series.Wins(0) >= WinTarget || series.Wins(1) >= WinTarget);
        public bool Overtime { get; }

        /// <summary>Length of one overtime half, game seconds.</summary>
        public int OvertimeSeconds { get; }
        public bool Penalties { get; }

        /// <summary>The team that plays on the left.</summary>
        public int HostTeam { get; }
        public bool SelectSwitch { get; }
        public int HalfSeconds { get; }
        public BotSpeed BotSpeed { get; }
        /// <summary>Logical team 1 follows the shared level unless overridden in a local CPU duel.</summary>
        public BotSpeed BotSpeed1 { get; }
        public bool CpuDuel => Mode == MatchMode.Minibattle && Humans(0) == 0 && Humans(1) == 0;
        public BotLevels BotLevels { get; }
        public BotSpeed BotAt(int team, int position) => BotLevels.Resolve(team, position, team == 0 ? BotSpeed : BotSpeed1);
        // Only a full Prime side delegates formation and character selection to its coach.
        public bool AllPrime(int team)
        {
            if (Mode != MatchMode.Minibattle) return false;
            for (int p = 0; p < TeamLineup.Positions; p++)
                if (BotAt(team, p) != BotSpeed.Prime) return false;
            return true;
        }

        /// <summary>Start humidity in percent, steps of 20; 0 = no puddles.</summary>
        public int Humidity { get; }

        /// <summary>0 = off, 4 = maximum.</summary>
        public int Rain { get; }

        /// <summary>0 = off, 4 = maximum.</summary>
        public int Wind { get; }
        public FieldSurface Surface { get; }

        /// <summary>0 = off, 1 = rare, 2 = medium, 3 = often.</summary>
        public int Lightning { get; }

        /// <summary>0 = off, 1 = rare, 2 = medium, 3 = often.</summary>
        public int Tornado { get; }
        public bool Autoban { get; }

        /// <summary>Number of teams removed at random for both sides; 0 when autoban is off.</summary>
        public int AutobanCount { get; }
        public bool CaptainMayMoveHumans { get; }

        /// <summary>Both sides may choose the same national team.</summary>
        public bool AllowSameTeam { get; }

        /// <summary>A gameplay rule (E11.g; Fill E19): one per match for all peers.</summary>
        public ClassicViewRule ViewRule { get; }

        /// <summary>E23: the super shots, the original's or the T358 hack's (developer, 2026-12-09: a game setting, default Hack).</summary>
        public ShotRule ShotRule { get; }

        /// <summary>E32.f: the character skills, the original's or the T358 hack's (developer, 2026-12-18: a game setting, default Hack).</summary>
        public SkillRule SkillRule { get; }

        /// <summary>Full logic and physics steps per nominal second. Higher values accelerate the game clock too.</summary>
        public int SimulationFps { get; }

        /// <summary>Human players of a team, 0 = CPU.</summary>
        public int Humans(int team) => _humans[team];

        public int Team(int side) => _teams[side];

        public TeamLineup Lineup(int team) => _lineups[team];

        /// <summary>Writes the binary form (see the type's remarks); returns <see cref="Size"/>.</summary>
        public int Write(Span<byte> target)
        {
            // Network games have one shared default. Never silently flatten a local duel for a room.
            if (BotSpeed != BotSpeed1) throw new InvalidOperationException("Separate bot levels are local only.");
            if (target.Length < Size) throw new ArgumentException("The buffer is too small.", nameof(target));
            target[0] = BotLevels.Empty ? (byte)8 : Version;
            target[1] = _humans[0];
            target[2] = _humans[1];
            target[3] = (byte)Mode;
            target[4] = (byte)((Overtime ? 1 : 0) | (Penalties ? 2 : 0) | HostTeam << 2 | (SelectSwitch ? 8 : 0)
                | (Autoban ? 16 : 0) | (CaptainMayMoveHumans ? 32 : 0) | (GoalReplays ? 0 : 64) | (AllowSameTeam ? 128 : 0));
            target[5] = (byte)OvertimeSeconds;
            target[6] = (byte)(OvertimeSeconds >> 8);
            target[7] = (byte)HalfSeconds;
            target[8] = (byte)(HalfSeconds >> 8);
            target[9] = (byte)BotSpeed;
            target[10] = (byte)Humidity;
            target[11] = (byte)Rain;
            target[12] = (byte)Wind;
            target[13] = (byte)Surface;
            target[14] = (byte)Lightning;
            target[15] = (byte)Tornado;
            target[16] = _teams[0];
            target[17] = _teams[1];
            target[18] = (byte)AutobanCount;
            for (int t = 0; t < 2; t++)
            {
                Span<byte> part = target.Slice(LineupStart + t * LineupSize, LineupSize);
                part[0] = (byte)_lineups[t].Formation;
                _lineups[t].Characters.CopyTo(part.Slice(1));
                // V9 uses the free upper nibble of each controller (0..12).
                for (int p = 0; p < TeamLineup.Positions; p++)
                    part[1 + TeamLineup.Positions + p] = (byte)(_lineups[t].Controllers[p] | BotLevels.Code(t, p) << 4);
                part[LineupSize - 1] = _lineups[t].Captain;
            }

            target[ReplayAt] = (byte)ReplaySeconds;
            target[ReplayAt + 1] = (byte)ReplaySlowdown;
            target[TargetAt] = (byte)WinTarget;
            target[RateAt] = (byte)SimulationFps;
            target[ViewRuleAt] = (byte)ViewRule;
            target[ShotRuleAt] = (byte)ShotRule;
            target[SkillRuleAt] = (byte)SkillRule;
            return Size;
        }

        public byte[] ToBytes()
        {
            var bytes = new byte[Size];
            Write(bytes);
            return bytes;
        }

        /// <summary>Reads the binary form; anything that <see cref="Write"/> cannot produce is rejected with
        /// <see cref="FormatException"/> (the bytes may come from the network).</summary>
        public static MatchConfig Read(ReadOnlySpan<byte> source)
        {
            if (source.Length != Size) throw new FormatException($"A match config is {Size} bytes.");
            if (source[0] != Version && source[0] != 8) throw new FormatException($"Unknown match config version {source[0]}.");
            try
            {
                BotLevels levels = default;
                Span<byte> decoded = stackalloc byte[Size];
                if (source[0] == Version)
                {
                    source.CopyTo(decoded);
                    Span<byte> codes = stackalloc byte[TeamLineup.Positions];
                    for (int team = 0; team < 2; team++)
                    {
                        int start = LineupStart + team * LineupSize + 1 + TeamLineup.Positions;
                        for (int p = 0; p < codes.Length; p++)
                        {
                            codes[p] = (byte)(decoded[start + p] >> 4);
                            decoded[start + p] &= 15;
                        }
                        levels = levels.WithTeam(team, codes);
                    }
                    if (levels.Empty) throw new FormatException("Empty overrides require version 8.");
                }
                return Decode(source[0] == Version ? decoded : source, levels);
            }
            catch (ArgumentException e)
            {
                throw new FormatException("Invalid match config: " + e.Message, e);
            }
        }

        private static MatchConfig Decode(ReadOnlySpan<byte> source, BotLevels levels)
        {
            byte flags = source[4];
            return new MatchConfig(
                    source[1], source[2], (MatchMode)source[3],
                    (flags & 1) != 0, source[5] | source[6] << 8, (flags & 2) != 0, flags >> 2 & 1, (flags & 8) != 0,
                    source[7] | source[8] << 8, (BotSpeed)source[9], source[10],
                    source[11], source[12], (FieldSurface)source[13], source[14], source[15],
                    source[16], source[17], (flags & 16) != 0, source[18],
                    (flags & 32) != 0, (flags & 128) != 0, (ClassicViewRule)source[ViewRuleAt],
                    ReadLineup(source.Slice(LineupStart, LineupSize)), ReadLineup(source.Slice(LineupStart + LineupSize, LineupSize)),
                    (ShotRule)source[ShotRuleAt], (SkillRule)source[SkillRuleAt], source[RateAt], source[TargetAt], (flags & 64) == 0,
                    source[ReplayAt], source[ReplayAt + 1], botLevels: levels);
        }

        private static TeamLineup ReadLineup(ReadOnlySpan<byte> part) => new TeamLineup(
            (Formation)part[0], part.Slice(1, TeamLineup.Positions), part.Slice(1 + TeamLineup.Positions, TeamLineup.Positions), part[LineupSize - 1]);

        private static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentOutOfRangeException(name);
        }
    }
}
