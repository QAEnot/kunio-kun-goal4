using System;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Client
{
    /// <summary>
    /// E5.m: walks a <see cref="NetClient"/> through the lobby to a match without a person (smoke runs and tests): readies in the
    /// Room as a captain of the draft (E24: the first two players are the captains and get numbers 1 and 2; <see cref="Number"/> is
    /// the number it expects), picks <see cref="Team"/> for its side as captain (side 0 first, §5) and
    /// readies in Team select and Tactics; the host starts the match when every taken number is ready. It acts at most once per
    /// LobbyState revision, so a refused request is tried again on the next state.
    /// </summary>
    public sealed class LobbyPilot
    {
        private readonly NetClient _client;
        private int _actedOn = -1;

        public LobbyPilot(NetClient client, int number, int team)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            if (number < 1 || number > LobbyState.Humans) throw new ArgumentOutOfRangeException(nameof(number));
            Number = number;
            Team = team;
        }

        public int Number { get; }
        public int Team { get; }

        /// <summary>Call after <see cref="NetClient.Tick"/>; sends what the newest LobbyState asks for.</summary>
        public void Step()
        {
            LobbyState? lobby = _client.Lobby;
            if (_client.Stage != NetClientStage.Lobby || lobby == null || !_client.SameGameplay || lobby.Revision == _actedOn) return;
            _actedOn = lobby.Revision;
            int own = _client.HumanNumber;
            bool has = own != 0;
            LobbySlot slot = has ? lobby.Slots[own - 1] : default;
            switch (lobby.Phase)
            {
                case LobbyPhase.Room:
                    // E24: the draft: a captain whose list holds nobody (or whose team is full) readies; the others wait.
                    for (int s = 0; s < 2; s++)
                        if (lobby.Draft.Captain(s) == _client.PlayerId && !lobby.Draft.Ready(s)) _client.Request(LobbyAction.Ready);
                    break;
                case LobbyPhase.TeamSelect:
                    if (!has || slot.Ready) break;
                    int side = (own - 1) % 2;
                    if (slot.Captain)
                    {
                        if (side == 1 && !SideReady(lobby, 0)) break;                 // side 0's captain picks first
                        _client.Edit(MenuEditKind.TeamPick, (byte)side, (byte)Team);
                    }
                    _client.Request(LobbyAction.Ready);
                    break;
                case LobbyPhase.Tactics:
                    if (has && !slot.Ready) _client.Request(LobbyAction.Ready);
                    else if (_client.IsHost && AllReady(lobby)) _client.Request(LobbyAction.StartMatch);
                    break;
            }
        }

        private static bool SideReady(LobbyState lobby, int side)
        {
            for (int i = side; i < lobby.Slots.Count; i += 2)
                if (lobby.Slots[i].Captain) return lobby.Slots[i].Ready;
            return true;                                                            // no humans on that side: the host decides
        }

        private static bool AllReady(LobbyState lobby)
        {
            foreach (LobbySlot s in lobby.Slots)
                if (s.PlayerId != 0 && !s.Ready) return false;
            return true;
        }
    }
}
