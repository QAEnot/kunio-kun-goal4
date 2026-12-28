using System;
using static Kunio.Game.Net.Client.PadBot;
using static Kunio.Game.Net.Client.CoachField;

namespace Kunio.Game.Net.Client
{
    // Remember visible turnovers, not a defender's private orders. Separate our
    // half and theirs so an intercepted clearance doesn't veto a later cross.
    internal sealed class PassLanes
    {
        private readonly int[] _losses = new int[6], _until = new int[6];
        private readonly int[] _lastLoss = new int[6];

        private static int Index(int x, int lane) => (x < Length / 2 ? 1 : 4) + lane;

        public void Clear() => Array.Clear(_losses, 0, _losses.Length);

        public void Observe(int x, int lane, int step, bool intercepted)
        {
            int i = Index(x, lane);
            int recent = step <= _until[i] ? _losses[i] : 0;
            _losses[i] = intercepted ? Math.Min(3, recent + 1) : Math.Max(0, recent - 1);
            _lastLoss[i] = intercepted ? x : -1;
            _until[i] = step + 600;
        }

        public bool RecentlyCut(int x, int lane, int step)
        {
            int i = Index(x, lane);
            return _losses[i] > 0 && _lastLoss[i] >= 0 && Math.Abs(_lastLoss[i] - x) <= 100 &&
                step <= _until[i] - 360;
        }

        public int Penalty(int x, int lane, int step)
        {
            int i = Index(x, lane);
            if (step > _until[i]) return 0;
            return _losses[i] switch { 1 => 36, 2 => 140, 3 => 240, _ => 0 };
        }
    }

    public sealed partial class CoachTeam
    {
        private readonly PassLanes _passingLanes = new PassLanes();
        private int _curveOwner = -1, _curveStart, _curveLast, _curveAge, _curveTarget;
        private int _receivedAt = -1, _finishUntil, _passLane;
        private bool _passing, _redirected, _heldShot;
        private PitchPoint _departure;
        private int _lastDy, _twiceVy;
        private int _touchP = -1, _touchUntil, _touchButton, _touchDirection, _incomingX, _incomingY;

        private void ResetCurves()
        {
            _curveOwner = _receivedAt = _touchP = -1;
            _passingLanes.Clear();
        }

        private void PrepareCurve(int p, bool pass, bool held, int direction)
        {
            _touchP = -1;
            _curveOwner = ObjectAt(p);
            _curveStart = _step;
            _curveAge = 0;
            _passing = pass && !held;
            _heldShot = held;
            _redirected = false;
            _passLane = PassLane(direction);
            _departure = _field[Ball];
            _receivedAt = -1;
        }

        private static int PassLane(int direction) =>
            (direction & Up) != 0 ? -1 : (direction & Down) != 0 ? 1 : 0;

        // A B press in front of goal may be a dive at the keeper. Do not steal
        // steering from the actual shooter just because a teammate pressed B.
        private void WatchTouch(int p, int button, int direction)
        {
            var ball = _field[Ball];
            if (!_field.SeeBall || _field.Owner >= 0 || At(p).Distance(ball) > 46 ||
                (_touchP >= 0 && At(_touchP).Distance(ball) < At(p).Distance(ball))) return;
            _touchP = p;
            _touchButton = button;
            _touchDirection = direction;
            _touchUntil = _step + 9;
            _incomingX = _track.Vx;
            _incomingY = _track.Vy;
        }

        private void ReadTouch(PitchPoint ball)
        {
            if (_step > _touchUntil || _field.Owner >= 0)
            {
                _touchP = -1;
                return;
            }
            var player = At(_touchP);
            if (_track.Vx >= 3 && player.Distance(ball) <= 29 && Math.Abs(player.Z - ball.Z) <= 32 &&
                (_track.Vx >= _incomingX + 2 || Math.Abs(_track.Vy - _incomingY) >= 3))
                PrepareCurve(_touchP, _touchButton == A, false, _touchDirection);
            _incomingX = _track.Vx;
            _incomingY = _track.Vy;
        }

        // A planned pass is not evidence that it left the foot. Require a visible
        // free flight followed by possession. Ignore tackles, obscured changes,
        // restarts and loose rebounds far beyond a normal pass.
        private void ReadCurves()
        {
            bool continuous = _curveLast + 1 == _step;
            _curveLast = _step;
            if (!continuous || !_field.SeeBall || _field.Restart)
            {
                _receivedAt = _curveOwner = _touchP = -1;
                return;
            }
            int owner = _field.Owner;
            if (owner != _receivedAt) _receivedAt = -1;
            var ball = _field[Ball];
            if (_touchP >= 0) ReadTouch(ball);
            if (_curveOwner < 0) return;
            if (owner == _curveOwner && _curveAge == 0 && _step - _curveStart <= 16)
            {
                _departure = ball;
                return;
            }
            if (owner >= 0)
            {
                if (_passing && _curveAge > 0 && owner != _curveOwner && ball.X - _departure.X >= 18)
                {
                    _passingLanes.Observe(_departure.X, _passLane, _step, !Ours);
                    if (Ours)
                    {
                        _receivedAt = owner;
                        _finishUntil = _step + 3;
                    }
                }
                _curveOwner = -1;
                return;
            }
            if (_track.Vx < 0 || ++_curveAge > (_passing ? 64 : 48))
            {
                _curveOwner = -1;
                return;
            }
            // Choose a corner once, then correct against the measured flight.
            // Switching targets every time a keeper crosses centre wastes the curl.
            if (_curveAge == 1)
            {
                int keeper = _field[11 - _side].Y;
                int side = Math.Abs(keeper - Centre) < 9 && Math.Abs(ball.Y - Centre) > 10
                    ? Math.Sign(ball.Y - Centre) : AwayFromKeeper();
                if (!_passing && _plan.Uses(FinishOptions.ShiftAim) && AttackRisk && _attackRead.Adjust &&
                    Math.Abs(keeper - Centre) < 10 && _departure.X >= 445)
                {
                    ChangedFinish = side != -_attackRead.LastLane;
                    side = -_attackRead.LastLane;
                }
                _curveTarget = Centre + 22 * side;
            }
            // Average two integer samples, skipping the initial kick's jump.
            _twiceVy = _track.Vy + (_curveAge <= 2 ? _track.Vy : _lastDy);
            _lastDy = _track.Vy;
        }

        private int CurvePad(int p, int obj, int pad)
        {
            if (obj != _curveOwner || _field.Restart || !_field.SeeBall)
                return pad;

            if (_field.Owner == obj)
            {
                // ClassicPassSetup reads the direction at contact. A short A can
                // still change receiver during the wind-up, but cannot curl later.
                if (!_passing || _redirected || _step <= _curveStart || _due[p] <= _step || (pad & (A | B)) != 0)
                    return pad;
                int alternative = Outlet(p, At(p));
                if (alternative != 0 && PassLane(alternative) != _passLane)
                {
                    _passLane = PassLane(alternative);
                    _redirected = true;
                    _follow[p] = alternative;
                }
                return _follow[p];
            }
            if (_passing || _curveAge == 0 || _intent[p] == CoachIntent.StandUp ||
                (pad & (A | B)) != 0 || (!_heldShot && _flight.Special)) return pad;

            var ball = _field[Ball];
            int gap = Length - ball.X;
            if (_track.Vx < 3 || gap <= 0 || gap > 414) return pad;
            // A long shot from a restart may already be drifting outside
            // both posts before the ball reaches the final third.
            if (gap > 182)
            {
                int crossing = ball.Y + gap * _twiceVy / (2 * _track.Vx);
                if (Math.Abs(crossing - Centre) < 26) return pad & 3;
                return Vertical(Centre - crossing);
            }
            int side = CurveDirection(ball.Y, _twiceVy, gap, _track.Vx, _curveTarget, _heldShot);
            return side == 0 ? pad & 3 : Vertical(side);
        }

        // ClassicShot.Steer changes lateral speed by 1/2 px per step on normal
        // shots. A horizontal held A uses 5/16 (T358Passes.Curl). Compare a single
        // vertical tap with no input, then observe again. Only the engine resolves
        // steering, deflections, high balls, wind and special shots.
        internal static int CurveDirection(int y, int twiceVy, int gap, int vx, int target, bool held)
        {
            int time = Math.Clamp((gap + vx / 2) / vx, 1, 24);
            int projected = 16 * y + 8 * twiceVy * time;
            int error = 16 * target - projected;
            int pulse = (held ? 5 : 8) * time;
            return Math.Abs(error) <= 16 * 3 + pulse / 2 ? 0 : Math.Sign(error);
        }
    }
}
