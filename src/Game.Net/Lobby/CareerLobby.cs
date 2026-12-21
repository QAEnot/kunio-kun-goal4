using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Lobbies
{
    public sealed partial class Lobby
    {
        private readonly HashSet<int> _confirmed = new HashSet<int>();
        private int _offerBy, _offerTo, _offerPosition;
        private long _offeredAt;
        internal Func<long> CareerClock { get; set; } = () => 0;

        internal void ExpireOffer(long now)
        {
            if (_offerBy == 0 || now - _offeredAt < 30000) return;
            ClearOffer();
            Changed();
        }
        internal Func<int, int, bool>? ExchangeAtBreak { get; set; }
        private void ClearOffer() => _offerBy = _offerTo = _offerPosition = 0;
        private void ResetConfirmations()
        {
            _confirmed.Clear();
            ClearOffer();
        }

        private bool IsTeamCaptain(int id) => HumanNumberOf(id) != 0 && HumanNumberOf(id) == Config.Lineup(0).Captain;

        private CareerState? CareerSnapshot()
        {
            var state = Career?.Snapshot();
            if (state == null) return null;
            state.OfferedBy = (byte)_offerBy;
            state.OfferedTo = (byte)_offerTo;
            state.OfferPosition = (byte)_offerPosition;
            state.BreakOpen = _breakOpen;
            return state;
        }

        private string CareerEdit(int id, ReadOnlySpan<byte> data)
        {
            if (Career == null || Phase != LobbyPhase.Room && !_breakOpen) return "outside career lobby";
            var action = (CareerAction)data[0];
            if (!Cooperative)
            {
                if (action != CareerAction.Enter || id != Host || _breakOpen) return "only room host can enter";
                _beforeCareer = Config;
                Career.Enter();
                Redraft();
                return "";
            }

            byte a = data.Length >= 2 ? data[1] : (byte)0;
            byte b = data.Length >= 3 ? data[2] : (byte)0;
            if (action == CareerAction.Position || action == CareerAction.Accept || action == CareerAction.Decline)
                return CareerPosition(id, action, a);
            if (_breakOpen || _offerBy != 0) return "finish the exchange first";
            bool captain = IsTeamCaptain(id);
            if (action == CareerAction.Leave && (captain || _captain[0] == 0 && id == Host))
            {
                StopCareer();
                Redraft();
                return "";
            }
            if (!Placed(id) || !Matches(id)) return "not playing";
            var season = Career.Book.Season;
            byte question = 0, reply = 0;
            try
            {
                switch (action)
                {
                    case CareerAction.Load when captain && Series.Games == 0:
                    case CareerAction.New when captain:
                        Career.Replace(data.Slice(1));
                        Series = new Series(_seeds(), Config.AllowSameTeam);
                        ResetConfirmations();
                        Draft();
                        return "";
                    case CareerAction.Next when captain:
                    case CareerAction.Previous when captain:
                        if (Career.Finished || Career.Cup) return "fixed cup draw";
                        Career.Cycle(action == CareerAction.Next ? 1 : -1);
                        break;
                    case CareerAction.Talk:
                        (question, reply) = season.Talk(a, (byte)Revision);
                        break;
                    case CareerAction.Give:
                        season.Give(a, (CareerItem)b);
                        break;
                    case CareerAction.Call when captain:
                        season.Call((CareerContact)a);
                        reply = (byte)Revision;
                        break;
                    case CareerAction.Tactics when captain:
                        season.SetTactics((Formation)a, b);
                        break;
                    case CareerAction.Favorite when a >= 6 && a < 12:
                        b = (byte)PositionOf(id);
                        season.Swap(a, b);
                        break;
                    case CareerAction.Swap when captain && a < 12 && b < 12 && a != b:
                        season.Swap(a, b);
                        break;
                    default: return "invalid career action or captain required";
                }
            }
            catch (InvalidOperationException e) { return e.Message; }
            Career.Log(new CareerEvent((byte)id, NameOf(id), action, a, b, question, reply));
            Career.Save();
            ResetConfirmations();
            Draft();
            return "";
        }

        private string CareerPosition(int id, CareerAction action, int target)
        {
            if (IsSpectator(id) || !Matches(id)) return "not a teammate";
            if (action == CareerAction.Decline)
            {
                if (id != _offerBy && id != _offerTo) return "no exchange";
                ClearOffer();
                return "";
            }
            if (action == CareerAction.Accept)
            {
                if (_offerTo != id || _at[0, _offerPosition] != id) return "no offer";
                id = _offerBy;
                target = _offerPosition;
            }
            else if (_offerBy != 0 || target >= Positions) return "position unavailable";

            int from = PositionOf(id), other = _at[0, target];
            if (from == target || from < 0 && (!_list.Contains(id) || _breakOpen)) return "invalid position";
            if (_breakOpen && (_at[0, 0] == 0 || Config.Lineup(0).Captain == 0 || _ready[Config.Lineup(0).Captain - 1])) return "break closing or captain missing";
            if (!Matches(id)) return "different game data";
            if (other == 0 && (from == 0 || _breakOpen)) return "exchange with a teammate";
            if (other != 0 && action == CareerAction.Position)
            {
                _offeredAt = CareerClock();
                _offerBy = id;
                _offerTo = other;
                _offerPosition = target;
                return "";
            }

            if (_breakOpen)
            {
                var old = Config.Lineup(0);
                var pads = old.Controllers.ToArray();
                (pads[from], pads[target]) = (pads[target], pads[from]);
                var updated = ConfigEdit.Lineup(Config, 0, new TeamLineup(old.Formation, old.Characters, pads, pads[0]));
                if (ExchangeAtBreak?.Invoke(from, target) != true) return "exchange unavailable";
                Config = updated;
                _captain[0] = HolderOf(pads[0]);
            }

            if (from < 0)
            {
                _list.Remove(id);
                if (other != 0) _list.Add(other);
            }
            else _at[0, from] = other;
            _at[0, target] = id;
            ResetConfirmations();
            if (!_breakOpen) Draft(); // Human numbers stay stable during a match.
            return "";
        }
    }
}
