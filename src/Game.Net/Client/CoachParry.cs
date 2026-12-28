using System;
using static Kunio.Game.Net.Client.CoachField;

namespace Kunio.Game.Net.Client
{
    public sealed partial class CoachTeam
    {
        private int _receiver = -1, _saveY;
        private PitchPoint _drop;

        // Aiming is by positioning only. Estimate the first playable part of
        // the return. After contact the observed flight overrides this guess.
        private void PrepareReturn(PitchPoint ball)
        {
            int previous = _receiver;
            _receiver = -1;
            var keeper = At(5);
            int gap = ball.X - keeper.X, speed = -_track.Vx;
            if (!_field.SeeBall || _field.Owner >= 0 || _field.Restart || _clearance.Active ||
                speed < 3 || gap < 0 || gap > _plan.Horizon * speed || ball.X > 240) return;
            int steps = gap / speed;
            var line = _track.At(steps);
            if (Math.Abs(line.Y - Centre) > 48 || line.Z > 60) return;

            int best = int.MinValue;
            // Keep a central save available. Only shade if we can reach the
            // line in time. When late, predict from the actual keeper instead.
            int reach = Math.Max(0, steps - 3) * 2;
            for (int offset = -6; offset <= 6; offset += 6)
            {
                int y = Math.Clamp(line.Y - offset, 158, 234);
                if (offset != 0 && Math.Abs(y - keeper.Y) > reach) continue;
                int contact = keeper.Y + Math.Clamp(y - keeper.Y, -reach, reach);
                int delta = Math.Clamp(line.Y - contact, -9, 9);
                // 06:92D4 adds delta/4 across the pitch and shortens
                // forward travel by |delta|/2 per step. Stage in front of
                // the keeper for an early interception. In practice moving
                // to the late contact (~32 steps) crowded the goalmouth.
                int t = line.Z < 12 ? 13 : 17;
                var point = new PitchPoint(Math.Clamp(keeper.X + 12 + t * (12 - Math.Abs(delta)) / 2, 54, 170),
                    Math.Clamp(line.Y + delta * t / 4, 115, 277));
                int rival = 112;
                for (int o = 1 - _side; o < 10; o += 2)
                    rival = Math.Min(rival, _field[o].Distance(point));
                for (int p = 0; p < 5; p++)
                {
                    if (p == Striker || p == Back && _coverPost != 0 || Unavailable(p)) continue;
                    int distance = At(p).Distance(point);
                    if (distance > 35 + (steps + t) * 4) continue;
                    int score = rival - distance + (p == Back ? 14 : 0) + (p == previous ? 9 : 0)
                        - Math.Abs(y - keeper.Y) / 2;
                    if (score <= best) continue;
                    best = score;
                    _saveY = y;
                    _drop = point;
                    _receiver = p;
                }
            }
        }

        private int _returnPlayer = -1, _outletPlayer = -1, _offerUntil;
        private PitchPoint _outletPoint;

        private void ReadOutlet(PitchPoint ball)
        {
            if (_jumper >= 0)
            {
                _returnPlayer = _jumper;
                _offerUntil = _step + 9;
            }
            else if (_returnPlayer < 0 || _field.Owner != ObjectAt(_returnPlayer) || _step > _offerUntil)
            {
                _returnPlayer = _outletPlayer = -1;
                return;
            }
            if (_outletPlayer >= 0 && _outletPlayer != _returnPlayer && !Unavailable(_outletPlayer)) return;
            _outletPlayer = -1;
            var start = _jumper < 0 ? ball : Mirror(_clearance.Target);
            if (start.X > 195) return;
            int best = 0;
            for (int p = 0; p <= Screen; p++)
            {
                if (p == Striker || p == _returnPlayer || Unavailable(p)) continue;
                for (int flank = -1; flank <= 1; flank += 2)
                {
                    var target = new PitchPoint(start.X + 94, Math.Clamp(start.Y + flank * 60, 80, 310));
                    int travel = At(p).Distance(target);
                    if (travel > 108) continue;
                    int space = 82;
                    for (int o = 1 - _side; o < 10; o += 2)
                    {
                        var rival = _field[o];
                        space = Math.Min(space, rival.Distance(target));
                        int along = rival.X - start.X;
                        if (along > 0 && along < 94 && Math.Abs(rival.Y - start.Y - (target.Y - start.Y) * along / 94) < 20)
                            space = 0;
                    }
                    int value = 2 * space - travel;
                    if (space < 42 || value <= best) continue;
                    best = value;
                    _outletPlayer = p;
                    _outletPoint = target;
                }
            }
        }

        private bool Unavailable(int p)
        {
            int pose = _field.Picture(ObjectAt(p));
            return pose < 0 ? _proneUntil[p] >= _step :
                pose == 0x0C || pose == 0x22 || pose == 0x2D || pose == 0x2E;
        }

        private readonly PitchPoint[] _lastSeen = new PitchPoint[5];
        private readonly int[] _seenAt = new int[5];
        private int _carrierPace;
        private PitchPoint _cut;

        private int ApproachPace(int p, int fallback)
        {
            var here = At(p);
            if (_field.Picture(ObjectAt(p)) < 0) return fallback;
            int speed = here.Distance(_lastSeen[p]);
            bool continuous = _seenAt[p] == _step - 1 && _step > 1;
            _lastSeen[p] = here;
            _seenAt[p] = _step;
            return continuous && here.Z == 0 && !Unavailable(p) && speed >= 2 && speed <= 6
                ? Math.Clamp(speed, 3, 5) : fallback;
        }

        private void ReadDribble(PitchPoint here)
        {
            int dx = here.X - _carrierLast.X, dy = here.Y - _carrierLast.Y;
            if (Ours || !_running || dx >= 0 || dx < -6 || Math.Abs(dy) > 5 || here.Z > 6)
            {
                _carrierPace = 0;
                return;
            }
            _carrierPace = Math.Min(6, _carrierPace + 1);
            int t = Math.Min(8, 2 + _carrierPace + Math.Max(0, _risk));
            _cut = new PitchPoint(Math.Max(40, here.X + t * dx), Math.Clamp(here.Y + t * dy, 66, 326));
        }
    }
}
