using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// A Classic match driven by pad input only: the whole simulation state is the 2 KiB of
    /// CPU RAM, advanced one logic step (one 07:C478 main-loop iteration) per
    /// <see cref="Step"/> through <see cref="ClassicMatchStep"/> and
    /// <see cref="ClassicHeadlessHost"/>. A step that reaches an unported routine throws
    /// <see cref="NotSupportedException"/> and leaves the state unchanged.
    /// The ROM is read-only input and is never part of the state.
    /// </summary>
    public sealed class ClassicMatch
    {
        public const int StateSize = 0x800;

        /// <summary>A snapshot: the RAM, then one byte of <see cref="ClassicStepState"/> flags (bit 0: inside the pad 3
        /// freeze, E4.10; bit 1: <see cref="ClassicViewRule.Wide"/>, E11.g;
        /// bit 2: <see cref="HalfBreak"/>; bit 3: <see cref="ClassicViewRule.Fill"/>, E19.b, never with bit 1), then the pause byte (<see cref="Flow.PauseFlow"/>, E13.f), then the shootout's kick number
        /// (<see cref="Flow.Penalties"/>, E13.e), then the T358 passes (<see cref="Flow.T358Passes.Size"/> bytes, E17.c; E17.a had its own held passes there), then the T358
        /// super shot state (<see cref="Flow.T358Supers.Size"/> bytes, E23.b), the goal replay clock, then the T358 skill state (<see cref="Flow.T358Skills.Size"/> bytes, E32.c). <see cref="LoadState"/>
        /// also takes a bare RAM image (not frozen, the rule unchanged) and the older snapshots: without the kick number
        /// (<see cref="StateSize"/> + 2 bytes, E13.f) and without the pass state (<see cref="StateSize"/> + 3, E13.e).
        /// A match with <see cref="Humans"/> (E6.b) appends their state: <see cref="ExtendedSnapshotSize"/> bytes.</summary>
        public const int SnapshotSize = StateSize + 3 + Flow.T358Passes.Size + Flow.T358Supers.Size + Flow.GoalReplay.Size + Flow.T358Skills.Size;
        private const int SupersAt = StateSize + 3 + Flow.T358Passes.Size;
        private const int ReplayAt = SupersAt + Flow.T358Supers.Size;
        private const int SkillsAt = ReplayAt + Flow.GoalReplay.Size;
        public Flow.GoalReplay Replay => _state.Replay;

        /// <summary>The snapshot of a match with <see cref="Humans"/>: <see cref="SnapshotSize"/>, then <see cref="Flow.HumanControl.Size"/> bytes.</summary>
        public const int ExtendedSnapshotSize = SnapshotSize + Flow.HumanControl.Size;
        public const int MaxSnapshotSize = ExtendedSnapshotSize + Flow.CustomSkillState.Size;

        public static bool IsSnapshotSize(int length) => length == SnapshotSize || length == ExtendedSnapshotSize ||
            length == SnapshotSize + Flow.CustomSkillState.Size || length == MaxSnapshotSize;

        /// <summary>
        /// Creates the state of the first match step ($58 = $59 = 0 at 07:C478, before kickoff setup) for menu inputs:
        /// the native power-on and menu path driven by a route generated from the options
        /// (<see cref="ClassicStartBuilder"/>). Unsupported option sets throw <see cref="NotSupportedException"/>.
        /// </summary>
        public static ClassicMatch NewMatch(ClassicPrgRom rom, ClassicMatchOptions options)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (options is null) throw new ArgumentNullException(nameof(options));
            return new ClassicMatch(rom, ClassicStartBuilder.Build(rom, options));
        }

        private readonly ClassicPrgRom _rom;
        private readonly byte[] _ram = new byte[StateSize];
        private readonly byte[] _work = new byte[StateSize];
        private readonly ClassicHeadlessHost _host = new ClassicHeadlessHost();
        private readonly ClassicStepState _state = new ClassicStepState();

        public ClassicMatch(ClassicPrgRom rom, ReadOnlySpan<byte> state)
        {
            _rom = rom ?? throw new ArgumentNullException(nameof(rom));
            LoadState(state);
        }

        /// <summary>Steps run since construction or the last <see cref="LoadState"/>.</summary>
        public long Steps { get; private set; }

        /// <summary>Optional observation buffer, cleared at each step. Never serialized or hashed.</summary>
        public System.Collections.Generic.List<MatchFact>? Facts
        {
            get => _state.Facts;
            set => _state.Facts = value;
        }

        public ReadOnlySpan<byte> Ram => _ram;

        /// <summary>APU registers written by the sound driver (presentation output, not state).</summary>
        public ClassicApu Apu { get; } = new ClassicApu();

        /// <summary>Runs one logic step with the four raw pad bytes (A..Right = bit 7..0); with <see cref="Humans"/> (E6.c), twelve, by human
        /// number (index 0 = human 1), which reach the RAM through <see cref="Flow.HumanWindow"/>.</summary>
        public void Step(ReadOnlySpan<byte> pads)
        {
            Facts?.Clear();
            Flow.HumanControl? humans = _state.Humans;
            if (humans == null && pads.Length != ClassicPadPoll.PadCount) throw new ArgumentException("Four pad bytes are required.", nameof(pads));
            if (humans != null && pads.Length != Flow.HumanControl.Humans) throw new ArgumentException("Twelve pad bytes are required.", nameof(pads));
            if (Over)
            {
                Steps++;
                return;
            }

            using var bots = Flow.BotControls.ForStep(Rules, _ram, humans);
            if (humans == null) pads.CopyTo(_host.Pads);
            else
            {
                Flow.HumanWindow.Poll(humans, pads);
                Flow.HumanWindow.SlotPads(_ram, humans, pads, _host.Pads);
            }

            _ram.CopyTo(_work, 0);
            ClassicMatchStep.Run(_work, _rom, _host, Apu, null, _state);
            _work.CopyTo(_ram, 0);
            Steps++;
        }

        /// <summary>True while the game is inside the pad 3 freeze (07:CEA0, E4.10).</summary>
        public bool Frozen => _state.Pad3Freeze;

        /// <summary>The rules of the match (E13.d), null for the original's. Like <see cref="ViewRule"/> a setting all peers share, but not in
        /// snapshots.</summary>
        public Flow.MatchRules? Rules
        {
            get => _state.Rules;
            set => _state.Rules = value;
        }

        /// <summary>E7.i: the team records of the two sides (<see cref="ClassicStepState.Teams"/>); null: the original's tables. A setting all
        /// peers share, not in snapshots.</summary>
        public TeamRecord[]? Teams
        {
            get => _state.Teams;
            set => _state.Teams = value;
        }

        /// <summary>E14.h.5: the sound data the driver reads (<see cref="ClassicSoundImage"/>); null: the ROM's. A setting, not in snapshots.</summary>
        public ClassicSoundImage? Sound
        {
            get => _state.Sound;
            set => _state.Sound = value;
        }

        /// <summary>The last step ended a half that is followed by another one (only with <see cref="Rules"/>): the host may hold the match
        /// here for the captains; the next step prepares the kickoff.</summary>
        public bool HalfBreak => _state.HalfBreak;

        /// <summary>E14.n: ends a held break (<see cref="Flow.MatchRules.HoldsBreaks"/>): <paramref name="settings"/> writes the half settings
        /// into the RAM (<see cref="Flow.MatchRules.WriteLineup"/>), then <see cref="Flow.MatchRules.EndBreak"/>. Like a pad input, all peers do it
        /// before the same step.</summary>
        public void EndBreak(Flow.RamEdit? settings = null)
        {
            Flow.MatchRules? rules = _state.Rules;
            if (rules == null || !Flow.MatchRules.Held(_state)) throw new InvalidOperationException("No held break.");
            settings?.Invoke(_ram);
            rules.EndBreak(_ram, _rom, _state);
        }

        /// <summary>The pause of a match with <see cref="Rules"/>; read it with <see cref="Flow.PauseFlow"/>.</summary>
        public byte Pause => _state.Pause;

        /// <summary>The player who paused has gone: any pad may resume (the host passes the captains' Start only). Changes the state, so all
        /// peers do it at the same step. Nothing happens when no pause waits for its owner.</summary>
        public void ReleasePause()
        {
            if (Flow.PauseFlow.Owner(_state.Pause) >= 0) _state.Pause = Flow.PauseFlow.Released;
        }

        /// <summary>E6.g: position <paramref name="position"/> (0-5) of engine side <paramref name="side"/> to human <paramref name="human"/>
        /// (1-12; only in a pause or a half break) or to the AI (0; any time). A match with <see cref="Humans"/> only; like a pad input, all
        /// peers do it before the same step (<see cref="Flow.HumanCommands"/>).</summary>
        public void SetController(int side, int position, int human) => Flow.HumanCommands.SetController(_ram, _state, side, position, human);

        /// <summary>E6.g: the controllers of two positions of <paramref name="side"/> change places (the captain's change; a pause or a half
        /// break only).</summary>
        public void SwapControllers(int side, int a, int b) => Flow.HumanCommands.Swap(_ram, _state, side, a, b);

        /// <summary>A match with <see cref="Rules"/> is over; further steps change nothing.</summary>
        public bool Over => _state.Rules != null && Flow.MatchRules.IsOver(_ram);

        /// <summary>The visibility rule of the match (E11.g). <see cref="ClassicViewRule.Classic"/> is the ROM's.</summary>
        public ClassicViewRule ViewRule
        {
            get => _state.ViewRule;
            set
            {
                if (value != ClassicViewRule.Classic && value != ClassicViewRule.Wide && value != ClassicViewRule.Fill) throw new ArgumentOutOfRangeException(nameof(value));
                _state.ViewRule = value;
            }
        }

        /// <summary>E17.c: the T358 pass state of a match with rules.</summary>
        public Flow.T358Passes Passes => _state.Passes;

        /// <summary>E6.b: the humans outside the four-pad line-up; null for the classic line-up. Set by the match's start (E6.d) or by
        /// an <see cref="ExtendedSnapshotSize"/>-byte snapshot; a classic snapshot clears it.</summary>
        public Flow.HumanControl? Humans
        {
            get => _state.Humans;
            set => _state.Humans = value;
        }

        private byte Flags => (byte)((_state.Pad3Freeze ? 1 : 0) | (_state.ViewRule == ClassicViewRule.Wide ? 2 : 0) | (_state.HalfBreak ? 4 : 0)
            | (_state.ViewRule == ClassicViewRule.Fill ? 8 : 0));

        /// <summary>The RAM and logic state (<see cref="SnapshotSize"/> bytes, <see cref="ExtendedSnapshotSize"/> with
        /// <see cref="Humans"/>), followed by <see cref="Flow.CustomSkillState.Size"/> bytes only while a custom move plays.</summary>
        public byte[] SaveState()
        {
            byte[] snapshot = new byte[StateSize + ExtensionSize];
            _ram.CopyTo(snapshot, 0);
            SaveExtension(snapshot.AsSpan(StateSize));
            return snapshot;
        }

        private int BaseExtensionSize => (_state.Humans != null ? ExtendedSnapshotSize : SnapshotSize) - StateSize;
        private int ExtensionSize => BaseExtensionSize + (_state.Moves.Active ? Flow.CustomSkillState.Size : 0);

        private void SaveExtension(Span<byte> bytes)
        {
            bytes[0] = Flags;
            bytes[1] = _state.Pause;
            bytes[2] = _state.Kick;
            _state.Passes.Save(bytes.Slice(3));
            _state.Supers.Save(bytes.Slice(SupersAt - StateSize));
            _state.Replay.Save(bytes.Slice(ReplayAt - StateSize));
            _state.Skills.Save(bytes.Slice(SkillsAt - StateSize));
            _state.Humans?.Save(bytes.Slice(SnapshotSize - StateSize));
            if (bytes.Length > BaseExtensionSize) _state.Moves.Save(bytes.Slice(BaseExtensionSize));
        }

        /// <summary>A snapshot from <see cref="SaveState"/>, or a bare RAM image (<see cref="StateSize"/> bytes, not frozen).</summary>
        public void LoadState(ReadOnlySpan<byte> state)
        {
            LoadSnapshot(state, _ram, _state);
            Steps = 0;
        }

        /// <summary>E5.m: <see cref="LoadState"/> into another RAM and step state (the client's picture of a network match, which runs the
        /// same steps through the presentation). Validates everything before it changes anything.</summary>
        public static void LoadSnapshot(ReadOnlySpan<byte> state, Span<byte> ram, ClassicStepState stepState)
        {
            if (ram.Length != StateSize) throw new ArgumentException($"The RAM is {StateSize} bytes.", nameof(ram));
            if (stepState is null) throw new ArgumentNullException(nameof(stepState));
            bool moves = state.Length == SnapshotSize + Flow.CustomSkillState.Size || state.Length == MaxSnapshotSize;
            var cursors = ReadOnlySpan<byte>.Empty;
            if (moves)
            {
                int size = state.Length - Flow.CustomSkillState.Size;
                cursors = state.Slice(size);
                state = state.Slice(0, size);
            }
            if (state.Length != StateSize && state.Length != StateSize + 2 && state.Length != StateSize + 3 && state.Length != SnapshotSize
                && state.Length != ExtendedSnapshotSize)
                throw new ArgumentException($"Unexpected match state size ({state.Length} bytes).", nameof(state));
            if (state.Length > StateSize)
            {
                if ((state[StateSize] & ~0x0F) != 0 || (state[StateSize] & 0x0A) == 0x0A || state[StateSize + 1] > Flow.PauseFlow.Last
                    || state.Length >= StateSize + 3 && state[StateSize + 2] > Flow.Penalties.LastKick)
                    throw new ArgumentException("Unknown step-state flags.", nameof(state));
            }
            if (state.Length >= SnapshotSize)                                                         // throws before anything changes
            {
                new Flow.T358Passes().Load(state.Slice(StateSize + 3));
                new Flow.T358Supers().Load(state.Slice(SupersAt));
                stepState.Replay.Load(state.Slice(ReplayAt), state.Length == ExtendedSnapshotSize, validateOnly: true);
                new Flow.T358Skills().Load(state.Slice(SkillsAt));
            }
            var humans = state.Length == ExtendedSnapshotSize ? new Flow.HumanControl() : null;
            humans?.Load(state.Slice(SnapshotSize));
            if (moves) stepState.Moves.Load(cursors);
            else stepState.Moves.Clear();

            state.Slice(0, StateSize).CopyTo(ram);
            if (state.Length > StateSize)
            {
                stepState.Pad3Freeze = (state[StateSize] & 1) != 0;
                stepState.ViewRule = (state[StateSize] & 2) != 0 ? ClassicViewRule.Wide
                    : (state[StateSize] & 8) != 0 ? ClassicViewRule.Fill : ClassicViewRule.Classic;
                stepState.HalfBreak = (state[StateSize] & 4) != 0;
                stepState.Pause = state[StateSize + 1];
                stepState.Kick = state.Length >= StateSize + 3 ? state[StateSize + 2] : (byte)0;
                if (state.Length >= SnapshotSize)
                {
                    stepState.Passes.Load(state.Slice(StateSize + 3));
                    stepState.Supers.Load(state.Slice(SupersAt));
                    stepState.Replay.Load(state.Slice(ReplayAt), humans != null);
                    stepState.Skills.Load(state.Slice(SkillsAt));
                }
                else { stepState.Passes.Clear(); stepState.Supers.Clear(); stepState.Skills.Clear(); }
            }
            else
            {
                stepState.Pad3Freeze = stepState.HalfBreak = false;
                stepState.Pause = stepState.Kick = 0;
                stepState.Passes.Clear();
                stepState.Supers.Clear();
                stepState.Skills.Clear();
            }

            if (state.Length < SnapshotSize) stepState.Replay.Clear();
            stepState.Humans = humans;
        }

        /// <summary>FNV-1a 64 over the RAM, and over the step-state flags only while one is set (so Classic hashes
        /// outside the pad 3 freeze are the RAM hashes; a Wide match always hashes its rule); the pause byte while it or the kick number is
        /// set, the kick number while it is set; the pass state while it differs from a new match's (E17.c), the super shot state too while it does (E23.b; a match that never
        /// used it hashes as before), the skill state too while it does (E32.c); the whole
        /// <see cref="ExtendedSnapshotSize"/>-byte snapshot while <see cref="Humans"/> is set (E6.b).</summary>
        public ulong Hash()
        {
            ulong hash = Hash(_ram);
            int size = ExtensionSize;
            int length = _state.Humans != null || _state.Replay.Active || _state.Skills.Active || size > BaseExtensionSize ? size
                : _state.Supers.Active ? ReplayAt - StateSize
                : _state.Passes.Active ? SupersAt - StateSize
                : _state.Kick != 0 ? 3 : _state.Pause != 0 ? 2 : Flags != 0 ? 1 : 0;
            if (length == 0) return hash;
            // Continue over the same serialized prefix without copying the RAM into a new snapshot each step.
            Span<byte> extension = stackalloc byte[size];
            SaveExtension(extension);
            return AppendHash(hash, extension.Slice(0, length));
        }

        public static ulong Hash(ReadOnlySpan<byte> state) => AppendHash(0xCBF29CE484222325UL, state);

        private static ulong AppendHash(ulong h, ReadOnlySpan<byte> state)
        {
            foreach (byte b in state) { h ^= b; h *= 0x100000001B3UL; }
            return h;
        }
    }
}
