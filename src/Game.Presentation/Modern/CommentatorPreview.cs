using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Modern
{
    internal sealed partial class Commentary
    {
        // Exercise the real event predicates on a fresh editor HUD. No RAM or game state is required.
        internal void Sample(string situation)
        {
            void Play(MatchAction action, int actor = 0, int detail = 0, bool tense = false, int margin = 1) =>
                Advance(0, false, new[] { new MatchFact(action, actor, detail, true) }, seconds: tense ? 9 : 45, margin: margin);
            var none = Array.Empty<MatchFact>();
            switch (situation)
            {
                case "hud.live": Advance(0, false, none); break;
                case "hud.goal": Play(MatchAction.Goal); break;
                case "own_goal": Play(MatchAction.Goal, 1); break;
                case "hud.level": Play(MatchAction.Goal, tense: true, margin: 0); break;
                case "hud.late_goal": Play(MatchAction.Goal, tense: true); break;
                case "hud.post": Play(MatchAction.Frame); break;
                case "hud.so_close": Play(MatchAction.Frame, tense: true); break;
                case "hud.catch": Play(MatchAction.Contact, 10, 0x0F); break;
                case "hud.parry": Play(MatchAction.Contact, 10, 0x10); break;
                case "hud.rescue": Play(MatchAction.Contact, 10, 0x10, true); break;
                case "hud.foul": Play(MatchAction.FreeKickFoul); break;
                case "hud.box": Play(MatchAction.PenaltyFoul); break;
                case "hud.corner": Play(MatchAction.Corner); break;
                case "hud.out": Play(MatchAction.ThrowIn); break;
                case "hud.kick": Play(MatchAction.GoalKick); break;
                case "hud.free": Advance(0, false, none, Restart.FreeKick); break;
                case "hud.spot": case "shootout_kick":
                    Advance(0, false, none, Restart.Penalty, 0, shootout: situation == "shootout_kick"); break;
                case "hud.super": Play(MatchAction.Shot, detail: 1); break;
                case "late_super": Play(MatchAction.Shot, detail: 1, tense: true); break;
                case "hud.shot": Play(MatchAction.Shot); break;
                case "pass_shot": Play(MatchAction.PassShot); break;
                case "hud.chance": Play(MatchAction.Shot, tense: true); break;
                case "hud.pass": Play(MatchAction.Pass); break;
                case "hud.hurry": Play(MatchAction.Pass, tense: true); break;
                case "hud.dribble": case "hud.possession": case "keeper_ball":
                    for (int i = 0; i < SettleSteps; i++)
                        Advance(0, false, none, carrier: situation == "keeper_ball" ? 10 : 0, dribbling: situation == "hud.dribble");
                    break;
                case "hud.thirty": Advance(0, false, none, seconds: 30); break;
                case "hud.ten": Advance(0, false, none, seconds: 10); break;
                case "hud.added": Advance(0, true, none); break;
                case "hud.tea": Advance(0, false, none, whistle: Whistle.Interval); break;
                case "hud.shootout": Advance(0, false, none, whistle: Whistle.Penalties); break;
                case "hud.breathe": Advance(0, false, none, whistle: Whistle.Final); break;
                case "hud.encore": case "hud.enough":
                    Play(situation == "hud.encore" ? MatchAction.Goal : MatchAction.Frame, tense: true);
                    Advance(0, false, none, margin: 1, whistle: Whistle.Final);
                    break;
                default: throw new ArgumentException(nameof(situation));
            }
        }

        internal void Seek(int step)
        {
            Age = _step = step;
            if (Studio == Scene.Tea) Caption = step < 25 ? "hud.tea" : "hud.hot";
            if (Studio == Scene.Bottle) Caption = step < 32 ? "hud.enough" : "hud.rebound";
        }
    }

    public sealed partial class Hud
    {
        /// <summary>Start one sample on a fresh workshop HUD. Return its original localized caption key.</summary>
        public string SampleCommentary(string situation, CommentatorTrack? track)
        {
            if (track != null) BindCommentary(situation, track);
            _commentary.Sample(situation);
            if (_commentary.Track != track) throw new InvalidOperationException(situation);
            return _commentary.Caption;
        }

        public void SeekCommentary(int step) => _commentary.Seek(step);
    }
}
