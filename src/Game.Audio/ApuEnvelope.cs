namespace Kunio.Game.Audio
{
    /// <summary>"APU Envelope" unit (pulse and noise channels).</summary>
    internal sealed class ApuEnvelope
    {
        public bool Start;
        public bool Loop;
        public bool Constant;
        public int Volume;   // V: constant volume, or the divider period
        public int Divider;
        public int Decay;

        /// <summary>Bits 5-0 of $4000/$4004/$400C: --LC VVVV.</summary>
        public void WriteControl(byte value)
        {
            Loop = (value & 0x20) != 0;
            Constant = (value & 0x10) != 0;
            Volume = value & 0x0F;
        }

        /// <summary>Clocked by the frame counter's quarter frame.</summary>
        public void Clock()
        {
            if (Start)
            {
                Start = false;
                Decay = 15;
                Divider = Volume;
                return;
            }

            if (Divider == 0)
            {
                Divider = Volume;
                if (Decay > 0)
                    Decay--;
                else if (Loop)
                    Decay = 15;
            }
            else
            {
                Divider--;
            }
        }

        public int Output => Constant ? Volume : Decay;

        internal void CopyFrom(ApuEnvelope source)
        {
            Start = source.Start;
            Loop = source.Loop;
            Constant = source.Constant;
            Volume = source.Volume;
            Divider = source.Divider;
            Decay = source.Decay;
        }
    }
}
