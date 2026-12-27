using System;
using static Kunio.Game.Net.Client.CoachField;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Client
{
    public sealed partial class CoachTeam
    {
        private int _shooter = -1, _runner = -1, _looseSteps, _atKeeper;
        private readonly ReboundTrack _teamReturn = new ReboundTrack();
        private bool _committed, _returning;

        private void ResetTeamwork()
        {
            _shooter = _runner = -1;
            _looseSteps = _atKeeper = 0;
            _committed = _returning = false;
            _teamReturn.Reset();
        }

        // All six pads use the same observation, even if the carrier is P1.
        // Do not anticipate a teammate's B button or inspect the shot tables.
        private void ReadTeamwork(PitchPoint ball)
        {
            if (!_field.SeeBall || _field.Restart || ball.X < _plan.RunFrom)
            {
                ResetTeamwork();
                return;
            }
            if (Ours)
            {
                int carrier = _field.Owner / 2;
                if (carrier >= Screen || carrier == Striker || Math.Abs(ball.Y - Centre) > 82) { ResetTeamwork(); return; }
                if (_shooter == carrier && _looseSteps == 0) return;
                ResetTeamwork();
                _shooter = carrier;
                _runner = 2 - carrier;
                return;
            }
            if (_shooter < 0) return;
            var keeper = _field[11 - _side];
            // A one-frame touch by the keeper can still turn into a rising
            // rebound. Keep the approach samples but withhold the jump and
            // all strikes until a free ball is visible again.
            if (_field.Owner >= 0)
            {
                if (_field.Owner != 11 - _side || _looseSteps == 0 || _returning ||
                    ++_atKeeper > 2 || ball.Distance(keeper) > 48)
                {
                    ResetTeamwork();
                    return;
                }
                _teamReturn.Read(ball, true, keeper);
                return;
            }
            _atKeeper = 0;
            _looseSteps++;
            _teamReturn.Read(ball, true, keeper);
            if (_teamReturn.Active)
            {
                _returning = true;
                return;
            }
            if (_returning || _looseSteps > 42 || _track.Vx < -2 || (_looseSteps > 4 && _track.Vx < 2))
                ResetTeamwork();
        }

        private int JoinShot(int p, PitchPoint here, PitchPoint ball)
        {
            var keeper = _field[11 - _side];
            if (_returning)
            {
                var target = _teamReturn.Target;
                int eta = _teamReturn.Arrival;
                if (p != _runner || here.Distance(target) > 25 + eta * 4) return -1;
                int move = Move(p, here, target, 4);
                if (here.Z == 0 && eta >= 5 && eta <= _plan.ReturnLead &&
                    here.Distance(target) <= 12 + eta * 2 && _cooldown[p] == 0)
                {
                    _cooldown[p] = 2;
                    return Choose(p, CoachIntent.ReturnJump, move | A | B);
                }
                if (here.Z > 0 && eta <= 5 && here.Distance(target) <= 23 && _cooldown[p] == 0)
                {
                    int pad = FirstTouch(p, B, 0);
                    return Choose(p, CoachIntent.ReturnStrike, pad);
                }
                return Choose(p, CoachIntent.SupportRun, move);
            }
            if (p == Striker)
            {
                // Stay within reach while a partner has the ball. A single B
                // only after visible release, with time left before contact.
                int dx = keeper.X - here.X;
                int dy = keeper.Y - here.Y;
                if (_atKeeper > 0) return Move(p, here, new PitchPoint(keeper.X - 15, keeper.Y), 4);
                if (_committed) return -1;
                if (_looseSteps > 0 && _track.Vx >= 4 &&
                    ball.X < keeper.X && keeper.X - ball.X <= _plan.DiveLead * _track.Vx &&
                    dx >= -15 && dx < 44 && Math.Abs(dy) < 14 && _cooldown[p] == 0 &&
                    (Power(p) + 18 >= _opposition[5] || keeper.Z > 0 || ball.X > 575))
                {
                    _committed = true;
                    return Choose(p, CoachIntent.TimedDive, Forward | Tap(p, B));
                }
                return Choose(p, CoachIntent.DrawKeeper, Move(p, here, new PitchPoint(keeper.X - 15, keeper.Y), 4));
            }
            if (p != _runner || here.X < 350 || (_risk < 0 && here.X < 480)) return -1;
            // Keep the third player out of the shooting lane. Correct the
            // estimated side of the return once the actual flight is visible.
            int flank = p == 0 ? -1 : 1;
            if (_outgoing > 0 && _track.Vx >= 4)
            {
                int t = Math.Clamp((keeper.X - ball.X) / _track.Vx, 0, _plan.Horizon);
                int y = _track.At(t).Y;
                if (Math.Abs(y - keeper.Y) > 4) flank = Math.Sign(y - keeper.Y);
            }
            var drop = new PitchPoint(Math.Clamp(keeper.X - 46, 620, 740),
                Math.Clamp(keeper.Y + flank * 16, Centre - 52, Centre + 52));
            return Choose(p, CoachIntent.SupportRun, Move(p, here, drop, 5));
        }
    }
}
