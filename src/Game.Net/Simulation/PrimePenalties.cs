using System;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.Game.Net.Simulation
{
    // Both teams shoot right in a series. A foul in the box uses the actual end.
    public sealed class PrimePenalties
    {
        private const int Right = 1, Left = 2, Down = 4, Up = 8, B = 64, A = 128;
        private const int Centre = CoachField.Centre;
        private readonly CoachField _field;
        private readonly BallTrack _track = new BallTrack();
        private readonly bool _adaptive;
        private readonly History[] _history = { new History(), new History() };
        private int _kicker = -1, _direction, _ticks, _attempt, _aim, _release, _dive;
        private int _startScore, _inPlay, _lane;
        private Approach _attack;
        private Defence _keeperPlan;

        private enum Approach { Place, Lift, Carry, Cut }
        private enum Defence { Close, Rush, Retreat }
        private sealed class History
        {
            public int Kicks, LastLane, Bias;
            public Defence KeeperPlan;
            public Approach Attack;
        }

        // The comparison trial uses a separate instance per side. The live host
        // uses one instance, with a separate memory for each attacking side.
        public PrimePenalties(ClassicViewRule view, bool adaptive = true)
        {
            _field = new CoachField(0, view);
            _adaptive = adaptive;
        }

        private void End(ReadOnlySpan<byte> ram)
        {
            if (_adaptive && _kicker >= 0)
            {
                var previous = _history[_kicker & 1];
                bool scored = CoachField.Score(ram, _kicker & 1) > _startScore;
                previous.Bias = Math.Clamp(previous.Bias / 2 + _lane * 2, -4, 4);
                previous.LastLane = _lane;
                // Rotate both openings, using a different successor after a goal.
                // Only the observed crossing and score persist across kicks.
                previous.KeeperPlan = (Defence)(((int)previous.KeeperPlan + (scored ? 2 : 1)) % 3);
                previous.Attack = (Approach)(((int)previous.Attack + (scored ? 2 : 1)) % 4);
            }
            _kicker = -1;
        }

        private void Begin(ReadOnlySpan<byte> ram, int side)
        {
            _startScore = CoachField.Score(ram, side);
            var history = _history[side];
            _attack = history.Attack;
            _keeperPlan = history.KeeperPlan;
            history.Kicks++;
            _inPlay = _lane = 0;
        }

        public void Play(ReadOnlySpan<byte> ram, HumanControl humans, HumanControl bots, Span<byte> inputs, bool series)
        {
            var image = new ClassicMatchState(ram);
            if (image.Screen != 0 || (image.Subscreen != 1 && image.Subscreen != 2))
            {
                End(ram);
                return;
            }
            if (series || image.Restart == ClassicKickoffSetup.PenaltyRestart)
            {
                int obj = series ? image.ShootoutCounter & 15 : ClassicKickoffSetup.PenaltyKicker(ram, humans);
                if (obj > HumanControl.LastObject) return;
                if (_kicker != obj)
                {
                    _kicker = obj;
                    _direction = series || (obj & 1) == 0 ? 1 : -1;
                    _track.Clear();
                    _ticks = _aim = _release = _dive = 0;
                    _attempt++;
                    if (_adaptive) Begin(ram, obj & 1);
                }
            }
            if (_kicker < 0) return;
            int keeper = 10 + ((_kicker & 1) ^ 1);
            _field.Observe(ram);
            var ball = _field[CoachField.Ball];
            _track.Watch(ball, _field.SeeBall);
            _ticks++;
            if (image.Subscreen == 2 || !series) _inPlay++;
            if (_adaptive && _field.SeeBall && _field.Owner < 0 && _direction * _track.Vx > 2 &&
                _direction * (_field[keeper].X - ball.X) >= 0)
                _lane = Math.Abs(ball.Y - Centre) < 6 ? 0 : Math.Sign(ball.Y - Centre);
            if (!series && (_ticks > 80 || (_field.Owner >= 0 && _field.Owner != _kicker) ||
                (_field.Owner < 0 && _track.Vx * _direction < -1)))
            {
                End(ram); // rebound or possession change: resume normal decisions
                return;
            }
            int shoot = bots.HumanOf(_kicker), guard = bots.HumanOf(keeper);
            if (shoot != 0) inputs[shoot - 1] = (byte)Shoot(ball, keeper);
            if (guard != 0) inputs[guard - 1] = (byte)Defend(ball, keeper);
        }

        private static int Vertical(int dy) => dy < 0 ? Up : Down;

        private int Shoot(PitchPoint ball, int keeper)
        {
            int forward = _direction > 0 ? Right : Left;
            if (!_field.SeeBall) return forward;
            if (_field.Owner != _kicker)
            {
                // Steer only while a loose ball is still travelling towards goal.
                int speed = _direction * _track.Vx;
                if (_release != 0 && speed > 1)
                {
                    int gap = _direction > 0 ? CoachField.Length - ball.X : ball.X;
                    int error = Centre + (_adaptive ? 26 : 22) * _aim - _track.At(Math.Clamp(gap / speed, 0, 10)).Y;
                    return Math.Abs(error) > 5 ? Vertical(error) : 0;
                }
                _release = 0;
                var here = _field[_kicker];
                int dx = ball.X - here.X, dy = ball.Y - here.Y;
                return (Math.Abs(dx) <= 3 ? 0 : dx > 0 ? Right : Left) |
                    (Math.Abs(dy) <= 4 ? 0 : Vertical(dy));
            }
            if (_adaptive) return Finish(ball, keeper, forward);
            if (_release == 0)
            {
                // Pick the uncovered post at pickup. Vary corner and run length.
                int offset = _field[keeper].Y - Centre;
                _aim = Math.Abs(offset) > 6 ? -Math.Sign(offset) : (_attempt & 2) == 0 ? -1 : 1;
                _release = _ticks + (_attempt % 3) * 2;
            }
            if (_ticks < _release) return forward;
            return Vertical(_aim) | ((_ticks - _release) % 4 == 0 ? B : 0);
        }

        private int Finish(PitchPoint ball, int keeper, int forward)
        {
            var memory = _history[_kicker & 1];
            int offset = _field[keeper].Y - Centre;
            if (_release == 0)
            {
                if (Math.Abs(offset) > 6) _aim = -Math.Sign(offset);
                else if (memory.LastLane != 0) _aim = -memory.LastLane;
                else _aim = (memory.Kicks & 1) == 0 ? 1 : -1;
                _release = _ticks + (_attack switch
                {
                    Approach.Lift => 11, Approach.Carry => 16, Approach.Cut => 8, _ => 6
                });
            }
            // With the ball, include a vertical direction to jump (horizontal
            // A+B lobs it). Release both buttons before a neutral airborne B.
            if (_attack == Approach.Lift && _ticks == _release - 8) return forward | Vertical(_aim) | A | B;
            if (_ticks < _release && _direction * (_field[keeper].X - ball.X) > 50)
                return _attack == Approach.Cut ? Vertical(_aim) : forward;
            if (_ticks < _release) _release = _ticks;
            if (_ticks == _release && Math.Abs(offset) > 7) _aim = -Math.Sign(offset);
            return (_attack == Approach.Lift ? 0 : Vertical(_aim)) | ((_ticks - _release) % 4 == 0 ? B : 0);
        }

        private int Defend(PitchPoint ball, int keeper)
        {
            // Only observations from the pitch. Neither the opposing pad nor
            // the shooter's chosen corner is available to this decision.
            if (!_field.SeeBall || _field.Owner == keeper) return 0;
            var here = _field[keeper];
            int speed = _direction * _track.Vx, gap = _direction * (here.X - ball.X);
            int y = Centre + (ball.Y - Centre) / 2;
            if (_adaptive && (_field.Owner == _kicker || (speed <= 1 && gap > 4)))
            {
                int forward = _direction > 0 ? Left : Right;
                int depth = _direction > 0 ? CoachField.Length - here.X : here.X;
                int bias = _history[_kicker & 1].Bias;
                // Desired depth from the goal line. A second press accelerates
                // a rush. The shooter can still pull us sideways during the run.
                int target = _keeperPlan switch { Defence.Rush => 76, Defence.Retreat => 33, _ => 65 };
                if (_keeperPlan == Defence.Rush && (_inPlay == 2 || _inPlay == 5)) return 0;
                if (_field.Owner == _kicker && gap <= 26 && gap >= 0) return forward | A;
                int drive = Math.Abs(target - depth) <= 2 ? 0 : target > depth ? forward : forward ^ 3;
                const int spotY = 193; // ClassicKickoffSetup.Place, 00:BDFA
                int shade = spotY + bias + (ball.Y - spotY) * 2 / 3 - here.Y;
                return drive | (Math.Abs(shade) > 2 ? Vertical(shade) : 0);
            }
            if (_field.Owner < 0 && speed > 1 && gap >= -6)
            {
                int steps = Math.Clamp(gap / speed, 0, 10);
                var crossing = _track.At(steps);
                y = crossing.Y;
                int dy = y - here.Y;
                // On launch 06:8EE9 integrates the first frame three times.
                // Move with that sighting and wait for a normal sample to dive.
                if (steps <= 4 && speed <= 16 && _ticks >= _dive && here.Z == 0 && (!_adaptive || crossing.Z >= 12))
                {
                    // A+B with up/down dives. A+B alone jumps. Stay on
                    // the ground to gather a low shot straight at the body.
                    if (Math.Abs(dy) <= 12 && crossing.Z < 12) return 0;
                    _dive = _ticks + 7;
                    return A | B | (Math.Abs(dy) > 12 ? Vertical(dy) : 0);
                }
            }
            else if (_field.Owner == _kicker && gap <= 26 && gap >= 0)
                return (_direction > 0 ? Left : Right) | A;
            int delta = Math.Clamp(y, 168, 224) - here.Y;
            return Math.Abs(delta) > 3 ? Vertical(delta) : 0;
        }
    }
}
