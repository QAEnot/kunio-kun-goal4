using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>Shared replay clock in console frames. Only the client stores pictures.
    /// The cursor wraps into the second lap so a short play never borrows the previous goal.</summary>
    public sealed class GoalReplay
    {
        public const int Capacity = 5 * 60, Slowdown = 4;
        public const int Size = 6;
        private int _cursor, _elapsed;
        private bool _pending;
        public int Owner { get; private set; }
        public int Length => _cursor < Capacity ? _cursor : Capacity;
        public bool Playing { get; private set; }
        public bool Recording { get; internal set; }
        public int Index => Playing ? (_cursor - Length + _elapsed / Slowdown) % Capacity : _cursor % Capacity;
        internal bool Active => _cursor != 0 || _pending || Playing;
        internal bool KeepMusic => _pending;

        internal void Goal(ReadOnlySpan<byte> ram, HumanControl? humans)
        {
            if (_pending || Playing) return;
            _pending = true;
            int player = ram[0x4D6];
            if (player > HumanControl.LastObject) return;
            if (humans != null) Owner = humans.HumanOf(player);
            else
                for (int pad = 0; pad < ClassicPadPoll.PadCount; pad++)
                    if (ram[0x568 + pad] == player) { Owner = pad + 1; break; }
        }

        internal void BeginStep(ReadOnlySpan<byte> ram, ClassicStepState state)
        {
            if (ram[0x58] == 0 && ram[0x59] == 0) Clear();
            CaptureStep = !_pending && ram[0x58] == 0 && (ram[0x59] == 1 || ram[0x59] == 2 || ram[0x59] == 6)
                && !state.FieldPaused(ram);
        }

        internal bool CaptureStep { get; private set; }

        internal void Recorded()
        {
            if (++_cursor == 2 * Capacity) _cursor = Capacity;
        }

        internal void EndStep(bool leftBoard)
        {
            Recording = CaptureStep = false;
            if (leftBoard && _pending && Length != 0) Playing = true;
        }

        internal bool Continue(ReadOnlySpan<byte> ram, HumanControl? humans)
        {
            if (_elapsed >= Length * Slowdown) return false;
            if (Owner == 0) return true;
            int press = humans == null ? ram[0x08 + Owner - 1] : humans.Record(Owner)[1];
            return (press & 0x90) == 0; // A or Start, edge only
        }

        internal void Advance() => _elapsed++;

        internal void Clear()
        {
            _cursor = _elapsed = Owner = 0;
            Playing = _pending = Recording = CaptureStep = false;
        }

        internal void Save(Span<byte> target)
        {
            target[0] = (byte)_cursor;
            target[1] = (byte)(_cursor >> 8);
            target[2] = (byte)_elapsed;
            target[3] = (byte)(_elapsed >> 8);
            target[4] = (byte)Owner;
            target[5] = Playing ? (byte)2 : _pending ? (byte)1 : (byte)0;
        }

        internal void Load(ReadOnlySpan<byte> data, bool extended)
        {
            int cursor = data[0] | data[1] << 8, elapsed = data[2] | data[3] << 8;
            if (cursor >= 2 * Capacity || elapsed > Capacity * Slowdown || elapsed > cursor * Slowdown ||
                data[4] > (extended ? HumanControl.Humans : ClassicPadPoll.PadCount) || data[5] > 2 ||
                (data[5] != 2 && elapsed != 0) || (data[5] == 0 && data[4] != 0))
                throw new ArgumentException("Invalid goal replay state.");
            _cursor = cursor;
            _elapsed = elapsed;
            Owner = data[4];
            _pending = data[5] != 0;
            Playing = data[5] == 2;
            Recording = CaptureStep = false;
        }
    }
}
