using System;
using System.Collections.Generic;
using Kunio.Game.Net.Authentication;

namespace Kunio.Game.Net.Server.Sessions
{
    /// <summary>One authenticated player as the server remembers it: its reconnect token and, once dropped, the kept human number.</summary>
    public sealed class PlayerSession
    {
        internal PlayerSession(int playerId, string name, byte[] token)
        {
            PlayerId = playerId;
            Name = name;
            Token = token;
        }

        public int PlayerId { get; }
        public string Name { get; }
        internal byte[] Token { get; }

        /// <summary>The human number kept for a reconnect (1-12); 0 while connected.</summary>
        public int KeptNumber { get; internal set; }

        /// <summary>When the connection dropped (ms); −1 while connected.</summary>
        public long DroppedAt { get; internal set; } = -1;

        public bool Dropped => DroppedAt >= 0;
    }

    /// <summary>
    /// The players' sessions (NETPLAY.md §10, E5.k, developer 2026-12-09). A player who drops while holding a human number in a match
    /// (or its result) keeps its session <see cref="KeptMs"/>: its name stays listed (disabled), its player id is not handed out, and a
    /// Reconnect with its token from a new connection gets the number back. A player who quits, is kicked, or drops without a number is
    /// forgotten at once.
    /// </summary>
    public sealed class PlayerSessions
    {
        /// <summary>5 minutes.</summary>
        public const long KeptMs = 300_000;

        private readonly SortedDictionary<int, PlayerSession> _sessions = new SortedDictionary<int, PlayerSession>();

        /// <summary>Every session, connected or dropped, by player id ascending.</summary>
        public IEnumerable<PlayerSession> All => _sessions.Values;

        /// <summary>A player id that a dropped session still holds.</summary>
        public bool Reserved(int playerId) => _sessions.TryGetValue(playerId, out PlayerSession? s) && s.Dropped;

        public PlayerSession? Of(int playerId) => _sessions.TryGetValue(playerId, out PlayerSession? s) ? s : null;

        public void Add(AuthenticatedPeer peer)
        {
            if (peer is null) throw new ArgumentNullException(nameof(peer));
            _sessions[peer.PlayerId] = new PlayerSession(peer.PlayerId, peer.Name, peer.ReconnectToken);
        }

        /// <summary>The connection dropped. <paramref name="number"/>: the human number it held in a match or result (kept), or 0
        /// (forgotten).</summary>
        public void Drop(int playerId, int number, long nowMs)
        {
            if (!_sessions.TryGetValue(playerId, out PlayerSession? s)) return;
            if (number == 0)
            {
                _sessions.Remove(playerId);
                return;
            }

            s.KeptNumber = number;
            s.DroppedAt = nowMs;
        }

        /// <summary>Quit, kicked, taken back by a reconnect or expired: the session is gone.</summary>
        public void Forget(int playerId) => _sessions.Remove(playerId);

        /// <summary>The session whose token is <paramref name="token"/> (compared in constant time), or null.</summary>
        public PlayerSession? ByToken(ReadOnlySpan<byte> token)
        {
            PlayerSession? found = null;
            foreach (PlayerSession s in _sessions.Values)
                if (RoomKey.Same(s.Token, token)) found = s;
            return found;
        }

        /// <summary>Forgets the dropped sessions older than <see cref="KeptMs"/>, or every dropped one when
        /// <paramref name="all"/> (the room left Match and Result); returns them.</summary>
        public List<PlayerSession> Expire(long nowMs, bool all)
        {
            var gone = new List<PlayerSession>();
            foreach (PlayerSession s in _sessions.Values)
                if (s.Dropped && (all || nowMs - s.DroppedAt >= KeptMs)) gone.Add(s);
            foreach (PlayerSession s in gone) _sessions.Remove(s.PlayerId);
            return gone;
        }
    }
}
