using System;
using Kunio.Game.Core;
using System.Collections.Generic;
using System.Security.Cryptography;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Transport;

namespace Kunio.Game.Net.Authentication
{
    /// <summary>A client the server authenticated: its peer, player id (1..32), name and reconnect token.</summary>
    public sealed class AuthenticatedPeer
    {
        internal AuthenticatedPeer(int peer, byte playerId, string name, byte[] token, HelloRole role = HelloRole.Play, string gameVersion = "",
            bool floorOnly = false, string? platform = null, ushort protocol = Hello.CurrentProtocol, ushort? simulation = null)
        {
            FloorOnly = floorOnly;
            Platform = platform;
            Protocol = protocol;
            SimulationVersion = simulation;
            Peer = peer;
            PlayerId = playerId;
            Name = name;
            ReconnectToken = token;
            Role = role;
            GameVersion = gameVersion;
        }

        /// <summary>E30.c: the role the room gave (the Hello wish, or the other one when the wished one is full).</summary>
        public HelloRole Role { get; }

        /// <summary>E30.c: the client's game version (may differ from the server's, developer 2026-12-17).</summary>
        public string GameVersion { get; }

        /// <summary>E30.g (docs/UPDATES.md §1, §2): another protocol (≥ <see cref="Hello.FloorProtocol"/>) or simulation version:
        /// the peer can decode only the frozen floor; it is offered the update and may watch the room's info, nothing else.</summary>
        public bool FloorOnly { get; }

        /// <summary>E30.g: the Hello's platform (<c>windows-x64</c>, <c>linux-x64</c>), null when not sent.</summary>
        public string? Platform { get; }
        internal bool Invited { get; set; }
        internal bool WatchOnly { get; set; }
        public bool AcceptsReports { get; internal set; }

        public ushort Protocol { get; }
        public ushort? SimulationVersion { get; }

        public int Peer { get; }
        public byte PlayerId { get; }
        public string Name { get; }
        public byte[] ReconnectToken { get; }
    }

    /// <summary>
    /// The server side of NETPLAY.md §4 (E5.d) for every connecting peer: Hello → Challenge → Auth → Welcome. The owner forwards the
    /// transport's events (<see cref="OnConnected"/>, <see cref="OnReceived"/>, <see cref="OnDisconnected"/>) and calls
    /// <see cref="Tick"/> regularly. A peer that has not finished in <see cref="TimeoutMs"/> is dropped; a rejected peer gets
    /// <see cref="Reject"/> and is dropped <see cref="LingerMs"/> later (so the reliable Reject arrives first) unless it leaves.
    /// After <see cref="Authenticated"/> the peer's messages are no longer the handshake's (<see cref="OnReceived"/> returns false).
    /// </summary>
    public sealed class ServerHandshake
    {
        public const int TimeoutMs = 5000, LingerMs = 1000;

        private enum Stage { AwaitHello, AwaitAuth, Closing, Done }

        private sealed class Pending
        {
            public Stage Stage;
            public long Deadline;
            public string Name = "";
            public byte[] ServerNonce = Array.Empty<byte>();
            public HelloRole Wish;
            public string GameVersion = "";
            public bool FloorOnly;
            public string? Platform;
            public bool AcceptsReports;
            public ushort Protocol;
            public ushort? Simulation;
        }

        private readonly ITransport _transport;
        private RoomKey _key;
        private readonly string _gameVersion;
        private readonly Func<long> _clock;
        private readonly Action<byte[]> _random;
        private readonly Dictionary<int, Pending> _peers = new Dictionary<int, Pending>();
        private readonly Dictionary<int, AuthenticatedPeer> _done = new Dictionary<int, AuthenticatedPeer>();

        /// <param name="clock">Milliseconds, monotonic.</param>
        /// <param name="random">Fills nonces and tokens; default <see cref="RandomNumberGenerator"/>.</param>
        public ServerHandshake(ITransport transport, RoomKey key, string gameVersion, uint roomId, Func<long> clock,
            AttemptLimiter? limiter = null, Action<byte[]>? random = null)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _key = key ?? throw new ArgumentNullException(nameof(key));
            _gameVersion = gameVersion ?? throw new ArgumentNullException(nameof(gameVersion));
            RoomId = roomId;
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Limiter = limiter ?? new AttemptLimiter();
            _random = random ?? Fill;
        }

        public uint RoomId { get; }
        public AttemptLimiter Limiter { get; }

        /// <summary>E5.l: the room holds at most this many players (humans and spectators, kept slots included): ids 1..MaxPlayers;
        /// 1..<see cref="Welcome.MaxPlayers"/>, default 32 (E30.b: spectators get ids above in E30.c). A later Auth gets Reject(Full).</summary>
        public int MaxPlayers
        {
            get => _maxPlayers;
            set
            {
                if (value < 1 || value > Welcome.MaxPlayers) throw new ArgumentOutOfRangeException(nameof(value), $"1..{Welcome.MaxPlayers}.");
                _maxPlayers = value;
            }
        }

        private int _maxPlayers = Welcome.MaxPlayers;

        /// <summary>E30.c: given the Hello role wish once the proof is good, the role the room grants (the other role when the
        /// wished one is full) or null for Reject(Full). Set, it replaces the id count limit of <see cref="MaxPlayers"/>: ids go
        /// up to <see cref="Welcome.MaxPlayerId"/>.</summary>
        public Func<HelloRole, HelloRole?>? AssignRole { get; set; }

        /// <summary>E30.g (docs/UPDATES.md §1, §2): set, a client of another protocol (≥ <see cref="Hello.FloorProtocol"/>) or
        /// simulation version is authenticated as usual instead of Reject(VersionMismatch) and welcomed as
        /// <see cref="AuthenticatedPeer.FloorOnly"/> when this says there is room (else Reject(Full)). Null: rejected as before.
        /// A protocol below the floor is always rejected.</summary>
        public Func<bool>? FloorOnlyRoom { get; set; }

        /// <summary>Raised when a peer is welcomed.</summary>
        public event Action<AuthenticatedPeer>? Authenticated;

        /// <summary>Player ids not to hand out although no peer holds them (E5.k: a dropped player's id while its slot is kept).</summary>
        public Func<int, bool>? Reserved { get; set; }

        /// <summary>E29.f: the room key; a new one applies to the next proofs (players already welcomed stay).</summary>
        public RoomKey Key
        {
            get => _key;
            set => _key = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>E29.d (docs/ADMIN.md §6): asked when a Hello arrives with the player's name and IP address; a close reason refuses
        /// the player with Reject(reason), null admits it.</summary>
        public Func<string, string, CloseReason?>? Admission { get; set; }

        /// <summary>Raised when a peer is rejected or dropped during the handshake: the peer and a reason for logs.</summary>
        public event Action<int, string>? Failed;

        /// <summary>The welcomed peers by peer id (until they disconnect).</summary>
        public IReadOnlyDictionary<int, AuthenticatedPeer> Peers => _done;

        public void OnConnected(int peer)
        {
            if (_peers.Count >= Welcome.MaxPlayerId)
            {
                Drop(peer, "pending handshake limit");
                return;
            }
            _peers[peer] = new Pending { Stage = Stage.AwaitHello, Deadline = _clock() + TimeoutMs };
        }

        /// <summary>Handles a packet of a peer still in the handshake; false for welcomed or unknown peers (not the handshake's).</summary>
        public bool OnReceived(int peer, ReadOnlySpan<byte> data)
        {
            if (!_peers.TryGetValue(peer, out Pending? p)) return false;
            if (p.Stage == Stage.Closing) return true;                         // a rejected peer: ignore until it is dropped
            Message message;
            try
            {
                message = MessageCodec.Read(data);
            }
            catch (FormatException e)
            {
                Drop(peer, "malformed: " + e.Message);
                return true;
            }

            switch (message)
            {
                case Hello hello when p.Stage == Stage.AwaitHello:
                    // E30.c (developer 2026-12-17): the game version may differ; the protocol and the simulation version must match
                    // to play or watch fully. E30.g: another one at or above the floor is welcomed floor-only (offered the update).
                    bool other = hello.Protocol != Hello.CurrentProtocol || hello.SimulationVersion != SimulationVersion.Current;
                    if (other && (hello.Protocol < Hello.FloorProtocol || FloorOnlyRoom == null))
                    {
                        Reject(peer, p, CloseReason.VersionMismatch, $"server {_gameVersion} p{Hello.CurrentProtocol} s{SimulationVersion.Current}");
                        Failed?.Invoke(peer, $"protocol {hello.Protocol}, simulation {hello.SimulationVersion?.ToString() ?? "-"}, version {hello.GameVersion}");
                        break;
                    }

                    if (Admission?.Invoke(hello.PlayerName, _transport.Address(peer) ?? "?") is CloseReason refused)
                    {
                        Reject(peer, p, refused, "not admitted");
                        break;
                    }

                    p.Name = hello.PlayerName;
                    p.Wish = hello.Role ?? HelloRole.Play;
                    p.GameVersion = hello.GameVersion;
                    p.FloorOnly = other;
                    p.Platform = hello.Platform;
                    var reports = hello.Tail.Get(Hello.ReportsField);
                    p.AcceptsReports = reports != null && reports.Length == 1 && reports[0] == 1;
                    p.Protocol = hello.Protocol;
                    p.Simulation = hello.SimulationVersion;
                    if (!other && _transport is MednafenTransport relay && hello.Tail.Get(Hello.MednafenField) is byte[] candidate)
                        relay.OfferSuccession(peer, candidate);
                    p.ServerNonce = new byte[Challenge.NonceSize];
                    _random(p.ServerNonce);
                    p.Stage = Stage.AwaitAuth;
                    Send(peer, new Challenge(p.ServerNonce, RoomId));
                    break;

                case Auth auth when p.Stage == Stage.AwaitAuth:
                    Authenticate(peer, p, auth);
                    break;

                default:
                    Drop(peer, $"unexpected {message.Type}");
                    break;
            }

            return true;
        }

        public void OnDisconnected(int peer)
        {
            _peers.Remove(peer);
            _done.Remove(peer);
        }

        /// <summary>Drops peers past their deadline.</summary>
        public void Tick()
        {
            long now = _clock();
            var late = new List<int>();
            foreach (KeyValuePair<int, Pending> e in _peers)
                if (now >= e.Value.Deadline) late.Add(e.Key);
            foreach (int peer in late)
            {
                bool closing = _peers[peer].Stage == Stage.Closing;
                _peers.Remove(peer);
                _transport.Disconnect(peer);
                if (!closing) Failed?.Invoke(peer, "timeout");
            }
        }

        private void Authenticate(int peer, Pending p, Auth auth)
        {
            string address = _transport.Address(peer) ?? "?";
            long now = _clock();
            if (Limiter.Blocked(address, now))
            {
                Reject(peer, p, CloseReason.BadKey, "too many tries");          // without checking the proof
                return;
            }

            var direct = _transport as LiteNetTransport;
            RoomKey key = direct?.Ticket(peer) ?? _key;
            bool invited = key.TicketId != null, watch = false;
            if (invited && direct?.Invitations?.Redeem(key, false, out watch) != true)
            {
                Reject(peer, p, CloseReason.BadKey, "expired invitation");
                return;
            }
            if (watch) p.Wish = HelloRole.Watch;
            byte[] expected = key.ClientProof(p.ServerNonce, auth.ClientNonce, p.Name);
            if (!RoomKey.Same(expected, auth.Proof))
            {
                Limiter.Fail(address, now);
                Reject(peer, p, CloseReason.BadKey, "bad key");
                return;
            }

            HelloRole role = p.Wish;
            if (p.FloorOnly)
            {
                if (FloorOnlyRoom?.Invoke() != true)
                {
                    Reject(peer, p, CloseReason.Full, "room full");
                    return;
                }

                role = HelloRole.Watch;
            }
            else if (AssignRole != null)
            {
                if (!(AssignRole(p.Wish) is HelloRole given))
                {
                    Reject(peer, p, CloseReason.Full, "room full");
                    return;
                }

                role = given;
            }

            int playerId = FreePlayerId();
            if (playerId == 0 || (watch && role != HelloRole.Watch))
            {
                Reject(peer, p, CloseReason.Full, "room full");
                return;
            }

            if (invited && direct?.Invitations?.Redeem(key, true, out watch) != true)
            {
                Reject(peer, p, CloseReason.BadKey, "expired invitation");
                return;
            }
            var token = new byte[Welcome.TokenSize];
            _random(token);
            _peers.Remove(peer);
            var welcomed = new AuthenticatedPeer(peer, (byte)playerId, p.Name, token, role, p.GameVersion, p.FloorOnly, p.Platform,
                p.Protocol, p.Simulation);
            welcomed.Invited = invited;
            welcomed.WatchOnly = watch;
            welcomed.AcceptsReports = p.AcceptsReports;
            _done[peer] = welcomed;
            Send(peer, new Welcome(playerId, key.ServerProof(auth.ClientNonce, p.ServerNonce), token));
            Authenticated?.Invoke(welcomed);
        }

        private int FreePlayerId()
        {
            var used = new bool[Welcome.MaxPlayerId + 1];
            foreach (AuthenticatedPeer a in _done.Values) used[a.PlayerId] = true;
            for (int id = 1; id <= (AssignRole != null ? Welcome.MaxPlayerId : MaxPlayers); id++)   // E30.c: roles count, ids go to 64
                if (!used[id] && Reserved?.Invoke(id) != true) return id;
            return 0;
        }

        private void Reject(int peer, Pending p, CloseReason reason, string text)
        {
            Send(peer, new Reject(reason, text));
            p.Stage = Stage.Closing;
            p.Deadline = _clock() + LingerMs;
            Failed?.Invoke(peer, $"{reason}: {text}");
        }

        private void Drop(int peer, string why)
        {
            _peers.Remove(peer);
            _transport.Disconnect(peer);
            Failed?.Invoke(peer, why);
        }

        private void Send(int peer, Message message) => _transport.Send(peer, message.Channel, MessageCodec.ToBytes(message));

        private static void Fill(byte[] bytes)
        {
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
        }
    }
}
