using System;
using static Kunio.Game.Net.Client.PadBot;
using static Kunio.Game.Net.Client.CoachField;

namespace Kunio.Game.Net.Client
{
    // A visible, rising ball leaving the keeper after an approach. Use a short
    // history of pixels to estimate the descending half of the new arc. A block
    // by a defender in the same area is also worth chasing.
    internal sealed class ReboundTrack
    {
        private readonly PitchPoint[] _history = new PitchPoint[4];
        private int _count, _approach, _life;
        public bool Active => _life > 0;
        public PitchPoint Target { get; private set; }
        public int Arrival { get; private set; }

        public void Reset() => _count = _life = _approach = 0;

        public void Read(PitchPoint ball, bool visibleAndFree, PitchPoint keeper)
        {
            if (!visibleAndFree || ball.X < 540) { Reset(); return; }
            PitchPoint last = _count > 0 ? _history[(_count - 1) & 3] : ball;
            int vx = ball.X - last.X, vz = ball.Z - last.Z;
            if (last.Distance(ball) > 48 || Math.Abs(vz) > 32) { Reset(); return; }
            if (_life > 0) _life--;
            if (_approach > 0) _approach--;
            if (vx >= 5 && Math.Abs(ball.Y - Centre) < 70)
            {
                _approach = 5;
                _life = 0;
            }
            if (_approach > 0 && vx <= 1 && vz >= 2 && ball.Distance(keeper) <= 52)
            {
                _life = 44;
                _count = _approach = 0;
            }
            _history[_count++ & 3] = ball;
            if (!Active) return;
            if (_count > 3 && ball.Z <= 3) { Reset(); return; }
            int n = Math.Min(3, _count - 1);
            if (n == 0) { Arrival = 14; Target = new PitchPoint(ball.X - 30, ball.Y); return; }
            var prev = _history[(_count - 1 - n) & 3];
            // Gravity of a free, deflected ball is about half a pixel per step
            // squared. Project from the midpoint of the sampled interval.
            int t = 0;
            for (; t < 32; t++)
            {
                int z = ball.Z + (ball.Z - prev.Z) * t / n - t * (n + t) / 4;
                if (z <= 38 && 4 * (ball.Z - prev.Z) < n * (2 * t + n)) break;
            }
            Arrival = t;
            Target = new PitchPoint(Math.Clamp(ball.X + (ball.X - prev.X) * t / n, 440, 780),
                Math.Clamp(ball.Y + (ball.Y - prev.Y) * t / n, 58, 338));
        }
    }

    public sealed partial class CoachTeam
    {
        private readonly ReboundTrack _secondBall = new ReboundTrack();
        private readonly ReboundTrack _clearance = new ReboundTrack();
        private int _jumper = -1;

        // One player attacks the descending ball. Prefer a runner already committed
        // to that lane and keep him assigned through take-off. The field observation
        // invalidates the whole prediction on a new owner or a lost sighting.
        private void SelectJumper()
        {
            if (!_clearance.Active) { _jumper = -1; return; }
            if (_jumper >= 0 && At(_jumper).Z > 0) return;
            PitchPoint point = Mirror(_clearance.Target);
            int best = 30 + Math.Min(30, _clearance.Arrival) * 4;
            int slot = -1;
            for (int p = 0; p < 5; p++)
            {
                if (p == Striker || _plan.Uses(CoachOptions.ReadReturn) && Unavailable(p)) continue;
                int cost = At(p).Distance(point) - (p == _jumper ? 9 : 0);
                if (cost >= best) continue;
                best = cost;
                slot = p;
            }
            _jumper = slot;
        }

        private int ClearInAir(int p, PitchPoint here)
        {
            PitchPoint projected = Mirror(_clearance.Target);
            var target = new PitchPoint(projected.X + _plan.AirOffset, projected.Y);
            int d = here.Distance(target);
            int eta = _clearance.Arrival;
            int move = Move(p, here, target, 4);
            if (_plan.Uses(CoachOptions.ReadReturn)) _intent[p] = CoachIntent.ClearReturn;
            int lead = _plan.AirLead;
            if (eta <= lead && eta >= 4 && here.Z == 0 && d <= 12 + eta * 2 && _cooldown[p] == 0)
            {
                _cooldown[p] = 2;
                return move | A | B;
            }
            // A and B at this height can release the ball straight to an opponent.
            // When there is no safe pass, let the ordinary jump meet the ball.
            if (_plan.AirPass && eta <= 4 && d < 22 && _cooldown[p] == 0)
            {
                int lane = Outlet(p, here);
                if (lane != 0) return FirstTouch(p, A, lane);
            }
            return move;
        }

        private static PitchPoint Mirror(PitchPoint point) => new PitchPoint(Length - point.X, point.Y, point.Z);

        private int CoverRebound(int p, PitchPoint here)
        {
            var target = Mirror(_clearance.Target);
            target = new PitchPoint(target.X - 7, target.Y);
            int distance = here.Distance(target);
            int eta = _clearance.Arrival;
            int move = Move(p, here, target, 4);
            if (distance < 18 && eta <= 4 && _cooldown[p] == 0)
            {
                int lane = Outlet(p, here);
                if (lane != 0 && here.Z < 5) return FirstTouch(p, A, lane);
                return FirstTouch(p, B, here.Z > 0 ? 0 : Forward);
            }
            if (eta >= 5 && eta <= 11 && distance < 26 && here.Z == 0 && _cooldown[p] == 0)
            {
                _cooldown[p] = 2;
                return move | A | B;
            }
            return move;
        }

        private int AttackRebound(int p, PitchPoint here, bool follow = false)
        {
            var target = _secondBall.Target;
            int distance = here.Distance(target);
            int steps = _secondBall.Arrival;
            int pad = Move(p, here, target, 4);
            if (follow && steps <= 4 && distance < 23 && _cooldown[p] == 0)
            {
                _intent[p] = CoachIntent.MeetReturn;
                return FirstTouch(p, B, here.Z > 0 ? 0 : Forward);
            }
            if (steps <= 4 && distance < 20 && _cooldown[p] == 0)
                return FirstTouch(p, B, here.Z > 0 ? 0 : Forward);
            if (steps >= 5 && steps <= (follow ? 12 : 10) && distance < 25 && here.Z == 0 && _cooldown[p] == 0)
            {
                _cooldown[p] = 2;
                return pad | A | B;
            }
            return pad;
        }
    }
}
