using System;
using Kunio.Game.Core.Flow;
using static Kunio.Game.Net.Client.PadBot;
using static Kunio.Game.Net.Client.CoachField;

namespace Kunio.Game.Net.Client
{
    public sealed partial class CoachTeam
    {
        private int _approachFrom;
        private int _keeperPunchStep = -1;
        private int _keeperChallengeStep;
        private int _postUntil;
        private int _escapeUntil;
        private int _exposedUntil = -1;
        private bool _expectFollowUp;

        // A visible second shot after a rising clearance is a reason to prioritise
        // possession in traffic for the rest of the match, including after half-time.
        private void ReadKeeperPressure(PitchPoint ball)
        {
            if (!_field.SeeBall || _field.Owner >= 0 || _track.Vx >= 0)
                _approachFrom = 0;
            else if (_flight.Special && _approachFrom == 0)
                _approachFrom = ball.X;
            if (!_field.SeeBall || _field.Owner >= 0 || _field.Restart || ball.X > 195)
                _exposedUntil = -1;
            else if (_exposedUntil >= _step && _track.Vx <= -5)
                _expectFollowUp = true;
            else if (_clearance.Active && _track.Vx >= 0)
                _exposedUntil = _step + 8;
        }

        private bool InTraffic()
        {
            for (int o = 1 - _side; o < 10; o += 2)
                if (_field[o].X < 140 && Math.Abs(_field[o].Y - Centre) < 70) return true;
            return false;
        }

        // A direct return from 06:92D4 is particularly dangerous to a keeper still
        // landing. Estimate who can reach the rebound in front of goal. Check
        // this lane again before the airborne B. Distances are coaching heuristics.
        private bool ExposedReturn(PitchPoint here, PitchPoint crossing)
        {
            int reach = _expectFollowUp ? 80 : 60;
            var drop = new PitchPoint(here.X + 46, crossing.Y);
            int opponent = int.MaxValue, cover = int.MaxValue;
            for (int o = 0; o < 10; o++)
            {
                int distance = _field[o].Distance(drop);
                if ((o & 1) == _side) cover = Math.Min(cover, distance);
                else opponent = Math.Min(opponent, distance);
            }
            return opponent <= reach && (opponent < 24 || opponent <= cover + 12);
        }

        private int ReleaseKeeper(PitchPoint here)
        {
            const int keeper = TeamLineup.Goalkeeper;
            if (_plan.Uses(CoachOptions.SafeKeeper)) return SafeRelease(here);
            var mode = _plan.Distribution;
            if (mode == KeeperRelease.Short) return Forward | Tap(keeper, A);
            if (mode == KeeperRelease.Clear) return Forward | Tap(keeper, B);
            bool crowded = InTraffic();
            if (crowded && mode == KeeperRelease.ClearInTraffic) return Forward | Tap(keeper, B);
            if (crowded && mode == KeeperRelease.PassShotInTraffic) return Forward | A;
            if (mode == KeeperRelease.Wide || (crowded && mode == KeeperRelease.WideInTraffic))
                return Forward | Vertical(here.Y < Centre ? -1 : 1) | Tap(keeper, A);
            // Ask for the best open cone. Core chooses the actual receiver.
            int lane = Outlet(keeper, here);
            return (lane == 0 ? Forward : lane) | Tap(keeper, A);
        }

        private static int BoxMargin(PitchPoint here) =>
            Math.Min(CornerGuard.Front(0, here.Y) - 112 - here.X,
                Math.Min(here.Y - CornerGuard.AreaTop, CornerGuard.AreaBottom - here.Y));

        private int SafeRelease(PitchPoint here)
        {
            const int keeper = TeamLineup.Goalkeeper;
            _run[keeper] = _heading[keeper] = 0;
            int margin = BoxMargin(here);
            // A held pass during a catch can turn into an uninterrupted walk.
            // Wait out the visible catch, then use separate presses from rest.
            int pose = _field.Picture(10 + _side);
            if (_carry < 32 && (pose == 0x40 || pose == 0x17 || pose == 0x11))
                return 0;
            if (_cooldown[keeper] > 0) return 0;
            if (margin <= 16 && here.Z == 0 && _step > _escapeUntil)
            {
                for (int o = 1 - _side; o < 12; o += 2)
                {
                    var rival = _field[o];
                    if (here.Distance(rival) > 46) continue;
                    int dy = here.Y - rival.Y;
                    if (dy == 0 || Math.Abs(here.Y - Centre) > 64) dy = Centre - here.Y;
                    _escapeUntil = _step + 22;
                    return Choose(keeper, CoachIntent.KeeperEscape,
                        (Forward ^ 3) | Vertical(dy) | Tap(keeper, A | B));
                }
            }
            int lane = Outlet(keeper, here);
            if (lane == 0 && (InTraffic() || margin <= 16)) return Forward | Tap(keeper, B);
            return (lane == 0 ? Forward : lane) | Tap(keeper, A);
        }

        private bool CanSweep(PitchPoint here, PitchPoint ball)
        {
            if (!_field.SeeBall || _field.Restart || _field.Owner >= 0 || ball.Z > 8 ||
                ball.X <= here.X || BoxMargin(ball) < 22 || Math.Abs(ball.Y - Centre) > 54 ||
                Math.Abs(_track.Vx) > 1 || Math.Abs(_track.Vy) > 2) return false;
            int travel = here.Distance(ball);
            for (int o = 0; o < 10; o++)
                if (_field[o].Distance(ball) <= travel + ((o & 1) == _side ? 0 : 20)) return false;
            return true;
        }

        // A alone on the ground is the keeper's short elbow ($22, 04:B737
        // context 5). Release without up/down so it cannot turn into a lateral
        // dive. No run-up, no chase beyond the goal area and no off-ball attack
        // while a shot is approaching. A save has its own button timing.
        private int ProtectKeeper(PitchPoint here, PitchPoint ball)
        {
            const int keeper = TeamLineup.Goalkeeper;
            if (_keeperChallengeStep > 0)
            {
                if (_step == _keeperChallengeStep + 1) return 0;
                if (_step - _keeperChallengeStep < 18) return -1;
            }
            if (_cooldown[keeper] != 0 || _field.Restart || !_field.SeeBall || _field.Picture(ObjectAt(keeper)) < 0 ||
                here.Z != 0 || BoxMargin(here) < 22 || here.X < 0) return -1;
            for (int o = 1 - _side; o < 10; o += 2)
            {
                PitchPoint rival = _field[o];
                int dx = rival.X - here.X;
                if (_field.Picture(o) < 0 || rival.Z > 8 || dx < 0 || dx > 23 ||
                    Math.Abs(here.Y - rival.Y) > 10 || BoxMargin(rival) < 0) continue;
                bool dribbler = _field.Owner == o && ball.Z < 16 && here.Distance(ball) <= 32;
                if (!dribbler && (ball.X - here.X < 120 || _track.Vx < 0 ||
                    (_field.Owner < 0 && _track.Vx == 0))) continue;
                _keeperChallengeStep = _step;
                return Choose(keeper, CoachIntent.KeeperChallenge, A);
            }
            return -1;
        }

        // A diagonal header from the wing can be caught standing at the near
        // post. On seed 46000 a late jump left the keeper landing as the return
        // shot arrived. Take one short step towards the post, then brace while
        // the observed crossing is still within reach. Recheck every sighting.
        private int GatherAtPost(PitchPoint here, PitchPoint ball, PitchPoint crossing, int steps)
        {
            const int keeper = TeamLineup.Goalkeeper;
            int flank = Math.Sign(here.Y - Centre);
            if (here.Z != 0 || _field.Restart || _field.Picture(ObjectAt(keeper)) < 0 ||
                _field.BallPicture > 3 || _cooldown[keeper] != 0 ||
                Math.Abs(here.Y - Centre) < 22 || Math.Abs(crossing.Y - here.Y) > 12 ||
                crossing.Z > 30 || crossing.Z < 16 || steps > 6 || _track.Vy * flank >= 0)
            {
                _postUntil = 0;
                return -1;
            }
            if (_step <= _postUntil) return Choose(keeper, CoachIntent.Gather, 0);
            if (steps < 2 || (ball.Y - Centre) * flank < 47 || ball.X - here.X > 64) return -1;
            _postUntil = _step + 6;
            return Choose(keeper, CoachIntent.Gather, Vertical(flank));
        }

        // All distances use the keeper's own goal as X=0. Only commit to a save after a
        // visible approach. The radar is sufficient for shading towards the near post.
        private int PositionKeeper(PitchPoint here, PitchPoint ball)
        {
            const int keeper = TeamLineup.Goalkeeper;
            // The partner window resolves a single B on release. Keep its
            // horizontal direction through that poll (04:B80D).
            if (_spinnerRelease == _step && _field.Owner < 0 && _field.SeeBall && _track.Vx < 0)
                return Forward;
            const int reach = 24, near = 12, offset = 7; // E28.c/d contact and rebound measurements
            int gap = ball.X - here.X;
            int speed = -_track.Vx;
            int depth = _plan.Depth;
            // Prime 16 retreated early against a persistent marker. Keep
            // normal depth against this press to preserve the lateral step.
            if (Pinned && ball.X > 120 && !Ours && !_plan.Uses(CoachOptions.EarlyMark)) depth = 14;
            int y = Centre + (ball.Y - Centre) / 3;
            bool incoming = _field.SeeBall && _field.Owner < 0 && speed > 0 && gap >= -8;
            if (_plan.Uses(CoachOptions.KeeperPressure) && !incoming)
            {
                _postUntil = 0;
                int challenge = ProtectKeeper(here, ball);
                if (challenge >= 0) return challenge;
            }
            bool parry = incoming && _plan.Uses(CoachOptions.ParryFirst);
            if (!parry && _plan.Uses(CoachOptions.SafeKeeper) && CanSweep(here, ball))
                return Choose(keeper, CoachIntent.KeeperSweep, Move(keeper, here, ball, 2));
            bool secure = _field.Seconds <= 5 || speed <= 6 || (ball.X > 120 && speed <= 9);
            if (_plan.Uses(KeeperOptions.ShadeNearPost) && ball.X < 166) y = Centre + (ball.Y - Centre) * 2 / 3;
            if (_plan.GatherLow && _field.Seconds > 5 && (!incoming || ball.Z < 28))
                return Guard(here, ball);

            if (incoming)
            {
                secure |= _plan.Uses(KeeperOptions.Gather)
                    || (_plan.Uses(KeeperOptions.CatchFast) && speed >= 12)
                    || ((_expectFollowUp || _plan.Uses(KeeperOptions.CatchInTraffic)) && InTraffic());
                int steps = Math.Max(0, gap / speed);
                PitchPoint crossing = _track.At(Math.Min(steps, _plan.Horizon));
                bool measured = Pinned ? !_plan.Uses(CoachOptions.EarlyMark) : _plan.Uses(CoachOptions.LowBlock);
                if (measured && steps <= _plan.Horizon)
                    crossing = new PitchPoint(crossing.X, _track.CrossingY(steps), crossing.Z);
                int dy = crossing.Y - here.Y;
                if (!parry && _plan.Uses(CoachOptions.KeeperPressure))
                {
                    int post = GatherAtPost(here, ball, crossing, steps);
                    if (post >= 0) return post;
                }
                bool manage = _plan.Uses(CoachOptions.Hands) && _flight.Plain;
                bool special = _plan.Uses(CoachOptions.Parries) && _flight.Special;
                // Prime 15 prioritizes a parry even in traffic and at the
                // whistle. Keep the older policies for paired comparisons.
                if (parry) secure = false;
                else if (special)
                    secure = _field.Seconds <= 5 || speed <= 4 || ExposedReturn(here, crossing);
                else if (manage)
                {
                    // Power and the action timer are not visible. A slow arrival
                    // favours hands. Avoid paying for fast catches unless a
                    // rebound would be more dangerous.
                    secure = _flight.Spent || _field.Seconds <= 5 || speed <= 6 || InTraffic();
                    if (!secure && _plan.Uses(CoachOptions.Skills) && Has(keeper, Skill.Spinner) &&
                        here.Z == 0 && Math.Abs(dy) < near && crossing.Z >= 12 &&
                        steps >= 3 && steps <= 5 && _cooldown[keeper] == 0)
                    {
                        _spinnerRelease = _step + 1;
                        return Choose(keeper, CoachIntent.Spinner, Forward | Tap(keeper, B));
                    }
                }
                // A centred deflection can go straight back to the shooter (06:92D4).
                // Keep the body on the centre side of the projected line, unless gathering.
                y = crossing.Y;
                if (parry && _receiver >= 0) y = _saveY;
                else if (!secure) y -= Math.Clamp(y - Centre, -offset, offset);
                // On an angled shot small lateral errors grow rapidly over
                // the last steps. Get to the line before shading the return.
                if (measured && Math.Abs(_track.Vy) >= 2)
                    y = crossing.Y + Math.Clamp(y - crossing.Y, -2, 2);
                // A lateral jump from a post can carry a catch beyond the
                // sideline of the box. Stay at the post for a wide, drifting ball.
                bool wide = _plan.Uses(CoachOptions.SafeKeeper) &&
                    Math.Abs(crossing.Y - Centre) > 54 && (crossing.Y - Centre) * _track.Vy >= 0 &&
                    Math.Abs(here.Y - Centre) >= 26 && (here.Y - Centre) * dy > 0;
                if (!wide && steps <= _plan.Horizon && Math.Abs(crossing.Y - Centre) < 73)
                {
                    // Track along the line. Moving upfield under a high shot shortens the
                    // time to jump and exposes the space behind the keeper (E46.a match 10).
                    depth = Math.Min(here.X, depth);
                    bool low = crossing.Z < 12 && !_plan.Uses(KeeperOptions.JumpLow);
                    int lead = manage && !secure && !low ? 4 :
                        _plan.KeeperLead + (crossing.Z >= 32 ? 3 : low ? 0 : 1);
                    // A level high super reaches the keeper above standing reach.
                    // Start rising before the ball is already in the contact box.
                    if (_plan.Uses(CoachOptions.KeeperPressure) && _flight.Special &&
                        speed >= 7 && crossing.Z >= 32 && Math.Abs(dy) < near)
                        lead = Math.Max(lead, 5);
                    // Rise earlier under a persistent mark on an aligned long
                    // super. Keep the usual four ticks when free to move.
                    if (_plan.Uses(CoachOptions.SuperTiming) && _flight.Special && _approachFrom >= 150 && Math.Abs(dy) < near)
                        lead = Pinned ? _plan.PressLead : 4;
                    if (_plan.Uses(CoachOptions.LowBlock) && !Pinned && parry && ball.Z <= 22 && crossing.Z <= 21 && Math.Abs(dy) < near)
                    {
                        // A level drive can pass underneath a rising keeper.
                        // Use the standing B before contact instead.
                        low = true;
                        lead = 2;
                    }
                    if (steps <= lead || gap <= reach)
                    {
                        // Context 5, 04:B737. A+B jumps to catch ($52), then release
                        // before a fresh airborne B ($54). Do not follow a deflection,
                        // a lost sighting or a failed jump with a blind ground lunge.
                        if (_keeperPunchStep == _step && here.Z > 0 && !secure)
                            return Choose(keeper, CoachIntent.Parry, B);
                        if (here.Z > 0 || _cooldown[keeper] != 0) return 0;
                        if (Math.Abs(dy) >= (_plan.Uses(KeeperOptions.StayUpright) ? 18 : near))
                            return Vertical(dy) | Tap(keeper, A | B); // $3E
                        if (parry || manage || special) _intent[keeper] = secure ? CoachIntent.Gather : CoachIntent.Parry;
                        // A standing keeper can gather a low shot. A directional or
                        // airborne deflection trades that chance for avoiding the HP duel.
                        if (low) return secure ? 0 : Tap(keeper, B); // ground $22
                        if (!secure && !_plan.KeeperJump && crossing.Z < 24)
                            return Forward | Tap(keeper, B);
                        if (!secure) _keeperPunchStep = _step + 2;
                        return Tap(keeper, A | B);
                    }
                }
            }
            else if (_field.SeeBall && !Ours && ball.X < 76 && Math.Abs(ball.Y - Centre) < 50)
            {
                if (gap < -8) return Move(keeper, here, ball, 2);
                // Close a dribbler or loose rebound within the box. Stay upright
                // while the attacker is still out of reach, especially on a feint.
                if (ball.Z < 20 && here.Distance(ball) <= reach)
                    return Move(keeper, here, ball, 3) | (_field.Owner >= 0 ? Tap(keeper, A) : 0);
            }
            return Move(keeper, here, new PitchPoint(depth, Math.Clamp(y, 158, 234)), 3);
        }
    }
}
