using System;
using System.Collections.Generic;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Server
{
    /// <summary>
    /// E30.j (docs/UPDATES.md §5): RoomInfo to the floor-only peers (info spectators): a peer gets the room's record when it joins and then
    /// whenever it changed, at most once every <see cref="IntervalMs"/>. The record is built only when a peer is due (a newcomer, or its
    /// interval is over), so a room without info spectators builds nothing. Engine and transport free (the caller sends).
    /// </summary>
    public sealed class RoomInfoFeed
    {
        /// <summary>At most one RoomInfo a second to a peer (UPDATES.md §5).</summary>
        public const int IntervalMs = 1000;

        /// <summary>The 14 classic teams' names (data/text/en.json <c>team.N</c>), the names RoomInfo field 4 carries when the host gives
        /// none (<see cref="ServerOptions.TeamName"/>); a client names the classic teams in its own language by field 11.</summary>
        public static readonly IReadOnlyList<string> ClassicTeamNames = new[]
        {
            "JAPAN 1", "JAPAN 2", "ITALY", "GERMANY", "ARGENTINA", "BRAZIL", "CAMEROON", "MEXICO", "MONGOLIA", "THAILAND", "ENGLAND",
            "GUINEA", "SENEGAL", "KOREA",
        };

        private sealed class Peer
        {
            public byte[]? Bytes;                                                   // the record it has (null: none yet)
            public long CheckedAt;
        }

        private readonly Dictionary<int, Peer> _peers = new Dictionary<int, Peer>();

        /// <summary>RoomInfo messages sent so far (tests, the log).</summary>
        public int Sent { get; private set; }

        public void Add(int peer) => _peers[peer] = new Peer();

        public void Remove(int peer) => _peers.Remove(peer);

        public int Count => _peers.Count;

        /// <summary>Sends <paramref name="build"/>'s record to a peer that has none yet at once, and to the others when their copy differs,
        /// each peer checked at most once every <see cref="IntervalMs"/> (a change waits at most that long).</summary>
        public void Pump(long now, Func<RoomInfoRecord> build, Action<int, RoomInfo> send)
        {
            RoomInfo? message = null;
            byte[]? bytes = null;
            foreach (KeyValuePair<int, Peer> e in _peers)
            {
                Peer p = e.Value;
                if (p.Bytes != null && now - p.CheckedAt < IntervalMs) continue;
                if (message == null)
                {
                    message = build().ToMessage();
                    bytes = MessageCodec.ToBytes(message);
                }

                p.CheckedAt = now;
                if (p.Bytes != null && Same(p.Bytes, bytes!)) continue;
                p.Bytes = bytes;
                send(e.Key, message);
                Sent++;
            }
        }

        private static bool Same(byte[] a, byte[] b) => a.AsSpan().SequenceEqual(b);
    }
}
