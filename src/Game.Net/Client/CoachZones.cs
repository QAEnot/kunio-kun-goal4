using System;
using static Kunio.Game.Net.Client.PadBot;
using static Kunio.Game.Net.Client.CoachField;

namespace Kunio.Game.Net.Client
{
    public sealed partial class CoachTeam
    {
        private int _first = -1, _support = -1;
        private PitchPoint _cover;
        private readonly int[] _prices = new int[5];

        private void ResetZones() => _first = _support = -1;

        private int _cornerUntil;

        private int RestartShape(int p, bool ourCorner)
        {
            var ball = _field[Ball];
            // The two takers deliver from different depths. Offer one short
            // option in the path of the cross, leaving the forward at goal
            // and both defensive positions in their normal restart lanes.
            if (ourCorner && p == 0)
            {
                var receive = ball.Y < Centre ? new PitchPoint(704, 94) : new PitchPoint(735, 295);
                return Move(p, At(p), receive, 6);
            }
            int x = ball.X;
            var target = p switch
            {
                Back => new PitchPoint(108, Centre),
                Screen => new PitchPoint(Math.Clamp(x - 106, 170, 360), Centre + 22),
                Striker => new PitchPoint(Math.Clamp(x + 115, 494, 727), Centre - 12),
                _ => new PitchPoint(Math.Clamp(x + (p == 0 ? 50 : -12), 248, 656), Centre + (p == 0 ? -65 : 67))
            };
            return Move(p, At(p), target, 8);
        }

        // Compare estimated travel with the space that would be left unguarded.
        // The small preference for the current runner avoids alternating assignments
        // on successive radar cells. The carrier, jump and shot routines still own
        // the actual button sequence.
        private void AssignZones(PitchPoint ball)
        {
            bool free = _field.Owner < 0;
            int first = -1, score = int.MaxValue;
            for (int p = 0; p < 5; p++)
            {
                var point = _targets[p];
                int x = point.X;
                int outside = p switch
                {
                    Back => Math.Max(x - 192, 0) + Math.Abs(point.Y - Centre) / 3,
                    Screen => Math.Max(134 - x, 0) + Math.Max(x - 389, 0),
                    Striker => Math.Max(468 - x, 0),
                    _ => Math.Max(225 - x, 0) / 2 + Math.Max(0, (point.Y - Centre) * (p == 0 ? 1 : -1)) / 3
                };
                int price = _cost[p] + outside - (p == _first ? 9 : 0);
                if (p == Striker && ball.X < At(p).X + 32 && _plan.Press != ForwardPress.None) price += 85;
                if (p == Back && free && x < 166 && _cost[p] < 48) price -= 14;
                if (_plan.Uses(CoachOptions.TrackPace) && Unavailable(p)) price += 192;
                else if (_proneUntil[p] >= _step) price += 38;
                _prices[p] = price;
                if (price >= score) continue;
                first = p;
                score = price;
            }
            _first = _jumper >= 0 ? _jumper : first;
            _support = -1;
            var target = _targets[_first];
            if (free)
            {
                int rival = 999;
                for (int o = 1 - _side; o < 12; o += 2)
                    rival = Math.Min(rival, _field[o].Distance(target));
                if (rival > _cost[_first] + 30 && _proneUntil[_first] < _step) return;
            }
            // A second player blocks a continuation instead of tackling through
            // the first. Keep the last defender between the posts.
            int best = 999;
            for (int p = 0; p < 5; p++)
            {
                if (p == _first || p == Striker || (p == Back && target.X > 172) ||
                    (p == Screen && target.X > 430) || _prices[p] >= best) continue;
                best = _prices[p];
                _support = p;
            }
            if (_support < 0) return;
            int flank = _support == 0 ? -1 : _support == 2 ? 1 : target.Y < Centre ? 1 : -1;
            int depth = _support == Back ? Math.Clamp(target.X - 46, 60, 135) :
                Math.Clamp(target.X - 39, _support == Screen ? 122 : 92, _support == Screen ? 368 : 645);
            int y = _support == Back ? Centre + (target.Y - Centre) / 4 : target.Y + flank * 36;
            _cover = new PitchPoint(depth, Math.Clamp(y, 78, 312));
        }

        private int ZoneAction(int p, PitchPoint here, PitchPoint ball)
        {
            bool near = _field.SeeBall && here.Distance(ball) <= 43;
            if (p == _first)
            {
                int strike = BreakCrowd(p, here, ball);
                if (strike >= 0) return strike;
                return -1;
            }
            if (p == Striker && ball.X < here.X + 32) return -1;
            if (p == Back && ball.X > 285 || p == Screen && ball.X > 475)
                return Choose(p, CoachIntent.HoldZone, Shape(p, here, ball));
            // Keep the decisive touch, not a second run from across the field.
            if (near && (_field.Owner >= 0 && At(_first).Distance(ball) > 24 ||
                _support >= 0 && _cost[_first] > 32)) return -1;
            if (p == _support)
            {
                if (_plan.Uses(CoachOptions.Defence) && p != Back && ball.X < 390 &&
                    (_field.Owner >= 0 || At(_first).Distance(ball) > 16))
                {
                    // A free pickup never gets a support assignment. Close
                    // down a contested ball while the two paths are separate.
                    // As they converge, protect the inside return lane.
                    if (here.Distance(At(_first)) >= 38) return -1;
                    var inside = new PitchPoint(Math.Clamp(ball.X - 55, 116, 364), Centre + (ball.Y - Centre) / 2);
                    return Choose(p, CoachIntent.SplitLane, Move(p, here, inside, 4));
                }
                if (p < Screen && ball.X > 452 && At(_first).Distance(here) > 46) return -1;
                if (p != Back && _field.Owner >= 0 && At(_first).Distance(here) > 52 &&
                    ball.X > 168 && ball.X < 453) return -1;
                return Choose(p, CoachIntent.SplitLane, Move(p, here, SpaceRoute(p, here, _cover), 6));
            }
            if (p < Screen && _support >= 0 && ball.X > 510 && here.X >= 443 &&
                (At(_first).Distance(here) > 54 || _secondBall.Active && p == _runner)) return -1;
            if (p == Back && _clearance.Active && _clearance.Arrival < 15) return -1;
            return Choose(p, CoachIntent.HoldZone, Shape(p, here, ball));
        }

        // A sprinting B towards our own goal may redirect the opponent's
        // release straight past our keeper. Challenge on the ground instead.
        private bool RetreatingAtGoal(int p, PitchPoint here, PitchPoint ball) =>
            here.X < 184 && here.Z == 0 && ball.X < here.X && ball.Z <= 12 && here.Distance(ball) <= 24 &&
            _field.Facing(ObjectAt(p)) == (_side == 0 ? -1 : 1);

        private int BreakCrowd(int p, PitchPoint here, PitchPoint ball)
        {
            if (!_field.SeeBall || _field.Owner >= 10 || _cooldown[p] != 0 ||
                here.Z != 0 || _caution[p] > 0) return -1;
            int target = _field.Owner;
            if (target < 0)
            {
                // Contest a loose ball about to enter a group. Do not lunge
                // towards our own goal or abandon the defensive line.
                if (ball.X < here.X || ball.X < 200 || ball.Z > 18 || here.Distance(ball) > 46) return -1;
                var drop = _track.At(2);
                for (int o = 1 - _side; o < 10; o += 2)
                    if (_field.Picture(o) >= 0 && _field[o].Distance(drop) <= 19) { target = o; break; }
                if (target < 0) return -1;
            }
            if (_field.Picture(target) < 0) return -1;
            var carrier = _field[target];
            int gap = here.Distance(carrier);
            if (gap > 39 || carrier.Z > 12 || Math.Abs(carrier.Y - here.Y) >= 14) return -1;
            for (int o = 1 - _side; o < 10; o += 2)
            {
                if (o == target || _field.Picture(o) < 0 || _field[o].Z > 12 ||
                    carrier.Distance(_field[o]) > 25 || Math.Abs(_field[o].Y - here.Y) > 15) continue;
                bool slide = Slide(Power(p), _opposition[target / 2], _running, gap) ||
                    (here.X < 184 && ball.X < here.X);
                if (_field.Owner >= 0 && _plan.Uses(CoachOptions.Skills) && Has(p, Skill.Knee) && gap >= 23) return -1;
                _lastChallenge[p] = _step;
                return Choose(p, CoachIntent.CrowdChallenge, Aim(here, carrier) | Tap(p, slide ? A : B));
            }
            return -1;
        }

        // Test a short segment of the run, including a teammate just ahead.
        // Preserve the main runner's route. Give overlapping support runs
        // opposite flanks and leave a passing lane out of the box.
        private PitchPoint SpaceRoute(int p, PitchPoint here, PitchPoint target)
        {
            if (p == _first) return target;
            int dx = Math.Clamp(target.X - here.X, -36, 36);
            int dy = Math.Clamp(target.Y - here.Y, -30, 30);
            var next = new PitchPoint(here.X + dx, here.Y + dy);
            for (int i = 0; i < 5; i++)
            {
                if (p == i) continue;
                var mate = At(i);
                if (here.Distance(mate) > 26 && next.Distance(mate) > 25 && target.Distance(mate) > 30) continue;
                if (p == Back && i != _first && _field.Owner != ObjectAt(i)) continue;
                int flank = p == 0 ? -1 : p == 2 ? 1 : here.Y != mate.Y ? Math.Sign(here.Y - mate.Y) : p < i ? -1 : 1;
                int y = mate.Y + flank * 44;
                if (y < 65 || y > 325) y = mate.Y - flank * 44;
                return new PitchPoint(target.X, p == Back ? Math.Clamp(y, 164, 228) : y);
            }
            return target;
        }
    }
}
