namespace Kunio.Game.Presentation.Modern
{
    /// <summary>A short average over *visible* console frames, never over gameplay steps.
    /// Two or three equal input positions end at the exact requested pixel. A sustained
    /// pan at 60 steps/s keeps its speed and softens only changes of speed.</summary>
    internal sealed class FieldCamera
    {
        private (int X, int Y) _last, _older;
        private bool _ready;

        public void Reset() => _ready = false;

        public (int X, int Y) Follow(int x, int y, int frames)
        {
            // A normal scroll in the E42.v trace is at most 8 pixels. Do not pan
            // across a large network correction, a camera cut or a wrapped coordinate.
            int dx = x - _last.X, dy = y - _last.Y;
            if (!_ready || dx < -16 || dx > 16 || dy < -16 || dy > 16)
            {
                _ready = true;
                return _older = _last = (x, y);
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
