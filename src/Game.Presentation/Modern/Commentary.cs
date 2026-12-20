using System.Collections.Generic;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Modern
{
    // One call per visible play step. Durations and priorities are presentation choices.
    internal sealed class Commentary
    {
        internal enum Expression { Watching, Speaking, Delighted, Surprised }

        private int _remaining, _priority, _step, _age;
        private int _half = -1;
        private Expression _reaction;
        private bool _loss;

        public string Caption { get; private set; } = "hud.live";
        public bool Speaking => _remaining > 0;
        public int Beat => _step / 2;
        public Expression Face => !Speaking
            ? (_step % 88 < 3 && _step > 3 ? Expression.Delighted : Expression.Watching)
            : _age < 9 && _reaction != Expression.Speaking ? _reaction
            : (_age / 3 & 1) == 0 ? Expression.Speaking : Expression.Watching;

        public void Advance(int half, bool loss, IReadOnlyList<MatchFact> facts)
        {
            if (_half != half)
            {
                _half = half;
                _loss = false;
                _step = _remaining = _priority = 0;
                Caption = "hud.live";
            }
            _step++;
            _age++;
            if (_remaining > 0 && --_remaining == 0)
            {
                _priority = 0;
                Caption = "hud.live";
            }
            if (loss && !_loss) Say("hud.added", Expression.Surprised, 2);
            _loss = loss;
            for (int i = 0; i < facts.Count; i++)
            {
                MatchFact fact = facts[i];
                switch (fact.Action)
                {
                    case MatchAction.Goal: Say("hud.goal", Expression.Delighted, 6); break;
                    case MatchAction.Frame: Say("hud.post", Expression.Surprised, 5); break;
                    case MatchAction.Contact when fact.Player >= 10 && fact.Detail == 0x0F:
                        Say("hud.catch", Expression.Delighted, 4); break;
                    case MatchAction.Contact when fact.Player >= 10 && (fact.Detail == 0x10 || fact.Detail == 0x17):
                        Say("hud.parry", Expression.Surprised, 4); break;
                    case MatchAction.PenaltyFoul:
                    case MatchAction.FreeKickFoul: Say("hud.foul", Expression.Surprised, 4); break;
                    case MatchAction.Corner: Say("hud.corner", Expression.Speaking, 3); break;
                    case MatchAction.ThrowIn: Say("hud.out", Expression.Speaking, 3); break;
                    case MatchAction.GoalKick: Say("hud.kick", Expression.Speaking, 3); break;
                    case MatchAction.ShootoutKick: Say("hud.penalty", Expression.Speaking, 3); break;
                    case MatchAction.Shot when fact.Detail != 0: Say("hud.super", Expression.Surprised, 3); break;
                    case MatchAction.Shot:
                    case MatchAction.PassShot: Say("hud.shot", Expression.Speaking, 2); break;
                    case MatchAction.Pass: Say("hud.pass", Expression.Speaking, 1); break;
                }
            }
        }

        private void Say(string caption, Expression reaction, int priority)
        {
            if (_remaining > 0 && (priority <= _priority && _age < 14 || priority == 1 || caption == Caption)) return;
            Caption = caption;
            _reaction = reaction;
            _age = 0;
            _priority = priority;
            _remaining = priority == 1 ? 24 : 38;
        }
    }
}
