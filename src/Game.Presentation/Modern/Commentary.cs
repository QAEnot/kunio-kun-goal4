using System.Collections.Generic;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Modern
{
    // One call per visible play step. Durations and priorities are presentation choices.
    internal sealed partial class Commentary
    {
        internal enum Expression { Watching, Speaking, Delighted, Surprised, Nervous, Dazzled, Furious, Grinning, Blinking,
            BitingLip, Screaming, Relieved, Stunned }
        internal enum Restart { None, FreeKick, Penalty }
        internal enum Whistle { None, Interval, Penalties, Final }
        internal enum Scene { Live, Tea, Jump, Bottle, Relief, Shootout }

        private readonly Dictionary<string, int> _uses = new Dictionary<string, int>();
        private sealed class Rotation
        {
            private readonly CommentatorTrack[] _variants;
            private int _next;
            public Rotation(CommentatorTrack[] variants)
            {
                if (variants.Length == 0) throw new System.ArgumentException(nameof(variants));
                _variants = (CommentatorTrack[])variants.Clone();
            }
            public CommentatorTrack Next => _variants[_next];
            public void Consume() => _next = (_next + 1) % _variants.Length;
        }

        private readonly Dictionary<string, Rotation> _tracks = new Dictionary<string, Rotation>();
        private Rotation? _pending;
        public void Bind(string situation, CommentatorTrack track) => BindVariants(situation, new[] { track });

        public void BindVariants(string situation, CommentatorTrack[] variants)
        {
            var rotation = _tracks[situation] = new Rotation(variants);
            if (!Speaking && situation == "hud.live") Track = rotation.Next;
        }

        public CommentatorTrack? Track { get; private set; }
        public (CommentatorTrack.Cue? Line, int Offset) Current
        {
            get
            {
                if (Track == null) return (null, 0);
                return Track.At(Speaking ? Age : Age % Track.Duration);
            }
        }
        private int _remaining, _priority, _step;
        private int _half = -1;
        private Expression _reaction;
        private bool _loss;
        private Restart _setup;
        private int _urgency;
        private bool _close;
        private MatchAction? _lateEvent;
        private int _carrier = -1, _untilPossession;
        private const int SettleSteps = 18, PossessionDuration = 60, RepeatSteps = 180;
        public bool CallingPossession => Speaking && _priority == 0;
        public Scene Studio { get; private set; }

        public string Caption { get; private set; } = "hud.live";
        public int Actor { get; private set; } = -1;
        public int Age { get; private set; }
        public bool Speaking => _remaining > 0;
        public int Beat => _urgency == 2 && _close ? _step : _step / 2;
        public Expression Face
        {
            get
            {
                if (Studio != Scene.Live) return Studio switch
                {
                    Scene.Tea => Age < 10 ? Expression.Watching : Age < 25 ? Expression.Relieved :
                        Age < 38 ? Expression.Screaming : Expression.Blinking,
                    Scene.Bottle => Age < 32 ? Expression.Furious : Expression.Stunned,
                    Scene.Jump => Age < 6 ? Expression.Surprised : Age < 40 ? Expression.Grinning : Expression.Delighted,
                    Scene.Shootout => Expression.Nervous,
                    _ => Expression.Relieved
                };
                if (!Speaking)
                {
                    if (_close && _urgency > 0) return _urgency == 2 && (_step / 6 & 1) == 0 ? Expression.BitingLip : Expression.Nervous;
                    return _step % 88 < 3 && _step > 3 ? Expression.Blinking : Expression.Watching;
                }
                if (Age < 9 && _reaction != Expression.Speaking) return _reaction;
                if (_reaction == Expression.Screaming && _priority == 6) return Expression.Grinning;
                if (Age < 18 && _reaction == Expression.Delighted) return Expression.Grinning;
                if (Age < 18 && _reaction == Expression.Surprised) return Expression.Dazzled;
                if (Age < 18 && _reaction != Expression.Speaking) return _reaction;
                if (_close && _urgency == 2) return (Age / 2 & 1) == 0 ? Expression.Speaking : Expression.BitingLip;
                return (Age / 3 & 1) == 0 ? Expression.Speaking : Expression.Watching;
            }
        }

        public void Advance(int half, bool loss, IReadOnlyList<MatchFact> facts, Restart setup = Restart.None, int kicker = -1,
            int seconds = -1, int margin = 0, Whistle whistle = Whistle.None, int carrier = -1, bool dribbling = false,
            bool shootout = false)
        {
            Step(half, loss, facts, setup, kicker, seconds, margin, whistle, carrier, dribbling, shootout);
            // Several calls may win priority in succession on one step. Only the last one is shown.
            _pending?.Consume();
            _pending = null;
        }

        private void Step(int half, bool loss, IReadOnlyList<MatchFact> facts, Restart setup, int kicker,
            int seconds, int margin, Whistle whistle, int carrier, bool dribbling, bool shootout)
        {
            Age++;
            if (_half != half)
            {
                _half = half;
                _loss = false;
                _step = 0;
                _setup = Restart.None;
                _urgency = 0;
                _lateEvent = null;
                _carrier = -1;
                Studio = Scene.Live;
                Clear();
            }
            else if (!Speaking && Track != null && Age >= Track.Duration) Clear();
            _step++;
            if (whistle != Whistle.None || setup != Restart.None) carrier = -1;
            if (_carrier != carrier)
            {
                if (CallingPossession) Clear();
                _carrier = carrier;
                _untilPossession = SettleSteps;
            }
            if (whistle != Whistle.None)
            {
                if (Studio == Scene.Live) StartScene(whistle, margin);
                if (Studio == Scene.Tea && Age == 25) Caption = "hud.hot";
                if (Studio == Scene.Bottle && Age == 32) Caption = "hud.rebound";
                return;
            }
            if (Studio != Scene.Live)
            {
                Studio = Scene.Live;
                _lateEvent = null;
                Clear();
            }
            if (_remaining > 0 && --_remaining == 0) Clear();
            _close = margin <= 1;
            int urgency = seconds < 0 || seconds > 30 ? 0 : seconds > 10 ? 1 : 2;
            if (loss && !_loss) Say("hud.added", Expression.Surprised, 2);
            else if (urgency > _urgency && (seconds == 30 || seconds == 10))
                Say(urgency == 1 ? "hud.thirty" : "hud.ten", _close ? Expression.BitingLip : Expression.Speaking, 1);
            _urgency = urgency;
            _loss = loss;
            if (setup != Restart.None && setup != _setup)
            {
                Clear();
                if (setup == Restart.FreeKick) Say("hud.free", Expression.Nervous, 1);
                else Say("hud.spot", Expression.Nervous, 1, kicker, specific: shootout ? "shootout_kick" : null);
            }
            _setup = setup;
            if (setup != Restart.None && (Caption == "hud.free" || Caption == "hud.spot") && _remaining < 28) _remaining = 28;
            for (int i = 0; i < facts.Count; i++)
            {
                MatchFact fact = facts[i];
                int actor = fact.Player;
                bool tense = _urgency > 0 && _close;
                switch (fact.Action)
                {
                    case MatchAction.Goal:
                        int scorer = (actor & 1) == fact.Detail ? actor : -1;
                        string? ownGoal = (uint)actor < 12 && scorer < 0 ? "own_goal" : null;
                        if (tense)
                        {
                            _lateEvent = fact.Action;
                            Say(margin == 0 ? "hud.level" : "hud.late_goal", Expression.Screaming, 6, scorer, specific: ownGoal);
                        }
                        else Say("hud.goal", Expression.Delighted, 6, scorer, "hud.net", ownGoal);
                        break;
                    case MatchAction.Frame when tense:
                        _lateEvent = fact.Action;
                        Say("hud.so_close", Expression.Stunned, 5);
                        break;
                    case MatchAction.Frame: Say("hud.post", Expression.Nervous, 5, -1, "hud.ring"); break;
                    case MatchAction.Contact when tense && actor >= 10 && fact.ThreatensGoal &&
                        (fact.Detail == 0x0F || fact.Detail == 0x10 || fact.Detail == 0x17):
                        _lateEvent = fact.Action;
                        Say("hud.rescue", Expression.Relieved, 4, actor);
                        break;
                    case MatchAction.Contact when actor >= 10 && fact.Detail == 0x0F:
                        Say("hud.catch", Expression.Grinning, 4, actor, "hud.glue"); break;
                    case MatchAction.Contact when actor >= 10 && (fact.Detail == 0x10 || fact.Detail == 0x17):
                        Say("hud.parry", Expression.Dazzled, 4, actor, "hud.wall"); break;
                    // The offence location is not the restart awarded by the game.
                    case MatchAction.PenaltyFoul:
                    case MatchAction.FreeKickFoul:
                        if (tense) _lateEvent = fact.Action;
                        if (fact.Action == MatchAction.PenaltyFoul) Say("hud.box", Expression.Furious, 4, actor);
                        else Say("hud.foul", Expression.Furious, 4, actor, "hud.wrestling");
                        break;
                    case MatchAction.Corner: Say("hud.corner", Expression.Speaking, 3); break;
                    case MatchAction.ThrowIn: Say("hud.out", Expression.Speaking, 3, -1, "hud.runaway"); break;
                    case MatchAction.GoalKick: Say("hud.kick", Expression.Speaking, 3); break;
                    case MatchAction.ShootoutKick:
                        if (setup != Restart.Penalty) Say("hud.spot", Expression.Nervous, 1, actor, specific: "shootout_kick");
                        break;
                    case MatchAction.Shot when tense:
                    case MatchAction.PassShot when tense:
                        Say("hud.chance", Expression.Screaming, 3, actor, "hud.please",
                            fact.Action == MatchAction.PassShot ? "pass_shot" : fact.Detail != 0 ? "late_super" : null); break;
                    case MatchAction.Shot when fact.Detail != 0:
                        Say("hud.super", Expression.Surprised, 3, actor, "hud.rocket"); break;
                    case MatchAction.Shot:
                    case MatchAction.PassShot: Say("hud.shot", Expression.Speaking, 2, actor, "hud.boom",
                        fact.Action == MatchAction.PassShot ? "pass_shot" : null); break;
                    case MatchAction.Pass when tense: Say("hud.hurry", Expression.BitingLip, 1, actor, "hud.quick"); break;
                    case MatchAction.Pass: Say("hud.pass", Expression.Speaking, 1, actor, "hud.delivery"); break;
                }
            }

            // Count only quiet steps with the same owner. Even an ordinary pass interrupts this call.
            if (carrier < 0 || (Speaking && !CallingPossession)) _untilPossession = SettleSteps;
            else if (--_untilPossession <= 0 && (!CallingPossession || Track == null))
            {
                Say(dribbling ? "hud.dribble" : "hud.possession", Expression.Speaking, 0, carrier,
                    dribbling ? "hud.possession" : "hud.control", carrier >= 10 ? "keeper_ball" : null);
                _untilPossession = RepeatSteps;
            }
        }

        // The studio follows the last big play, regardless of which team the viewer controls.
        private void StartScene(Whistle whistle, int margin)
        {
            Studio = whistle switch
            {
                Whistle.Interval => Scene.Tea,
                Whistle.Penalties => Scene.Shootout,
                _ when margin > 1 || (margin == 0 && _lateEvent == null) => Scene.Relief,
                _ when _lateEvent == MatchAction.Frame || _lateEvent == MatchAction.FreeKickFoul || _lateEvent == MatchAction.PenaltyFoul => Scene.Bottle,
                _ => Scene.Jump
            };
            Clear();
            Say(Studio switch
            {
                Scene.Tea => "hud.tea",
                Scene.Jump => "hud.encore",
                Scene.Bottle => "hud.enough",
                Scene.Shootout => "hud.shootout",
                _ => "hud.breathe"
            }, Expression.Watching, 7);
        }

        private void Clear()
        {
            _remaining = _priority = 0;
            Age = 0;
            _tracks.TryGetValue("hud.live", out _pending);
            Track = _pending?.Next;
            Actor = -1;
            Caption = "hud.live";
        }

        private void Say(string caption, Expression reaction, int priority, int actor = -1, string? variation = null,
            string? specific = null)
        {
            if (Speaking && ((priority <= _priority && (Age < 14 || Track != null)) || (priority == 1 && !CallingPossession))) return;
            if (specific == null || !_tracks.TryGetValue(specific, out _pending))
                _tracks.TryGetValue(caption, out _pending);
            Track = _pending?.Next;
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
            _remaining = Track?.Duration ?? (priority switch { 0 => PossessionDuration, 1 => 24, _ => 38 });
        }
    }
}
