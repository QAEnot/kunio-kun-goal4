namespace Kunio.Game.Audio
{
    /// <summary>
    /// One pulse channel ("APU Pulse", "APU Sweep", "APU Length Counter"). <see cref="ClockTimer"/> is called once
    /// per APU cycle (every second CPU cycle).
    /// </summary>
    internal sealed class ApuPulse
    {
        private readonly bool _onesComplement; // pulse 1 negates with ones' complement, pulse 2 with two's

        public readonly ApuEnvelope Envelope = new ApuEnvelope();

        public bool Enabled;       // $4015 bit
        public int Length;         // length counter
        public bool Halt;          // length counter halt (= envelope loop flag)
        public int DutyMode;
        public int Step;           // sequencer position 0..7
        public int Period;         // 11-bit timer period
        public int Timer;

        public bool SweepEnabled;
        public int SweepPeriod;    // P of EPPP NSSS
        public bool SweepNegate;
        public int SweepShift;
        public int SweepDivider;
        public bool SweepReload;

        public ApuPulse(bool onesComplement)
        {
            _onesComplement = onesComplement;
        }

        public void Write(int register, byte value)
        {
            switch (register)
            {
                case 0: // DDLC VVVV
                    DutyMode = value >> 6;
                    Halt = (value & 0x20) != 0;
                    Envelope.WriteControl(value);
                    break;
                case 1: // EPPP NSSS
                    SweepEnabled = (value & 0x80) != 0;
                    SweepPeriod = (value >> 4) & 7;
                    SweepNegate = (value & 0x08) != 0;
                    SweepShift = value & 7;
                    SweepReload = true;
                    break;
                case 2: // timer low
                    Period = (Period & 0x700) | value;
                    break;
                case 3: // LLLL Lhhh
                    Period = (Period & 0xFF) | ((value & 7) << 8);
                    if (Enabled)
                        Length = ApuTables.Length[value >> 3];
                    Step = 0;               // the sequencer is restarted
                    Envelope.Start = true;  // the envelope is restarted
                    break;
            }
        }

        public void SetEnabled(bool enabled)
        {
            Enabled = enabled;
            if (!enabled)
                Length = 0;
        }

        /// <summary>The sweep unit's target period, computed continuously.</summary>
        public int TargetPeriod
        {
            get
            {
                int change = Period >> SweepShift;
                if (!SweepNegate)
                    return Period + change;
                return Period - change - (_onesComplement ? 1 : 0);
            }
        }

        /// <summary>Muting applies whether or not the sweep is enabled.</summary>
        public bool SweepMuted => Period < 8 || TargetPeriod > 0x7FF;

        public void ClockTimer()
        {
            if (Timer == 0)
            {
                Timer = Period;
                Step = (Step - 1) & 7; // the sequencer counts down ("APU Pulse")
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

            if (SweepDivider == 0 && SweepEnabled && SweepShift != 0 && !SweepMuted)
                Period = TargetPeriod;
            if (SweepDivider == 0 || SweepReload)
            {
                SweepDivider = SweepPeriod;
                SweepReload = false;
            }
            else
            {
                SweepDivider--;
            }
        }

        /// <summary>Current output 0..15.</summary>
        public int Output
        {
            get
            {
                if (Length == 0 || SweepMuted || ApuTables.Duty[DutyMode][Step] == 0)
                    return 0;
                return Envelope.Output;
            }
        }

        internal void CopyFrom(ApuPulse source)
        {
            Enabled = source.Enabled;
            Length = source.Length;
            Halt = source.Halt;
            DutyMode = source.DutyMode;
            Step = source.Step;
            Period = source.Period;
            Timer = source.Timer;
            SweepEnabled = source.SweepEnabled;
            SweepPeriod = source.SweepPeriod;
            SweepNegate = source.SweepNegate;
            SweepShift = source.SweepShift;
            SweepDivider = source.SweepDivider;
            SweepReload = source.SweepReload;
            Envelope.CopyFrom(source.Envelope);
        }
    }
}
