using System;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Client
{
    public sealed partial class CoachTeam
    {
        private readonly int[] _proneUntil = new int[5];
        private readonly int[] _retryAt = new int[5];

        private bool FinishingClearance(int obj, PitchPoint here, PitchPoint ball)
        {
            if (here.X >= 184 || here.Z != 0 || !_field.SeeBall || _field.Restart || ball.X >= here.X) return false;
            // A second B just before the pass leaves can dive into our own
            // release while the player still faces goal (seed 34000, step 5908).
            int pose = _field.Picture(obj);
            if (pose == 0x05 && _field.Owner == obj) return true;
            // The same risk occurs mid-turn with a low ball behind our feet.
            return (pose == 0x2B || pose == 0x0E) && ball.Z <= 8 && here.Distance(ball) <= 24;
        }

        private void PauseRecovery()
        {
            // A throw-in can move the camera and pause a player mid-recovery.
            for (int p = 0; p < 5; p++)
            {
                if (_field.Kickoff)
                {
                    _proneUntil[p] = 0;
                    _retryAt[p] = 0;
                }
                else if (_proneUntil[p] >= _step) _proneUntil[p]++;
            }
        }

        private void RememberChallenge(int p, int pad)
        {
            // A dive can start right as a pass takes the camera away.
            if ((pad & (A | B)) == B && (pad & 15) != 0 && !Ours && At(p).Z == 0)
                _proneUntil[p] = _step + 24;
        }

        private bool DownAfterDive(int p, int obj, PitchPoint here)
        {
            int pose = _field.Picture(obj);
            if (_field.Owner == obj)
            {
                _proneUntil[p] = 0;
                return false;
            }
            // The camera can follow the ball away from a diving player.
            // Remember a visible descent briefly. Radar has no animation or Z.
            if (pose < 0) return _proneUntil[p] >= _step;
            bool prone = pose == 0x0C || pose == 0x22 || pose == 0x2D || pose == 0x2E;
            // Allow two input polls for the initial lunge to become visible.
            if (!prone && _proneUntil[p] >= _step + 22) return false;
            _proneUntil[p] = prone ? _step + 16 : pose == 0x0E && here.Z > 0 ? _step + 22 : 0;
            if (!prone && here.Z == 0) _retryAt[p] = 0;
            return prone && here.Z == 0;
        }

        private int RecoverDive(int p, PitchPoint here, PitchPoint ball)
        {
            _heading[p] = _run[p] = _due[p] = _edge[p] = _bend[p] = _kneeAt[p] = 0;
            // A direction alone restarts a crawl (04:B69B). Only make a fresh
            // challenge if there is still a low, reachable target in its path.
            if (!_field.Restart && _field.Picture(ObjectAt(p)) >= 0 && _field.SeeBall && !Ours &&
                _field.Owner < 10 && _caution[p] == 0)
            {
                // Keep the aim through the B release poll, even if the first
                // frame has already changed to the horizontal crawl pose.
                if (_retryAt[p] > 0 && _retryAt[p] == _step - 1) return _follow[p];
                var target = _field.Owner < 0 ? _track.At(2) : _field[_field.Owner];
                if (_field.Picture(ObjectAt(p)) == 0x0C && _retryAt[p] == 0 && _cooldown[p] == 0 &&
                    target.Z < 15 && here.Distance(target) <= 25 && Math.Abs(target.Y - here.Y) < 12 &&
                    ball.Distance(here) < 42)
                {
                    _retryAt[p] = _step;
                    _follow[p] = Aim(here, target);
                    return Choose(p, CoachIntent.RepeatDive, _follow[p] | Tap(p, B));
                }
            }
            return Choose(p, CoachIntent.StandUp, 0);
        }
    }
}
