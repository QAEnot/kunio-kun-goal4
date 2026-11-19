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
    /// <para>This leaf (E4.6.a) implements the frame counter and both pulse channels; triangle, noise and DMC
    /// registers are accepted and ignored.</para>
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

        private static readonly float[] PulseMix = BuildPulseMix();

        private readonly int _sampleRate;
        private long _fraction;      // CPU-cycle remainder, in units of 1/sampleRate cycle
        private int _frameCycle;     // position in the frame counter sequence
        private bool _fiveStep;
        private bool _apuCycle;      // pulse timers tick on every second CPU cycle

        internal readonly ApuPulse Pulse1 = new ApuPulse(onesComplement: true);
        internal readonly ApuPulse Pulse2 = new ApuPulse(onesComplement: false);

        internal int QuarterClocks { get; private set; }
        internal int HalfClocks { get; private set; }

        public ApuSynth(int sampleRate)
        {
            if (sampleRate <= 0 || sampleRate > ApuTables.CpuClock)
                throw new ArgumentOutOfRangeException(nameof(sampleRate));
            _sampleRate = sampleRate;
        }

        public int SampleRate => _sampleRate;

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
            else if (address == 0x4015)
            {
                Pulse1.SetEnabled((value & 0x01) != 0);
                Pulse2.SetEnabled((value & 0x02) != 0);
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
            // $4008-$4013 (triangle, noise, DMC) and $4014/$4016: later leaves / not APU audio.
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
                output[i] = cycles > 0 ? sum / cycles : Mix();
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
        }

        internal void ClockHalf()
        {
            HalfClocks++;
            Pulse1.ClockHalf();
            Pulse2.ClockHalf();
        }

        private float Mix() => PulseMix[Pulse1.Output + Pulse2.Output];

        /// <summary>"APU Mixer": pulse_out = 95.88 / (8128 / (pulse1 + pulse2) + 100), 0 for silence.</summary>
        private static float[] BuildPulseMix()
        {
            var table = new float[31];
            for (int n = 1; n < table.Length; n++)
                table[n] = (float)(95.88 / (8128.0 / n + 100.0));
            return table;
        }
    }
}
