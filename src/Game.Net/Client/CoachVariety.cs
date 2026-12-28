using System;
using Kunio.Game.Core.Flow;
using static Kunio.Game.Net.Client.CoachField;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Client
{
    public sealed partial class CoachTeam
    {
        private int _jumpStart = -1, _lastCarrier = -1, _jumpShots;
        private int _openings, _openingDirection, _openingUntil, _opening;
        private bool _starting;

        private int SuperPower(int p) => _record.SuperPower(Teams.Number(_teamId, _lineup.Characters[p]) - 1);

        private void ReadOpening(HumanControl humans)
        {
            if (_lastCarrier != _field.Owner || !_field.Live) _jumpStart = -1;
            _lastCarrier = _field.Owner;
            if (!_field.Kickoff)
            {
                _starting = false;
                if (!_field.Live || _field.Restart || (_field.Owner >= 0 && !Ours)) _openingUntil = 0;
                return;
            }
            if (!Ours) { _openingUntil = 0; return; }
            if (!_starting)
            {
                _starting = true;
                // Keep one direction through the whole run-up. The opponent,
                // striker and two centres influence the first combination.
                int preference = Power(Striker) + SuperPower(0) + _opposition[Back];
                _opening = (preference + _openings++) % 3;
                if (_plan.Uses(CoachOptions.AdaptStarts) && humans.HumanOf(_field.Owner) != 0 &&
                    humans.HumanOf(ObjectAt(Striker)) != 0 && humans.HumanOf(ObjectAt(2)) != 0)
                    _opening = BeginOpening();
                _openingDirection = _opening switch { 0 => 0, 1 => Up, _ => Down };
            }
            _openingUntil = _step + 48;
        }

        private int BuildAttack(int p, PitchPoint here, int threat, int outlet)
        {
            int age = _step - _jumpStart;
            bool high = Has(p, Skill.HighJump);
            int y = here.Y - Centre;
            int gap = Length - here.X;
            if (_step <= _openingUntil && _trial >= 0 && p == Striker && OpeningPressure < 0)
                ReadReception(threat);
            // A jump with the ball and an airborne reception use different
            // windows. Count from our actual A+B, even after a long dribble.
            if (_jumpStart >= 0 && age <= 14 && gap >= 56 && gap <= 426 && Math.Abs(y) < 98)
            {
                // In the observed short arc, B at height 17 released at 31,
                // one pixel below the Hack threshold. Wait for 18. High
                // jumpers have a wider choice of headers and foot shots.
                if (age < (high ? 6 : 8) || (here.Z < (high ? 25 : 18) && age < 11))
                    return Choose(p, CoachIntent.Advance, Forward);
                _jumpStart = -1;
                if (here.Z > 0)
                {
                    int interval = SuperPower(p) >= 24 ? 4 : 3;
                    bool header = (++_jumpShots % interval == 0) && here.Z >= (high ? 25 : 18);
                    if (_trial >= 0 && _step <= _openingUntil && _opening != 2)
                        header = _opening == 0 && here.Z >= (high ? 25 : 18);
                    else if (_plan.Uses(CoachOptions.RotateFinish) && gap < 250 && here.Z >= (high ? 25 : 18))
                    {
                        var keeper = _field[11 - _side];
                        if (keeper.X >= here.X && keeper.X - here.X < 92 && keeper.Z == 0 &&
                            Math.Abs(keeper.Y - here.Y) > 10) header = true;
                        else if (keeper.Z > 8) header = false;
                    }
                    return Choose(p, CoachIntent.JumpShot, Strike(p, header));
                }
            }
            if (here.Z != 0 || _cooldown[p] != 0) return -1;
            if (_plan.Uses(FinishOptions.SwitchShot) && AttackRisk && _step > _openingUntil && gap >= 84 && gap < 150 &&
                _carry <= 3 && threat < 83 && Math.Abs(y) < 60 && _field[11 - _side].Z == 0)
            {
                int lane = Math.Abs(y) < 25 ? OpenSide(here, AwayFromKeeper()) : -y;
                return Choose(p, CoachIntent.Advance, Forward | Vertical(lane) | Tap(p, A | B));
            }
            if (_plan.Uses(FinishOptions.ChangeLane) && AttackRisk && _attackRead.Adjust &&
                gap >= 75 && gap <= 355 && _step > _openingUntil && _carry <= 3 &&
                Math.Abs(y) < 38 && threat < 92)
            {
                ChangedFinish = true;
                return Choose(p, CoachIntent.Advance, Forward | Vertical(OpenSide(here, -_attackRead.LastLane)) | Tap(p, A | B));
            }
            if (_plan.Uses(CoachOptions.RotateFinish) && gap >= 63 && gap <= 147 &&
                Math.Abs(y) < 30 && threat >= 24 && _step > _openingUntil)
            {
                var keeper = _field[11 - _side];
                if (keeper.Z > 8 || Math.Abs(keeper.Y - Centre) > 16 && Math.Abs(keeper.Y - here.Y) > 12)
                    return Choose(p, CoachIntent.BuildUp, Kick(p, A, Forward, held: true));
                if (Math.Abs(y) < 16 && threat > 51 && _carry < 5 && keeper.X > 743 &&
                    (_keeperReads[_rivalKeeper] > 0 || !Pinned))
                    return Choose(p, CoachIntent.Advance, Forward | Vertical(AwayFromKeeper()));
            }
            if (_step <= _openingUntil && p != 0 && gap > 365 && _carry <= 3)
            {
                // A short return to the taker changes the shooting angle.
                // Cancel it when the opponent can step onto that pass.
                if (_opening == 2 && _carry == 0 && threat > 24)
                {
                    _openingUntil = 0;
                    var centre = At(0);
                    bool clear = here.Distance(centre) < 70 && Math.Abs(centre.Y - here.Y) > 22;
                    for (int o = 1 - _side; clear && o < 10; o += 2)
                        clear = _field[o].Distance(centre) > 34;
                    if (clear) return Choose(p, CoachIntent.BuildUp, Kick(p, A, Vertical(centre.Y - here.Y)));
                }
                if (_opening == 0 && threat > 34 && _carry < 3)
                    return Choose(p, CoachIntent.Advance, Forward | Vertical(-y));
            }
            // Prefer a strong individual super from the middle. Near the
            // keeper leave room for an immediate finish or a curling pass-shot.
            bool power = SuperPower(p) >= 24 || high;
            if (gap >= 150 && gap <= 413 && Math.Abs(y) <= 75 && _carry <= 3 &&
                (threat <= 85 || (p != Striker && (power || outlet == 0)) ||
                 (_step <= _openingUntil && _opening == 1)))
            {
                int lane = y == 0 ? AwayFromKeeper() : -y;
                if (_plan.Uses(CoachOptions.Flank) && Math.Abs(y) < 52 && _step <= _openingUntil && _opening == 0)
                    lane = y == 0 ? AwayFromKeeper() : y;
                else if (_plan.Uses(CoachOptions.RotateFinish) && Math.Abs(y) <= 38 && threat < 75 && _step > _openingUntil)
                    lane = OpenSide(here, lane);
                return Choose(p, CoachIntent.Advance, Forward | Vertical(lane) | Tap(p, A | B));
            }
            return -1;
        }

        private bool CollectInsteadOfPressing(PitchPoint here, PitchPoint ball)
        {
            if (_field.Owner >= 0 || !_field.SeeBall || _field.Restart || ball.X < 480 ||
                _track.Vx > 3 || here.Distance(ball) > 85) return false;
            var target = _targets[Striker];
            int cost = _cost[Striker];
            if (cost > 80 || target.X < 460 || target.Z > 31) return false;
            // Let the better placed centre take it. A fast outbound shot is
            // still the signal to challenge the keeper, never to block the shot.
            return cost <= _cost[0] + 4 && cost <= _cost[2] + 4;
        }
    }
}
