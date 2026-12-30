using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>Network-only offset between two predictions of the same step boundary.
    /// Apply to a display sample after ordinary movement interpolation.</summary>
    public sealed class FieldCorrection
    {
        private const int Ball = ClassicFieldState.BallIndex;
        private const int Frames = 4, Limit = 24;
        private readonly (int X, int Y, bool Active)[] _previous = new (int, int, bool)[Ball + 1];
        private readonly Offset[] _offsets = new Offset[Ball + 1];
        private int _next = -1;
        private int _carrier = -1;

        private static bool Playing(ClassicFieldState field) =>
            !field.Shootout && field.OnField && !field.PauseFlag;

        public static int LocalObject(ReadOnlySpan<byte> ram, Core.Flow.HumanControl? humans,
            ReadOnlySpan<byte> padHumans, int human)
        {
            if (human <= 0) return -1;
            Span<int> owners = stackalloc int[Ball];
            HumanMarkers.Fill(ram, humans, padHumans, owners);
            return owners.IndexOf(human);
        }

        public void Reset()
        {
            _next = -1;
            Array.Clear(_offsets, 0, _offsets.Length);
        }

        /// <summary>Remember the unmodified end of the last queued step, never a quiet resimulation.</summary>
        public void Remember(int step, ReadOnlySpan<byte> ram)
        {
            var field = new ClassicFieldState(ram);
            if (!Playing(field)) { Reset(); return; }
            _next = step + 1;
            _carrier = field.Carrier;
            for (int i = 0; i <= Ball; i++)
            {
                var obj = field.Object(i);
                _previous[i] = (obj.X, obj.Y, obj.Active);
            }
        }

        /// <summary>The next step starts at the same instant, now with the latest inputs.</summary>
        public void Begin(int step, ReadOnlySpan<byte> ram, int localObject)
        {
            var field = new ClassicFieldState(ram);
            if (_next != step || step < 0 || !Playing(field)) { Reset(); return; }
            _next = -1;
            for (int i = 0; i <= Ball; i++)
            {
                var old = _previous[i];
                var obj = field.Object(i);
                if (i == localObject || !old.Active || !obj.Active ||
                    i == Ball && (_carrier >= 0 || field.Carrier >= 0))
                {
                    _offsets[i] = default;
                    continue;
                }
                _offsets[i].Correct((short)(old.X - obj.X), (short)(old.Y - obj.Y));
            }
        }

        /// <summary>Advance exactly once per queued console frame. A carrier and ball share the same offset.</summary>
        public bool Apply(Span<byte> sample)
        {
            var field = new ClassicFieldState(sample);
            if (!Playing(field)) { Reset(); return false; }
            var edit = new ClassicFieldEditor(sample);
            int carrier = field.Carrier;
            bool changed = false;
            for (int i = 0; i <= Ball; i++)
            {
                var obj = field.Object(i);
                if (!obj.Active || i == Ball && carrier >= 0) _offsets[i] = default;
                else _offsets[i].Advance();
                var offset = _offsets[i == Ball && carrier >= 0 ? carrier : i];
                if (offset.X == 0 && offset.Y == 0) continue;
                edit.SetGroundPosition(i, obj.X + offset.X, obj.Y + offset.Y);
                changed = true;
            }
            return changed;
        }

        private struct Offset
        {
            private int _x, _y, _remaining;
            internal int X => FieldMotion.Blend(0, -_x, _remaining, Frames);
            internal int Y => FieldMotion.Blend(0, -_y, _remaining, Frames);

            private static bool Large(int x, int y) => x < -Limit || x > Limit || y < -Limit || y > Limit;

            internal void Correct(int dx, int dy)
            {
                if (dx == 0 && dy == 0) return;
                int x = X + dx, y = Y + dy;
                if (Large(dx, dy) || Large(x, y)) { this = default; return; }
                (_x, _y, _remaining) = (x, y, Frames);
            }

            internal void Advance()
            {
                if (_remaining > 0) _remaining--;
            }
        }
    }
}
