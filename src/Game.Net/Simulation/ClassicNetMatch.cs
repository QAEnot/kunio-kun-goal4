using System;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Simulation
{
    /// <summary>
    /// A <see cref="ClassicMatch"/> as an <see cref="INetMatch"/> (E5.f) with the mode adapter of NETPLAY.md §7.1: a classic line-up steps
    /// with the four pads' humans (<see cref="MatchStart.PadHumans"/>), an extended one with the 12 bytes by human number. The server
    /// (E5.f) and the clients (E5.g) build it the same way from <c>Start</c> (<see cref="Create"/>), so their hashes agree.
    /// </summary>
    public sealed class ClassicNetMatch : INetMatch
    {
        private readonly MatchConfig _config;
        private readonly byte[] _padHumans;
        private readonly byte[] _pads = new byte[ClassicPadPoll.PadCount];

        /// <param name="padHumans">Human number (1-12) of each of the four pads, 0 = none; ignored when the match has
        /// <see cref="ClassicMatch.Humans"/>.</param>
        public ClassicNetMatch(ClassicMatch match, MatchConfig config, ReadOnlySpan<byte> padHumans)
        {
            Match = match ?? throw new ArgumentNullException(nameof(match));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            if (padHumans.Length != ClassicPadPoll.PadCount) throw new ArgumentException("Four pad humans expected.", nameof(padHumans));
            _padHumans = padHumans.ToArray();
        }

        /// <summary>The match of a network start (NETPLAY.md §5 "Start"): <see cref="MatchStarter.Start"/>, the config's
        /// <see cref="MatchRules"/> with held breaks when a team has humans (their captains set the half settings), under the config's
        /// <see cref="MatchConfig.ViewRule"/> (E5.r).</summary>
        public static ClassicNetMatch Create(ClassicPrgRom rom, MatchConfig config, ushort seed) => Create(rom, config, seed, null);

        /// <summary>E7.m: <see cref="Create(ClassicPrgRom, MatchConfig, ushort)"/> with the sides' team records (left = the host's team,
        /// as <see cref="MatchStarter.Records"/>); null: the config's classic teams.</summary>
        public static ClassicNetMatch Create(ClassicPrgRom rom, MatchConfig config, ushort seed, TeamRecord[]? teams)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (config is null) throw new ArgumentNullException(nameof(config));
            if (PrimePads.Enabled(config))
            {
                teams ??= MatchStarter.Records(config, rom);
                config = PrimePads.Opening(config, teams);
            }
            MatchStart start = MatchStarter.Start(config, rom, seed, teams);
            ClassicMatch match = start.Match(rom, MatchRules.ForNetplay(config));
            match.ViewRule = config.ViewRule;                                   // E5.r: the room's visibility rule, as offline (E11.g, E19.c)
            return new ClassicNetMatch(match, config, start.PadHumans);
        }

        private JapanSquad? _squad;
        private PrimePads? _prime;
        public ClassicMatch Match { get; private set; }

        // Server only. Predictions and playback use Step with the transmitted pads.
        internal void FillPrimeInputs(Span<byte> inputs)
        {
            if (!PrimePads.Enabled(_config) || Match.Humans == null) return;
            _prime ??= new PrimePads(_config, Match.Teams!, Match.Ram);
            _prime.Play(Match.Rules!, Match.Ram, Match.Humans, inputs, Match.Pause != 0);
        }

        internal MatchConfig BreakChoices(MatchConfig config) => _prime?.Break(config, Match.Ram) ?? config;

        public void ConfigureCareer(ClassicPrgRom rom, ushort seed, JapanSquad? squad)
        {
            if (squad == null) return;
            _squad = squad;
            var start = MatchStarter.Start(_config, rom, seed, Match.Teams, squad);
            Match = start.Match(rom, MatchRules.ForNetplay(_config, japanCareer: true));
            Match.ViewRule = _config.ViewRule;
        }

        /// <summary>E5.m: the human number (1-12, 0 none) of each of the four pads of a classic line-up (the client's picture steps the same
        /// pads through the presentation).</summary>
        public ReadOnlySpan<byte> PadHumans => _padHumans;

        // Classic line-ups cannot use SetController. A missing owner otherwise waits at
        // 04:B850 forever. Match the CPU pass cadence (the step increments $0300 before polling).
        internal int KickoffHuman()
        {
            ReadOnlySpan<byte> ram = Match.Ram;
            if (Match.Humans != null || ram[0x58] != 0 || ram[0x59] != 1 || (ram[0x5C] & 1) == 0 ||
                (ram[0x57] & 0x20) != 0 || (ram[0x492] & 0x40) == 0 || ram[0x4D6] > 1 ||
                ((ram[0x300] + 1) & 0x1F) != 0) return 0;
            for (int pad = 0; pad < _padHumans.Length; pad++)
                if (ram[0x568 + pad] == ram[0x4D6]) return _padHumans[pad];
            return 0;
        }

        public int Frames => Match.Ram[0x5E6] == 0 ? 1 : Match.Ram[0x5E6];

        public bool Over => Match.Over;

        /// <summary>The score bytes <c>$052E</c> (left) and <c>$052F</c> (right) are BCD, so they compare as numbers; the left side is
        /// the host team's (as the client's MatchRunner).</summary>
        public int Winner
        {
            get
            {
                int left = Match.Ram[0x52E], right = Match.Ram[0x52F];
                if (left == right) return -1;
                return left > right ? _config.HostTeam : _config.HostTeam ^ 1;
            }
        }

        /// <summary>The half <c>$0559</c> + 1, the clock digits <c>$05C1</c> (minutes), <c>$05C0</c>, <c>$05BF</c> (seconds) and the BCD
        /// score <c>$052E</c>/<c>$052F</c> (left = the host team), as the HUD shows them (Game.Presentation Modern/Hud.cs).</summary>
        public MatchClock? Clock
        {
            get
            {
                ReadOnlySpan<byte> ram = Match.Ram;
                int left = Bcd(ram[0x52E]), right = Bcd(ram[0x52F]);
                int seconds = ram[0x5C1] * 60 + ram[0x5C0] * 10 + ram[0x5BF];
                return _config.HostTeam == 0 ? new MatchClock(ram[0x559] + 1, seconds, left, right) : new MatchClock(ram[0x559] + 1, seconds, right, left);
            }
        }

        private static int Bcd(byte b) => (b >> 4) * 10 + (b & 15);

        public bool HeldBreak => Match.HalfBreak && Match.Rules is { HoldsBreaks: true };

        public bool Changeable => Match.Pause != 0 || Match.HalfBreak;

        public int PositionOf(int human)
        {
            if (Match.Humans == null) return -1;
            byte obj = Match.Humans.Object(human);
            return obj == HumanControl.None ? -1 : obj;
        }

        public int HumanAt(int obj) => Match.Humans == null ? -1 : Match.Humans.HumanOf(obj);

        public string Check(Command command)
        {
            string args = MatchCommands.CheckArgs(command);
            if (args.Length > 0) return args;
            ReadOnlySpan<byte> a = command.Args;
            switch (command.Id)
            {
                case CommandId.ReleasePause:
                    return PauseFlow.Owner(Match.Pause) >= 0 ? "" : "no pause waits for its owner";
                case CommandId.EndBreak:
                    return HeldBreak ? "" : "no held break";
                case CommandId.SetController:
                    if (Match.Humans == null) return "a classic line-up";
                    if (a[2] != 0 && !Changeable) return "a human takes a position in a pause or a break";
                    if (a[2] != 0 && ((a[2] - 1) % 2 ^ _config.HostTeam) != a[0]) return "the human plays on the other side";
                    return "";
                case CommandId.SwapPositions:
                    if (Match.Humans == null) return "a classic line-up";
                    return Changeable ? "" : "positions change in a pause or a break";
                case CommandId.Music:
                    return "";
                default:
                    return "unknown command";
            }
        }

        public void Apply(Command command)
        {
            string why = Check(command);
            if (why.Length > 0) throw new InvalidOperationException($"Command {command.Id}: {why}.");
            ReadOnlySpan<byte> a = command.Args;
            switch (command.Id)
            {
                case CommandId.ReleasePause:
                    Match.ReleasePause();
                    break;
                case CommandId.EndBreak:
                    _prime = null;
                    byte[] args = a.ToArray();
                    Match.EndBreak(ram =>
                    {
                        for (int side = 0; side < 2; side++)
                        {
                            int team = side ^ _config.HostTeam;
                            TeamLineup old = _config.Lineup(team);
                            var lineup = new TeamLineup((Formation)args[side * 7], args.AsSpan(side * 7 + 1, TeamLineup.Positions),
                                old.Controllers, old.Captain);
                            MatchRules.WriteLineup(ram, side, lineup, Teams.FirstCharacter(_config.Team(team)));
                            if (side == 0) _squad?.Lineup(ram, lineup.Characters);
                        }
                    });
                    break;
                case CommandId.SetController:
                    Match.SetController(a[0], a[1], a[2]);
                    break;
                case CommandId.SwapPositions:
                    Match.SwapControllers(a[0], a[1], a[2]);
                    if (_squad != null && a[0] == 0 && Match.Humans!.HumanOf(0) is int captain && captain > 0)
                        Match.Humans.SetCaptain(0, captain);
                    break;
                case CommandId.Music:
                    // E25.s: $055A as offline's locker room writes it (LockerRoomView: the start state, or EndBreak's edit); the snapshot
                    // starts with the 2 KiB RAM, so the tune goes in through it (Game.Core has no single-byte edit).
                    byte[] state = Match.SaveState();
                    state[0x55A] = a[0];
                    Match.LoadState(state);
                    break;
            }
        }

        public void Step(ReadOnlySpan<byte> inputs)
        {
            if (inputs.Length != Messages.LobbyState.Humans) throw new ArgumentException("Twelve input bytes expected.", nameof(inputs));
            if (Match.Humans != null)
            {
                Match.Step(inputs);
                return;
            }

            for (int i = 0; i < _pads.Length; i++) _pads[i] = _padHumans[i] == 0 ? (byte)0 : inputs[_padHumans[i] - 1];
            Match.Step(_pads);
        }

        public ulong Hash() => Match.Hash();

        public byte[] SaveState() => Match.SaveState();

        public void LoadState(ReadOnlySpan<byte> state) => Match.LoadState(state);
    }
}
