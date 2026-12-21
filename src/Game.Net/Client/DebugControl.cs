using System;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;

namespace Kunio.Game.Net.Client
{
    /// <summary>
    /// E31.f (developer 2026-12-17): in the local debug room the player decides for everybody. The lobby acts for one captain at a time;
    /// <see cref="ActorOf"/> tells which captain the room waits for, and <see cref="Suggest"/> reports it once when that changes, so the
    /// control moves on by itself and a switch made by hand stays until the room needs somebody else.
    /// <list type="bullet">
    /// <item>Room: the captain who answers a reset; then who owes a pick or whose turn it is while somebody can be placed; then the
    /// acting captain until it is ready, then the other one.</item>
    /// <item>Team select: side 0's captain until ready, then side 1's (the server's order).</item>
    /// <item>Tactics: the acting captain until ready, then the other one.</item>
    /// </list>
    /// </summary>
    public sealed class DebugControl
    {
        private LobbyPhase _phase;
        private int _last;

        /// <summary>The player id of <paramref name="side"/>'s captain, 0 for none.</summary>
        public static int Captain(LobbyState lobby, int side)
        {
            if (lobby == null) throw new ArgumentNullException(nameof(lobby));
            if (lobby.Phase == LobbyPhase.Room) return lobby.Draft.Captain(side);
            for (int i = side; i < lobby.Slots.Count; i += 2)
                if (lobby.Slots[i].Captain) return lobby.Slots[i].PlayerId;
            return 0;
        }

        /// <summary>The captain (player id) the room waits for, 0 when nobody has to act.</summary>
        public static int ActorOf(LobbyState lobby, int acting)
        {
            int first = Captain(lobby, 0), second = Captain(lobby, 1);
            if (first == 0 || second == 0) return first + second;                // one captain at most: nothing to share
            switch (lobby.Phase)
            {
                case LobbyPhase.Room:
                    LobbyDraft d = lobby.Draft;
                    if (d.ResetAskedBy >= 0) return d.Captain(d.ResetAskedBy ^ 1);
                    if (d.List.Count > 0 && !(Full(d, 0) && Full(d, 1)))
                    {
                        for (int side = 0; side < 2; side++)
                            if (d.Owed(side) > 0 && !Full(d, side)) return d.Captain(side);
                        return d.Captain(Full(d, d.Turn) ? d.Turn ^ 1 : d.Turn);
                    }
                    return Unready(first, d.Ready(0), second, d.Ready(1), acting);
                case LobbyPhase.TeamSelect:
                    return !Ready(lobby, first) ? first : !Ready(lobby, second) ? second : 0;
                case LobbyPhase.Tactics:
                    return Unready(first, Ready(lobby, first), second, Ready(lobby, second), acting);
                default:
                    return 0;
            }
        }

        /// <summary>The captain to switch to now, 0 to stay: <see cref="ActorOf"/> when it (or the phase) changed since the last call.</summary>
        public int Suggest(LobbyState lobby, int acting)
        {
            int actor = ActorOf(lobby, acting);
            if (actor == _last && lobby.Phase == _phase) return 0;
            _last = actor;
            _phase = lobby.Phase;
            return actor == acting ? 0 : actor;
        }

        private static int Unready(int first, bool firstReady, int second, bool secondReady, int acting)
        {
            if (acting == second && !secondReady) return second;
            return !firstReady ? first : !secondReady ? second : 0;
        }

        private static bool Full(LobbyDraft d, int side)
        {
            for (int p = 0; p < LobbyDraft.Positions; p++)
                if (d.At(side, p) == 0) return false;
            return true;
        }

        private static bool Ready(LobbyState lobby, int playerId)
        {
            foreach (LobbySlot s in lobby.Slots)
                if (s.PlayerId == playerId) return s.Ready;
            return false;
        }
    }

    /// <summary>
    /// E31.f: the steps of a debug room's client that decide nothing: a player with a number who is not a captain is readied in Team
    /// select and Tactics; a bot captain also asks for the end of a held half break (the server waits for every captain). Sent again
    /// after <see cref="RetryMs"/> or a new LobbyState until the lobby has it. Captains in the lobby are never touched.
    /// </summary>
    public sealed class DebugFollower
    {
        public const int RetryMs = 400;
        private readonly NetClient _client;
        private readonly Func<long> _clock;
        private readonly bool _endsBreaks;
        private int _sentOn = -1;
        private long _sentAt;

        public DebugFollower(NetClient client, Func<long> clock, bool endsBreaks)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _endsBreaks = endsBreaks;
        }

        /// <summary>Call after <see cref="NetClient.Tick"/>.</summary>
        public void Step()
        {
            int own = _client.HumanNumber;
            if (own == 0) return;
            LobbyState lobby = _client.Lobby!;
            LobbySlot slot = lobby.Slots[own - 1];
            if (slot.Ready) return;
            bool lobbyReady = _client.Stage == NetClientStage.Lobby && !slot.Captain
                && (lobby.Phase == LobbyPhase.TeamSelect || lobby.Phase == LobbyPhase.Tactics
                    || _endsBreaks && lobby.Career != null && lobby.Phase == LobbyPhase.Room);
            bool breakReady = _endsBreaks && slot.Captain && _client.Stage == NetClientStage.Match && lobby.Phase == LobbyPhase.Match
                && _client.Match?.Session.Match.HeldBreak == true;
            if (!lobbyReady && !breakReady) return;
            long now = _clock();
            if (lobby.Revision == _sentOn && now - _sentAt < RetryMs) return;
            _sentOn = lobby.Revision;
            _sentAt = now;
            if (lobbyReady) _client.Request(LobbyAction.Ready);
            else _client.Command(MatchCommands.EndBreak(lobby.Config));
        }
    }
}
