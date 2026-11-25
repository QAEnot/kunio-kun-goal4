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
        /// freeze, E4.10). <see cref="LoadState"/> also takes a bare RAM image (flags 0).</summary>
        public const int SnapshotSize = StateSize + 1;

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

        public ReadOnlySpan<byte> Ram => _ram;

        /// <summary>APU registers written by the sound driver (presentation output, not state).</summary>
        public ClassicApu Apu { get; } = new ClassicApu();

        /// <summary>Runs one logic step with the four raw pad bytes (A..Right = bit 7..0).</summary>
        public void Step(ReadOnlySpan<byte> pads)
        {
            if (pads.Length != ClassicPadPoll.PadCount) throw new ArgumentException("Four pad bytes are required.", nameof(pads));
            pads.CopyTo(_host.Pads);
            _ram.CopyTo(_work, 0);
            ClassicMatchStep.Run(_work, _rom, _host, Apu, null, _state);
            _work.CopyTo(_ram, 0);
            Steps++;
        }

        /// <summary>True while the game is inside the pad 3 freeze (07:CEA0, E4.10).</summary>
        public bool Frozen => _state.Pad3Freeze;

        /// <summary>The RAM and the step-state flags (<see cref="SnapshotSize"/> bytes).</summary>
        public byte[] SaveState()
        {
            byte[] snapshot = new byte[SnapshotSize];
            _ram.CopyTo(snapshot, 0);
            snapshot[StateSize] = (byte)(_state.Pad3Freeze ? 1 : 0);
            return snapshot;
        }

        /// <summary>A snapshot from <see cref="SaveState"/>, or a bare RAM image (<see cref="StateSize"/> bytes, not frozen).</summary>
        public void LoadState(ReadOnlySpan<byte> state)
        {
            if (state.Length != StateSize && state.Length != SnapshotSize)
                throw new ArgumentException($"A state is {StateSize} bytes of RAM or a {SnapshotSize}-byte snapshot.", nameof(state));
            state.Slice(0, StateSize).CopyTo(_ram);
            _state.Pad3Freeze = state.Length == SnapshotSize && (state[StateSize] & 1) != 0;
            Steps = 0;
        }

        /// <summary>FNV-1a 64 over the RAM, and over the step-state flags only while one is set (so hashes of states
        /// outside the pad 3 freeze are the RAM hashes).</summary>
        public ulong Hash() => _state.Pad3Freeze ? Hash(SaveState()) : Hash(_ram);

        public static ulong Hash(ReadOnlySpan<byte> state)
        {
            ulong h = 0xCBF29CE484222325UL;
            foreach (byte b in state) { h ^= b; h *= 0x100000001B3UL; }
            return h;
        }
    }
}
