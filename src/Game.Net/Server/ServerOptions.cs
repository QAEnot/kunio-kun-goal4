using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Simulation;

namespace Kunio.Game.Net.Server
{
    /// <summary>The settings of a <see cref="ServerCore"/> (E5.f): the room, the clock and how a match is built.</summary>
    public sealed class ServerOptions
    {
        public ServerOptions(RoomKey key, string gameVersion, byte[] gameplayHash, Func<long> clock, Func<MatchConfig, ushort, INetMatch> matchFactory)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            GameVersion = gameVersion ?? throw new ArgumentNullException(nameof(gameVersion));
            GameplayHash = gameplayHash ?? throw new ArgumentNullException(nameof(gameplayHash));
            Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            MatchFactory = matchFactory ?? throw new ArgumentNullException(nameof(matchFactory));
        }

        public RoomKey Key { get; }
        public string GameVersion { get; }

        /// <summary>The server's gameplay hash (CONTENT_PACKS.md §6), 32 bytes.</summary>
        public byte[] GameplayHash { get; }

        /// <summary>Milliseconds, monotonic, non-negative (the step clock and the handshake's timeouts).</summary>
        public Func<long> Clock { get; }

        /// <summary>Builds the match of a Start from the lobby's config and the drawn seed: normally
        /// <see cref="ClassicNetMatch.Create"/> with the content pack's ROM data; a development server may load a capture state.</summary>
        public Func<MatchConfig, ushort, INetMatch> MatchFactory { get; }

        /// <summary>E7.m: builds the match when a side plays a mod team: config, seed, config team 0's and 1's mod team (registry number,
        /// -1 classic). Null: <see cref="MatchFactory"/> (mod teams play their look).</summary>
        public Func<MatchConfig, ushort, int, int, INetMatch>? TeamMatchFactory { get; set; }

        /// <summary>Local host option. The names are indexed by match human number, 0 being the AI.</summary>
        public Func<Messages.Start, string[], Guid, Core.IMatchObserver>? Referee { get; set; }

        /// <summary>E7.w: the mods of the server's content, offered to every client after Welcome (<see cref="Mods.ModOfferSet"/>);
        /// null or empty: no ModList is sent.</summary>
        public Mods.ModOfferSet? Mods { get; set; }

        /// <summary>E7.m: the room's teams by registry number (<see cref="Lobbies.Lobby.TeamLooks"/>); null: the 14 classic teams.</summary>
        public IReadOnlyList<byte>? TeamLooks { get; set; }

        public uint RoomId { get; set; } = 1;
        public string RoomName { get; set; } = "";

        /// <summary>The settings the room opens with (humans, teams and line-ups are the lobby's).</summary>
        public MatchConfig? Config { get; set; }

        /// <summary>Fills nonces, tokens and seeds; default the system's cryptographic random source.</summary>
        public Action<byte[]>? Random { get; set; }

        public AttemptLimiter? Limiter { get; set; }

        /// <summary>Step 0 is due this long after Start is sent, so every client builds the match (and may show the versus screen).</summary>
        public int StartDelayMs { get; set; } = 3000;

        /// <summary>A held half break ends after this long even when a captain is not ready; 0 (the default) = no limit: the break waits
        /// for the players as long as needed (developer 2026-12-09; the server keeps answering meanwhile).</summary>
        public int BreakLimitMs { get; set; }

        /// <summary>E5.l, §5: the dedicated server's <c>--admin</c>: a player who authenticates with this name becomes the host (also
        /// when somebody else joined first). Null or empty: the first player is the host. Anyone with the room key may use the name, so
        /// it orders the room, it does not secure it.</summary>
        public string? AdminName { get; set; }

        /// <summary>E5.l: <c>--max-players</c>, see <see cref="ServerHandshake.MaxPlayers"/> (1..32, default 32).</summary>
        /// <summary>E20.k: the lobby's kit rules (<see cref="Lobbies.KitTable.From"/> with T358's image; null: picks go out as
        /// chosen, no clash test).</summary>
        public Lobbies.KitTable? KitTable { get; set; }

        public int MaxPlayers { get; set; } = Messages.Welcome.MaxPlayers;

        /// <summary>E30.c: <c>--max-spectators</c> (0..32, default 16; docs/UPDATES.md §5).</summary>
        public int MaxSpectators { get; set; } = Lobbies.Lobby.DefaultMaxSpectators;

        /// <summary>E30.g (docs/UPDATES.md §4): the packages offered to a client of another version: the dedicated server's
        /// <c>--update &lt;dir&gt;</c> (set before the room opens). A listen server leaves it null and hands its own install (client
        /// and editor, deflated in the background) to <see cref="ServerCore.SetUpdates"/> later (E30.q). Null: no packages (a
        /// floor-only client still gets an empty UpdateOffer: the server's version). The owner disposes it.</summary>
        public Update.UpdateStore? Updates { get; set; }

        /// <summary>E30.g: <c>--update-rate</c>, bytes a second for all package transfers together; a quarter of it while a match
        /// is played. <see cref="DefaultUpdateRate"/> (4 MB/s) on the dedicated server, <see cref="ListenUpdateRate"/> (1 MB/s) in
        /// a listen server.</summary>
        public int UpdateRate { get; set; } = DefaultUpdateRate;

        public const int DefaultUpdateRate = 4_000_000, ListenUpdateRate = 1_000_000;

        /// <summary>E30.j: the name RoomInfo gives a team by registry number (a mod team's own name); null or a null answer: the classic
        /// team's English name (<see cref="RoomInfoFeed.ClassicTeamNames"/>) of the team's look.</summary>
        public Func<int, string?>? TeamName { get; set; }
    }
}
