using System;
using Kunio.Game.Core.Flow;
using static Kunio.Game.Net.Client.PadBot;
using static Kunio.Game.Net.Client.CoachField;

namespace Kunio.Game.Net.Client
{
    [Flags]
    public enum CoachOptions
    {
        None = 0, Skills = 1, Cover = 2, Hands = 4, Wear = 8,
        Repertoire = Skills | Cover | Hands | Wear,
        JumpFinish = 16, Follow = 32, RecoverDive = 64, SafeKeeper = 128,
        Zones = 256, KeeperPressure = 512, Curves = 1024, Defence = 2048, SuperTiming = 4096,
        Variety = 8192, Parries = 16384,
        AdaptStarts = 32768, SecondWave = 65536, ReadPressure = 131072, Flank = 262144,
        ParryFirst = 524288, ReadReturn = 1048576, TrackPace = 2097152, CutOff = 4194304,
        OpenOutlet = 8388608, LowBlock = 16777216, HighOutlet = 33554432,
        GuardLine = 67108864, EscapePress = 1 << 27, RotateFinish = 1 << 28, Balance = 1 << 29, EarlyMark = 1 << 30,
        All = EscapePress | RotateFinish | Balance | EarlyMark | GuardLine | LowBlock | HighOutlet | OpenOutlet | CutOff | TrackPace | ReadReturn | ParryFirst | Flank | AdaptStarts | SecondWave | ReadPressure | Variety | Parries | Repertoire | JumpFinish | Follow | RecoverDive | SafeKeeper | Zones | KeeperPressure | Curves | Defence | SuperTiming
    }

    // Intent is for the offline referee. Only the game decides if the input succeeds.
    public enum CoachIntent
    {
        None, Dodge, Knee, Volley, Spinner, Drill, HighJump, Twist, Custom,
        GuardPost, Gather, Parry, TestKeeper, Advance, JumpShot, MeetReturn, BuildUp,
        DrawKeeper, TimedDive, SupportRun, ReturnJump, ReturnStrike,
        StandUp, RepeatDive, KeeperEscape, KeeperSweep, KeeperChallenge, HoldZone, SplitLane, CrowdChallenge, Collect,
        PrepareReturn, ClearReturn
    }

    // The Coach challenge and fixtures use the Hack rules. These are the public
    // roster bits in ClassicAirMovement.Skill. Lightning protection is passive
    // and disabled in Hack. T358Skills.Gate replaces the volley bit entirely.
    internal enum Skill
    {
        Dodge = 128, Knee = 64, Volley = 32, Spinner = 16, Drill = 8, HighJump = 4, Twist = 2
    }

    public sealed partial class CoachTeam
    {
        private readonly CoachIntent[] _intent = new CoachIntent[6];
        private readonly int[] _kneeAt = new int[5];
        private readonly int[] _kneeTarget = new int[5];
        private readonly int[] _keeperReads = new int[6];
        private int _rivalKeeper, _nextDrive, _recentDrive, _coverPost, _coverHeight, _spinnerRelease;
        private bool _closeLaunch;
        private readonly VisualFlight _flight = new VisualFlight();

        public CoachIntent Intent(int position) => _intent[position];
        public bool LooksSpent => _flight.Spent;

        private int Choose(int p, CoachIntent intent, int pad)
        {
            _intent[p] = intent;
            return pad;
        }

        internal bool Has(int p, Skill skill)
        {
            int row = Teams.Number(_teamId, _lineup.Characters[p]) - 1;
            if (skill == Skill.Volley) return _field.Wind || (_record.EngineId == 0 && row == 2);
            if (skill == Skill.Spinner && p != TeamLineup.Goalkeeper) return false;
            return (_record.Roster(row, 3) & (int)skill) != 0;
        }

        private void ResetSkills()
        {
            _flight.Reset();
            _closeLaunch = false;
            _recentDrive = _coverPost = _spinnerRelease = 0;
            Array.Clear(_kneeAt, 0, _kneeAt.Length);
        }

        private void ReadSituation(PitchPoint ball)
        {
            _coverPost = 0;
            _flight.Watch(_field.BallPicture, _field.Owner < 0, _track.Vx);
            if (_flight.Start) _closeLaunch = ball.X > Length - 182;
            // Remember a visible fast arrival followed by a catch. A rebound or a
            // different keeper does not carry this observation to a new character.
            if (_field.Owner == 11 - _side && _recentDrive > 0)
                _keeperReads[_rivalKeeper] = Math.Min(3, _keeperReads[_rivalKeeper] + 1);
            else if (_recentDrive > 0 && _track.Vx < -2 && _keeperReads[_rivalKeeper] > 0)
                _keeperReads[_rivalKeeper]--;
            if (!_field.SeeBall || _field.Owner >= 0 || _track.Vx < 0 || _flight.Spent) _recentDrive = 0;
            else if (_track.Vx >= 7 && ball.X > 630 && (_flight.Special || (_closeLaunch && _flight.Costly)) &&
                ball.Distance(_field[11 - _side]) < 42)
                _recentDrive = 3;
            else if (_recentDrive > 0) _recentDrive--;

            if (!_plan.Uses(CoachOptions.Cover) || !_flight.Plain || _track.Vx > -5 || ball.X > 320) return;
            var back = At(Back);
            var keeper = At(5);
            if (back.X > 177 || ball.X <= back.X + 3 || back.X <= keeper.X + 8) return;
            int speed = -_track.Vx;
            var line = _track.At(ball.X / speed);
            if (Math.Abs(line.Y - Centre) > 32 || line.Z > 47) return;
            // The keeper already occupies one side. Intercept on the other side
            // only if the projection is within reach before the ball passes.
            int flank = Math.Sign(line.Y - Centre);
            if (flank == 0 || (line.Y - keeper.Y) * flank < 12) return;
            int eta = (ball.X - back.X) / speed;
            var cross = _track.At(eta);
            if (cross.Z > 45 || Math.Abs(cross.Y - back.Y) > 13 + 3 * eta) return;
            _coverPost = Math.Clamp(cross.Y, Centre - 33, Centre + 33);
            _coverHeight = cross.Z;
        }

        private int GuardPost(PitchPoint here)
        {
            int move = Move(Back, here, new PitchPoint(here.X, _coverPost), 2);
            int eta = (_field[Ball].X - here.X) / -_track.Vx;
            if (eta >= 3 && eta <= 7 && _coverHeight > 21 && here.Z == 0) move |= Tap(Back, A | B);
            return Choose(Back, CoachIntent.GuardPost, move);
        }

        private int Aim(PitchPoint from, PitchPoint to)
        {
            int direction = to.X >= from.X ? Forward : Forward ^ 3;
            return direction | (Math.Abs(to.Y - from.Y) < 6 ? 0 : Vertical(to.Y - from.Y));
        }

        private int ChallengeSkill(int p, PitchPoint here, PitchPoint rival, int gap)
        {
            int custom = CustomMove(p, here, false);
            if (custom >= 0) return custom;
            if (_field.Owner >= 10 || _caution[p] > 0) return -1;
            int aim = Aim(here, rival);
            if (here.Z != 0)
            {
                // $42 from the airborne challenge table at 04:B7DD. On a
                // running jump the drill replaces it, unlike an elbow ($22).
                if (Has(p, Skill.Drill) && gap < 28 && Math.Abs(here.Z - rival.Z) < 18)
                    return Choose(p, CoachIntent.Drill, aim | Tap(p, A));
                return -1;
            }
            if (Has(p, Skill.Twist) && gap >= 16 && (rival.Z > 0 || Power(p) < _opposition[_field.Owner / 2]))
                return Choose(p, CoachIntent.Twist, aim | Tap(p, A | B));
            if (Has(p, Skill.Knee) && gap >= 23 && rival.Z <= 12)
            {
                _kneeAt[p] = _step + 3;
                _kneeTarget[p] = _field.Owner;
                _lastChallenge[p] = _step;
                return Choose(p, CoachIntent.Knee, aim | Tap(p, A));
            }
            return -1;
        }

        // CustomSkillState.Route uses exact relative inputs. Consider enabled
        // attack phases against a carrier and protected or jumping escapes with
        // possession. No direct animation, extra speed or phase injection.
        private int CustomMove(int p, PitchPoint here, bool carrying)
        {
            int facing = _field.Facing(ObjectAt(p));
            if (facing == 0) return -1;
            foreach (var skill in _record.CustomSkills)
            {
                if (!skill.AllowBots || skill.WithBall != carrying || skill.InAir != (here.Z > 0) ||
                    (skill.Characters & (1 << _lineup.Characters[p])) == 0) continue;
                if (carrying)
                {
                    bool escape = skill.Jumps || skill.RunOut;
                    foreach (var phase in skill.Phases) escape |= phase.Protected;
                    if (!escape) continue;
                }
                else if (!skill.Attacks) continue;
                int dir = skill.Direction;
                if (facing < 0 && (dir & 3) != 0) dir ^= 3;
                _cooldown[p] = skill.Duration;
                return Choose(p, CoachIntent.Custom, dir | skill.Buttons);
            }
            return -1;
        }
    }

    // Read only ball pictures on screen. 04:BE64 cycles through four ordinary
    // frames. Other animations occasionally share one, so require a sequence
    // and veto further cover on this flight after seeing a special picture.
    internal sealed class VisualFlight
    {
        private int _direction, _last, _plain, _age;
        private bool _special;
        public bool Plain => !_special && _plain >= 4;
        public bool Special => _special;
        public bool Start => _age == 1;
        public bool Costly => Plain && _age <= 12;
        // The ordinary launch lasts 16 steps (04:BD5E). Count only continuous
        // visible flight. A ricochet, sudden acceleration or turn resets the estimate.
        public bool Spent => Plain && _age > 16;
        private int _speed;

        public void Reset()
        {
            _direction = _plain = _age = _speed = 0;
            _special = false;
        }

        public void Watch(int picture, bool free, int vx)
        {
            if (!free || picture < 0) { Reset(); return; }
            int direction = Math.Sign(vx);
            if (direction == 0) { _plain = _age = 0; return; }
            if (_direction != direction) _plain = _age = 0;
            // A one-touch shot may follow a pass in the same direction. Never
            // transfer the old picture sequence across the new acceleration.
            if (Math.Abs(vx) > _speed + 2) _age = _plain = 0;
            _speed = Math.Abs(vx);
            _age++;
            _direction = direction;
            if (picture > 3) _special = true;
            _plain = picture == ((_last + 1) & 3) ? _plain + 1 : 1;
            _last = picture;
        }
    }
}
