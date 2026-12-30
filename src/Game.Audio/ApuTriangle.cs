namespace Kunio.Game.Audio
{
    /// <summary>"APU Triangle": 32-step sequencer gated by the linear and length counters. The timer is clocked
    /// on every CPU cycle, so f = fCPU / (32 (t + 1)).</summary>
    internal sealed class ApuTriangle
    {
        private static readonly byte[] Sequence =
        {
            15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0,
            0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
        };

        public bool Enabled;
        public int Length;
        public bool Control;        // length counter halt and linear counter control
        public int LinearReload;
        public int Linear;
        public bool LinearReloadFlag;
        public int Period;
        public int Timer;
        public int Step;

        public void Write(int register, byte value)
        {
            switch (register)
            {
                case 0: // CRRR RRRR
                    Control = (value & 0x80) != 0;
                    LinearReload = value & 0x7F;
                    break;
                case 2:
                    Period = (Period & 0x700) | value;
                    break;
                case 3: // LLLL Lhhh
                    Period = (Period & 0xFF) | ((value & 7) << 8);
                    if (Enabled)
                        Length = ApuTables.Length[value >> 3];
                    LinearReloadFlag = true;
                    break;
            }
        }

        public void SetEnabled(bool enabled)
        {
            Enabled = enabled;
            if (!enabled)
                Length = 0;
        }

        public void ClockTimer()
        {
            if (Timer == 0)
            {
                Timer = Period;
                if (Linear > 0 && Length > 0)
                    Step = (Step + 1) & 31;
            }
            else
            {
                Timer--;
            }
        }

        public void ClockQuarter()
        {
            if (LinearReloadFlag)
                Linear = LinearReload;
            else if (Linear > 0)
                Linear--;
            if (!Control)
                LinearReloadFlag = false;
        }

        public void ClockHalf()
        {
            if (!Control && Length > 0)
                Length--;
        }

        /// <summary>The sequencer value; a halted triangle keeps outputting its last step (no muting).</summary>
        public int Output => Sequence[Step];

        internal void CopyFrom(ApuTriangle source)
        {
            Enabled = source.Enabled;
            Length = source.Length;
            Control = source.Control;
            LinearReload = source.LinearReload;
            Linear = source.Linear;
            LinearReloadFlag = source.LinearReloadFlag;
            Period = source.Period;
            Timer = source.Timer;
            Step = source.Step;
        }
    }
}
