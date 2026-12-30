using System;

namespace Kunio.Game.Core
{
    /// <summary>Bank 00 work area shared by sound requests and frame updates.
    /// This view borrows the same image as the rest of the simulation.</summary>
    internal readonly ref struct ClassicAudioState
    {
        private const int Command = 0x7E6;
        private readonly ClassicImage _cpu;

        internal ClassicAudioState(Span<byte> ram) => _cpu = new ClassicImage(ram);
        internal ClassicAudioChannel Channel(int index) => new ClassicAudioChannel(_cpu, index);

        // 00:8217 and 00:8963 reuse zero-page pairs for pointers and arithmetic.
        internal ref byte PointerLow => ref _cpu.Mirrored(0x00);
        internal ref byte PointerHigh => ref _cpu.Mirrored(0x01);
        internal ref byte WorkLow => ref _cpu.Mirrored(0x02);
        internal ref byte WorkHigh => ref _cpu.Mirrored(0x03);

        internal ref byte SoundId => ref _cpu.Mirrored(ClassicLayout.Match.SoundId);
        internal ref byte ResumeId => ref _cpu.Mirrored(0x701);
        internal ref byte RepeatDelay => ref _cpu.Mirrored(0x702);
        internal ref byte RepeatId => ref _cpu.Mirrored(0x703);
        internal ref byte SavedChannel => ref _cpu.Mirrored(0x704);
        internal ref byte Tempo => ref _cpu.Mirrored(0x705);
        internal ref byte TempoPhase => ref _cpu.Mirrored(0x706);

        // 00:8600/865F. Sample parameters overlay channel 8 pitch, fine tuning and volume.
        internal ref byte DmcAddress => ref _cpu.Mirrored(0x741);
        internal ref byte DmcControl => ref _cpu.Mirrored(0x74A);
        internal ref byte DmcLength => ref _cpu.Mirrored(0x753);

        internal ref byte DrumTableLow => ref _cpu.Mirrored(0x7BF);
        internal ref byte DrumTableHigh => ref _cpu.Mirrored(0x7C0);

        // 00:88BB sets and executes the four-byte store trampoline in the image.
        internal ref byte StoreOpcode => ref _cpu.Mirrored(0x7E1);
        internal ref byte TargetLow => ref _cpu.Mirrored(0x7E2);
        internal ref byte TargetHigh => ref _cpu.Mirrored(0x7E3);
        internal ref byte ReturnOpcode => ref _cpu.Mirrored(0x7E4);
        internal ref byte Flags => ref _cpu.Mirrored(ClassicLayout.Match.SoundFlags);
        internal ref byte RequestId => ref _cpu.Mirrored(Command);
        internal ref byte Register(int index) => ref _cpu.Mirrored(0x7C1 + index);

        internal int Pointer(int zp) => _cpu.Mirrored(zp) | _cpu.Mirrored(zp + 1) << 8;
        internal ref byte IndirectByte(int address) => ref _cpu.Mirrored(address);

        // 00:8166 clears only the driver region. The caller then restores the trampoline.
        internal void Clear()
        {
            for (int a = ClassicLayout.Match.SoundId; a <= Command; a++) _cpu.Mirrored(a) = 0;
        }
    }

    /// <summary>Index the original parallel columns with the stream's channel byte.
    /// Mirror after adding the index, including for offsets outside the nine channels.</summary>
    internal readonly ref struct ClassicAudioChannel
    {
        private readonly ClassicImage _cpu;
        private readonly int _index;

        internal ClassicAudioChannel(ClassicImage cpu, int index)
        {
            _cpu = cpu;
            _index = index;
        }

        // Priority applies to effects. Smaller channel numbers alias the global control bytes.
        internal ref byte Priority => ref _cpu.Mirrored(0x703 + _index);
        internal ref byte PendingWrites => ref _cpu.Mirrored(0x70C + _index);
        internal ref byte Flags => ref _cpu.Mirrored(0x715 + _index);
        internal ref byte StreamLow => ref _cpu.Mirrored(0x71E + _index);
        internal ref byte StreamHigh => ref _cpu.Mirrored(0x727 + _index);
        internal ref byte TicksLeft => ref _cpu.Mirrored(0x730 + _index);
        internal ref byte Pitch => ref _cpu.Mirrored(0x739 + _index);
        internal ref byte FineTune => ref _cpu.Mirrored(0x742 + _index);
        internal ref byte Volume => ref _cpu.Mirrored(0x74B + _index);
        internal ref byte FirstLoop => ref _cpu.Mirrored(0x754 + _index);
        internal ref byte SecondLoop => ref _cpu.Mirrored(0x75D + _index);
        internal ref byte ReturnLow => ref _cpu.Mirrored(0x766 + _index);
        internal ref byte ReturnHigh => ref _cpu.Mirrored(0x76F + _index);
        internal ref byte Repeats => ref _cpu.Mirrored(0x778 + _index);
        internal ref byte VolumeScale => ref _cpu.Mirrored(0x781 + _index);

        // 00:8270..8311. The note duration and its gate have separate counters.
        internal ref byte NoteLength => ref _cpu.Mirrored(0x78A + _index);
        internal ref byte Accent => ref _cpu.Mirrored(0x78E + _index);
        internal ref byte GateLength => ref _cpu.Mirrored(0x792 + _index);
        internal ref byte GateTicks => ref _cpu.Mirrored(0x796 + _index);
        internal ref byte GateLimit => ref _cpu.Mirrored(0x79A + _index);
        internal ref byte GateScale => ref _cpu.Mirrored(0x79E + _index);
        internal ref byte Transpose => ref _cpu.Mirrored(0x7A2 + _index);

        // 00:86A3 updates the two pulse envelopes. 00:88D9 handles vibrato on channels 0..2.
        internal ref byte EnvelopeLevel => ref _cpu.Mirrored(0x7A6 + _index);
        internal ref byte EnvelopeLow => ref _cpu.Mirrored(0x7A8 + _index);
        internal ref byte EnvelopeHigh => ref _cpu.Mirrored(0x7AA + _index);
        internal ref byte EnvelopeStep => ref _cpu.Mirrored(0x7AC + _index);
        internal ref byte EnvelopeTicks => ref _cpu.Mirrored(0x7AE + _index);
        internal ref byte VibratoOffset => ref _cpu.Mirrored(0x7B0 + _index);
        internal ref byte VibratoStep => ref _cpu.Mirrored(0x7B3 + _index);
        internal ref byte VibratoDelay => ref _cpu.Mirrored(0x7B6 + _index);
        internal ref byte VibratoTicks => ref _cpu.Mirrored(0x7B9 + _index);
        internal ref byte VibratoRange => ref _cpu.Mirrored(0x7BC + _index);
    }
}
