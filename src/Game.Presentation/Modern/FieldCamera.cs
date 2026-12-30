namespace Kunio.Game.Presentation.Modern
{
    /// <summary>A short average over console frames, including corrected frames on rollback.
    /// Two or three equal input positions end at the exact requested pixel. A sustained
    /// pan at 60 steps/s keeps its speed and softens only changes of speed.</summary>
    internal sealed class FieldCamera
    {
        private (int X, int Y) _last, _older;
        private bool _ready;
        private int _nextStep = -1;
        private (int Step, bool Ready, (int X, int Y) Last, (int X, int Y) Older)[]? _history;

        public void Reset() => _ready = false;

        // At 60 Hz one step contributes one picture. Its starting snapshot
        // alone cannot recover both preceding camera samples. Use the same
        // history span as T358Players, covering the 16-step prediction window.
        public bool BeginNetworkStep(int step)
        {
            if (step < 0)
            {
                _history = null;
                _nextStep = -1;
                Reset();
                return false;
            }
            const int capacity = 32;
            var history = _history ??= new (int, bool, (int, int), (int, int))[capacity];
            ref var entry = ref history[step % capacity];
            bool consecutive = step == _nextStep;
            if (!consecutive)
            {
                if (step < _nextStep && _nextStep - step <= capacity && entry.Step == step)
                    (_ready, _last, _older) = (entry.Ready, entry.Last, entry.Older);
                else
                {
                    Reset();
                    System.Array.Clear(history, 0, capacity);
                }
            }
            entry = (step, _ready, _last, _older);
            _nextStep = step + 1;
            return consecutive;
        }

        // At two or three pictures per step the previous endpoint fills the
        // entire averaging window. A rollback can replace that endpoint.
        public void StartAt(int x, int y)
        {
            _ready = true;
            _older = _last = (x, y);
        }

        internal static bool Cut(int dx, int dy) => dx < -16 || dx > 16 || dy < -16 || dy > 16;

        public (int X, int Y) Follow(int x, int y, int frames)
        {
            // A normal scroll in the E42.v trace is at most 8 pixels. Do not pan
            // across a large network correction, a camera cut or a wrapped coordinate.
            int dx = x - _last.X, dy = y - _last.Y;
            if (!_ready || Cut(dx, dy))
            {
                StartAt(x, y);
                return _last;
            }

            var result = frames == 2
                ? ((x + _last.X + 1) / 2, (y + _last.Y + 1) / 2)
                : ((x + _last.X + _older.X + 1) / 3, (y + _last.Y + _older.Y + 1) / 3);
            _older = _last;
            _last = (x, y);
            return result;
        }
    }
}
