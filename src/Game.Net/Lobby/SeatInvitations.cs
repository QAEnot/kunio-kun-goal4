using System;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Lobbies
{
    /// <summary>One offer per match. A guest's consent lasts until a valid handover or cancellation.
    /// The server checks live drivers and reserved positions again at the actual step.</summary>
    internal sealed class SeatInvitations
    {
        private long _deadline;
        public SeatInvite? Current { get; private set; }

        private static bool Available(Lobby lobby, int guest) =>
            lobby.IsSpectator(guest) && lobby.Matches(guest) && (lobby.CanPromote?.Invoke(guest) ?? true);

        public static ulong Guests(Lobby lobby)
        {
            if (lobby.Phase != LobbyPhase.Match || lobby.Opening == null) return 0;
            ulong mask = 0;
            foreach (int id in lobby.PlayerIds)
                if (Available(lobby, id)) mask |= 1UL << (id - 1);
            return mask;
        }

        private static bool Eligible(Lobby lobby, SeatInvite seat)
        {
            if (lobby.Phase != LobbyPhase.Match || lobby.Opening == null || lobby.PlayerCount >= lobby.MaxPlayers)
                return false;
            var live = lobby.Config.Lineup(seat.Team);
            return live.Captain != 0 && lobby.HolderOf(live.Captain) == seat.Captain &&
                live.Controllers[seat.Position] == TeamLineup.Ai &&
                lobby.Opening.Config.Lineup(seat.Team).Controllers[seat.Position] == TeamLineup.Ai &&
                Available(lobby, seat.Guest);
        }

        public string Edit(Lobby lobby, int player, ReadOnlySpan<byte> data, long now)
        {
            if (data.Length == 3 && data[0] == (byte)SeatAction.Offer)
            {
                if (Current != null || !lobby.State.CanRequestReturn(player) || data[2] >= TeamLineup.Positions)
                    return "only a captain can invite to a vacant position";
                int team = Lobby.Team(lobby.HumanNumberOf(player));
                var offer = new SeatInvite(player, data[1], team, data[2], false);
                if (!Eligible(lobby, offer)) return "spectator or position unavailable";
                Current = offer;
                _deadline = now + Lobby.ReturnTimeoutMs;
                return "";
            }

            if (data.Length != 1 || !(Current is SeatInvite current)) return "no invitation";
            if (data[0] == (byte)SeatAction.Decline && (player == current.Captain || player == current.Guest))
            {
                Clear();
                return "";
            }
            if (data[0] != (byte)SeatAction.Accept || current.Accepted || player != current.Guest ||
                now >= _deadline || !Eligible(lobby, current)) return "not the invited spectator";
            Current = new SeatInvite(current.Captain, player, current.Team, current.Position, true);
            return "";
        }

        public void Clear() => Current = null;

        public void InvalidateIfChanged(Lobby lobby)
        {
            if (Current is SeatInvite seat && !Eligible(lobby, seat)) Clear();
        }

        public bool Expire(long now)
        {
            if (!(Current is { Accepted: false }) || now < _deadline) return false;
            Clear();
            return true;
        }
    }
}
