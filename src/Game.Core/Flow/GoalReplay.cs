using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>Shared replay clock in console frames. Only the client stores pictures.
    /// A fixed interval uses a rolling cursor. Last shot keeps one second before the kick.</summary>
    public sealed class GoalReplay
    {
        public const int MinSeconds = 2, MaxSeconds = 5, MinSlowdown = 1, MaxSlowdown = 4;
        public const int Capacity = MaxSeconds * 60;
        public const int LastShot = 0;
        private const int LeadFrames = 60; // One second of play before slowdown, at all simulation rates.
        public static bool ValidWindow(int seconds) => seconds == LastShot || (seconds >= MinSeconds && seconds <= MaxSeconds);
        public bool IsLastShot => _window == LastShot;
        private int _window = Capacity;
        private bool _configured;
        public int Slowdown { get; private set; } = MaxSlowdown;

        // A match rule, shared by every peer and unchanged by snapshot restores.
        public void Configure(int seconds, int slowdown)
        {
            if (!ValidWindow(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (slowdown < MinSlowdown || slowdown > MaxSlowdown) throw new ArgumentOutOfRangeException(nameof(slowdown));
            _configured = true;
            _window = seconds * 60;
            Slowdown = slowdown;
        }

        public const int Size = 6;
        private int _cursor, _elapsed;
        private bool _pending, _captureStep;
        public int Owner { get; private set; }
        public int Length => IsLastShot || _cursor < _window ? _cursor : _window;
        public bool Playing { get; private set; }
        public bool Recording { get; internal set; }
        public int Index
        {
            get
            {
                int frame = Playing ? _cursor - Length + _elapsed / Slowdown : _cursor;
                return IsLastShot ? frame : frame % Capacity;
            }
        }
        internal bool Active => _cursor != 0 || _pending || Playing;
        internal bool KeepMusic => _pending;

        internal void Goal(ReadOnlySpan<byte> ram, HumanControl? humans)
        {
            if (_pending || Playing) return;
            _pending = true;
            int player = new ClassicFieldState(ram).LastOwner;
            if (player > HumanControl.LastObject) return;
            if (humans != null)
            {
                int human = humans.HumanOf(player);
                if (human != 0 && !humans.IsBotPad(human)) Owner = human;
            }
            else
                for (int pad = 0; pad < ClassicPadPoll.PadCount; pad++)
                    if (ClassicPadWindow.Assigned(ram, pad) == player) { Owner = pad + 1; break; }
        }

        internal void BeginStep(ReadOnlySpan<byte> ram, ClassicStepState state)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Screen == 0 && cpu.Subscreen == 0) Clear();
            _captureStep = cpu.Screen == 0 && !state.FieldPaused(ram) &&
                (_pending ? IsLastShot && cpu.Subscreen == 3 : cpu.Subscreen == 1 || cpu.Subscreen == 2 || cpu.Subscreen == 6);
        }

        // At dispatch the high bit is clear only on entry. Movement 05 starts a shot
        // (06:8EE9), 04 a pass or pass-shot (06:8E8F). A direct pass can also score.
        // Keep the preceding second even when a new kick follows a rebound immediately.
        internal void BeforeBallMovement(ReadOnlySpan<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (!IsLastShot || !_captureStep || _pending || _cursor <= LeadFrames) return;
            int movement = cpu.Ball.Movement;
            bool kick = movement == 4 || movement == 5;
            // Bound history during a dribble. Deflections ($10) preserve the flight.
            bool carried = (cpu.Ball.StateFlags & 0x40) != 0 && (movement & 0x7F) != 0x10;
            if (kick || carried) _cursor = LeadFrames;
        }

        // Celebration calls StartOut (07:C6F4) before this step's first picture.
        internal bool PrepareCapture(ReadOnlySpan<byte> ram) =>
            _captureStep && (!IsLastShot || !_pending || (ClassicImage.From(ram).FadeFlags & 0x40) == 0);

        internal void Recorded()
        {
            if (IsLastShot)
            {
                if (_cursor < ushort.MaxValue) _cursor++;
            }
            else if (++_cursor == 2 * Capacity) _cursor = Capacity;
        }

        internal void EndStep(bool leftBoard)
        {
            Recording = _captureStep = false;
            if (leftBoard && _pending && Length != 0) Playing = true;
        }

        internal bool Continue(ReadOnlySpan<byte> ram, HumanControl? humans)
        {
            if (_elapsed >= Length * Slowdown) return false;
            if (Owner == 0) return true;
            int press = humans == null ? ClassicPadWindow.Pressed(ram, Owner - 1) : humans.Record(Owner)[1];
            return (press & 0x90) == 0; // A or Start, edge only
        }

        internal void Advance() => _elapsed++;

        internal void Clear()
        {
            _cursor = _elapsed = Owner = 0;
            Playing = _pending = Recording = _captureStep = false;
        }

        internal void Save(Span<byte> target)
        {
            target[0] = (byte)_cursor;
            target[1] = (byte)(_cursor >> 8);
            target[2] = (byte)_elapsed;
            target[3] = (byte)(_elapsed >> 8);
            target[4] = (byte)Owner;
            // The longest half fits a 16-bit source count. At 4x playback the
            // elapsed console clock needs two more bits alongside the phase.
            int phase = Playing ? 2 : _pending ? 1 : 0;
            target[5] = (byte)(phase | (_elapsed >> 16) << 2);
        }

        internal void Load(ReadOnlySpan<byte> data, bool extended, bool validateOnly = false)
        {
            int cursor = data[0] | data[1] << 8, elapsed = data[2] | data[3] << 8 | (data[5] >> 2) << 16;
            int phase = data[5] & 3;
            // ClassicMatch(rom, snapshot) loads before the object initializer attaches
            // the match rules. Both window types are possible until then.
            if ((_configured && !IsLastShot && (cursor >= 2 * Capacity || elapsed > _window * Slowdown)) ||
                elapsed > cursor * Slowdown ||
                data[4] > (extended ? HumanControl.Humans : ClassicPadPoll.PadCount) || phase > 2 ||
                (phase != 2 && elapsed != 0) || (phase == 2 && cursor == 0) || (phase == 0 && data[4] != 0))
                throw new ArgumentException("Invalid goal replay state.");
            if (validateOnly) return;
            _cursor = cursor;
            _elapsed = elapsed;
            Owner = data[4];
            _pending = phase != 0;
            Playing = phase == 2;
            Recording = _captureStep = false;
        }
    }
}
