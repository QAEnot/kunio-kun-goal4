using System;
using static Kunio.Game.Net.Client.CoachField;

namespace Kunio.Game.Net.Client
{
    // Team-local, reset for each live half (as in PrimePads). Only scoreboard,
    // sightings and possession are inputs. A transient keeper touch is not a loss.
    public sealed partial class CoachTeam
    {
        private int _trial = -1, _until, _initialLead, _heldByRival, _prior, _streak;
        private readonly int[] _ratings = new int[3];
        private bool _testedKeeper;
        public int OpeningChoice => _opening;
        public int OpeningPressure { get; private set; } = -1;

        private void ResetFeedback()
        {
            _supportRunner = _trial = -1;
            _prior = _streak = 0;
            Array.Clear(_ratings, 0, _ratings.Length);
        }

        private int BeginOpening()
        {
            // No settled result (e.g. a restart during an interrupted play).
            // Keep rotating until there is evidence for one of the routes.
            if (_trial >= 0)
            {
                _prior = (_trial + 1) % 3;
                _streak = 0;
            }
            OpeningPressure = -1;
            _initialLead = _field.Lead;
            _heldByRival = 0;
            _testedKeeper = false;
            _until = _step + 100;
            return _trial = _prior;
        }

        private void ObserveResults()
        {
            if (_trial < 0 || _field.Kickoff) return;
            var ball = _field[Ball];
            if (_field.Live && _field.SeeBall && ball.X > 630 && Math.Abs(ball.Y - Centre) < 70)
                _testedKeeper = true;
            _heldByRival = _field.Owner >= 0 && !Ours ? _heldByRival + 1 : 0;
            bool goal = _field.Lead > _initialLead;
            if (!goal && _field.Lead == _initialLead && _heldByRival < 3 &&
                !_field.Restart && _step < _until) return;

            // Remember which route produced a goal. Prefer an untried route
            // over a known turnover. Cap the influence of early successes.
            _ratings[_trial] = Math.Clamp(_ratings[_trial] + (goal ? 2 : _testedKeeper ? -1 : -2), -3, 3);
            if (goal && _streak == 0)
            {
                _streak = 1;
                _prior = _trial;
            }
            else
            {
                _streak = 0;
                int first = _trial == 2 ? 0 : !_testedKeeper || _trial == 1 ? 2 : 1;
                int other = 3 - first - _trial;
                _prior = _ratings[other] > _ratings[first] ? other : first;
            }
            _trial = -1;
        }

        // Decision stump fitted on first reception in balanced practice.
        // The kickoff pad is already committed. Only change the run-up and
        // finish when a defender has closed the gap before the first touch.
        internal const int RunUpSpace = 64;

        private void ReadReception(int threat)
        {
            OpeningPressure = threat;
            if (_plan.Uses(CoachOptions.ReadPressure) && _trial == 0 && threat < RunUpSpace && _ratings[0] <= _ratings[1])
                _opening = _trial = 1;
        }

        // Median of per-recording medians, 2–4 seconds before second-chance
        // goals (tools/Kunio.SelfPlay/fit_support.py). A staging depth only.
        internal const int SupportDepth = 542;
        private int _supportRunner = -1, _supportUntil;

        private void ReadSupport(PitchPoint ball)
        {
            if (!_field.SeeBall || _field.Restart || ball.X < Length / 2 - 13 ||
                Math.Abs(ball.Y - Centre) > 82 || _risk < 0)
            {
                _supportRunner = -1;
                return;
            }
            if (_field.Owner == ObjectAt(Striker))
            {
                if (_supportRunner < 0)
                {
                    var staging = new PitchPoint(SupportDepth, Centre);
                    int cost0 = At(0).Distance(staging);
                    int cost2 = At(2).Distance(staging);
                    _supportRunner = cost0 < cost2 ? 0 : 2;
                }
                _supportUntil = _step + 42;
            }
            else if (_field.Owner >= 0 || _step > _supportUntil || _secondBall.Active ||
                _track.Vx < 2 || _shooter >= 0)
                _supportRunner = -1;
        }

        private int SupportStriker(int p, PitchPoint here, PitchPoint ball)
        {
            var keeper = _field[11 - _side];
            bool shot = _outgoing > 0;
            int x = shot ? Math.Clamp(keeper.X - 46, 620, 740) : Math.Max(SupportDepth, ball.X);
            int y = (shot ? keeper.Y : Centre) + (p == 0 ? -1 : 1) * (shot ? 27 : 52);
            var point = SpaceRoute(p, here, new PitchPoint(Math.Min(x, 740), Math.Clamp(y, 128, 264)));
            return Choose(p, CoachIntent.SupportRun, Move(p, here, point, 5));
        }
    }
}
