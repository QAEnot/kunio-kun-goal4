using System;
using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Game.Net.Client
{
    // Team coordinates: own net at depth zero, opponent's at 800. No subpixel fields,
    // velocity, target, shot type, AI orders, RNG, opponent buttons or future simulation.
    internal readonly struct PitchPoint
    {
        public PitchPoint(int x, int y, int z = 0) { X = x; Y = y; Z = z; }
        public int X { get; }
        public int Y { get; }
        public int Z { get; }
        public int Distance(PitchPoint other)
        {
            int dx = Math.Abs(X - other.X), dy = Math.Abs(Y - other.Y);
            return Math.Max(dx, dy) + Math.Min(dx, dy) / 2;
        }
    }

    internal sealed class CoachField
    {
        public const int Centre = 196, Length = 800, Ball = 12;
        private readonly int _side;
        private readonly PitchPoint[] _positions = new PitchPoint[13];
        private readonly ClassicViewRule _view;
        public CoachField(int side, ClassicViewRule view = ClassicViewRule.Wide) => (_side, _view) = (side, view);
        public PitchPoint this[int obj] => _positions[obj];
        public int Owner { get; private set; }
        public int Lead { get; private set; }
        public int Seconds { get; private set; }
        public bool FinalHalf { get; private set; }
        public bool Kickoff { get; private set; }
        public bool Live { get; private set; }
        public bool Restart { get; private set; }
        public bool SeeBall { get; private set; }
        public int BallPicture { get; private set; }
        public bool Wind { get; private set; }
        private readonly int[] _facing = new int[12];
        private readonly int[] _picture = new int[12];
        public int Facing(int obj) => _facing[obj];
        public int Picture(int obj) => _picture[obj];

        public static int Score(ReadOnlySpan<byte> ram, int side)
        {
            int b = ram[0x52E + side];
            return (b >> 4) * 10 + (b & 15);
        }

        public void Observe(ReadOnlySpan<byte> ram)
        {
            Lead = Score(ram, _side) - Score(ram, _side ^ 1);
            Seconds = ram[0x5C1] * 60 + ram[0x5C0] * 10 + ram[0x5BF];
            FinalHalf = ram[0x559] != 0;
            Kickoff = ram[0x58] == 0 && (ram[0x5C] & 1) != 0;
            Live = ram[0x58] == 0 && ram[0x59] == 2 && (ram[0x5C] & 0x80) == 0;
            Restart = (ram[0x5C] & 0x40) != 0;
            int cx = ram[0xF0] | ram[0xF1] << 8, cy = ram[0xF2] | ram[0xF3] << 8;
            SeeBall = false;
            BallPicture = -1;
            Wind = ram[0x5FD] != 0; // the HUD's non-empty wind meter
            for (int o = 0; o <= Ball; o++)
            {
                if (o < Ball)
                {
                    _facing[o] = 0;
                    _picture[o] = -1;
                }
                if ((ram[0x74 + o] & 0x7F) == 0x7F) continue; // retain last sighting
                int x = ram[0x314 + o] | ram[0x327 + o] << 8, y = ram[0x34D + o] | ram[0x360 + o] << 8;
                int z = Math.Max(0, (int)(short)(ram[0x386 + o] | ram[0x399 + o] << 8));
                int line = y + ram[0xF5] - z;
                bool visible = _view switch
                {
                    ClassicViewRule.Classic => (uint)(x - cx) < 256 && (uint)(line - cy) < WideView.FieldLines,
                    ClassicViewRule.Fill => FillView.Contains(cx, x) && (uint)(line - FillView.Top(cy)) < FillView.Height,
                    _ => WideView.Contains(cx, x) && (uint)(line - cy) < WideView.FieldLines
                };
                if (!visible)
                {
                    (x, y) = Radar(x, y);
                    z = 0;
                }
                if (o == Ball)
                {
                    SeeBall = visible;
                    if (visible) BallPicture = ram[0x74 + Ball] & 0x7F;
                }
                else if (visible)
                {
                    _facing[o] = (ram[0x74 + o] & 0x80) != 0 ? -1 : 1;
                    _picture[o] = ram[0x74 + o] & 0x7F;
                }
                _positions[o] = new PitchPoint(_side == 0 ? x - 112 : 912 - x, y, z);
            }
            Owner = (SeeBall || Kickoff) && (ram[0x492] & 0x40) != 0 && ram[0x4D6] < 12 ? ram[0x4D6] : -1;
        }

        // Quantize off-screen objects to the same marker cells as HudMap.PitchMap.Position.
        // Reconstruct from the cell alone, including the trapezoidal pitch's changing width.
        private static (int X, int Y) Radar(int x, int y)
        {
            const int mid = 193, height = Hud.MapHeight / 2 - 3, width = Hud.MapWidth / 2 - 5;
            int span = y < mid ? mid - 48 : 348 - mid;
            int dy = ((y - mid) * height + Math.Sign(y - mid) * (span / 2)) / span;
            int w = 352 + (Math.Clamp(y - 48, 0, 300) >> 3);
            int dx = ((x - 512) * width + Math.Sign(x - 512) * (w / 2)) / w;
            // The HUD clips the marker at the edge, including a ball travelling
            // out for a throw-in. Use the tighter limits of the two-digit shirt.
            int margin = Hud.MapWidth / 2 - (Hud.TinyWidth + 1);
            dx = Math.Clamp(dx, -margin, margin - 1);
            dy = Math.Clamp(dy, -height, height - 1);
            y = mid + dy * (dy < 0 ? mid - 48 : 348 - mid) / height;
            w = 352 + (Math.Clamp(y - 48, 0, 300) >> 3);
            return (512 + dx * w / width, y);
        }
    }

    // Refit every sighting. A pass, bounce, deflection or change of direction replaces
    // the previous course. This is a player's short extrapolation, not the physics engine.
    internal sealed class BallTrack
    {
        private PitchPoint _last;
        private int _samples, _vx, _vy, _vz, _az, _previousVy;
        public int Vx => _vx;
        public int Vy => _vy;
        public void Clear() => _samples = 0;

        public void Watch(PitchPoint ball, bool visible)
        {
            int vz = ball.Z - _last.Z;
            if (!visible || _last.Distance(ball) > 48) Clear();
            _vx = _samples == 0 ? 0 : ball.X - _last.X;
            _previousVy = _vy;
            _vy = _samples == 0 ? 0 : ball.Y - _last.Y;
            _az = _samples < 2 || _last.Z == 0 ? 0 : Math.Clamp(vz - _vz, -2, 0);
            _vz = _samples == 0 ? 0 : vz;
            _last = ball;
            if (visible) _samples++;
        }

        public int CrossingY(int steps)
        {
            int twice = _samples >= 3 && Math.Abs(_vy - _previousVy) <= 1 ? _vy + _previousVy : 2 * _vy;
            return Math.Clamp(_last.Y + steps * twice / 2, 48, 348);
        }

        public PitchPoint At(int t) => new PitchPoint(
            Math.Clamp(_last.X + t * _vx, 0, CoachField.Length),
            Math.Clamp(_last.Y + t * _vy, 48, 348),
            Math.Max(0, _last.Z + t * _vz + _az * t * (t + 1) / 2));

        public (PitchPoint Target, int Cost) Intercept(PitchPoint from, int horizon, int pace)
        {
            PitchPoint target = _last;
            int t = 0;
            for (; t <= horizon; t++)
            {
                target = At(t);
                if (target.Z <= 20 && from.Distance(target) <= 8 + pace * t) break;
            }
            return (target, t * pace + Math.Max(0, from.Distance(target) - t * pace));
        }
    }
}
