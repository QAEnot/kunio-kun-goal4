using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>Visible camera travel during one step. The Fill crop can keep
    /// scrolling even after the 640-pixel rule area has reached the edge.</summary>
    internal readonly struct FieldPan
    {
        public readonly Axis X, Y;

        public FieldPan(ClassicMatchState start, ClassicMatchState end, (int X, int Y) drawn,
            (int Width, int Height) size)
        {
            if (FieldCamera.Cut(end.CameraX - start.CameraX, end.CameraY - start.CameraY))
            {
                this = default;
                return;
            }
            var a = ModernView.DrawnOrigin(start.CameraX, start.CameraY, size.Width, size.Height);
            var b = ModernView.DrawnOrigin(end.CameraX, end.CameraY, size.Width, size.Height);
            var p = ModernView.DrawnOrigin(drawn.X, drawn.Y, size.Width, size.Height);
            X = new Axis(b.Left - a.Left, b.Left - p.Left);
            Y = new Axis(b.Top - a.Top, b.Top - p.Top);
        }

        internal readonly struct Axis
        {
            private readonly int _travel, _left;
            private static int Abs(int value) => value < 0 ? -value : value;

            public Axis(int travel, int left)
            {
                _travel = travel;
                _left = left;
            }

            public static Axis Stadium(int start, int end, int remaining, int frames, out int drawn)
            {
                int dx = end - start;
                drawn = end;
                if (remaining <= 0 || FieldCamera.Cut(dx, 0)) return default;
                drawn = FieldMotion.Blend(end, dx, remaining, frames);
                return new Axis(dx, end - drawn);
            }

            // Round shared travel only once. If the camera overtakes the object,
            // each pixel of camera travel can carry it at most one pixel.
            public int Position(int end, int delta, int remaining, int frames, bool smooth)
            {
                if (delta * _travel <= 0)
                    return smooth ? FieldMotion.Blend(end, delta, remaining, frames) : end;
                if (Abs(delta) < Abs(_travel))
                    return FieldMotion.Blend(end, delta, Abs(_left), Abs(_travel));

                // Current keeps the unshared part of the movement at the step
                // boundary. Smooth spreads it over the original display frames.
                return smooth ? FieldMotion.Blend(end - _left, delta - _travel, remaining, frames) : end - _left;
            }
        }
    }
}
