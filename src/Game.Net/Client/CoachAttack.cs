using System;
using static Kunio.Game.Net.Client.PadBot;
using static Kunio.Game.Net.Client.CoachField;

namespace Kunio.Game.Net.Client
{
    public sealed partial class CoachTeam
    {
        private readonly int[] _edge = new int[5];
        private int _evade, _evadeStart, _evader = -1;

        private int Distribute(int p, PitchPoint here)
        {
            if (_field.Restart) return Forward | Tap(p, A);
            int threat = 999, rival = 0;
            for (int o = 1 - _side; o < 12; o += 2)
            {
                if (_field[o].X < here.X - 15) continue;
                int distance = here.Distance(_field[o]);
                if (distance < threat) { threat = distance; rival = o; }
            }
            int gap = Length - here.X;
            int y = here.Y - Centre;
            bool inside = Math.Abs(y) < 84;
            bool advanced = here.X > 412;
            bool urgent = threat <= _plan.Release;
            bool finish = inside && gap <= _plan.Range;
            int outlet = Outlet(p, here);
            bool counter = p >= Screen || !advanced;
            if (_plan.Uses(CoachOptions.EscapePress) && p == _escapeCarrier && here.Z > 0 &&
                _carry > 0 && _step < _holdUntil && threat < 74)
                return Choose(p, CoachIntent.Advance, Forward);
            if (_plan.Uses(CoachOptions.EscapePress) && here.X > 105 && here.X < 392 && here.Z == 0 &&
                _cooldown[p] == 0 && _step > _openingUntil)
            {
                int escape = EscapePressure(p, here, outlet);
                if (escape >= 0) return escape;
            }
            if (_plan.Uses(CoachOptions.Variety) && p < Screen)
            {
                int action = BuildAttack(p, here, threat, outlet);
                if (action >= 0) return action;
            }
            // The first touch from a corner can leave too little flight time
            // for curl to bring a wide shot back inside the post. Cut in first.
            if (_plan.Uses(CoachOptions.Zones) && p < Screen && _step <= _cornerUntil &&
                gap > 0 && gap < 136 && Math.Abs(y) > 54 && _carry < 28)
                return Vertical(-y);
            // A just-received cutback can leave one corner open only briefly.
            if (_plan.Uses(CoachOptions.Curves) && p < Screen && _receivedAt == ObjectAt(p) &&
                _step <= _finishUntil && here.Z == 0 && gap >= 42 && gap <= 120 && threat > 31 &&
                Math.Abs(y) <= 23 && Math.Abs(here.Y - _field[11 - _side].Y) > 18)
                return Kick(p, A, Forward, held: true);
            // Look for repeated catches. Keep an open finish ahead of wearing
            // the keeper down, especially when a pass-shot can beat him.
            if (_plan.Uses(CoachOptions.Wear) && p < Screen && gap >= 105 && gap <= 210 && Math.Abs(y) < 54 &&
                (!finish || Math.Abs(_field[11 - _side].Y - Centre) <= 7) &&
                _keeperReads[_rivalKeeper] >= 2 &&
                (!_plan.Uses(CoachOptions.JumpFinish) || gap <= 140 || (here.Z >= 24 && (_carry == 0 || _carry >= 8))) &&
                _field.Seconds > 10 && _risk <= 1 && _step >= _nextDrive)
            {
                // A close drive can still have power on arrival. Farther away
                // prefer a jumping shot with a chance of triggering a super.
                var keeper = _field[11 - _side];
                if (here.Z >= 24 || (here.Z == 0 && keeper.X - here.X <= 106 && threat > 20))
                {
                    _nextDrive = _step + 100;
                    _keeperReads[_rivalKeeper]--;
                    return Choose(p, CoachIntent.TestKeeper, Strike(p, here.Z == 0));
                }
                if (here.Z > 0 && _carry < 9) return Choose(p, CoachIntent.BuildUp, Forward);
                if (here.Z == 0 && threat > 24 && _carry < 6)
                    return Choose(p, CoachIntent.BuildUp, Forward | Vertical(-y) | Tap(p, A | B));
            }
            if (p < Screen && _plan.Uses(CoachOptions.JumpFinish) && Math.Abs(y) <= 68 && gap > 70 && gap < 255)
            {
                // Finish a running escape with a jump. Do not mix the second
                // vertical tap into the button chord. Re-evaluate on every touch.
                int age = _step - _evadeStart;
                if (p == _evader && age >= 3 && age <= 8 && _carry >= age && here.Z == 0 && _cooldown[p] == 0)
                    return Choose(p, CoachIntent.Advance, Forward | Vertical(y == 0 ? AwayFromKeeper() : -y) | Tap(p, A | B));
                if (here.Z > 0 && _carry > 0)
                {
                    // Begin the wind-up a step earlier for the high jump.
                    // Bend only if the ball really travels forwards.
                    int wait = Has(p, Skill.HighJump) ? 8 : 9;
                    if (_carry < wait) return Choose(p, CoachIntent.Advance, Forward);
                    return Choose(p, CoachIntent.JumpShot, Strike(p, false));
                }
            }
            if (_plan.Uses(CoachOptions.Skills) && urgent && !finish && _cooldown[p] == 0)
            {
                int custom = CustomMove(p, here, true);
                if (custom >= 0) return custom;
                if (p < Screen && inside && advanced && threat < 46 && here.Z == 0 && _carry < 5 && Has(p, Skill.HighJump))
                    return Choose(p, CoachIntent.HighJump, Forward | Vertical(-y) | Tap(p, A | B));
                if (p < Screen && _running && here.Z == 0 && threat < 48 && _carry > 3 &&
                    _step - _evadeStart > 10 && Has(p, Skill.Dodge))
                {
                    _evadeStart = _step;
                    _evader = p;
                    _evade = here.Y < _field[rival].Y ? Up : Down;
                    return Choose(p, CoachIntent.Dodge, Forward | _evade);
                }
            }
            // In the central corridor, spend a few more steps closing the gap while
            // airborne. Keep the existing quick shot inside 70 px or beyond the box.
            if (_plan.ShotDelay > 0 && p < Screen && here.Z > 0 && inside && gap > 70 && gap < 255 &&
                _carry < _plan.ShotDelay && CanAdvance(here, gap, threat)) return Forward;
            // Cross the last line while airborne instead of releasing in traffic.
            if (_plan.Uses(FinishOptions.CarryThrough) && p < Screen && gap < 242 && gap > 112 && inside && _carry < 14)
            {
                if (here.Z > 0) return Forward;
                if (threat <= 44) return Forward | Vertical(-y) | Tap(p, A | B);
                return Move(p, here, new PitchPoint(Length, Centre + AwayFromKeeper() * 18), 6);
            }
            int evadeAge = _step - _evadeStart;
            if (p == _evader && evadeAge <= 2 && _carry >= evadeAge && here.Z == 0)
                return Forward | (evadeAge == 1 ? 0 : _evade);
            if (_running && threat < 54 && _carry > 3 && evadeAge > 10 && here.Z == 0 && !finish && outlet == 0)
            {
                // Double tap vertically while running. Against a stronger opponent
                // jump instead of risking the HP contest (06:9D65).
                int side = here.Y < _field[rival].Y ? Up : Down;
                if (Power(p) + 18 < _opposition[rival / 2]) return Forward | side | Tap(p, A | B);
                _evadeStart = _step;
                _evader = p;
                _evade = side;
                return Forward | side;
            }
            if (p != Striker && p < Screen && outlet != 0 && At(Striker).X > here.X + 55 &&
                threat > 77 && here.Z == 0 && !_plan.Direct && !finish && _carry < 3) return Kick(p, A, outlet);
            if (!finish && (p < Screen || outlet == 0 || threat < 42 || _plan.Direct))
            {
                if ((threat <= 100 || (gap < 275 && p != Striker)) && Math.Abs(y) < 108)
                {
                    int delay = _plan.Uses(FinishOptions.EarlyStrike) && advanced && p < Screen ? 3 : 5;
                    if (_carry < delay && here.Z < 28)
                        return Forward | Vertical(-y) | Tap(p, A | B);
                    if (advanced && p < Screen && (_plan.Direct || gap > 304 && p != Striker && threat > 54))
                        return Strike(p, false);
                    int shot = Tap(p, B);
                    if (shot != 0 && _plan.Uses(CoachOptions.Curves)) PrepareCurve(p, false, false, Forward);
                    return Forward | shot;
                }
            }

            if (here.Z > 0)
            {
                // $37 needs a neutral B after releasing the jump. These delays
                // include the wind-up. Only ordinary shots and pass-shots will bend.
                if (finish)
                {
                    if (_carry < 5 && here.Z < 28) return Forward;
                    return Strike(p, false);
                }
                if (here.Z < 19 && _carry < 12 && !urgent) return 0;
                if (counter && outlet != 0) return Kick(p, A, outlet);
                return Strike(p, false);
            }

            if (counter && outlet != 0 && (urgent || p >= Screen || _carry >= 3))
                return Kick(p, A, outlet);
            if (finish || (advanced && (urgent || _carry > 24) && inside))
            {
                if (!finish && outlet != 0 && threat > 17 && p != Striker && !_plan.Direct)
                    return Kick(p, A, outlet);
                if (finish && gap < 132 && gap > 53 && Math.Abs(y) < 27 && threat > 32 && Math.Abs(_field[11 - _side].Y - Centre) > 7)
                    return Kick(p, A, Forward, held: true);
                if (gap < 51 || threat < 14) return Strike(p, true);
                // With a ball, horizontal A+B alone lobs it. Include a vertical
                // component for a real jump and release both buttons before B.
                int lane = y == 0 ? AwayFromKeeper() : -y;
                return Forward | Vertical(lane) | Tap(p, A | B);
            }
            if (urgent && outlet != 0 && (p != Striker || !inside)) return Kick(p, A, outlet);
            if (urgent && threat < 28 && (p >= Screen || !advanced))
                return threat < 17 ? Strike(p, true) : Kick(p, A, Forward, held: true);
            return Move(p, here, new PitchPoint(Length, Centre + AwayFromKeeper() * 18), 6);
        }

        private bool CanAdvance(PitchPoint here, int gap, int threat)
        {
            var keeper = _field[11 - _side];
            return _plan.Window switch
            {
                ShotWindow.KeeperDeep => keeper.X - here.X > 105,
                ShotWindow.KeeperCentral => Math.Abs(keeper.Y - Centre) < 12,
                ShotWindow.OutsideBox => gap > 150,
                ShotWindow.UnderPressure => threat < 54,
                ShotWindow.KeeperSet => keeper.X > 750 && Math.Abs(keeper.Y - Centre) < 18,
                _ => true
            };
        }

        private int AwayFromKeeper() => _field[11 - _side].Y >= Centre ? -1 : 1;

        private int Strike(int p, bool directional) => Kick(p, B, directional ? Forward : 0);

        private int Kick(int p, int button, int direction, bool held = false)
        {
            // Keep the intended receiving lane through the pass animation. Short A
            // releases on the next poll. The pass-shot keeps A through contact.
            _follow[p] = direction | (held ? A : 0);
            _due[p] = _step + (held ? 12 : 6);
            if (_plan.Uses(CoachOptions.Curves))
            {
                _bend[p] = 0;
                PrepareCurve(p, button == A, held, direction);
            }
            else _bend[p] = button == B || held ? AwayFromKeeper() : 0;
            return direction | button;
        }

        private int FirstTouch(int p, int button, int direction)
        {
            if (_cooldown[p] != 0) return direction;
            if (_plan.Uses(CoachOptions.Skills) && button == B && At(p).Z > 0 &&
                _field.Owner < 0 && At(p).X > 480 && Has(p, Skill.Volley))
            {
                // T358Skills.Pass requires the single horizontal direction toward our own net.
                direction = Forward ^ 3;
                _intent[p] = CoachIntent.Volley;
            }
            _edge[p] = _step + 1;
            _follow[p] = direction;
            if (_plan.Uses(CoachOptions.Curves))
            {
                _bend[p] = 0;
                WatchTouch(p, button, direction);
            }
            else if (button == B) _bend[p] = AwayFromKeeper();
            return direction | Tap(p, button);
        }

        private int MeetBall(int p, PitchPoint here, PitchPoint ball, int approach)
        {
            int best = 99, eta = 0;
            for (int t = 0; t <= 6; t++)
            {
                int distance = here.Distance(_track.At(t));
                if (distance < best) { best = distance; eta = t; }
            }
            if (best > 19 || !_field.SeeBall) return approach;
            int height = _track.At(eta).Z;
            if (p >= Screen && ball.X < 279 && eta <= 2 && height <= 23)
            {
                int outlet = Outlet(p, here);
                return FirstTouch(p, outlet != 0 ? A : B, outlet != 0 ? outlet : Forward);
            }
            if (p < Screen && here.X > 435 && ball.X > 389)
            {
                if (here.Z == 0 && height >= 23 && eta >= _plan.Jump && _cooldown[p] == 0)
                {
                    _cooldown[p] = 2;
                    return approach | A | B;
                }
                if (eta <= 3 && height <= here.Z + 30 && (here.Z > 0 || _rebound > 0))
                    return FirstTouch(p, B, here.Z > 0 ? 0 : Forward);
            }
            if (height >= 26 && here.Z == 0 && eta >= 3) return approach | Tap(p, A | B);
            return approach;
        }

        // The game picks the nearest player in a cone. Score only the first
        // receiver in each forward lane, including the line to that receiver.
        private int Outlet(int p, PitchPoint here)
        {
            int choice = 0, highest = 0;
            bool freshLane = false;
            for (int lane = -1; lane <= 1; lane++)
            {
                int near = 310, receiver = -1;
                for (int i = 0; i < 5; i++)
                {
                    if (i == p) continue;
                    var a = At(i);
                    int dx = a.X - here.X, dy = a.Y - here.Y;
                    if (dx <= 0 || Math.Abs(dy) * 2 > dx * 5) continue;
                    int sector = Math.Abs(dy) * 5 <= dx * 2 ? 0 : Math.Sign(dy);
                    int d = here.Distance(a);
                    if (sector != lane || d >= near) continue;
                    near = d;
                    receiver = i;
                }
                if (receiver < 0 || near < 32) continue;
                PitchPoint mate = At(receiver);
                int gain = mate.X - here.X, space = 68;
                if (gain < 24) continue;
                for (int o = 1 - _side; o < 12; o += 2)
                {
                    var defender = _field[o];
                    space = Math.Min(space, defender.Distance(mate));
                    int along = defender.X - here.X;
                    if (along <= 0 || along >= gain) continue;
                    int line = here.Y + (mate.Y - here.Y) * along / gain;
                    if (Math.Abs(defender.Y - line) < 13) space = Math.Min(space, 14);
                }
                if (space < 13 || (space < 18 && p < Screen)) continue;
                if (_plan.Uses(CoachOptions.Zones) && here.X < 360 && (space < 22 || gain < 42)) continue;
                int value = gain + 2 * space + (receiver == Striker ? 60 : 0) - Math.Abs(mate.Y - Centre) / 2;
                // Deep in our half, allow for the opponent closing while the
                // ball travels. These are policy margins, not physics constants.
                if (_plan.Uses(CoachOptions.Defence) && p >= Back && here.X < 230 && space < 19 + gain / 4)
                    continue;
                if (_plan.Uses(CoachOptions.Curves))
                {
                    // Prefer a different clear lane on the next attempt. An
                    // intercepted lane is still usable if it is the only exit.
                    bool fresh = !_passingLanes.RecentlyCut(here.X, lane, _step);
                    if (freshLane && !fresh) continue;
                    if (!freshLane && fresh) highest = 0;
                    freshLane = fresh;
                    value = Math.Max(1, value - _passingLanes.Penalty(here.X, lane, _step));
                }
                if (value <= highest) continue;
                highest = value;
                choice = Forward | (lane == 0 ? 0 : Vertical(lane));
            }
            return choice;
        }
    }
}
