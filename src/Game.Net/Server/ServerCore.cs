using Kunio.Game.Core;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Lobbies;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Resync;
using Kunio.Game.Net.Server.Admin;
using Kunio.Game.Net.Server.Health;
using Kunio.Game.Net.Server.Sessions;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Kunio.Game.Net.Update;

namespace Kunio.Game.Net.Server
{
    /// <summary>
    /// The authoritative server of NETPLAY.md (E5.f), the same class for the dedicated server (E5.l) and the host inside a client (E5.m):
    /// the handshake (§4), the lobby (§5), and during a match the input arbiter (§6):
    /// <list type="bullet">
    /// <item>Step k is due at the <see cref="StepClock"/> time; at due(k) + <see cref="GraceFrames"/> frames it is confirmed whatever has
    /// arrived: a human whose input for k is missing gets their last confirmed byte (the server never waits). It is confirmed earlier,
    /// as soon as every active human holding a number has sent its input for k (E25.m), at most <see cref="EarlySteps"/> steps ahead of
    /// the deadline; Ping still reports the deadline's step (<see cref="DeadlineStep"/>), the clients' lead follows the deadline.</item>
    /// <item>Pending commands (§8) are applied before the step and travel with it; the match steps; every peer gets Confirmed with the
    /// last <see cref="Confirmed.MaxSteps"/> steps; after every <see cref="HashInterval"/>-th step (k = 19, 39, ...) the hash of the state
    /// after step k joins every Confirmed that still carries k.</item>
    /// <item>A held half break stops the steps; the captains edit their line-ups (MenuEdit 5) and send CommandRequest EndBreak when
    /// ready; when all present captains are ready (or after <see cref="ServerOptions.BreakLimitMs"/>, if set; by default the break waits
    /// as long as needed, developer 2026-12-09) the next step carries EndBreak with the lobby's line-ups and the clock is re-based to
    /// that moment.</item>
    /// <item>Health (E5.p, §10): each human number gets a <see cref="PlayerHealth"/>; a human who stops being active has its position
    /// handed to the AI (SetController, or neutral input in a classic line-up) and gets it back when active again, as soon as the
    /// match allows a human to take a position (a pause or a break: developer 2026-11-27).</item>
    /// </list>
    /// The owner calls <see cref="Tick"/> often (every few milliseconds); everything happens on that thread.
    /// </summary>
    public sealed class ServerCore : IDisposable
    {
        /// <summary>The deadline grace D of §6: one match step (3 frames, 49.92 ms).</summary>
        public const int GraceFrames = 3;

        /// <summary>How far confirmations may run ahead of the deadline when every input is in (E25.m).</summary>
        public const int EarlySteps = 3;

        /// <summary>The newest Confirmed goes out once more this long after it, when no newer one went out (E25.o): a lost one costs half
        /// a step, not a whole one.</summary>
        public const int ResendMs = 25;

        public const int HashInterval = 20;

        /// <summary>Inputs are kept for steps up to this far ahead of the next confirmed step; later ones are dropped.</summary>
        public const int InputWindow = 64;

        /// <summary>At most this many steps per <see cref="Tick"/> (a stalled server catches up over several ticks).</summary>
        public const int MaxStepsPerTick = 64;

        private const int Humans = LobbyState.Humans;

        private readonly ITransport _transport;
        private readonly ServerOptions _options;
        private readonly ServerHandshake _handshake;
        private readonly Action<byte[]> _random;
        private readonly (ushort Value, long At)[] _pings = new (ushort, long)[Welcome.MaxPlayerId];
        private long _nextPings;
        private readonly Dictionary<int, int> _playerOfPeer = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _peerOfPlayer = new Dictionary<int, int>();
        private readonly List<KeyValuePair<int, long>> _closing = new List<KeyValuePair<int, long>>();
        private int _sentRevision = -1;
        private bool _playersChanged;
        private readonly AttemptLimiter _chat = new AttemptLimiter(5, 3000);
        private readonly AttemptLimiter _previews = new AttemptLimiter(30, 1000);

        // The running match.
        private readonly byte[,] _inputs = new byte[Humans, InputWindow];
        private readonly int[,] _inputStep = new int[Humans, InputWindow];
        private readonly int[,] _predicted = new int[Humans, InputWindow];          // steps confirmed with the prediction
        private readonly byte[] _last = new byte[Humans];
        private readonly List<ConfirmedStep> _history = new List<ConfirmedStep>();
        private readonly Queue<Command> _pending = new Queue<Command>();
        private readonly bool[] _breakReady = new bool[2];
        private readonly sbyte[] _votes = new sbyte[Humans];                       // held break: −1 none, 0 go on, 1 wait (E5.q)
        private long _goneSince = -1;                                              // no human of the match connected since (E5.q)
        private StepClock? _clock;
        private byte[]? _resend;                                                   // the newest Confirmed, until sent again (E25.o)
        private long _resendAt;
        private readonly long[] _deadline = new long[InputWindow];                 // due + D of the confirmed steps, by step (E25.m)
        private readonly int[] _deadlineStep = new int[InputWindow];
        private StepHash? _lastHash;
        private long _breakSince = -1;
        private readonly PlayerHealth?[] _health = new PlayerHealth?[Humans];
        private readonly int[] _taken = new int[Humans];                           // the object handed to the AI, −1 none
        private readonly PlayerSessions _sessions = new PlayerSessions();
        private Start? _start;                                                     // the running match's, for a reconnect
        private readonly HashSet<int> _watching = new HashSet<int>();              // E30.c: spectators sent this match's Start
        private readonly Dictionary<int, ResyncLimiter> _resyncs = new Dictionary<int, ResyncLimiter>();   // by player id
        private readonly Dictionary<int, long> _joinedAt = new Dictionary<int, long>();                     // by player id (E29.b)
        private bool _endBreakNow;                                                 // the operator ends a held break (E29.d)
        private readonly Dictionary<int, AuthenticatedPeer> _floor = new Dictionary<int, AuthenticatedPeer>();   // E30.g: by peer
        private readonly Dictionary<int, int[]> _offers = new Dictionary<int, int[]>();   // E30.g: peer → store packages it was offered
        private readonly HashSet<int> _transferRefused = new HashSet<int>();       // E30.g: peers whose refused request was logged
        private readonly RoomInfoFeed _roomInfo = new RoomInfoFeed();              // E30.j: RoomInfo to the floor-only peers
        private MatchClock? _finalClock;                                           // E30.j: the last match's score, for the Result phase
        private UpdateStore? _updates;                                             // E30.g: the options' store, or E30.q's late one
        private UpdateTransfer? _transfer;
        private readonly HashSet<int> _chose = new HashSet<int>();                 // E30.q: peers that answered an offer (UpdateChoice)
        private readonly Dictionary<int, AuthenticatedPeer> _notOffered = new Dictionary<int, AuthenticatedPeer>();   // E30.q: by peer

        public ServerCore(ITransport transport, ServerOptions options)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _random = options.Random ?? (b => RandomNumberGenerator.Fill(b));
            if (transport is LiteNetTransport direct) direct.Invitations = new InviteBook(options.Clock);
            _handshake = new ServerHandshake(transport, options.Key, options.GameVersion, options.RoomId, options.Clock, options.Limiter, _random);
            _reports = new MatchReports(options, Send, BroadcastReport, message => Log?.Invoke(message));
            _handshake.Authenticated += OnAuthenticated;
            _handshake.Reserved = _sessions.Reserved;
            _handshake.MaxPlayers = options.MaxPlayers;
            _handshake.Admission = Admit;
            _handshake.Failed += (peer, why) => Log?.Invoke($"peer {peer}: handshake failed: {why}");
            Lobby = new Lobby(options.GameplayHash, options.RoomName, options.Config, Seed)
            {
                Clock = options.Clock,
                ExchangeAtBreak = ExchangeAtBreak,
                Career = options.CareerRom == null ? null : new CoopCareer(options.CareerRom, options.CareerPath),
                KitTable = options.KitTable, MaxPlayers = options.MaxPlayers, MaxSpectators = options.MaxSpectators,
            };
            Lobby.CanPromote = CanPromote;
            _handshake.AssignRole = AssignRole;                                         // E30.c: players and spectators apart
            // E30.g: another protocol (≥ 8) or simulation version is welcomed floor-only, counted with the spectators.
            _handshake.FloorOnlyRoom = () => Lobby.SpectatorCount + _floor.Count < Lobby.MaxSpectators;
            if (options.Updates is { } updates && updates.Packages.Count > 0)
            {
                _updates = updates;
                _transfer = new UpdateTransfer(updates, options.UpdateRate);
            }
            if (options.TeamLooks != null) Lobby.TeamLooks = options.TeamLooks;          // E7.m
            Lobby.Kicked += OnKicked;
            _transport.Connected += _handshake.OnConnected;
            _transport.Received += OnReceived;
            _transport.Disconnected += OnDisconnected;
            if (transport is MednafenTransport relay && relay.Recovery is MednafenRecovery recovery)
                RestoreRoom(recovery);
        }

        public Lobby Lobby { get; }

        /// <summary>The running match, null outside phase Match.</summary>
        public INetMatch? Match { get; private set; }
        private readonly MatchReports _reports;
        private readonly string[] _careerNames = new string[Humans];

        /// <summary>The next step to confirm (the number of confirmed steps of the running match).</summary>
        public int NextStep => _clock?.Step ?? 0;

        /// <summary>Steps confirmed by this server, starting at its takeover step after a migration.</summary>
        public IReadOnlyList<ConfirmedStep> History => _history;

        /// <summary>Input bytes of held human numbers that arrived after their step was confirmed with the prediction (dropped); counts
        /// every number, also those nobody holds, only when a byte comes.</summary>
        public int LateInputs { get; private set; }
        private int _lateAtStart;

        /// <summary>States sent to clients that asked for a resync (§9) in the running (or the last) match.</summary>
        public int Resyncs { get; private set; }

        /// <summary>A line for the server's log.</summary>
        public event Action<string>? Log;

        /// <summary>The hash of the state after a confirmed step was published: the step and the hash.</summary>
        public event Action<int, ulong>? Hashed;

        /// <summary>A match started: the seed and the start state's hash.</summary>
        public event Action<ushort, ulong>? MatchStarted;

        /// <summary>The health of human number <paramref name="number"/> (1-12) in the running match; Active without a match or holder.</summary>
        /// <summary>The players' sessions: tokens and the slots kept for dropped players (E5.k).</summary>
        public PlayerSessions Sessions => _sessions;

        /// <summary>E29.d: new players are refused (Reject(Locked), E29.i); a player whose name has a kept slot may still come
        /// back (Hello has no token: its Reconnect follows the Welcome).</summary>
        public bool Locked { get; private set; }

        /// <summary>E29.d (docs/ADMIN.md §6): the owner's admission check (bans, E29.f), asked on Hello before the lock: the name and the
        /// IP address; a close reason refuses the player.</summary>
        public Func<string, string, CloseReason?>? Admission { get; set; }

        /// <summary>E29.f: a new room key for the next handshakes; connected players stay (one who drops needs the new key).</summary>
        public void ChangeKey(RoomKey key)
        {
            if (_transport is LiteNetTransport direct) direct.Invitations?.Remove(null, all: true);
            _handshake.Key = key;
        }

        /// <summary>The players the handshake admits: ids 1..MaxPlayers.</summary>
        public int MaxPlayers => _handshake.MaxPlayers;

        private CloseReason? Admit(string name, string address)
        {
            if (Admission?.Invoke(name, address) is CloseReason refused) return refused;
            if (!Locked) return null;
            foreach (PlayerSession s in _sessions.All)
                if (s.Dropped && s.KeptNumber != 0 && s.Name == name) return null;
            return CloseReason.Locked;
        }

        /// <summary>The room was closed: everybody left a match for 5 minutes (§10, E5.q). The owner may stop the server.</summary>
        public bool Closed { get; private set; }

        /// <summary>Raised once when <see cref="Closed"/> becomes true.</summary>
        public event Action? RoomClosed;

        /// <summary>True while team <paramref name="team"/> (0/1) holds a held break for its absent humans (§10, E5.q).</summary>
        public bool TeamWaits(int team) => _breakSince >= 0 && Waits(team);

        public HealthState HealthOf(int number) =>
            Match != null && number >= 1 && number <= Humans && _health[number - 1] is PlayerHealth h ? h.State : HealthState.Active;

        /// <summary>Polls the transport and runs everything that is due.</summary>
        public void Tick()
        {
            _transport.Poll();
            _handshake.Tick();
            long now = _options.Clock();
            Lobby.ExpireOffer(now);
            Lobby.ExpireReturn(now);
            for (int i = _closing.Count - 1; i >= 0; i--)
            {
                if (now < _closing[i].Value) continue;
                _transport.Disconnect(_closing[i].Key);
                _closing.RemoveAt(i);
            }

            if (_recovering && !ResumeRoom(now)) { Flush(); return; }
            if (Match != null) Run(now);
            ExpireSessions(now);
            Flush();
            if (!Closed && now >= _nextPings) SendPlayerPings(now);
            _transfer?.Pump(now, Match != null, OfferIndex, (peer, chunk) => Send(peer, chunk));   // E30.g, after the match's sends
            if (!Closed) _roomInfo.Pump(now, RoomInfoNow, (peer, info) => Send(peer, info));          // E30.j
        }

        /// <summary>E30.g: the peers welcomed floor-only (another protocol or simulation version): they get only frozen-floor messages
        /// (UpdateOffer, PackageChunk, ServerNotice, Leave, RoomInfo).</summary>
        public int FloorOnlyCount => _floor.Count;

        /// <summary>E30.j: RoomInfo messages sent to floor-only peers so far.</summary>
        public int RoomInfoSent => _roomInfo.Sent;

        /// <summary>E30.j (docs/UPDATES.md §5): the room as an info spectator sees it: name, phase, the server's game version, the
        /// spectators (the lobby's and the floor-only peers), why the room waits; from the locker room on the teams; in a match the score,
        /// the half's clock and the half (<see cref="INetMatch.Clock"/>; omitted when the match has none), in the result the last score;
        /// the people with side and flags.</summary>
        public RoomInfoRecord RoomInfoNow()
        {
            LobbyDraft draft = Lobby.State.Draft;
            LobbyPhase phase = Lobby.Phase;
            var r = new RoomInfoRecord
            {
                RoomName = RoomInfoRecord.Fit(Lobby.RoomName),
                Phase = phase,
                GameVersion = RoomInfoRecord.Fit(_options.GameVersion),
                Spectators = Math.Min(255, Lobby.SpectatorCount + _floor.Count),
                Waiting = phase switch
                {
                    LobbyPhase.TeamSelect => WaitingReason.TeamSelect,
                    LobbyPhase.Tactics => WaitingReason.LockerRoom,
                    LobbyPhase.Match when Match != null && (_breakSince >= 0 || Match.HeldBreak) => WaitingReason.Break,
                    LobbyPhase.Match when Match != null && _history.Count == 0 => WaitingReason.Start,
                    _ => WaitingReason.None,
                },
            };
            if (phase == LobbyPhase.Tactics || phase == LobbyPhase.Match || phase == LobbyPhase.Result)
            {
                var names = new string[2];
                var numbers = new int[2];
                for (int t = 0; t < 2; t++)
                {
                    int look = Lobby.Series.Pick(t) >= 0 ? Lobby.Series.Pick(t) : Lobby.Config.Team(t);
                    int registry = Lobby.ModTeam(t) >= 0 ? Lobby.ModTeam(t) : look;
                    numbers[t] = registry >= 0 && registry < RoomInfoRecord.NoTeam ? registry : RoomInfoRecord.NoTeam;
                    string? name = _options.TeamName?.Invoke(registry);
                    names[t] = RoomInfoRecord.Fit(name ?? (look >= 0 && look < RoomInfoFeed.ClassicTeamNames.Count ? RoomInfoFeed.ClassicTeamNames[look] : ""));
                }

                r.TeamNames = names;
                r.Teams = numbers;
            }

            MatchClock? clock = Match?.Clock;
            if (clock is MatchClock c)
            {
                r.Score = new[] { Math.Min(255, c.Score0), Math.Min(255, c.Score1) };
                r.ClockSeconds = Math.Max(0, Math.Min(ushort.MaxValue, c.Seconds));
                r.Half = Math.Max(0, Math.Min(255, c.Half));
            }
            else if (phase == LobbyPhase.Result && _finalClock is MatchClock last)
                r.Score = new[] { Math.Min(255, last.Score0), Math.Min(255, last.Score1) };

            var people = new List<RoomInfoPlayer>();
            foreach (int id in Lobby.PlayerIds)
            {
                if (people.Count == 255) break;
                int side = draft.Place(id).Side;
                byte at = Lobby.IsSpectator(id) ? RoomInfoPlayer.SpectatorSide : side >= 0 ? (byte)side : RoomInfoPlayer.ListSide;
                int flags = (id == draft.Captain(0) || id == draft.Captain(1) ? RoomInfoPlayer.CaptainFlag : 0)
                    | (id == Lobby.Host ? RoomInfoPlayer.HostFlag : 0) | (Lobby.HumanNumberOf(id) != 0 ? RoomInfoPlayer.PlaysFlag : 0);
                people.Add(new RoomInfoPlayer(at, (byte)flags, RoomInfoRecord.Fit(Lobby.NameOf(id))));
            }

            foreach (PlayerSession kept in _sessions.All)                               // dropped, slot kept (§10)
            {
                if (!kept.Dropped || people.Count == 255) continue;
                int side = draft.Place(kept.PlayerId).Side;
                int flags = RoomInfoPlayer.DroppedFlag | (kept.KeptNumber != 0 ? RoomInfoPlayer.PlaysFlag : 0);
                people.Add(new RoomInfoPlayer(side >= 0 ? (byte)side : RoomInfoPlayer.ListSide, (byte)flags, RoomInfoRecord.Fit(kept.Name)));
            }

            r.Players = people;
            return r;
        }

        /// <summary>E30.g: package bytes sent so far (all peers).</summary>
        public long UpdateBytesSent => _transfer?.Sent ?? 0;

        /// <summary>A server command (§8: ReleasePause, SetController on a disconnect, ...) for the next confirmed step. It is checked
        /// against the match again when the step is confirmed and dropped if it no longer applies.</summary>
        public bool Schedule(Command command, out string reason)
        {
            if (command is null) throw new ArgumentNullException(nameof(command));
            reason = Match == null ? "no match" : Match.Check(command);
            if (reason.Length > 0) return false;
            _pending.Enqueue(command);
            return true;
        }

        /// <summary>Closes the room as "everybody gone" does (E5.q): Leave(ServerShutdown) to every player, <see cref="Closed"/>, then
        /// <see cref="RoomClosed"/>; later joiners are told the same. Keep calling <see cref="Tick"/> for
        /// <see cref="ServerHandshake.LingerMs"/> so the reliable Leave goes out before the connections close. E5.l: the dedicated
        /// server's stop (SIGTERM, Ctrl+C). A second call does nothing.</summary>
        public void Shutdown()
        {
            if (Closed) return;
            Log?.Invoke("server shutting down");
            if (Match != null) { _reports.End(); Match = null; _breakSince = -1; _goneSince = -1; Lobby.AbandonMatch(); }
            Close();
        }

        /// <summary>E29.i: a ServerNotice to every authenticated peer (players, list, spectators); logged without the text's length
        /// limit check (the message checks it).</summary>
        public void Notice(NoticeKind kind, int seconds, string text)
        {
            var notice = new ServerNotice(kind, seconds, text);
            Log?.Invoke(kind == NoticeKind.Info ? $"notice: {text}" : $"notice: {kind.ToString().ToLowerInvariant()} {seconds} s");
            Broadcast(notice);
            foreach (int peer in _floor.Keys) Send(peer, notice);                       // E30.g: ServerNotice is on the floor
        }

        public void Dispose()
        {
            _reports.End();
            _transport.Connected -= _handshake.OnConnected;
            _transport.Received -= OnReceived;
            _transport.Disconnected -= OnDisconnected;
        }

        private void OnAuthenticated(AuthenticatedPeer p)
        {
            if (Closed)
            {
                Send(p.Peer, new Leave(CloseReason.ServerShutdown));
                _closing.Add(new KeyValuePair<int, long>(p.Peer, _options.Clock() + ServerHandshake.LingerMs));
                return;
            }

            if (p.FloorOnly)
            {
                // E30.g (docs/UPDATES.md §1, §2): not in the lobby; it hears only frozen-floor messages.
                _floor[p.Peer] = p;
                Log?.Invoke($"peer {p.Peer} ({p.Name}) joined floor-only: protocol {p.Protocol}, simulation "
                    + $"{p.SimulationVersion?.ToString() ?? "-"}, game version {p.GameVersion}, platform {p.Platform ?? "-"}");
                Offer(p, canWatchFully: false);
                _roomInfo.Add(p.Peer);                                                  // E30.j: the room's info from the next Tick
                return;
            }

            _playerOfPeer[p.Peer] = p.PlayerId;
            if (p.AcceptsReports) _reports.Joined(p.Peer, Lobby.Series.Games);
            _pings[p.PlayerId - 1] = default;
            _peerOfPlayer[p.PlayerId] = p.Peer;
            _sessions.Add(p);
            Lobby.Join(p.PlayerId, p.Name, spectator: p.Role == HelloRole.Watch);
            if (_transport is MednafenTransport room && room.IsLocalHost(p.Peer))
            {
                room.LocalAdmitted = true;
                if (Lobby.Host != p.PlayerId) Lobby.SetHost(p.PlayerId);
            }
            _joinedAt[p.PlayerId] = _options.Clock();
            _playersChanged = true;
            _sentRevision = -1;                                                         // the new player needs the state
            if (_options.Mods is { } mods && mods.List.Mods.Count > 0) Send(p.Peer, mods.List);   // E7.w: what a client may download
            string role = p.Role == HelloRole.Watch ? " as a spectator" : "";
            string version = p.GameVersion != _options.GameVersion ? $", game version {p.GameVersion}" : "";
            Log?.Invoke($"player {p.PlayerId} ({p.Name}) joined{role}{version}");
            // E30.g: another game version plays (developer 2026-12-17) and is offered the server's packages, when it has any.
            if (p.GameVersion != _options.GameVersion)
            {
                if (_updates != null) Offer(p, canWatchFully: true);
                else _notOffered[p.Peer] = p;                                           // E30.q: offered if a store comes later
            }
        }

        /// <summary>E30.q (docs/UPDATES.md §4): the packages, given after the room opened (a listen server deflates its own install
        /// in the background). Call it on the thread that ticks this core (<see cref="ServerThread.SetUpdates"/>). Every connected
        /// peer that would have been offered them at its handshake and has not answered an offer yet gets the UpdateOffer now: the
        /// floor-only peers (they had an empty one) and the players of another game version; new peers as with
        /// <see cref="ServerOptions.Updates"/>. Once: a core that has packages keeps them. The owner disposes the store.</summary>
        public void SetUpdates(UpdateStore store)
        {
            if (store is null) throw new ArgumentNullException(nameof(store));
            if (_updates != null) throw new InvalidOperationException("The room already offers packages.");
            if (store.Packages.Count == 0) { Log?.Invoke("update: the late store has no packages: nothing offered"); return; }
            _updates = store;
            _transfer = new UpdateTransfer(store, _options.UpdateRate);
            int offered = 0;
            foreach (AuthenticatedPeer p in new List<AuthenticatedPeer>(_floor.Values))
                if (!_chose.Contains(p.Peer)) { Offer(p, canWatchFully: false); offered++; }
            foreach (AuthenticatedPeer p in new List<AuthenticatedPeer>(_notOffered.Values)) { Offer(p, canWatchFully: true); offered++; }
            _notOffered.Clear();
            Log?.Invoke($"update: {store.Packages.Count} packages ready: offered to {offered} waiting peers");
        }

        // E30.g (docs/UPDATES.md §3, §4): the packages for the client's platform (the client and the editor for every platform: they
        // are windows-x64 only today; a server package only for its own platform), remembered for its PackageRequests.
        private void Offer(AuthenticatedPeer p, bool canWatchFully)
        {
            var indices = new List<int>();
            var offers = new List<PackageOffer>();
            if (_updates is { } store)
                for (int i = 0; i < store.Packages.Count; i++)
                {
                    UpdatePackage package = store.Packages[i];
                    bool server = package.Name.StartsWith("server", StringComparison.Ordinal);
                    if (server && package.Platform != p.Platform) continue;
                    indices.Add(i);
                    offers.Add(package.Offer());
                }

            _offers[p.Peer] = indices.ToArray();
            Send(p.Peer, new UpdateOffer(_options.GameVersion, Hello.CurrentProtocol, Kunio.Game.Core.SimulationVersion.Current, offers, canWatchFully));
            var names = new List<string>();
            foreach (PackageOffer o in offers) names.Add(o.Name);
            Log?.Invoke($"peer {p.Peer} ({p.Name}): update offered: {(names.Count == 0 ? "no packages" : string.Join(", ", names))}");
        }

        private int OfferIndex(int peer, int package) => _offers.TryGetValue(peer, out int[]? offer) ? Array.IndexOf(offer, package) : -1;

        // E30.g: a choice is logged (0 declines: the peer keeps its role; a floor-only one stays floor-only, an info spectator with
        // E30.j); the downloads themselves are the PackageRequests (any package of the offer).
        private void OnUpdateChoice(int peer, string who, UpdateChoice choice)
        {
            if (!_offers.TryGetValue(peer, out int[]? offer)) { Log?.Invoke($"{who}: UpdateChoice without an offer"); return; }
            _chose.Add(peer);                                                           // E30.q: a late store does not ask it again
            if (choice.Declined)
            {
                Log?.Invoke($"{who} declines the update: " + (_floor.ContainsKey(peer) ? "stays floor-only" : "keeps its role"));
                return;
            }

            var names = new List<string>();
            for (int i = 0; i < 8; i++)
                if ((choice.Mask >> i & 1) != 0) names.Add(i < offer.Length ? _updates!.Packages[offer[i]].Name : $"#{i}?");
            Log?.Invoke($"{who} takes the update: {string.Join(", ", names)}");
        }

        private void OnPackageRequest(int peer, string who, PackageRequest request)
        {
            string? refused = !_offers.TryGetValue(peer, out int[]? offer) || request.Package >= offer.Length || _transfer == null
                ? "package not offered"
                : _transfer.Request(peer, offer[request.Package], request.File, request.Offset);
            if (refused != null && _transferRefused.Add(peer)) Log?.Invoke($"{who}: PackageRequest refused: {refused} (logged once)");
        }

        // E30.g: a floor-only peer: only the floor's client messages are read (a newer client's others cannot be decoded here).
        private void OnFloorReceived(int peer, ReadOnlySpan<byte> data)
        {
            AuthenticatedPeer p = _floor[peer];
            string who = $"peer {peer} ({p.Name})";
            Message message;
            try
            {
                message = MessageCodec.Read(data);
            }
            catch (FormatException)
            {
                return;                                                             // a newer client's message: not for this server
            }

            switch (message)
            {
                case UpdateChoice choice:
                    OnUpdateChoice(peer, who, choice);
                    break;
                case PackageRequest request:
                    OnPackageRequest(peer, who, request);
                    break;
                case Leave _:
                    _transport.Disconnect(peer);
                    Log?.Invoke($"{who} quit");
                    break;
            }
        }

        // E30.c (docs/UPDATES.md §5): the wished role, else the other one, else full (Reject(Full)). Players count the kept slots of
        // dropped players (they come back as players).
        private bool HasPlayerCapacity()
        {
            int occupied = Lobby.PlayerCount;
            foreach (PlayerSession session in _sessions.All) if (session.Dropped) occupied++;
            return occupied < Lobby.MaxPlayers;
        }

        private bool CanPromote(int guest) =>
            _peerOfPlayer.TryGetValue(guest, out int peer) &&
            _handshake.Peers.TryGetValue(peer, out var participant) && !participant.WatchOnly && HasPlayerCapacity();

        // Do this on the very step that carries the command. During a held break
        // this is the first step to resume, before the queued EndBreak.
        private void AdmitSpectator(INetMatch match, List<Command> applied)
        {
            if (!match.Changeable || !(Lobby.State.Invitation is { Accepted: true } seat)) return;
            int side = seat.Team ^ Lobby.Config.HostTeam;
            int obj = side + 2 * seat.Position;
            int number = TeamLineup.HumanNumber(seat.Team, Lobby.Config.Humans(seat.Team));
            Command command = MatchCommands.SetController(side, seat.Position, number);
            foreach (Command other in _pending)
                if (other.Id == CommandId.SwapPositions || other.Id == CommandId.SetController) return;
            if (!_watching.Contains(seat.Guest) || !CanPromote(seat.Guest) || match.HumanAt(obj) > 0 || Array.IndexOf(_taken, obj) >= 0 ||
                Lobby.HolderOf(number) != 0 || match.Check(command).Length != 0)
            {
                Lobby.FinishInvitation(false);
                return;
            }

            match.Apply(command);
            applied.Add(command);
            Lobby.FinishInvitation(true);
            _reports.SetName(number, Lobby.NameOf(seat.Guest));
            _health[number - 1] = new PlayerHealth(_options.Clock());
            _taken[number - 1] = -1;
            _playersChanged = true;
            Log?.Invoke($"player {seat.Guest} accepted a position, human {number} on object {obj}");
        }

        private HelloRole? AssignRole(HelloRole wish)
        {
            bool players = HasPlayerCapacity(), spectators = Lobby.SpectatorCount + _floor.Count < Lobby.MaxSpectators;
            if (wish == HelloRole.Watch) return spectators ? HelloRole.Watch : players ? HelloRole.Play : (HelloRole?)null;
            return players ? HelloRole.Play : spectators ? HelloRole.Watch : (HelloRole?)null;
        }

        // E30.c: a spectator joining a running match gets the match's Start and the State before the next step, then Confirmed (as a
        // reconnect, E5.k), once its game data is the room's (after PeerInfo, so mods are loaded first).
        private void SendMatchToSpectator(int peer, int player)
        {
            if (_recovering || Match == null || _start == null || !Lobby.IsSpectator(player) || !Lobby.Matches(player) || !_watching.Add(player)) return;
            Flush();
            Send(peer, _start);
            Send(peer, new State(NextStep, Match.SaveState()));
            Log?.Invoke($"player {player} ({Lobby.NameOf(player)}) watches the match from step {NextStep}");
        }

        private void OnDisconnected(int peer, string reason)
        {
            _handshake.OnDisconnected(peer);
            _transfer?.Remove(peer);                                                    // E30.g
            _offers.Remove(peer);
            _transferRefused.Remove(peer);
            _chose.Remove(peer);                                                        // E30.q
            _notOffered.Remove(peer);
            if (_floor.Remove(peer, out AuthenticatedPeer? floor))
            {
                _roomInfo.Remove(peer);                                                 // E30.j
                Log?.Invoke($"peer {peer} ({floor.Name}) left (floor-only): {reason}");
                return;
            }

            if (!_playerOfPeer.TryGetValue(peer, out int player)) return;
            Remove(peer, player);
            Log?.Invoke($"player {player} left: {reason}");
        }

        // A player leaves the room: one who drops holding a number in a match or result keeps it 5 minutes (§10); one who quits
        // frees it at once.
        private void Remove(int peer, int player, bool quit = false)
        {
            if (HealthFor(player) is PlayerHealth health) health.Drop();
            _watching.Remove(player);
            int number = Lobby.HumanNumberOf(player);
            bool keep = !quit && number != 0 && (Lobby.Phase == LobbyPhase.Match || Lobby.Phase == LobbyPhase.Result);
            _sessions.Drop(player, keep ? number : 0, _options.Clock());
            _reports.Left(peer);
            _playerOfPeer.Remove(peer);
            _peerOfPlayer.Remove(player);
            _joinedAt.Remove(player);
            Lobby.Leave(player);
            _playersChanged = true;
        }

        /// <summary>The room as the admin API shows it (docs/ADMIN.md §4, E29.b): immutable, built here on the loop thread.</summary>
        public RoomSnapshot AdminSnapshot()
        {
            long now = _options.Clock();
            LobbyState state = Lobby.State;
            LobbyDraft draft = state.Draft;
            var players = new List<PlayerSnapshot>();
            foreach (int id in Lobby.PlayerIds)
            {
                int number = Lobby.HumanNumberOf(id);
                (int side, int position) = draft.Place(id);
                PlayerRole role = number != 0 ? PlayerRole.Player
                    : Lobby.Phase == LobbyPhase.Room && Contains(draft.List, id) ? PlayerRole.List : PlayerRole.Spectator;
                PlayerHealth? health = HealthFor(id);
                HealthState h = health?.State ?? HealthState.Active;
                bool waiting = health != null && h == HealthState.Active && _taken[number - 1] >= 0;
                int peer = _peerOfPlayer.TryGetValue(id, out int pr) ? pr : -1;
                players.Add(new PlayerSnapshot(id, Lobby.NameOf(id), peer >= 0 ? _transport.Address(peer) : null,
                    _joinedAt.TryGetValue(id, out long joined) ? joined : -1, number, side, position,
                    id == draft.Captain(0) || id == draft.Captain(1), id == Lobby.Host, role, h, waiting,
                    peer >= 0 ? _transport.RoundTripMs(peer) : -1, Lobby.Matches(id), -1));
            }

            foreach (PlayerSession kept in _sessions.All)
                if (kept.Dropped)
                    players.Add(new PlayerSnapshot(kept.PlayerId, kept.Name, null, -1, kept.KeptNumber, -1, -1, false, false,
                        kept.KeptNumber != 0 ? PlayerRole.Player : PlayerRole.Spectator, HealthState.Disconnected, false, -1, false,
                        kept.DroppedAt + PlayerSessions.KeptMs));
            players.Sort((a, b) => a.Id.CompareTo(b.Id));

            MatchSnapshot? match = Match is INetMatch m
                ? new MatchSnapshot(NextStep, m.Changeable && !m.HeldBreak, m.HeldBreak, TeamWaits(0), TeamWaits(1), m.Clock, LateInputs, Resyncs)
                : null;
            Core.Flow.MatchConfig config = Lobby.Config;
            Core.Flow.Series series = Lobby.Series;
            return new RoomSnapshot(now, _options.RoomId, Lobby.RoomName, Lobby.Phase, Lobby.Revision, Lobby.Host, MaxPlayers, Locked, config,
                new TeamSnapshot(config.Team(0), draft.Captain(0), draft.Ready(0), Lobby.Pick(0)),
                new TeamSnapshot(config.Team(1), draft.Captain(1), draft.Ready(1), Lobby.Pick(1)),
                series.Games, series.Wins(0), series.Wins(1), players.ToArray(), match);
        }

        /// <summary>Applies an operator's action (docs/ADMIN.md §5, E29.c) with host authority; empty when applied, else why not
        /// (nothing changes). Every applied action is logged as an <c>admin:</c> line.</summary>
        public string Admin(AdminAction action)
        {
            if (action is null) throw new ArgumentNullException(nameof(action));
            int id = action.Target;
            string why;
            switch (action.Kind)
            {
                case AdminActionKind.Kick:
                {
                    PlayerHealth? health = HealthFor(id);
                    if (!Lobby.Kick(id, out why)) break;                               // OnKicked: Leave(Kicked), the session forgotten
                    health?.Drop();                                                     // in a match the AI plays the position
                    break;
                }

                case AdminActionKind.SetHost:
                    why = Lobby.HasPlayer(id) ? "" : "no such player";
                    if (why.Length == 0) Lobby.SetHost(id);
                    break;

                case AdminActionKind.SetCaptain:
                    Lobby.MakeCaptain(id, action.Side, out why);
                    break;

                case AdminActionKind.ToList:
                {
                    PlayerHealth? health = HealthFor(id);
                    if (!Lobby.ToList(id, out why)) break;
                    health?.Drop();                                                     // as a quit: the AI plays, the player watches
                    _playersChanged = true;
                    break;
                }

                case AdminActionKind.FreeSlot:
                {
                    bool kept = Lobby.Phase == LobbyPhase.Match || Lobby.Phase == LobbyPhase.Result;
                    why = kept ? "no kept slot" : "no match or result";
                    PlayerSession? slot = null;
                    foreach (PlayerSession s in _sessions.All)
                        if (kept && s.Dropped && s.KeptNumber == id) slot = s;
                    if (slot == null) break;
                    _sessions.Forget(slot.PlayerId);                                    // its reconnect token is unknown now
                    _playersChanged = true;
                    why = "";

                    break;
                }

                case AdminActionKind.Settings:
                    Lobby.ChangeSettings(action.Settings!, out why);
                    break;

                case AdminActionKind.ResetDraft:
                    Lobby.RestartDraft(out why);
                    break;

                case AdminActionKind.ForceStart:
                    if (Lobby.CanForceStart(out why)) why = StartWith(() => Lobby.ForceStart(out string w) ? "" : w);
                    break;

                case AdminActionKind.AbortMatch:
                    why = Match == null ? "no match" : "";
                    if (why.Length > 0) break;
                    DiscardMatch();
                    Lobby.AbandonMatch();
                    break;

                case AdminActionKind.NextGame:
                    Lobby.NextGame(id == 1, out why);
                    break;

                case AdminActionKind.ReleasePause:
                    Schedule(MatchCommands.ReleasePause(), out why);
                    break;

                case AdminActionKind.EndBreak:
                    why = Match == null ? "no match" : !Match.HeldBreak || _breakSince < 0 ? "no held break" : "";
                    if (why.Length == 0) _endBreakNow = true;
                    break;

                case AdminActionKind.Rename:
                    Lobby.Rename(action.Reason, out why);
                    break;

                case AdminActionKind.Lock:
                    Locked = id == 1;
                    why = "";
                    break;

                case AdminActionKind.MaxPlayers:
                    why = id < 1 || id > Welcome.MaxPlayers ? $"1-{Welcome.MaxPlayers}" : "";
                    if (why.Length == 0) _handshake.MaxPlayers = Lobby.MaxPlayers = id;
                    break;

                default:
                    why = "unknown action";
                    break;
            }

            if (why.Length == 0) Log?.Invoke($"admin: {action}");
            return why;
        }

        private static bool Contains(IReadOnlyList<byte> list, int id)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == id) return true;
            return false;
        }

        // §10: the dropped slots end after 5 minutes, and all of them when the room leaves Match and Result.
        private void ExpireSessions(long now)
        {
            bool all = Lobby.Phase != LobbyPhase.Match && Lobby.Phase != LobbyPhase.Result;
            foreach (PlayerSession s in _sessions.Expire(now, all))
            {
                _playersChanged = true;
                Log?.Invoke($"player {s.PlayerId} ({s.Name}): slot of human {s.KeptNumber} freed");
            }
        }

        // §10: a new connection with the token of a dropped (or still connected) player takes its human number back; in a match it
        // gets Start and the server's state, and its position returns in the next pause unless somebody else plays it by then.
        private string OnReconnect(int peer, int player, Reconnect reconnect)
        {
            PlayerSession? old = _sessions.ByToken(reconnect.Token);
            if (old == null || old.PlayerId == player)
            {
                Send(peer, new Reject(CloseReason.NotAllowed, "no slot is kept for this token"));
                return "unknown token";
            }

            if (!old.Dropped)
            {
                if (_peerOfPlayer.TryGetValue(old.PlayerId, out int oldPeer))                 // the old connection is not closed yet
                {
                    Remove(oldPeer, old.PlayerId);
                    _transport.Disconnect(oldPeer);
                }

                old = _sessions.Of(old.PlayerId);
                if (old == null || !old.Dropped)
                {
                    Send(peer, new Reject(CloseReason.NotAllowed, "no slot is kept for this token"));
                    return "the old session held no number";
                }
            }

            int number = old.KeptNumber;
            if (!Lobby.Reclaim(player, number, out string why))
            {
                Send(peer, new Reject(CloseReason.NotAllowed, why));
                return why;
            }

            _sessions.Forget(old.PlayerId);
            _playersChanged = true;
            Log?.Invoke($"player {player} ({Lobby.NameOf(player)}) reconnected as human {number} (was player {old.PlayerId})");
            if (Match != null && _start != null)
            {
                _health[number - 1] = new PlayerHealth(_options.Clock());
                Flush();                                                                // LobbyState and Players before Start
                Send(peer, _start);
                Send(peer, new State(NextStep, Match.SaveState()));
            }

            return "";
        }

        private void OnKicked(int player)
        {
            _sessions.Forget(player);
            if (!_peerOfPlayer.TryGetValue(player, out int peer)) return;
            _reports.Left(peer);
            _playerOfPeer.Remove(peer);
            _peerOfPlayer.Remove(player);
            _playersChanged = true;
            Send(peer, new Leave(CloseReason.Kicked));
            _closing.Add(new KeyValuePair<int, long>(peer, _options.Clock() + ServerHandshake.LingerMs));
            Log?.Invoke($"player {player} kicked");
        }

        private void OnReceived(int peer, int channel, ReadOnlyMemory<byte> data)
        {
            if (_handshake.OnReceived(peer, data.Span)) return;
            if (_floor.ContainsKey(peer)) { OnFloorReceived(peer, data.Span); return; }   // E30.g
            if (!_playerOfPeer.TryGetValue(peer, out int player)) return;           // kicked or unknown: ignore
            Message message;
            try
            {
                message = MessageCodec.Read(data.Span);
            }
            catch (FormatException e)
            {
                Log?.Invoke($"player {player}: malformed message: {e.Message}");
                return;
            }

            long now = _options.Clock();
            PlayerHealth? health = HealthFor(player);
            health?.OnPacket(now);
            string refused = "";
            switch (message)
            {
                case RoomChat line:
                    string sender = Lobby.NameOf(player);
                    if (!_chat.Blocked(peer.ToString(), now) && RoomChat.SingleLine(sender))
                    {
                        _chat.Fail(peer.ToString(), now);
                        Broadcast(new RoomChat(line.Text, sender));
                    }
                    break;
                case LockerPreview preview:
                    RelayPreview(player, peer, preview, now);
                    break;
                case InviteMessage invite when _transport is LiteNetTransport direct && direct.Invitations is { } book:
                    if (!_handshake.Peers.TryGetValue(peer, out var owner) || owner.Invited) break;
                    if (invite.Action == InviteAction.RevokeMine)
                    {
                        book.Remove(owner);
                        Send(peer, new InviteMessage(InviteAction.Revoked));
                    }
                    else if (invite.Action == InviteAction.Issue)
                    {
                        string? ticket = book.Issue(owner, invite.Minutes, invite.Uses, invite.Watch);
                        Send(peer, ticket == null ? new InviteMessage(InviteAction.Denied)
                            : new InviteMessage(InviteAction.Granted, credential: ticket));
                    }
                    break;
                case Input input:
                    OnInput(player, input, health, now);
                    break;
                case Ping ping:
                    health?.OnClientStep(now, ping.SenderStep);
                    // Display only. Only the authenticated sender's own row can change.
                    if (ping.EchoTimeMs <= PlayerPings.MaxRttMs + 1)
                        _pings[player - 1] = ((ushort)ping.EchoTimeMs, now);
                    Send(peer, new Ping((uint)_options.Clock(), ping.SenderTimeMs, Match != null ? DeadlineStep(now) : -1));
                    break;
                case UpdateChoice choice:                                               // E30.g: an optional update
                    OnUpdateChoice(peer, $"player {player}", choice);
                    break;
                case PackageRequest packageRequest:
                    OnPackageRequest(peer, $"player {player}", packageRequest);
                    break;
                case ModRequest request:                                                // E7.w: one chunk per request
                    if (_options.Mods?.Chunk(request) is { } chunk) Send(peer, chunk);
                    else refused = "no such mod file";
                    break;
                case PeerInfo info:
                    Lobby.SetPeerInfo(player, info.GameplayHash);
                    if (_recovering && Lobby.Matches(player)) RestoreSeat(peer, player);
                    if (!Lobby.Matches(player))                                         // E25.v: why a player only watches
                        Log?.Invoke($"player {player} ({Lobby.NameOf(player)}): other gameplay hash {Hex(info.GameplayHash)} (room "
                            + $"{Hex(_options.GameplayHash)}), packs '{info.PackList}': may only watch");
                    _playersChanged = true;
                    SendMatchToSpectator(peer, player);
                    break;
                case LobbyRequest request:
                    if (request.Action == LobbyAction.ToList && _handshake.Peers[peer].WatchOnly) break;
                    OnLobbyRequest(player, request, out refused);
                    break;
                case MenuEdit edit:
                    if (Lobby.Edit(player, edit, out refused) && edit.Kind == MenuEditKind.ReturnToTeams)
                    {
                        bool stopped = Match != null && Lobby.Phase != LobbyPhase.Match;
                        if (stopped) DiscardMatch();
                        if (Lobby.State.EndedEarly) _reports.DeliverMissed(Lobby.Series);
                        if (stopped && Lobby.Phase == LobbyPhase.Tactics)
                        {
                            // A reliable phase boundary disposes old sessions before the fresh Start.
                            Flush();
                            refused = StartWith(() => Lobby.ForceStart(out string why) ? "" : why, Lobby.Opening);
                        }
                    }
                    break;
                case CommandRequest command:
                    refused = OnCommandRequest(player, command.Command);
                    break;
                case ResyncRequest resync:
                    refused = OnResyncRequest(peer, player, resync, now);
                    break;
                case Reconnect reconnect:
                    if (_handshake.Peers[peer].WatchOnly) break;
                    refused = OnReconnect(peer, player, reconnect);
                    break;
                case Leave _:
                    Remove(peer, player, quit: true);
                    _transport.Disconnect(peer);
                    Log?.Invoke($"player {player} quit");
                    break;
                default:
                    refused = $"{message.Type} is not handled here";
                    break;
            }

            if (refused.Length > 0) Log?.Invoke($"player {player}: {message.Type} refused: {refused}");
        }

        private void OnLobbyRequest(int player, LobbyRequest request, out string reason)
        {
            if (request.Action != LobbyAction.StartMatch)
            {
                // E30.j (E30.g's gap): the floor-only peers take spectator slots too.
                if (request.Action == LobbyAction.ToSpectators && !Lobby.IsSpectator(player) && Lobby.SpectatorCount + _floor.Count >= Lobby.MaxSpectators)
                {
                    reason = "the spectators are full";
                    return;
                }

                // E30.h (E30.d's finding): a role switch changes the Players spectator bit, so Players goes out again.
                if (Lobby.Apply(player, request, out reason) && (request.Action == LobbyAction.ToSpectators || request.Action == LobbyAction.ToList))
                    _playersChanged = true;
                return;
            }

            // Build the match first: a config the engine cannot start leaves the lobby in Tactics.
            if (player != Lobby.Host || !Lobby.CanStart(out reason))
            {
                Lobby.Apply(player, request, out reason);
                return;
            }

            reason = StartWith(() => Lobby.Apply(player, request, out string why) ? "" : why);
        }

        // Builds the match first (a config the engine cannot start leaves the lobby in Tactics), then lets the lobby enter Match.
        private string StartWith(Func<string> enter, MatchOpening? rematch = null)
        {
            ushort seed = Seed16();
            INetMatch match;
            try
            {
                int mod0 = Lobby.ModTeam(0), mod1 = Lobby.ModTeam(1);                       // E7.m
                match = _options.TeamMatchFactory != null && (mod0 >= 0 || mod1 >= 0)
                    ? _options.TeamMatchFactory(Lobby.Config, seed, mod0, mod1) : _options.MatchFactory(Lobby.Config, seed);
            }
            catch (NotSupportedException e)
            {
                return "the match cannot start: " + e.Message;
            }

            if (match is ClassicNetMatch game && Lobby.Career is { Active: true } career)
                game.ConfigureCareer(_options.CareerRom!, seed, career.Squad);
            string reason = enter();
            if (reason.Length == 0) Begin(match, seed, rematch);
            return reason;
        }

        private bool _recovering, _localReady;
        private long _resumeBy;
        private readonly HashSet<int> _returning = new HashSet<int>();

        private void RestoreRoom(MednafenRecovery recovery)
        {
            Lobby.Restore(recovery.Lobby);
            _recovering = true;
            _resumeBy = _options.Clock() + ServerHandshake.TimeoutMs;
            if (Lobby.Phase == LobbyPhase.Room) return;
            foreach (int number in recovery.Seats.Values) if (number != 0) _returning.Add(number);
            if (recovery.LocalNumber != 0) _returning.Add(recovery.LocalNumber);
            if (Lobby.Phase != LobbyPhase.Match) return;

            var start = recovery.Start ?? throw new InvalidOperationException("Missing match start.");
            var state = recovery.State ?? throw new InvalidOperationException("Missing confirmed state.");
            int a = start.ModTeams[0], b = start.ModTeams[1];
            var match = _options.TeamMatchFactory != null && (a >= 0 || b >= 0)
                ? _options.TeamMatchFactory(start.Config, start.Seed, a, b) : _options.MatchFactory(start.Config, start.Seed);
            if (match is ClassicNetMatch game && start.Squad != null)
                game.ConfigureCareer(_options.CareerRom!, start.Seed, start.Squad);
            if (match.Hash() != start.StartStateHash) throw new InvalidOperationException("Incompatible match start.");
            match.LoadState(state.Snapshot);
            _start = start;
            PrepareMatch(match, _options.Clock(), state.Step);
            LateInputs = recovery.LateInputs;
            for (int n = 1; n <= Humans; n++)
            {
                if (recovery.Lobby.Slots[n - 1].PlayerId == 0 && match.PositionOf(n) < 0) continue;
                var health = new PlayerHealth(_options.Clock());
                health.Drop();
                _health[n - 1] = health;
                if (recovery.Taken.Length == Humans && match.PositionOf(n) < 0)
                    _taken[n - 1] = recovery.Taken[n - 1];
            }
        }

        private void RestoreSeat(int peer, int player)
        {
            var relay = (MednafenTransport)_transport;
            if (relay.IsLocalHost(peer)) _localReady = true;
            int number = relay.RecoveryNumber(peer);
            if (number == 0 || !_returning.Contains(number) || !Lobby.Reclaim(player, number, out _)) return;
            _returning.Remove(number);
            if (Match != null) _health[number - 1] = new PlayerHealth(_options.Clock());
        }

        private bool ResumeRoom(long now)
        {
            if (!_localReady) return false;
            if (_returning.Count != 0 && now < _resumeBy) return false;
            _recovering = false;
            var relay = (MednafenTransport)_transport;
            relay.Recovery = null;
            if (Lobby.Phase == LobbyPhase.Match || Lobby.Phase == LobbyPhase.Result) Lobby.ReplaceMissingCaptains();
            if (Match == null || _start == null) return true;
            long due = now + _options.StartDelayMs;
            _clock!.Rebase(due);
            for (int n = 1; n <= Humans; n++)
                if (Lobby.HolderOf(n) != 0) _health[n - 1] = new PlayerHealth(due);
            _start = new Start(_start.Config, _start.Series, _start.Seed, _start.StartStateHash, (uint)due,
                _start.Kits, new[] { _start.Pick(0), _start.Pick(1) }) { ModTeams = _start.ModTeams, Squad = _start.Squad };
            Flush();
            var state = new State(NextStep, Match.SaveState());
            foreach (var pair in _playerOfPeer)
            {
                if (!Lobby.Matches(pair.Value) || (Lobby.HumanNumberOf(pair.Value) == 0 && !Lobby.IsSpectator(pair.Value))) continue;
                _watching.Add(pair.Value);
                Send(pair.Key, state);
                Send(pair.Key, _start); // NetClient applies the snapshot before raising MatchStarted.
            }
            Log?.Invoke($"relay host resumed at step {NextStep}");
            return true;
        }

        private void PrepareMatch(INetMatch match, long t0, int step)
        {
            Match = match;
            _finalClock = null;
            _clock = new StepClock(t0, step);
            _resend = null;
            _history.Clear();
            _pending.Clear();
            _lastHash = null;
            _breakSince = -1;
            _goneSince = -1;
            _resyncs.Clear();
            Resyncs = 0;
            _lateAtStart = LateInputs;
            Array.Clear(_last, 0, Humans);
            for (int n = 1; n <= Humans; n++)
            {
                _health[n - 1] = Lobby.HolderOf((byte)n) != 0 ? new PlayerHealth(t0) : null;
                _taken[n - 1] = -1;
            }
            for (int h = 0; h < Humans; h++)
                for (int i = 0; i < InputWindow; i++) _inputStep[h, i] = _predicted[h, i] = -1;
        }

        private void Begin(INetMatch match, ushort seed, MatchOpening? rematch)
        {
            long t0 = _options.Clock() + _options.StartDelayMs;
            PrepareMatch(match, t0, 0);
            byte tune = rematch?.Tune ?? Lobby.TakeMusic(n => (int)(Seed() % (uint)n));
            Lobby.SaveOpeningMusic(tune);
            if (tune != 0) _pending.Enqueue(MatchCommands.Music(tune));                 // E25.s: before step 0, as offline's start state
            ulong hash = match.Hash();
            Flush();                                                                    // LobbyState (phase Match) before Start
            _start = new Start(Lobby.Config, Lobby.Series, seed, hash, (uint)t0, Lobby.Kits, new[] { Lobby.Pick(0), Lobby.Pick(1) })
            {
                Squad = Lobby.Career is { Active: true } career ? career.Squad : null,
                ModTeams = _options.TeamMatchFactory != null ? new[] { Lobby.ModTeam(0), Lobby.ModTeam(1) } : new[] { -1, -1 },
            };
            if (_start.Squad != null)
                for (int n = 1; n <= Humans; n++)
                {
                    int id = Lobby.HolderOf(n);
                    _careerNames[n - 1] = id == 0 ? "" : Lobby.NameOf(id);
                }
            Broadcast(_start);
            _reports.Begin(match, _start, Lobby);
            _watching.Clear();                                                          // E30.c: everybody here has this Start
            foreach (int id in Lobby.PlayerIds) _watching.Add(id);
            MatchStarted?.Invoke(seed, hash);
            Log?.Invoke($"match started: seed {seed:X4}, hash {hash:X16}, step 0 at {t0} ms");
        }

        private void OnInput(int player, Input input, PlayerHealth? health, long now)
        {
            if (Match == null || _clock == null) return;
            int number = Lobby.HumanNumberOf(player);
            if (number == 0 || input.HumanNumber != number) return;                    // spectators and wrong numbers
            ReadOnlySpan<byte> pads = input.Pads;
            for (int i = 0; i < pads.Length; i++)
            {
                int step = input.FirstStep + i;
                if (step < _clock.Step)
                {
                    if (step >= 0 && _predicted[number - 1, Mod(step)] == step)          // confirmed without it: count once
                    {
                        LateInputs++;
                        _predicted[number - 1, Mod(step)] = -1;
                    }

                    continue;
                }

                if (step >= _clock.Step + InputWindow) break;
                health?.OnInput(now, step, pads[i]);
                _inputs[number - 1, Mod(step)] = pads[i];
                _inputStep[number - 1, Mod(step)] = step;
            }
        }

        private string OnCommandRequest(int player, Command command)
        {
            if (Match == null) return "no match";
            string args = MatchCommands.CheckArgs(command);
            if (args.Length > 0) return args;
            int number = Lobby.HumanNumberOf(player);
            int team = number == 0 ? -1 : (number - 1) % 2;
            bool captain = team >= 0 && Lobby.Config.Lineup(team).Captain == number;
            switch (command.Id)
            {
                case CommandId.EndBreak:
                    if (!captain) return "only a captain";
                    if (!Match.HeldBreak || _breakSince < 0) return "no held break";
                    if (Lobby.State.Career?.OfferedBy > 0) return "pending exchange";
                    _breakReady[team] = true;                                           // the server sends EndBreak itself
                    Lobby.MarkBreakReady(number);                                       // E25.q: every client sees it
                    return "";
                case CommandId.SwapPositions:
                    if (Lobby.Career?.Active == true) return "use career positions";
                    if (!captain) return "only a captain";
                    if (command.Args[0] != (team ^ Lobby.Config.HostTeam)) return "the other side";
                    return Schedule(command, out string why) ? "" : why;
                case CommandId.BreakVote:
                    if (number == 0) return "only a human of the match";
                    if (!Match.HeldBreak || _breakSince < 0) return "no held break";
                    if (HealthOf(number) != HealthState.Active) return "only a present human";
                    _votes[number - 1] = (sbyte)command.Args[0];
                    Log?.Invoke($"human {number}: votes {(command.Args[0] == 1 ? "wait" : "go on")}");
                    return "";
                case CommandId.SetController:
                {
                    if (number == 0) return "only a human of the match";
                    int obj = command.Args[0] + 2 * command.Args[1];
                    int target = command.Args[2];
                    if (target == 0 && Match.PositionOf(number) == obj)
                    {
                        _health[number - 1]?.RequestAway();                             // its own position to the AI: away (§10)
                        return "";
                    }

                    if (Lobby.Career?.Active == true) return "use career positions";
                    return Replace(number, team, obj, target);
                }
                default:
                    return "only the server";                                           // ReleasePause
            }
        }

        // §10 Replacement (developer 2026-12-09): the team's manager puts a present human of its team on a position the AI plays, in
        // a pause or a held break. The manager is the captain, or, when the captain is not active, the lowest-numbered active human
        // of the team.
        private string Replace(int number, int team, int obj, int target)
        {
            INetMatch match = Match!;
            if (Manager(team) != number) return "only the captain (or its stand-in)";
            if (!match.Changeable) return "only in a pause or a break";
            if (target == 0 || (target - 1) % 2 != team) return "a human of the own team";
            if (Lobby.HolderOf(target) == 0 || !(_health[target - 1] is PlayerHealth h) || h.State != HealthState.Active)
                return "the human is not present";
            if (match.HumanAt(obj) != 0) return "a human plays that position";
            if (!Schedule(MatchCommands.SetController(obj & 1, obj >> 1, target), out string why)) return why;
            if (_taken[target - 1] >= 0)
            {
                _taken[target - 1] = -1;                                                // placed: no longer waits for its old position
                _playersChanged = true;
            }

            Log?.Invoke($"human {number}: human {target} to object {obj}");
            return "";
        }

        private int Manager(int team)
        {
            byte captain = Lobby.Config.Lineup(team).Captain;
            if (captain != 0 && Lobby.HolderOf(captain) != 0 && HealthOf(captain) == HealthState.Active) return captain;
            for (int i = 0; i < Humans / 2; i++)
            {
                int n = 2 * i + 1 + team;
                if (Lobby.HolderOf(n) != 0 && HealthOf(n) == HealthState.Active) return n;
            }

            return 0;
        }

        private void Run(long now)
        {
            INetMatch match = Match!;
            StepClock clock = _clock!;
            if (EverybodyGone(now)) return;
            if (_resend != null && now - _resendAt >= ResendMs)
            {
                foreach (int peer in _playerOfPeer.Keys) _transport.Send(peer, Channels.Unreliable, _resend);
                _resend = null;
            }

            UpdateHealth(match, now);
            for (int n = 0; n < MaxStepsPerTick; n++)
            {
                if (match.Over)
                {
                    Finish(match);
                    return;
                }

                if (match.HeldBreak && !EndBreakPending() && !HoldBreak(now)) return;
                if (!clock.Reached(now, GraceFrames) && !AllInputsIn(clock.Step, now)) return;
                Confirm(match, clock);
            }
        }

        // Project agreed commands waiting for the first step of the next half.
        private bool ExchangeAtBreak(int from, int to)
        {
            if (Match == null || !Match.HeldBreak || _breakReady[0]) return false;
            var pads = Lobby.Config.Lineup(0).Controllers;
            var projected = new int[6];
            for (int i = 0; i < 6; i++) projected[i] = Match.HumanAt(2 * i);
            foreach (var command in _pending)
            {
                var a = command.Args;
                if (command.Id == CommandId.SwapPositions && a[0] == 0)
                    (projected[a[1]], projected[a[2]]) = (projected[a[2]], projected[a[1]]);
                if (command.Id == CommandId.SetController && a[0] == 0) projected[a[1]] = a[2];
            }
            return projected[from] == pads[from] && projected[to] == pads[to]
                && Schedule(MatchCommands.SwapPositions(0, from, to), out _);
        }

        private bool HoldBreak(long now)
        {
            if (_breakSince < 0)
            {
                _breakSince = now;
                _breakReady[0] = _breakReady[1] = false;
                for (int i = 0; i < Humans; i++) _votes[i] = -1;
                Lobby.BreakOpen = true;
                Log?.Invoke($"half break held before step {NextStep}");
            }

            bool ready = true;
            for (int team = 0; team < 2; team++)
            {
                byte captain = Lobby.Config.Lineup(team).Captain;
                if (captain != 0 && Lobby.HolderOf(captain) != 0 && !_breakReady[team]) ready = false;
            }

            bool forced = _endBreakNow;                                                 // E29.d: the operator ends it now
            _endBreakNow = false;
            if (!forced && (Waits(0) || Waits(1))) return false;                        // a waiting team outlasts the limit too
            if (!forced && !ready && (_options.BreakLimitMs <= 0 || now - _breakSince < _options.BreakLimitMs)) return false;
            byte tune = Lobby.TakeMusic(n => (int)(Seed() % (uint)n));
            if (tune != 0) _pending.Enqueue(MatchCommands.Music(tune));                 // E25.s: a tune chosen in the break
            _pending.Enqueue(MatchCommands.EndBreak(Match is ClassicNetMatch game ? game.BreakChoices(Lobby.Config) : Lobby.Config));
            Lobby.BreakOpen = false;
            _breakSince = -1;
            _clock!.Rebase(now);
            Log?.Invoke($"half break over at step {NextStep}" + (forced ? " (operator)" : ready ? "" : " (time limit)"));
            return true;
        }

        // §10 (developer 2026-12-09): a team with absent humans (stalled, away, or disconnected with the slot kept) waits unless a
        // majority of its present (active) humans voted "go on"; no majority, or nobody present, means wait.
        private bool Waits(int team)
        {
            int absent = 0, present = 0, goOn = 0;
            for (int n = 1 + team; n <= Humans; n += 2)
            {
                if (_health[n - 1] == null) continue;                                   // no human held the number at the start
                if (Lobby.HolderOf(n) == 0)
                {
                    if (Kept(n)) absent++;                                              // quit or freed: not waited for
                }
                else if (HealthOf(n) != HealthState.Active) absent++;
                else
                {
                    present++;
                    if (_votes[n - 1] == 0) goOn++;
                }
            }

            return absent > 0 && goOn * 2 <= present;
        }

        private bool Kept(int number)
        {
            foreach (PlayerSession s in _sessions.All)
                if (s.Dropped && s.KeptNumber == number) return true;
            return false;
        }

        // §10: no human of the match connected: the match is held (no steps) and ends without a result after 5 minutes.
        private bool EverybodyGone(long now)
        {
            bool any = false;
            for (int n = 1; n <= Humans; n++)
            {
                if (_health[n - 1] == null) continue;
                any = true;
                if (Lobby.HolderOf(n) != 0)
                {
                    if (_goneSince >= 0)
                    {
                        _goneSince = -1;
                        _clock!.Rebase(now);
                        Log?.Invoke($"human {n} is back: the match goes on at step {NextStep}");
                    }

                    return false;
                }
            }

            if (!any) return false;                                                     // a match without humans
            if (_goneSince < 0)
            {
                _goneSince = now;
                Log?.Invoke($"no human connected: the match waits at step {NextStep}");
            }

            if (now - _goneSince < PlayerSessions.KeptMs) return true;
            Log?.Invoke($"no human came back in 5 minutes: the match ends without a result after {_history.Count} steps; the room closes");
            _reports.End();
            Match = null;
            _breakSince = -1;
            _goneSince = -1;
            Lobby.AbandonMatch();
            Close();
            return true;
        }

        private static string Hex(ReadOnlySpan<byte> hash)
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < hash.Length && i < 8; i++) text.Append(hash[i].ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            return text.ToString();
        }

        private void Close()
        {
            Closed = true;
            long now = _options.Clock();
            var everyone = new List<int>(_playerOfPeer.Keys);
            everyone.AddRange(_floor.Keys);                                             // E30.g: Leave is on the floor
            foreach (int peer in everyone)
            {
                Send(peer, new Leave(CloseReason.ServerShutdown));
                _closing.Add(new KeyValuePair<int, long>(peer, now + ServerHandshake.LingerMs));
            }

            RoomClosed?.Invoke();
        }

        private PlayerHealth? HealthFor(int player)
        {
            if (Match == null) return null;
            int number = Lobby.HumanNumberOf(player);
            return number == 0 ? null : _health[number - 1];
        }

        // §10: the states from what arrived; a human who stops being active has its position handed to the AI at once; one who is
        // active again gets it back when the match allows a human to take a position, unless somebody else drives it by then.
        private void UpdateHealth(INetMatch match, long now)
        {
            bool running = !match.HeldBreak;
            bool inPlay = running && !match.Changeable;
            for (int n = 1; n <= Humans; n++)
            {
                if (!(_health[n - 1] is PlayerHealth health)) continue;
                HealthState before = health.State;
                HealthState state = health.Update(now, running, inPlay);
                if (state != before)
                {
                    _playersChanged = true;
                    Log?.Invoke($"human {n}: {state}");
                }

                if (state != HealthState.Active)
                {
                    if (_taken[n - 1] >= 0) continue;
                    int obj = match.PositionOf(n);
                    if (obj < 0) continue;                                              // a classic line-up: neutral input only
                    if (Schedule(MatchCommands.SetController(obj & 1, obj >> 1, 0), out string why))
                    {
                        _taken[n - 1] = obj;
                        // PauseFlow stores a pad slot. Once its owner hands off, that slot
                        // can become empty. Release the lock, leaving the game paused.
                        if (state == HealthState.Away && match is ClassicNetMatch net && net.Match.Humans is HumanControl humans)
                        {
                            int slot = PauseFlow.Owner(net.Match.Pause);
                            if (slot >= 0 && HumanWindow.Resident(net.Match.Ram, humans, slot) == n)
                                Schedule(MatchCommands.ReleasePause(), out _);
                        }
                    }
                    else Log?.Invoke($"human {n}: no take-over: {why}");
                    continue;
                }

                int taken = _taken[n - 1];
                if (taken < 0 || !match.Changeable) continue;
                int driver = match.HumanAt(taken);
                if (driver == 0 && match.PositionOf(n) < 0
                    && Schedule(MatchCommands.SetController(taken & 1, taken >> 1, n), out _))
                    Log?.Invoke($"human {n}: position given back");
                _taken[n - 1] = -1;                                                     // given back, or somebody else drives it
                _playersChanged = true;                                                 // no longer waiting to join
            }
        }

        private bool EndBreakPending()
        {
            foreach (Command c in _pending)
                if (c.Id == CommandId.EndBreak) return true;
            return false;
        }

        private void Confirm(INetMatch match, StepClock clock)
        {
            int k = clock.Step;
            var inputs = new byte[Humans];
            for (int h = 0; h < Humans; h++)
            {
                bool arrived = _inputStep[h, Mod(k)] == k;
                inputs[h] = arrived ? _inputs[h, Mod(k)] : _last[h];
                if (_health[h] is PlayerHealth health && health.State != HealthState.Active) inputs[h] = 0;   // the AI's or idle
                _predicted[h, Mod(k)] = arrived ? -1 : k;
                _last[h] = inputs[h];
            }

            var applied = new List<Command>();
            AdmitSpectator(match, applied);
            while (_pending.Count > 0 && applied.Count < ConfirmedStep.MaxCommands)
            {
                Command command = _pending.Dequeue();
                string why = match.Check(command);
                if (why.Length > 0)
                {
                    Log?.Invoke($"step {k}: {command.Id} dropped: {why}");
                    continue;
                }

                match.Apply(command);
                applied.Add(command);
            }

            // Confirm a single A press through normal input history. Keep _last neutral:
            // a returning player must never inherit a predicted pass.
            if (match is ClassicNetMatch game)
            {
                int kicker = game.KickoffHuman();
                if (kicker != 0 && HealthOf(kicker) == HealthState.Disconnected) inputs[kicker - 1] = 0x80;
                game.FillBotInputs(inputs);
            }

            match.Step(inputs);
            _reports.Record();
            _history.Add(new ConfirmedStep(inputs, applied));
            if ((k + 1) % HashInterval == 0)
            {
                ulong hash = match.Hash();
                _lastHash = new StepHash(k, hash);
                Hashed?.Invoke(k, hash);
            }

            int first = _transport is MednafenTransport ? k : Math.Max(0, k + 1 - Confirmed.MaxSteps);
            StepHash? carried = _lastHash.HasValue && _lastHash.Value.Step >= first ? _lastHash : null;
            int count = k + 1 - first;
            var confirmed = new Confirmed(first, _history.GetRange(_history.Count - count, count), carried);
            if (_transport is MednafenTransport relay)
            {
                // One ordered TCP stream. No separate UDP loss recovery copy.
                relay.Confirm(_playerOfPeer.Keys, MessageCodec.ToBytes(confirmed), LateInputs - _lateAtStart);
            }
            else
            {
                Broadcast(confirmed);
                _resend = MessageCodec.ToBytes(confirmed);
                _resendAt = _options.Clock();
            }
            _deadline[Mod(k)] = clock.DueUnits + GraceFrames * StepClock.UnitsPerFrame;
            _deadlineStep[Mod(k)] = k;
            clock.Advance(match.Frames);
        }

        /// <summary>The step the deadline clock is at (NETPLAY.md §6): the next step to confirm, less the steps confirmed early whose
        /// deadline has not come yet. What Ping reports, so the clients' lead does not chase the early confirmations (E25.m).</summary>
        public int DeadlineStep(long nowMs)
        {
            int k = NextStep;
            long now = nowMs * StepClock.UnitsPerMs;
            while (k > 0 && NextStep - k < EarlySteps && _deadlineStep[Mod(k - 1)] == k - 1 && _deadline[Mod(k - 1)] > now) k--;
            return k;
        }

        // E25.m: every active human holding a number has sent its input for step k, and k is at most EarlySteps ahead of the
        // deadline. False without any such human (the AI alone follows the clock).
        private bool AllInputsIn(int k, long now)
        {
            if (k - DeadlineStep(now) >= EarlySteps) return false;
            bool any = false;
            for (int h = 0; h < Humans; h++)
            {
                if (!(_health[h] is PlayerHealth health) || health.State != HealthState.Active || Lobby.HolderOf(h + 1) == 0) continue;
                if (_inputStep[h, Mod(k)] != k) return false;
                any = true;
            }

            return any;
        }

        // §9: the state before the next step to confirm (every earlier step confirmed); the fourth request in 60 s disconnects.
        private string OnResyncRequest(int peer, int player, ResyncRequest request, long now)
        {
            if (Match == null) return "no match is running";
            if (!_resyncs.TryGetValue(player, out ResyncLimiter? limiter)) _resyncs[player] = limiter = new ResyncLimiter();
            string server = _lastHash is StepHash h && h.Step == request.Step ? $", server hash {h.Hash:X16}" : "";
            if (request.Reason == ResyncReason.Stuck)                                   // lost confirmations: not counted (developer 2026-12-09)
            {
                Resyncs++;
                Send(peer, new State(NextStep, Match.SaveState()));
                Log?.Invoke($"player {player}: stuck at step {request.Step}: state before step {NextStep} sent");
                return "";
            }

            if (!limiter.TryGrant(now))
            {
                Log?.Invoke($"player {player}: resync at step {request.Step}{server}: more than {ResyncLimiter.Limit} in 60 s, disconnected");
                Send(peer, new Leave(CloseReason.Desync));
                Remove(peer, player);
                _closing.Add(new KeyValuePair<int, long>(peer, now + ServerHandshake.LingerMs));
                return "";
            }

            Resyncs++;
            Send(peer, new State(NextStep, Match.SaveState()));
            Log?.Invoke($"player {player}: resync at step {request.Step}{server}: state before step {NextStep} sent ({limiter.Count} in 60 s)");
            return "";
        }

        private void BroadcastReport(ReportChunk chunk)
        {
            foreach (int peer in _playerOfPeer.Keys)
                if (_handshake.Peers.TryGetValue(peer, out var p) && p.AcceptsReports && !p.FloorOnly)
                    Send(peer, chunk);
        }

        private void DiscardMatch()
        {
            _reports.End();
            Match = null;
            _breakSince = _goneSince = -1;
            _endBreakNow = false;
            _pending.Clear();
        }

        private void Finish(INetMatch match)
        {
            int winner = match.Winner;
            Appearance[]? participants = null;
            byte[]? conditions = null;
            if (Lobby.Career?.Active == true)
            {
                participants = new Appearance[6];
                for (int i = 0; i < participants.Length; i++)
                {
                    int number = 1 + 2 * i;
                    int id = Lobby.HolderOf(number);
                    var stats = _reports.Totals(number);
                    participants[i] = new Appearance(_careerNames[number - 1] ?? (id == 0 ? "" : Lobby.NameOf(id)),
                        stats.Goals, stats.Shots, stats.Assists);
                }
                if (match is ClassicNetMatch game) conditions = game.Match.Ram.ToArray();
            }
            _finalClock = match.Clock;                                                  // E30.j: the result's score for RoomInfo
            _reports.End(finished: true);
            Match = null;
            Lobby.FinishMatch(winner, _finalClock, match is ClassicNetMatch classic ? new ClassicMatchState(classic.Match.Ram).Frame : (byte)0, participants, conditions);
            if (Lobby.State.Career?.SaveFailed == true) Log?.Invoke("career checkpoint unavailable, progress held in memory");
            Log?.Invoke($"match over after {_history.Count} steps, winner {winner}");
        }

        private void SendPlayerPings(long now)
        {
            _nextPings = now + PlayerPings.IntervalMs;
            Span<ushort> samples = stackalloc ushort[Welcome.MaxPlayerId];
            samples.Clear();
            int last = 0;
            foreach (int id in _peerOfPlayer.Keys)
            {
                var sample = _pings[id - 1];
                if (sample.Value == 0 || now - sample.At >= PlayerPings.ExpiryMs) continue;
                samples[id - 1] = sample.Value;
                if (id > last) last = id;
            }
            if (last == 0) return;
            byte[] data = MessageCodec.ToBytes(new PlayerPings((uint)now, samples.Slice(0, last)));
            // Older clients always send zero in requests. They never receive an unknown message.
            foreach (var pair in _peerOfPlayer)
                if (samples[pair.Key - 1] != 0) _transport.Send(pair.Value, Channels.Unreliable, data);
        }

        private void Flush()
        {
            bool rosterChanged = _playersChanged || _sentRevision != Lobby.Revision;
            if (_playersChanged)
            {
                _playersChanged = false;
                var entries = new List<PlayerEntry>();
                foreach (int id in Lobby.PlayerIds)
                {
                    int flags = (Lobby.Matches(id) ? PlayerEntry.MatchesFlag : 0) | (Lobby.IsSpectator(id) ? PlayerEntry.SpectatorFlag : 0);
                    if (HealthFor(id) is PlayerHealth health)
                    {
                        flags |= (int)health.State << PlayerEntry.HealthShift;
                        if (health.State == HealthState.Active && _taken[Lobby.HumanNumberOf(id) - 1] >= 0) flags |= PlayerEntry.WaitingFlag;
                    }

                    entries.Add(new PlayerEntry(id, Lobby.NameOf(id), flags));
                }

                foreach (PlayerSession kept in _sessions.All)                           // dropped, slot kept: listed disabled (§10)
                    if (kept.Dropped)
                        entries.Add(new PlayerEntry(kept.PlayerId, kept.Name, (int)HealthState.Disconnected << PlayerEntry.HealthShift));
                entries.Sort((a, b) => a.PlayerId.CompareTo(b.PlayerId));
                Broadcast(new Players(entries));
            }

            if (_sentRevision != Lobby.Revision)
            {
                _sentRevision = Lobby.Revision;
                Broadcast(Lobby.State);
            }
            if (rosterChanged && _transport is MednafenTransport relay)
                relay.UpdateSuccession(Lobby, _playerOfPeer, _taken);
        }

        private void RelayPreview(int player, int peer, LockerPreview preview, long now)
        {
            if (Lobby.Phase != LobbyPhase.Tactics && !Lobby.BreakOpen) return;
            int number = Lobby.HumanNumberOf(player);
            if (number == 0 || !Lobby.State.Slots[number - 1].Captain || _previews.Blocked(peer.ToString(), now)) return;
            _previews.Fail(peer.ToString(), now);
            for (int i = (number - 1) % 2; i < LobbyState.Humans; i += 2)
            {
                int id = Lobby.HolderOf(i + 1);
                if (id != 0 && id != player && _peerOfPlayer.TryGetValue(id, out int teammate)) Send(teammate, preview);
            }
        }

        private void Broadcast(Message message)
        {
            byte[] bytes = MessageCodec.ToBytes(message);
            foreach (int peer in _playerOfPeer.Keys) _transport.Send(peer, message.Channel, bytes);
        }

        private void Send(int peer, Message message) => _transport.Send(peer, message.Channel, MessageCodec.ToBytes(message));

        private uint Seed()
        {
            var b = new byte[4];
            _random(b);
            return BitConverter.ToUInt32(b, 0);
        }

        // MatchStarter: 0 is a fixed point of the generator.
        private ushort Seed16()
        {
            var b = new byte[2];
            ushort seed = 0;
            for (int i = 0; i < 16 && seed == 0; i++)
            {
                _random(b);
                seed = (ushort)(b[0] | b[1] << 8);
            }

            return seed == 0 ? (ushort)1 : seed;
        }

        private static int Mod(int step) => (int)((uint)step % InputWindow);
    }
}
