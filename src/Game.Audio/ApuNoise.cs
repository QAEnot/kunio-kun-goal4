namespace Kunio.Game.Audio
{
    /// <summary>"APU Noise": 15-bit LFSR clocked by a timer from the period table, envelope, length counter.</summary>
    internal sealed class ApuNoise
    {
        /// <summary>NESdev "APU Noise", NTSC timer periods in CPU cycles for $400E bits 3-0.</summary>
        public static readonly short[] Periods =
        {
            4, 8, 16, 32, 64, 96, 128, 160, 202, 254, 380, 508, 762, 1016, 2034, 4068,
        };

        public readonly ApuEnvelope Envelope = new ApuEnvelope();

        public bool Enabled;
        public int Length;
        public bool Halt;
        public bool Mode;           // short mode: feedback from bit 6 instead of bit 1
        public int Period = Periods[0];
        public int Timer;
        public int Shift = 1;       // the shift register is 1 at power-up

        public void Write(int register, byte value)
        {
            switch (register)
            {
                case 0: // --LC VVVV
                    Halt = (value & 0x20) != 0;
                    Envelope.WriteControl(value);
                    break;
                case 2: // M--- PPPP
                    Mode = (value & 0x80) != 0;
                    Period = Periods[value & 0x0F];
                    break;
                case 3: // LLLL L---
                    if (Enabled)
                        Length = ApuTables.Length[value >> 3];
                    Envelope.Start = true;
                    break;
            }
        }

        public void SetEnabled(bool enabled)
        {
            Enabled = enabled;
            if (!enabled)
                Length = 0;
        }

        /// <summary>Called on every CPU cycle; the register shifts once per <see cref="Period"/> cycles.</summary>
        public void ClockTimer()
        {
            if (Timer == 0)
            {
                Timer = Period - 1;
                int feedback = (Shift ^ (Shift >> (Mode ? 6 : 1))) & 1;
                Shift = (Shift >> 1) | (feedback << 14);
            }
            else
            {
                Timer--;
            }
        }

        public void ClockQuarter() => Envelope.Clock();

        public void ClockHalf()
        {
            if (!Halt && Length > 0)
                Length--;
        }

        public int Output => (Shift & 1) != 0 || Length == 0 ? 0 : Envelope.Output;

        internal void CopyFrom(ApuNoise source)
        {
            Enabled = source.Enabled;
            Length = source.Length;
            Halt = source.Halt;
            Mode = source.Mode;
            Period = source.Period;
            Timer = source.Timer;
            Shift = source.Shift;
            Envelope.CopyFrom(source.Envelope);
        }
    }
}
