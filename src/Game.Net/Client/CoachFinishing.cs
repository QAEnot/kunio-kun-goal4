using System;
using static Kunio.Game.Net.Client.CoachField;

namespace Kunio.Game.Net.Client
{
    // One attack can include a loose ball and several rebounds. Require
    // settled opposing control before learning from a failed approach.
    internal sealed class AttackRead
    {
        private int _lead, _deadline, _lane, _held, _expires;
        public int Failures { get; private set; }
        public bool Adjust => Failures >= 2;
        public int LastLane { get; private set; }

        public void Reset()
        {
            _deadline = _held = Failures = LastLane = 0;
        }

        public void Observe(CoachField field, int side, int step, bool open)
        {
            if (field.Lead != _lead || step > _expires && Failures > 0) Reset();
            _lead = field.Lead;
            if (!open || field.Restart || !field.SeeBall)
            {
                _deadline = _held = 0;
                return;
            }
            int owner = field.Owner;
            var ball = field[Ball];
            if (owner >= 0 && (owner & 1) == side)
            {
                _held = 0;
                if (owner < 10 && ball.X >= 445 && ball.X < Length && Math.Abs(ball.Y - Centre) < 105)
                {
                    _deadline = step + 84;
                    _lane = ball.Y == Centre ? (field[11 - side].Y >= Centre ? -1 : 1) : Math.Sign(ball.Y - Centre);
                }
                else if (ball.X < 400) _deadline = 0;
                return;
            }
            if (owner < 0 || step > _deadline)
            {
                _held = 0;
                return;
            }
            if (++_held < 3) return;
            LastLane = _lane;
            Failures++;
            _expires = step + 1200;
            _deadline = _held = 0;
        }
    }

    public sealed partial class CoachTeam
    {
        private readonly AttackRead _attackRead = new AttackRead();
        // A draw restored during the half immediately ends the extra risk.
        // The unconditional variant is retained for paired training.
        private bool AttackRisk => _field.Lead < 0 || !_plan.Uses(FinishOptions.Behind);
        public bool ChangedFinish { get; private set; }
    }
}
