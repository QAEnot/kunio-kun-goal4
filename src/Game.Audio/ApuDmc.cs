using System;

namespace Kunio.Game.Audio
{
    /// <summary>"APU DMC": delta-modulation sample playback. The memory reader fetches bytes from CPU space
    /// ($C000 + A * 64 upwards, wrapping from $FFFF to $8000); the output unit moves a 7-bit level by ±2.</summary>
    internal sealed class ApuDmc
    {
        /// <summary>NESdev "APU DMC", NTSC rates in CPU cycles for $4010 bits 3-0.</summary>
        public static readonly short[] Rates =
        {
            428, 380, 340, 320, 286, 254, 226, 214, 190, 160, 142, 128, 106, 84, 72, 54,
        };

        private readonly Func<int, byte>? _read;

        public bool IrqEnabled;
        public bool Loop;
        public int Rate = Rates[0];
        public int Timer;
        public int Level;            // output 0..127
        public int SampleAddress;    // from $4012
        public int SampleLength;     // from $4013, in bytes
        public int CurrentAddress;
        public int BytesRemaining;
        public bool Irq;

        public int? Buffer;          // sample buffer, null when empty
        public int ShiftRegister;
        public int BitsRemaining = 8;
        public bool Silence = true;

        public ApuDmc(Func<int, byte>? read)
        {
            _read = read;
        }

        public void Write(int register, byte value)
        {
            switch (register)
            {
                case 0: // IL-- RRRR
                    IrqEnabled = (value & 0x80) != 0;
                    Loop = (value & 0x40) != 0;
                    Rate = Rates[value & 0x0F];
                    if (!IrqEnabled)
                        Irq = false;
                    break;
                case 1: // -DDD DDDD
                    Level = value & 0x7F;
                    break;
                case 2:
                    SampleAddress = 0xC000 + value * 64;
                    break;
                case 3:
                    SampleLength = value * 16 + 1;
                    break;
            }
        }

        public void SetEnabled(bool enabled)
        {
            Irq = false;
            if (!enabled)
            {
                BytesRemaining = 0;
                return;
            }
            if (BytesRemaining == 0)
            {
                Restart();
                Fetch();
            }
        }

        public bool Active => BytesRemaining > 0;

        private void Restart()
        {
            CurrentAddress = SampleAddress;
            BytesRemaining = SampleLength;
        }

        private void Fetch()
        {
            if (Buffer.HasValue || BytesRemaining == 0)
                return;
            Buffer = _read != null ? _read(CurrentAddress) : 0;
            CurrentAddress = CurrentAddress == 0xFFFF ? 0x8000 : CurrentAddress + 1;
            BytesRemaining--;
            if (BytesRemaining == 0)
            {
                if (Loop)
                    Restart();
                else if (IrqEnabled)
                    Irq = true;
            }
        }

        /// <summary>Called on every CPU cycle; the output unit steps once per <see cref="Rate"/> cycles.</summary>
        public void ClockTimer()
        {
            if (Timer > 0)
            {
                Timer--;
                return;
            }
            Timer = Rate - 1;

            if (!Silence)
            {
                if ((ShiftRegister & 1) != 0)
                {
                    if (Level <= 125)
                        Level += 2;
                }
                else if (Level >= 2)
                {
                    Level -= 2;
                }
            }
            ShiftRegister >>= 1;

            if (--BitsRemaining == 0)
            {
                BitsRemaining = 8;
                if (Buffer.HasValue)
                {
                    Silence = false;
                    ShiftRegister = Buffer.Value;
                    Buffer = null;
                    Fetch();
                }
                else
                {
                    Silence = true;
                }
            }
        }

        public int Output => Level;

        internal void CopyFrom(ApuDmc source)
        {
            IrqEnabled = source.IrqEnabled;
            Loop = source.Loop;
            Rate = source.Rate;
            Timer = source.Timer;
            Level = source.Level;
            SampleAddress = source.SampleAddress;
            SampleLength = source.SampleLength;
            CurrentAddress = source.CurrentAddress;
            BytesRemaining = source.BytesRemaining;
            Irq = source.Irq;
            Buffer = source.Buffer;
            ShiftRegister = source.ShiftRegister;
            BitsRemaining = source.BitsRemaining;
            Silence = source.Silence;
        }
    }
}
