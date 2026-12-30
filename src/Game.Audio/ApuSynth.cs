using System;

namespace Kunio.Game.Audio
{
    /// <summary>
    /// 2A03 APU synthesis, written from the NESdev wiki ("APU", "APU Frame Counter", "APU Length Counter",
    /// "APU Envelope", "APU Sweep", "APU Pulse", "APU Mixer"). It takes the APU register writes the sound driver
    /// makes (<c>ClassicApu.Write</c>) and produces mono PCM samples.
    /// <para>
    /// Simplification: a write takes effect at the CPU cycle the synth has reached when <see cref="Write"/> is
    /// called. The caller applies a frame's writes and then renders that frame's samples, so every write lands at
    /// the start of its frame; on the console the driver runs within a few hundred CPU cycles after the NMI.
    /// The frame counter's 3-4 cycle reset delay after a $4017 write and the frame IRQ (the game inhibits it by
    /// writing $40 at reset) are not modelled.
    /// </para>
    /// <para>All five channels (E4.6.a pulses, E4.6.b triangle, noise, DMC) feed <see cref="ApuMixer"/>; the
    /// output filters can be switched off with <see cref="OutputFilters"/> for raw-level measurements. DMC samples
    /// are fetched through the reader given to the constructor (CPU address $8000-$FFFF); the DMC CPU stall and the
    /// DMC/frame IRQ lines are not modelled.</para>
    /// </summary>
    public sealed class ApuSynth
    {
        // "APU Frame Counter", NTSC, in CPU cycles.
        private const int Step1 = 7457;
        private const int Step2 = 14913;
        private const int Step3 = 22371;
        private const int Step4Mode0 = 29829;
        private const int PeriodMode0 = 29830;
        private const int Step5Mode1 = 37281;
        private const int PeriodMode1 = 37282;

        private readonly int _sampleRate;
        private long _fraction;      // CPU-cycle remainder, in units of 1/sampleRate cycle
        private int _frameCycle;     // position in the frame counter sequence
        private bool _fiveStep;
        private bool _apuCycle;      // pulse timers tick on every second CPU cycle

        internal readonly ApuPulse Pulse1 = new ApuPulse(onesComplement: true);
        internal readonly ApuPulse Pulse2 = new ApuPulse(onesComplement: false);
        internal readonly ApuTriangle Triangle = new ApuTriangle();
        internal readonly ApuNoise Noise = new ApuNoise();
        internal readonly ApuDmc Dmc;
        private readonly ApuMixer _mixer;

        internal int QuarterClocks { get; private set; }
        internal int HalfClocks { get; private set; }

        /// <param name="sampleRate">Output rate in Hz.</param>
        /// <param name="readMemory">Reads a CPU address ($8000-$FFFF) for DMC sample fetches; null reads 0.</param>
        public ApuSynth(int sampleRate, Func<int, byte>? readMemory = null)
        {
            if (sampleRate <= 0 || sampleRate > ApuTables.CpuClock)
                throw new ArgumentOutOfRangeException(nameof(sampleRate));
            _sampleRate = sampleRate;
            Dmc = new ApuDmc(readMemory);
            _mixer = new ApuMixer(sampleRate);
        }

        public int SampleRate => _sampleRate;

        /// <summary>Apply the console's high-pass 90 Hz, high-pass 440 Hz and low-pass 14 kHz filters (default).</summary>
        public bool OutputFilters { get; set; } = true;

        /// <summary>Copy playback state into an existing synth at the same rate. The destination
        /// keeps its own DMC reader, which must supply the same sample data for exact continuation.</summary>
        public void CopyStateFrom(ApuSynth source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (_sampleRate != source._sampleRate)
                throw new ArgumentException("APU sample rates must match.", nameof(source));

            _fraction = source._fraction;
            _frameCycle = source._frameCycle;
            _fiveStep = source._fiveStep;
            _apuCycle = source._apuCycle;
            QuarterClocks = source.QuarterClocks;
            HalfClocks = source.HalfClocks;
            OutputFilters = source.OutputFilters;
            Pulse1.CopyFrom(source.Pulse1);
            Pulse2.CopyFrom(source.Pulse2);
            Triangle.CopyFrom(source.Triangle);
            Noise.CopyFrom(source.Noise);
            Dmc.CopyFrom(source.Dmc);
            _mixer.CopyFrom(source._mixer);
        }

        public void Write(int address, byte value)
        {
            if (address < 0x4000 || address > 0x4017)
                throw new ArgumentOutOfRangeException(nameof(address), $"${address:X4} is not an APU register.");

            if (address <= 0x4003)
            {
                Pulse1.Write(address - 0x4000, value);
            }
            else if (address <= 0x4007)
            {
                Pulse2.Write(address - 0x4004, value);
            }
            else if (address <= 0x400B)
            {
                Triangle.Write(address - 0x4008, value);
            }
            else if (address <= 0x400F)
            {
                Noise.Write(address - 0x400C, value);
            }
            else if (address <= 0x4013)
            {
                Dmc.Write(address - 0x4010, value);
            }
            else if (address == 0x4015)
            {
                Pulse1.SetEnabled((value & 0x01) != 0);
                Pulse2.SetEnabled((value & 0x02) != 0);
                Triangle.SetEnabled((value & 0x04) != 0);
                Noise.SetEnabled((value & 0x08) != 0);
                Dmc.SetEnabled((value & 0x10) != 0);
            }
            else if (address == 0x4017)
            {
                _fiveStep = (value & 0x80) != 0;
                _frameCycle = 0;
                if (_fiveStep)
                {
                    ClockQuarter();
                    ClockHalf();
                }
            }
            // $4014 (OAM DMA) and $4016 (controllers) are not APU audio.
        }

        /// <summary>Advances the APU by <c>output.Length</c> samples and writes them (box-filtered over the CPU
        /// cycles of each sample). Returns the number of samples written.</summary>
        public int Render(Span<float> output)
        {
            for (int i = 0; i < output.Length; i++)
            {
                _fraction += ApuTables.CpuClock;
                int cycles = (int)(_fraction / _sampleRate);
                _fraction -= (long)cycles * _sampleRate;

                float sum = 0;
                for (int c = 0; c < cycles; c++)
                {
                    StepCycle();
                    sum += Mix();
                }
                float raw = cycles > 0 ? sum / cycles : Mix();
                output[i] = OutputFilters ? _mixer.Filter(raw) : raw;
            }
            return output.Length;
        }

        /// <summary>Advances by whole CPU cycles without producing samples (tests).</summary>
        internal void StepCpu(int cycles)
        {
            for (int c = 0; c < cycles; c++)
                StepCycle();
        }

        private void StepCycle()
        {
            _apuCycle = !_apuCycle;
            if (_apuCycle)
            {
                Pulse1.ClockTimer();
                Pulse2.ClockTimer();
            }
            Triangle.ClockTimer();
            Noise.ClockTimer();
            Dmc.ClockTimer();

            _frameCycle++;
            switch (_frameCycle)
            {
                case Step1:
                case Step3:
                    ClockQuarter();
                    break;
                case Step2:
                    ClockQuarter();
                    ClockHalf();
                    break;
                case Step4Mode0:
                    if (!_fiveStep)
                    {
                        ClockQuarter();
                        ClockHalf();
                    }
                    break;
                case PeriodMode0:
                    if (!_fiveStep)
                        _frameCycle = 0;
                    break;
                case Step5Mode1:
                    ClockQuarter();
                    ClockHalf();
                    break;
                case PeriodMode1:
                    _frameCycle = 0;
                    break;
            }
        }

        internal void ClockQuarter()
        {
            QuarterClocks++;
            Pulse1.ClockQuarter();
            Pulse2.ClockQuarter();
            Triangle.ClockQuarter();
            Noise.ClockQuarter();
        }

        internal void ClockHalf()
        {
            HalfClocks++;
            Pulse1.ClockHalf();
            Pulse2.ClockHalf();
            Triangle.ClockHalf();
            Noise.ClockHalf();
        }

        private float Mix() =>
            ApuMixer.Mix(Pulse1.Output, Pulse2.Output, Triangle.Output, Noise.Output, Dmc.Output);
    }
}
