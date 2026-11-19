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

        /// <summary>
        /// Creates the first kickoff-entry state from menu inputs. Requires a
        /// verified inherited-state profile; captured RAM is never substituted.
        /// </summary>
        public static ClassicMatch NewMatch(ClassicPrgRom rom, ClassicMatchOptions options)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (options is null) throw new ArgumentNullException(nameof(options));
            throw new NotSupportedException("NewMatch requires the verified startup profile and state builder (E3.3.e/f). No captured or zero-filled RAM fallback is available.");
        }

        private readonly ClassicPrgRom _rom;
        private readonly byte[] _ram = new byte[StateSize];
        private readonly byte[] _work = new byte[StateSize];
        private readonly ClassicHeadlessHost _host = new ClassicHeadlessHost();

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
            ClassicMatchStep.Run(_work, _rom, _host, Apu);
            _work.CopyTo(_ram, 0);
            Steps++;
        }

        public byte[] SaveState() => (byte[])_ram.Clone();

        public void LoadState(ReadOnlySpan<byte> state)
        {
            if (state.Length != StateSize) throw new ArgumentException($"A state is {StateSize} bytes.", nameof(state));
            state.CopyTo(_ram);
            Steps = 0;
        }

        /// <summary>FNV-1a 64 over the whole state.</summary>
        public ulong Hash() => Hash(_ram);

        public static ulong Hash(ReadOnlySpan<byte> state)
        {
            ulong h = 0xCBF29CE484222325UL;
            foreach (byte b in state) { h ^= b; h *= 0x100000001B3UL; }
            return h;
        }
    }
}
