using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server.Health;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Game.Net.Server.Admin
{
    /// <summary>How a player takes part (docs/ADMIN.md §4).</summary>
    public enum PlayerRole : byte
    {
        /// <summary>Holds a human number.</summary>
        Player = 0,

        /// <summary>In the draft's common list.</summary>
        List = 1,

        /// <summary>Neither: watches (no number outside the Room, or another pack).</summary>
        Spectator = 2,
    }

    /// <summary>One player of <see cref="RoomSnapshot.Players"/>, or a slot kept for a dropped one (then <see cref="Address"/> is null,
    /// <see cref="Health"/> is Disconnected and <see cref="KeptUntilMs"/> is set).</summary>
    public sealed class PlayerSnapshot
    {
        public PlayerSnapshot(int id, string name, string? address, long joinedAtMs, int number, int side, int position, bool captain,
            bool host, PlayerRole role, HealthState health, bool waitingToJoin, int rttMs, bool packMatches, long keptUntilMs)
        {
            Id = id;
            Name = name;
            Address = address;
            JoinedAtMs = joinedAtMs;
            Number = number;
            Side = side;
            Position = position;
            Captain = captain;
            Host = host;
            Role = role;
            Health = health;
            WaitingToJoin = waitingToJoin;
            RttMs = rttMs;
            PackMatches = packMatches;
            KeptUntilMs = keptUntilMs;
        }

        public int Id { get; }
        public string Name { get; }

        /// <summary>The IP without the port; only the admin API shows it.</summary>
        public string? Address { get; }

        /// <summary>When the player joined, on <see cref="ServerOptions.Clock"/>; −1 for a kept slot.</summary>
        public long JoinedAtMs { get; }

        /// <summary>Human number 1-12, 0 for none.</summary>
        public int Number { get; }

        /// <summary>Draft side 0/1 and position 0-5 (5 = keeper), −1 when not placed.</summary>
        public int Side { get; }
        public int Position { get; }

        public bool Captain { get; }
        public bool Host { get; }
        public PlayerRole Role { get; }
        public HealthState Health { get; }

        /// <summary>Active again while the AI still plays its position: joins in the next pause.</summary>
        public bool WaitingToJoin { get; }

        /// <summary>From <see cref="Transport.ITransport.RoundTripMs"/>, −1 unknown.</summary>
        public int RttMs { get; }

        /// <summary>The player's gameplay hash is the server's.</summary>
        public bool PackMatches { get; }

        /// <summary>A kept slot is freed at this time (<see cref="ServerOptions.Clock"/>); −1 for a connected player.</summary>
        public long KeptUntilMs { get; }
    }

    /// <summary>A config team of the room: team number, captain (player id, 0 none), the draft's ready flag and the kit pick.</summary>
    public readonly struct TeamSnapshot
    {
        public TeamSnapshot(int team, int captain, bool ready, KitPick kit)
        {
            Team = team;
            Captain = captain;
            Ready = ready;
            Kit = kit;
        }

        public int Team { get; }
        public int Captain { get; }
        public bool Ready { get; }
        public KitPick Kit { get; }
    }

    /// <summary>The running match (docs/ADMIN.md §4 <c>match</c>).</summary>
    public sealed class MatchSnapshot
    {
        public MatchSnapshot(int step, bool paused, bool breakHeld, bool waits0, bool waits1, MatchClock? clock, int lateInputs, int resyncs)
        {
            Step = step;
            Paused = paused;
            BreakHeld = breakHeld;
            _waits = new[] { waits0, waits1 };
            Clock = clock;
            LateInputs = lateInputs;
            Resyncs = resyncs;
        }

        private readonly bool[] _waits;

        /// <summary>The next step to confirm.</summary>
        public int Step { get; }

        /// <summary>A pause (the match allows controller changes outside a held break).</summary>
        public bool Paused { get; }
        public bool BreakHeld { get; }

        /// <summary>Team (0/1) holds the held break for its absent humans.</summary>
        public bool TeamWaits(int team) => _waits[team];

        /// <summary>Half, clock and score; null when the match does not expose them.</summary>
        public MatchClock? Clock { get; }
        public int LateInputs { get; }
        public int Resyncs { get; }
    }

    /// <summary>
    /// Everything the admin API shows of one room (docs/ADMIN.md §4), built by <see cref="ServerCore.AdminSnapshot"/> on the loop
    /// thread and immutable afterwards, so other threads may read it.
    /// </summary>
    public sealed class RoomSnapshot
    {
        private readonly TeamSnapshot[] _teams;
        private readonly int[] _wins;

        public RoomSnapshot(long takenAtMs, uint roomId, string roomName, LobbyPhase phase, int revision, int hostPlayerId, int maxPlayers, bool locked,
            MatchConfig config, TeamSnapshot team0, TeamSnapshot team1, int games, int wins0, int wins1,
            IReadOnlyList<PlayerSnapshot> players, MatchSnapshot? match)
        {
            TakenAtMs = takenAtMs;
            RoomId = roomId;
            RoomName = roomName;
            Phase = phase;
            Revision = revision;
            HostPlayerId = hostPlayerId;
            MaxPlayers = maxPlayers;
            Locked = locked;
            Config = config ?? throw new ArgumentNullException(nameof(config));
            _teams = new[] { team0, team1 };
            Games = games;
            _wins = new[] { wins0, wins1 };
            Players = players ?? throw new ArgumentNullException(nameof(players));
            Match = match;
        }

        /// <summary>When it was taken, on <see cref="ServerOptions.Clock"/>.</summary>
        public long TakenAtMs { get; }
        public uint RoomId { get; }
        public string RoomName { get; }
        public LobbyPhase Phase { get; }
        public int Revision { get; }
        public int HostPlayerId { get; }
        public int MaxPlayers { get; }

        /// <summary>New players are refused (E29.d).</summary>
        public bool Locked { get; }

        /// <summary>The settings (an immutable <see cref="MatchConfig"/>).</summary>
        public MatchConfig Config { get; }

        /// <summary>Config team 0/1.</summary>
        public TeamSnapshot Team(int team) => _teams[team];

        /// <summary>Games played in the series and the wins by side (<see cref="Series.Wins"/>).</summary>
        public int Games { get; }
        public int Wins(int team) => _wins[team];

        /// <summary>Connected players and kept slots, by player id.</summary>
        public IReadOnlyList<PlayerSnapshot> Players { get; }

        /// <summary>Null outside phase Match.</summary>
        public MatchSnapshot? Match { get; }
    }
}
