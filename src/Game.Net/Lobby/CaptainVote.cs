using System;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Lobbies
{
    /// <summary>A proposal is bound to the two people and the phase in which it was made.
    /// The lobby applies a transition only when TryDecide returns an approved action.</summary>
    internal sealed class CaptainVote
    {
        private int _recipient;
        private LobbyPhase _phase;
        private long _deadline;

        public int Proposer { get; private set; }
        public ReturnAction Action { get; private set; }
        public bool Pending => Proposer != 0;

        public string TryDecide(Lobby lobby, int player, ReadOnlySpan<byte> data, long now, out ReturnAction? approved)
        {
            approved = null;
            if (data.Length != 1 || data[0] > (byte)ReturnAction.EndSeries) return "invalid return request";
            var action = (ReturnAction)data[0];
            bool reply = action == ReturnAction.Accept || action == ReturnAction.Decline;
            bool end = (reply ? Action : action) == ReturnAction.EndSeries;
            var state = lobby.State;
            if (!(end ? state.CanEndSeries(player) : state.CanRequestReturn(player))) return "only a Minibattle captain";
            if (reply)
            {
                if (!Pending || player != _recipient || now >= _deadline) return "no current request for this captain";
                if (action == ReturnAction.Accept) approved = Action;
                Clear();
                return "";
            }

            if (Pending) return "already requested";
            var config = lobby.Config;
            int other = Lobby.Team(lobby.HumanNumberOf(player)) ^ 1;
            if (config.Humans(other) == 0)
            {
                approved = action;
                return "";
            }
            int captain = config.Lineup(other).Captain;
            // A dropped captain keeps a seat and cannot grant automatic consent.
            if (captain == 0 || state.Slots[captain - 1].PlayerId == 0) return "opposing captain absent";
            Proposer = player;
            _recipient = state.Slots[captain - 1].PlayerId;
            Action = action;
            _phase = state.Phase;
            _deadline = now + Lobby.ReturnTimeoutMs;
            return "";
        }

        public void InvalidateIfChanged(Lobby lobby)
        {
            if (!Pending) return;
            if (lobby.Phase != _phase || lobby.Career?.Active == true || lobby.Config.Mode != Core.Flow.MatchMode.Minibattle ||
                !lobby.StillCaptain(Proposer) || !lobby.StillCaptain(_recipient)) Clear();
        }

        public bool Expire(long now)
        {
            if (!Pending || now < _deadline) return false;
            Clear();
            return true;
        }

        private void Clear()
        {
            Proposer = _recipient = 0;
            Action = ReturnAction.Request;
        }
    }
}
