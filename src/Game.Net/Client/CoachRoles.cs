using System;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using static Kunio.Game.Net.Client.PadBot;
using static Kunio.Game.Net.Client.CoachField;

namespace Kunio.Game.Net.Client
{
    public sealed partial class CoachTeam
    {
        // Slots 0 and 2 are the two links between the lines. The nominal formation
        // controls the starting grid and how far the second centre drops.
        private const int Striker = 1, Screen = 3, Back = 4;
        private readonly int[] _opposition = new int[6], _roster = new int[6];
        private readonly int[] _due = new int[5], _follow = new int[5], _bend = new int[5];
        private readonly int[] _lastChallenge = new int[5], _caution = new int[5], _warnings = new int[5];
        private int _rebound, _reboundY, _outgoing, _reboundX;
        private PitchPoint _carrierLast;
        private bool _running;

        // Only the two public starting sheets. Never read remaining HP from a live match.
        public void Scout(TeamRecord record, int team, TeamLineup lineup)
        {
            for (int c = 0; c < 6; c++)
            {
                var card = CoachLineup.Card(record, team, c);
                _roster[c] = card.Hp;
                int rating = card.Strength;
                _keeperBonusByCharacter[c] = rating == 16 ? 15 : rating;
            }
            UpdateOpposition(lineup);
        }

        private readonly int[] _keeperBonusByCharacter = new int[6];

        public void UpdateOpposition(TeamLineup lineup)
        {
            _rivalKeeper = lineup.Characters[5];
            for (int p = 0; p < 6; p++) _opposition[p] = _roster[lineup.Characters[p]];
            _opposition[5] += _keeperBonusByCharacter[lineup.Characters[5]];
        }

        private int Power(int p) => CoachLineup.Card(_record, _teamId, _lineup.Characters[p]).Hp;

        private void ResetPlay()
        {
            _supportRunner = -1;
            ResetSkills();
            ResetTeamwork();
            ResetZones();
            _rebound = _outgoing = 0;
            _keeperPunchStep = -1;
            _approachFrom = 0;
            if (_plan.Uses(CoachOptions.RecoverDive)) PauseRecovery();
            _escapeUntil = 0;
            _exposedUntil = -1;
            Array.Clear(_due, 0, 5);
            Array.Clear(_bend, 0, 5);
            Array.Clear(_edge, 0, 5);
            _evader = -1;
            _secondBall.Reset();
            _clearance.Reset();
            _jumper = _receiver = -1;
            _returnPlayer = _outletPlayer = -1;
            _carrierPace = 0;
        }

        private void ReadRestart()
        {
            // A stoppage can be a throw-in or someone else's foul. Require a second
            // such incident for this position before easing off at the restart.
            for (int p = 0; p < 5; p++)
            {
                if (_lastChallenge[p] <= 0 || _step - _lastChallenge[p] >= 20) continue;
                _lastChallenge[p] = 0;
                if (++_warnings[p] >= 2) _caution[p] = 220;
            }
        }

        private void ReadAttack(PitchPoint ball)
        {
            if (!_field.Restart)
                for (int p = 0; p < 5; p++) if (_caution[p] > 0) _caution[p]--;
            _running = false;
            if (_field.Owner >= 0)
            {
                PitchPoint here = _field[_field.Owner];
                _running = _carry > 0 && here.Distance(_carrierLast) >= 3;
                if (_plan.Uses(CoachOptions.CutOff)) ReadDribble(here);
                _carrierLast = here;
            }
            // Anticipate a block using the crossing point. A real bounce immediately
            // supersedes that guess and is tracked as a new flight.
            if (_rebound > 0) _rebound--;
            if (_field.Owner >= 0 || !_field.SeeBall) _rebound = 0;
            if (_field.Owner < 0 && ball.X > 555 && _track.Vx > 4)
            {
                PitchPoint keeper = _field[11 - _side];
                int t = Math.Max(0, (keeper.X - ball.X) / _track.Vx);
                var cross = _track.At(t);
                if (Math.Abs(cross.Y - Centre) < 70 && t < 25)
                {
                    _reboundY = Math.Clamp(cross.Y + (cross.Y < keeper.Y ? -21 : 21), 138, 254);
                    _reboundX = Math.Clamp(keeper.X - 46, 624, 741);
                    _rebound = t + 12;
                }
            }
            _outgoing = _field.Owner < 0 && _track.Vx > 3 ? _outgoing + 1 : 0;
            if (_plan.Uses(FinishOptions.ReadRebound))
                _secondBall.Read(ball, _field.SeeBall && _field.Owner < 0, _field[11 - _side]);
            if (_plan.RunFrom > 0) ReadTeamwork(ball);
            if (_plan.Uses(CoachOptions.SecondWave)) ReadSupport(ball);
            if (_plan.AirLead > 0 || _plan.Uses(FinishOptions.CoverRebound) || _plan.Keeping != KeeperOptions.None)
            {
                _clearance.Read(Mirror(ball), _field.SeeBall && _field.Owner < 0, Mirror(At(5)));
                if (_plan.Uses(CoachOptions.ReadReturn)) PrepareReturn(ball);
                if (_plan.AirLead > 0) SelectJumper();
                if (_plan.Uses(CoachOptions.OpenOutlet)) ReadOutlet(ball);
                if (_plan.Keeping != KeeperOptions.None) ReadKeeperPressure(ball);
            }
        }

        private int PlayRole(int p, int obj)
        {
            var here = At(p);
            var ball = _field[Ball];
            if (p == TeamLineup.Goalkeeper)
                return _field.Owner == obj ? ReleaseKeeper(here) : PositionKeeper(here, ball);
            if (_plan.Uses(CoachOptions.RecoverDive) && DownAfterDive(p, obj, here))
                return RecoverDive(p, here, ball);
            if (_cooldown[p] == 0 && _plan.Uses(CoachOptions.SafeKeeper) && FinishingClearance(obj, here, ball))
                return Forward;
            if (_plan.Uses(CoachOptions.Skills) && _kneeAt[p] == _step && !Ours &&
                _field.Owner == _kneeTarget[p] && here.Distance(ball) <= 48 && Has(p, Skill.Knee))
                return Choose(p, CoachIntent.Knee, B | Aim(here, ball));
            if (_edge[p] == _step && _field.Owner < 0) return _follow[p];
            if (_due[p] > _step && _field.Owner == obj) return _follow[p];
            if (_field.Owner != obj) _due[p] = 0;
            if (_bend[p] != 0)
            {
                if (_field.Owner < 0 && _outgoing > 0 && _outgoing <= 2 && ball.X > here.X && ball.X < Length)
                {
                    // Steer only while there is still room inside the far post.
                    int side = _bend[p];
                    int crossingY = _track.At(Math.Min(14, (Length - ball.X) / _track.Vx)).Y;
                    if ((ball.Y - Centre) * side < 20 && (crossingY - Centre) * side < 23)
                        return Vertical(side);
                }
                if (_field.Owner != obj && (_field.Owner >= 0 || _outgoing > 6 || here.Distance(ball) > 85))
                    _bend[p] = 0;
            }
            if (_field.Owner == obj)
            {
                if (p == _returnPlayer && _cooldown[p] == 0)
                {
                    int lane = Outlet(p, here);
                    if (lane != 0) return Choose(p, CoachIntent.ClearReturn, Kick(p, A, lane));
                }
                return Distribute(p, here);
            }
            if (p == _jumper) return ClearInAir(p, here);
            if (p == _outletPlayer)
                return Choose(p, CoachIntent.SplitLane, Move(p, here, _outletPoint, 6));
            if (_plan.Uses(CoachOptions.SecondWave) && p == _supportRunner)
                return SupportStriker(p, here, ball);
            if (p == Striker && _plan.Uses(CoachOptions.Variety) && CollectInsteadOfPressing(here, ball))
            {
                if (_secondBall.Active && here.Distance(_secondBall.Target) <= 16 + 3 * _secondBall.Arrival)
                    return AttackRebound(p, here, true);
                var pickup = _targets[p];
                int run = Move(p, here, pickup, 3);
                return Choose(p, CoachIntent.Collect, MeetBall(p, here, ball, run));
            }
            if (_shooter >= 0 && p < Screen)
            {
                int coordinated = JoinShot(p, here, ball);
                if (coordinated >= 0) return coordinated;
            }
            if (p == Back && _plan.Uses(CoachOptions.Cover) && _coverPost != 0)
                return GuardPost(here);
            if (p == _receiver)
                return Choose(p, CoachIntent.PrepareReturn, Move(p, here, _drop, 3));
            if (p == Back && _plan.Uses(CoachOptions.Cover) && _flight.Special && _track.Vx < -4 &&
                ball.X > here.X && ball.X < 260 && Math.Abs(ball.Y - Centre) < 60)
            {
                // Leave the flight path clear and prepare for the keeper's return.
                int lane = ball.Y < Centre ? 30 : -30;
                return Move(p, here, new PitchPoint(104, Centre + lane), 4);
            }
            if (_plan.Uses(CoachOptions.Zones) && !Ours && !_field.Restart)
            {
                int assignment = ZoneAction(p, here, ball);
                if (assignment >= 0) return assignment;
            }
            // Read a deflection before committing to a second challenge on
            // the keeper if this forward can reach the descending ball.
            if (_plan.Uses(CoachOptions.Follow) && _secondBall.Active && p == Striker &&
                here.Distance(_secondBall.Target) <= 16 + 3 * _secondBall.Arrival)
                return AttackRebound(p, here, true);
            // Keep a high outlet across the keeper's passing lane while the ball
            // is behind the striker. A teammate's possession suppresses the dive.
            bool contest = p == Striker && _plan.Uses(CoachOptions.Balance) && _field.Owner >= 0 && !Ours &&
                _field.Owner < 10 && ball.X > 434 && here.Distance(ball) <= 68 &&
                here.Distance(ball) < Math.Min(At(0).Distance(ball), At(2).Distance(ball));
            if (p == Striker && !contest && _plan.Press != ForwardPress.None && ball.X < here.X + 32)
            {
                var keeper = _field[11 - _side];
                if (_plan.Uses(CoachOptions.HighOutlet) && !Pinned && ball.X < 495 && here.X > ball.X + 48)
                {
                    // Offer the midfield a diagonal while it is too early to
                    // challenge. Stay high enough for a pass behind the back.
                    int lane = ball.Y < Centre ? 1 : -1;
                    var targetLane = new PitchPoint(Math.Clamp(ball.X + 216, 520, 684), Centre + lane * 34);
                    return Move(p, here, SpaceRoute(p, here, targetLane), 6);
                }
                int move = Move(p, here, new PitchPoint(keeper.X - 15, keeper.Y), 4);
                bool challenge = _plan.Press == ForwardPress.Challenge ||
                    (_plan.Press == ForwardPress.MatchStrength && Power(p) + 18 >= _opposition[5]);
                if (challenge && !Ours && ball.X > 465 && here.Distance(keeper) < 44 && Math.Abs(keeper.Y - here.Y) < 14)
                    return Forward | Tap(p, B);
                return move;
            }
            if (p < Screen && _secondBall.Active && here.X >= 502)
                return AttackRebound(p, here);
            if (_plan.Uses(FinishOptions.CoverRebound) && _clearance.Active && p == Back && _clearance.Arrival < 15 && here.X < 176)
                return CoverRebound(p, here);
            if (Ours)
            {
                // In support of a central run, occupy the keeper only before a catch,
                // only when the public cards suggest the duel is winnable.
                if (p == Striker && ball.X > 515 && ball.X < here.X && Power(p) + 18 >= _opposition[5])
                {
                    var keeper = _field[11 - _side];
                    return Move(p, here, keeper, 5);
                }
                return Shape(p, here, ball);
            }

            var target = _targets[p];
            bool free = _field.Owner < 0;
            int distance = here.Distance(ball);
            // Hold the middle of the box on a fast incoming shot. The other
            // midfielders still follow the ball. Release this assignment on contact.
            if (p == Back && free && !_plan.Uses(CoachOptions.Cover) && _plan.Uses(KeeperOptions.Screen) &&
                _track.Vx < -5 && ball.X < 350 && distance > 30)
            {
                var line = _track.At(Math.Max(0, (ball.X - 80) / -_track.Vx));
                if (Math.Abs(line.Y - Centre) < 70)
                    return Move(p, here, new PitchPoint(80, line.Y), 3);
            }
            // A teammate still holding the ball suppresses the dive (context 3).
            // Wait for release, then attack the keeper only as the ball arrives.
            if (p == Striker && _rebound > 0 && _outgoing > 0 && Power(p) + 18 >= _opposition[5])
            {
                var keeper = _field[11 - _side];
                if (here.Distance(keeper) < 39 && Math.Abs(keeper.Y - here.Y) < 15 && here.X <= keeper.X && ball.X < here.X)
                    return FirstTouch(p, B, Forward);
            }
            int rank = 0;
            for (int i = 0; i < 5; i++)
                if (_cost[i] < _cost[p] || (_cost[i] == _cost[p] && i < p)) rank++;
            if (_plan.Uses(FinishOptions.JoinAttack) && free && p < Screen && _outgoing > 1 && ball.X > 405 &&
                _track.Vx > 4 && here.X + 32 < ball.X && (p == Striker || rank > 0))
                return Move(p, here, new PitchPoint(p == Striker ? 725 : 685, Centre + (p == Striker ? 0 : p == 0 ? -27 : 27)), 6);
            if (free && _rebound > 0 && p < Screen && ball.X > 554 && _track.Vx > 0 && here.X < ball.X - 16)
            {
                var drop = new PitchPoint(p == Striker ? _reboundX : _reboundX - 40,
                    p == Striker ? _reboundY : _reboundY + (p == 0 ? -23 : 23));
                int chase = Move(p, here, drop, 5);
                if (here.Z == 0 && here.Distance(drop) < 27 && _cooldown[p] == 0 && _rebound <= 12 + _plan.Jump)
                {
                    _cooldown[p] = 2;
                    return chase | A | B;
                }
                return chase;
            }
            // A loose ball close to the back takes precedence over all assignments.
            bool emergency = ball.X < 170 && p != Striker;
            int pressure = Math.Clamp(_plan.Pressure + _risk, 2, 4);
            bool engage = p switch
            {
                Striker => ball.X > 328 && rank < pressure,
                Back => ball.X < 330 && (rank == 0 || Math.Abs(target.Y - Centre) < 67),
                Screen => rank < pressure && (ball.X < 525 || rank == 0),
                _ => rank < pressure || (ball.X < 340 && _lineup.Formation == Formation.F221)
            };
            if (distance < 37 || (free && rank == 0 && p != Back && (p != Striker || ball.X > 337))
                || emergency || engage)
            {
                if (!free && rank > 0 && distance > 50)
                    target = new PitchPoint(Math.Max(48, target.X - 30 * rank), (target.Y + Centre) / 2);
                if (p == Back && distance > 48 && !free)
                    target = new PitchPoint(Math.Clamp(target.X - 32, 68, 166), Math.Clamp(target.Y, 164, 228));
                int approach = Move(p, here, target, 4);
                if (free)
                {
                    if (_plan.Uses(CoachOptions.Skills) && Has(p, Skill.Drill) && here.Z == 0 &&
                        ball.Z < 19 && ball.X > here.X && ball.X > 400 && distance < 30 &&
                        Math.Abs(ball.Y - here.Y) < 12 && _cooldown[p] == 0)
                        return Choose(p, CoachIntent.Drill, FirstTouch(p, B, Forward));
                    if (p == Back && _track.Vx > 0 && ball.X < 184 && Outlet(p, here) != 0) return MeetBall(p, here, ball, approach);
                    return here.X < 540 || (rank > 0 && _rebound <= 0) ? approach : MeetBall(p, here, ball, approach);
                }
                var rival = _field[_field.Owner];
                int gap = here.Distance(rival);
                if (_plan.Uses(CoachOptions.Skills) && gap < 45 && _cooldown[p] == 0 &&
                    Math.Abs(rival.Y - here.Y) < 16)
                {
                    int action = ChallengeSkill(p, here, rival, gap);
                    if (action >= 0) return action;
                }
                if (gap < _plan.Tackle && Math.Abs(rival.Y - here.Y) < 15)
                {
                    if (rival.Z > 12) return approach;
                    bool slide = Slide(Power(p), _opposition[_field.Owner / 2], _running, gap) ||
                        (_plan.Uses(CoachOptions.Zones) && RetreatingAtGoal(p, here, ball));
                    if (_caution[p] > 0 && !slide)
                        return _running ? approach | Tap(p, A) : approach;
                    if (ball.X < 180 && rank != 0 && !slide) return approach;
                    int tackle = Tap(p, slide ? A : B);
                    if (tackle == B) _lastChallenge[p] = _step;
                    return approach | tackle;
                }
                return approach;
            }
            return Shape(p, here, ball);
        }

        // ClassicPlayerContact.Collide: a slide takes a runner down irrespective
        // of HP, and ClassicBallCollision gives it superior ground-ball contact.
        internal static bool Slide(int hp, int rival, bool running, int gap) =>
            hp + 8 < rival || (running && hp < rival && gap < 19);

        private int Shape(int p, PitchPoint here, PitchPoint ball)
        {
            int advance = _risk * 26 + (_lineup.Formation == Formation.F122 ? 24 : _lineup.Formation == Formation.F221 ? -24 : 0);
            int x, y;
            switch (p)
            {
                case Striker:
                    x = Math.Clamp(ball.X + _plan.Support + 70 + advance, 494, 710);
                    y = Centre + Math.Clamp((ball.Y - Centre) / 3, -34, 34);
                    break;
                case Back:
                    x = Math.Clamp(ball.X / 4 + advance / 2, 82, 155);
                    y = Centre + Math.Clamp((ball.Y - Centre) / 4, -26, 26);
                    break;
                case Screen:
                    x = Math.Clamp(ball.X - 75 + advance, 163, 373);
                    y = Centre + (ball.Y - Centre) / 2;
                    break;
                default:
                    bool high = p == (ball.Y < Centre ? 0 : 2);
                    x = Math.Clamp(ball.X + (high ? 76 : -40) + advance, high ? 302 : 232, high ? 644 : 552);
                    y = Centre + (p == 0 ? -64 : 64) + (ball.Y - Centre) / 4;
                    if (_plan.Uses(CoachOptions.Balance) && Ours && ball.X < 407 && here.Distance(ball) > 60)
                    {
                        x = Math.Clamp(ball.X + (high ? 135 : 54), 232, 532);
                        y = Math.Clamp(ball.Y + (p == 0 ? -52 : 52), 88, 298);
                    }
                    break;
            }
            var home = new PitchPoint(x, y);
            if (_plan.Uses(CoachOptions.Zones)) home = SpaceRoute(p, here, home);
            return Move(p, here, home, 8);
        }
    }
}
