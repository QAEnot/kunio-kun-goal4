using System.Collections.Generic;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Modern
{
    // One call per visible play step. Durations and priorities are presentation choices.
    internal sealed class Commentary
    {
        internal enum Expression { Watching, Speaking, Delighted, Surprised, Nervous, Dazzled, Furious, Grinning, Blinking }
        internal enum Restart { None, FreeKick, Penalty }

        private readonly Dictionary<string, int> _uses = new Dictionary<string, int>();
        private int _remaining, _priority, _step;
        private int _half = -1;
        private Expression _reaction;
        private bool _loss;
        private Restart _setup;

        public string Caption { get; private set; } = "hud.live";
        public int Actor { get; private set; } = -1;
        public int Age { get; private set; }
        public bool Speaking => _remaining > 0;
        public int Beat => _step / 2;
        public Expression Face
        {
            get
            {
                if (!Speaking) return _step % 88 < 3 && _step > 3 ? Expression.Blinking : Expression.Watching;
                if (Age < 9 && _reaction != Expression.Speaking) return _reaction;
                if (Age < 18 && _reaction == Expression.Delighted) return Expression.Grinning;
                if (Age < 18 && _reaction == Expression.Surprised) return Expression.Dazzled;
                if (Age < 18 && _reaction != Expression.Speaking) return _reaction;
                return (Age / 3 & 1) == 0 ? Expression.Speaking : Expression.Watching;
            }
        }

        public void Advance(int half, bool loss, IReadOnlyList<MatchFact> facts, Restart setup = Restart.None, int kicker = -1)
        {
            if (_half != half)
            {
                _half = half;
                _loss = false;
                _step = 0;
                _setup = Restart.None;
                Clear();
            }
            _step++;
            Age++;
            if (_remaining > 0 && --_remaining == 0) Clear();
            if (loss && !_loss) Say("hud.added", Expression.Surprised, 2);
            _loss = loss;
            if (setup != Restart.None && setup != _setup)
            {
                Clear();
                if (setup == Restart.FreeKick) Say("hud.free", Expression.Nervous, 1);
                else Say("hud.spot", Expression.Nervous, 1, kicker);
            }
            _setup = setup;
            if (setup != Restart.None && (Caption == "hud.free" || Caption == "hud.spot")) _remaining = 28;
            for (int i = 0; i < facts.Count; i++)
            {
                MatchFact fact = facts[i];
                int actor = fact.Player;
                switch (fact.Action)
                {
                    case MatchAction.Goal:
                        Say("hud.goal", Expression.Delighted, 6, (actor & 1) == fact.Detail ? actor : -1, "hud.net");
                        break;
                    case MatchAction.Frame: Say("hud.post", Expression.Nervous, 5, -1, "hud.ring"); break;
                    case MatchAction.Contact when actor >= 10 && fact.Detail == 0x0F:
                        Say("hud.catch", Expression.Grinning, 4, actor, "hud.glue"); break;
                    case MatchAction.Contact when actor >= 10 && (fact.Detail == 0x10 || fact.Detail == 0x17):
                        Say("hud.parry", Expression.Dazzled, 4, actor, "hud.wall"); break;
                    // The offence location is not the restart awarded by the game.
                    case MatchAction.PenaltyFoul: Say("hud.box", Expression.Furious, 4, actor); break;
                    case MatchAction.FreeKickFoul: Say("hud.foul", Expression.Furious, 4, actor, "hud.wrestling"); break;
                    case MatchAction.Corner: Say("hud.corner", Expression.Speaking, 3); break;
                    case MatchAction.ThrowIn: Say("hud.out", Expression.Speaking, 3, -1, "hud.runaway"); break;
                    case MatchAction.GoalKick: Say("hud.kick", Expression.Speaking, 3); break;
                    case MatchAction.ShootoutKick:
                        if (setup != Restart.Penalty) Say("hud.spot", Expression.Nervous, 1, actor);
                        break;
                    case MatchAction.Shot when fact.Detail != 0:
                        Say("hud.super", Expression.Surprised, 3, actor, "hud.rocket"); break;
                    case MatchAction.Shot:
                    case MatchAction.PassShot: Say("hud.shot", Expression.Speaking, 2, actor, "hud.boom"); break;
                    case MatchAction.Pass: Say("hud.pass", Expression.Speaking, 1, actor, "hud.delivery"); break;
                }
            }
        }

        private void Clear()
        {
            _remaining = _priority = 0;
            Actor = -1;
            Caption = "hud.live";
        }

        private void Say(string caption, Expression reaction, int priority, int actor = -1, string? variation = null)
        {
            if (Speaking && ((priority <= _priority && Age < 14) || priority == 1)) return;
            if (variation != null)
            {
                _uses.TryGetValue(caption, out int times);
                _uses[caption] = times + 1;
                if ((times & 1) != 0) caption = variation;
            }
            Caption = caption;
            Actor = actor;
            _reaction = reaction;
            Age = 0;
            _priority = priority;
            _remaining = priority == 1 ? 24 : 38;
        }
    }
}
