using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;

namespace Kunio.Game.Net.Client
{
    /// <summary>One voluntary handoff per continuous SELECT hold on the same paused position.</summary>
    public sealed class PauseHold
    {
        public const int DurationMs = 10000;
        private const byte Select = 0x20;
        private int _human, _object = -1;
        private long _since = -1;
        private bool _sent;
        public int RemainingSeconds { get; private set; }
        public bool Available { get; private set; }
        public bool Capturing => _sent || _since >= 0;

        public void Interrupt()
        {
            _since = -1;
            Available = false;
            RemainingSeconds = 0;
        }

        // Use the physical buttons, before tap buffering. A release must never look
        // like a new gameplay input to PlayerHealth after the handoff.
        public Command? Update(long now, int human, int obj, bool paused, bool blocked, byte held)
        {
            if ((held & Select) == 0) _sent = false;
            if (blocked || !paused || human < 1 || human > 12 || obj < 0 || obj >= 12)
            {
                Interrupt();
                return null;
            }
            Available = !_sent;
            if (held != Select || _sent)
            {
                _since = -1;
                RemainingSeconds = 0;
                return null;
            }
            if (_since < 0 || now < _since || _human != human || _object != obj)
            {
                _since = now;
                _human = human;
                _object = obj;
            }
            long elapsed = now - _since;
            if (elapsed < DurationMs)
            {
                RemainingSeconds = (int)((DurationMs - elapsed + 999) / 1000);
                return null;
            }
            RemainingSeconds = 0;
            _sent = true;
            Available = false;
            return MatchCommands.SetController(obj & 1, obj >> 1, 0);
        }

        public byte Filter(byte pad) => Capturing ? (byte)(pad & ~Select) : pad;
    }
}
