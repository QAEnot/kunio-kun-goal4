using System;

namespace Kunio.Game.Audio
{
    /// <summary>
    /// "APU Mixer": lookup-table approximation of the nonlinear DAC,
    /// pulse_table[n] = 95.52 / (8128 / n + 100), tnd_table[n] = 163.67 / (24329 / n + 100),
    /// output = pulse_table[p1 + p2] + tnd_table[3 t + 2 n + d]; and the console's output filters
    /// (first-order high-pass 90 Hz, high-pass 440 Hz, low-pass 14 kHz), applied at the output sample rate.
    /// </summary>
    internal sealed class ApuMixer
    {
        private static readonly float[] PulseTable = Build(31, 95.52, 8128.0);
        private static readonly float[] TndTable = Build(203, 163.67, 24329.0);

        private readonly float _hp90;
        private readonly float _hp440;
        private readonly float _lp14k;
        private float _hp90In, _hp90Out, _hp440In, _hp440Out, _lpOut;

        public ApuMixer(int sampleRate)
        {
            double dt = 1.0 / sampleRate;
            _hp90 = HighPass(90, dt);
            _hp440 = HighPass(440, dt);
            _lp14k = LowPass(14000, dt);
        }

        /// <summary>Documented maximum: pulse_table[30] + tnd_table[202].</summary>
        public static float Max => PulseTable[30] + TndTable[202];

        public static float Mix(int pulse1, int pulse2, int triangle, int noise, int dmc) =>
            PulseTable[pulse1 + pulse2] + TndTable[3 * triangle + 2 * noise + dmc];

        public float Filter(float x)
        {
            float a = _hp90 * (_hp90Out + x - _hp90In);
            _hp90In = x;
            _hp90Out = a;

            float b = _hp440 * (_hp440Out + a - _hp440In);
            _hp440In = a;
            _hp440Out = b;

            _lpOut += (b - _lpOut) * _lp14k;
            return _lpOut;
        }

        private static float HighPass(double hz, double dt)
        {
            double rc = 1.0 / (2 * Math.PI * hz);
            return (float)(rc / (rc + dt));
        }

        private static float LowPass(double hz, double dt)
        {
            double rc = 1.0 / (2 * Math.PI * hz);
            return (float)(dt / (rc + dt));
        }

        private static float[] Build(int size, double scale, double divisor)
        {
            var table = new float[size];
            for (int n = 1; n < size; n++)
                table[n] = (float)(scale / (divisor / n + 100.0));
            return table;
        }

        internal void CopyFrom(ApuMixer source)
        {
            _hp90In = source._hp90In;
            _hp90Out = source._hp90Out;
            _hp440In = source._hp440In;
            _hp440Out = source._hp440Out;
            _lpOut = source._lpOut;
        }
    }
}
