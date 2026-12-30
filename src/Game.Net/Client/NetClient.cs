using System;
using System.Collections.Generic;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client.Timing;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;

namespace Kunio.Game.Net.Client
{
    /// <summary>Where a <see cref="NetClient"/> is.</summary>
    public enum NetClientStage
    {
        /// <summary>Waiting for the transport and the handshake (NETPLAY.md §4).</summary>
        Connecting,
        /// <summary>Welcomed: the lobby (phases Room .. Tactics, Result; §5).</summary>
        Lobby,
        /// <summary>A match runs (<see cref="NetClient.Match"/>).</summary>
        Match,
        /// <summary>The handshake failed, the server left or rejected us, or we quit.</summary>
        Closed,
    }

    /// <summary>
    /// E5.m: one client of a room, engine free: the handshake (with the room key), PeerInfo with the own gameplay hash, the lobby's
    /// LobbyState and Players, lobby requests and menu edits, Ping in the lobby (so the link estimate is ready at Start), and from
    /// Start on a <see cref="MatchClient"/> on a match the caller builds. A Reconnect token (E5.k) can be given to take a kept slot
    /// back. Everything runs on the caller's thread inside <see cref="Tick"/> (the transport is polled there).
    /// </summary>
    public sealed class NetClient : IDisposable
    {
        private readonly ITransport _transport;
        private readonly RoomKey _key;
        private readonly string _gameVersion;
        private byte[] _gameplayHash;
        private string _packList;
        private readonly Func<long> _clock;
        private readonly Func<Start, INetMatch> _matchFactory;
        private byte[]? _reconnectToken;
        private HelloRole _role;
        private readonly string? _platform;
        private ClientHandshake? _handshake;
        private int _server = -1;
        private long _lastPing = -ClientTiming.PingIntervalMs;
        private PlayerPings? _pings;
        private long _pingsAt;
        private ulong _pingRoster;
        private State? _early;                                                 // a State before the match client exists (reconnect)

        /// <param name="transport">Connecting to the server (<see cref="LiteNetTransport.Connect"/>); owned and disposed by this client.</param>
        /// <param name="matchFactory">Builds the match of a Start (normally <see cref="ClassicNetMatch.Create"/> with the pack's ROM).</param>
        /// <param name="reconnectToken">A previous Welcome's token: after the handshake the client asks for its kept slot (§10).</param>
        /// <param name="role">E30.d: the join screen's choice, sent as the Hello role wish (the server may grant the other role when
        /// the wished one is full, docs/UPDATES.md §5).</param>
        /// <param name="platform">E30.h: the Hello's platform (<c>windows-x64</c>, <c>linux-x64</c>): the server offers the server package
        /// of it (E30.g); null: not sent.</param>
        public NetClient(ITransport transport, RoomKey key, string gameVersion, string playerName, byte[] gameplayHash, string packList,
            Func<long> clock, Func<Start, INetMatch> matchFactory, byte[]? reconnectToken = null, HelloRole role = HelloRole.Play,
            string? platform = null)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _key = key ?? throw new ArgumentNullException(nameof(key));
            _gameVersion = gameVersion ?? throw new ArgumentNullException(nameof(gameVersion));
            Name = playerName ?? throw new ArgumentNullException(nameof(playerName));
            _gameplayHash = gameplayHash ?? throw new ArgumentNullException(nameof(gameplayHash));
            _packList = packList ?? throw new ArgumentNullException(nameof(packList));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _matchFactory = matchFactory ?? throw new ArgumentNullException(nameof(matchFactory));
            _reconnectToken = reconnectToken;
            _role = role;
            _platform = platform;
            _transport.Connected += OnConnected;
            _transport.Disconnected += OnDisconnected;
            _transport.Received += OnReceived;
            if (transport is MednafenRoom room) room.Handoff = BeginHandoff;
        }

        public string Name { get; }
        public NetClientStage Stage { get; private set; }

        /// <summary>Why the client is <see cref="NetClientStage.Closed"/>: the handshake's failure, the server's Leave or Reject, ...</summary>
        public string? CloseText { get; private set; }

        /// <summary>The server's reason when it rejected us or left (null otherwise).</summary>
        public CloseReason? CloseReason { get; private set; }

        public byte PlayerId => _handshake?.PlayerId ?? 0;
        public uint RoomId => _handshake?.RoomId ?? 0;

        /// <summary>The token to reconnect with (§10), empty before the Welcome.</summary>
        public byte[] ReconnectToken => _handshake?.ReconnectToken ?? Array.Empty<byte>();

        public LobbyState? Lobby { get; private set; }
        public Players? Players { get; private set; }
        public Start? LastStart { get; private set; }
        public MatchClient? Match { get; private set; }
        public ClientTiming Timing { get; private set; } = new ClientTiming();

        /// <summary>Recent median round trip to the game server in ms, or -1 if unavailable.</summary>
        public int PingMs(int playerId)
        {
            if (playerId <= 0 || playerId > Welcome.MaxPlayerId) return -1;
            long now = _clock();
            if (playerId == PlayerId) return Timing.RecentRtt((uint)now);
            if (_pings == null || now - _pingsAt >= PlayerPings.ExpiryMs || (_pingRoster & (1UL << (playerId - 1))) == 0) return -1;
            return _pings.Milliseconds(playerId);
        }

        // IDs 1..64 can be reassigned. Remove a departed player's reading until a fresh snapshot arrives.
        private static ulong ConnectedIds(Players? players)
        {
            ulong mask = 0;
            if (players != null)
                foreach (PlayerEntry entry in players.Entries)
                    if (entry.Health != (int)Server.Health.HealthState.Disconnected) mask |= 1UL << (entry.PlayerId - 1);
            return mask;
        }

        /// <summary>The own human number (1-12) in the newest LobbyState, 0 = none (a spectator).</summary>
        public int HumanNumber
        {
            get
            {
                if (Lobby == null || PlayerId == 0) return 0;
                for (int i = 0; i < Lobby.Slots.Count; i++)
                    if (Lobby.Slots[i].PlayerId == PlayerId) return i + 1;
                return 0;
            }
        }

        /// <summary>The server's gameplay hash equals ours (else we cannot take a human number, §4 step 7).</summary>
        public bool SameGameplay => Lobby != null && Lobby.GameplayHash.SequenceEqual(_gameplayHash);

        public bool IsHost => Lobby != null && PlayerId != 0 && Lobby.HostPlayerId == PlayerId;

        /// <summary>E30.d: the role wished in the Hello.</summary>
        public HelloRole WishedRole => _role;

        /// <summary>E30.d: this client is a spectator (<see cref="IsSpectatorEntry"/>): it sends no Input and no commands and watches the
        /// confirmed match.</summary>
        public bool IsSpectator => Own() is PlayerEntry own && IsSpectatorEntry(own);

        /// <summary>E30.d: a player of the newest Players is a spectator: in neither the draft list nor a team. Players flags it (bit 4),
        /// but the server (E30.c) does not resend Players after LobbyRequest 11 / 12, while the LobbyState of the change always comes;
        /// so once there is a LobbyState its draft decides (the server's lobby keeps every non-spectator in the list or a team and every
        /// spectator in neither; a dropped player's kept slot, listed disconnected, is not in the lobby and is no spectator), before it
        /// the flag.</summary>
        public bool IsSpectatorEntry(PlayerEntry p)
        {
            if (Lobby == null) return p.Spectator;
            if (p.Health == 3 && !p.Spectator) return false;                                // a kept slot (NETPLAY.md §10)
            for (int i = 0; i < Lobby.Draft.List.Count; i++)
                if (Lobby.Draft.List[i] == p.PlayerId) return false;
            return Lobby.Draft.Place(p.PlayerId).Side < 0;
        }

        /// <summary>E30.d: the spectators in the newest Players.</summary>
        public int SpectatorCount
        {
            get
            {
                int n = 0;
                if (Players != null)
                    foreach (PlayerEntry p in Players.Entries)
                        if (IsSpectatorEntry(p)) n++;
                return n;
            }
        }

        private PlayerEntry? Own()
        {
            if (Players == null || PlayerId == 0) return null;
            foreach (PlayerEntry p in Players.Entries)
                if (p.PlayerId == PlayerId) return p;
            return null;
        }

        /// <summary>A line for the log: lobby changes, the match's desyncs and resyncs, the close.</summary>
        public event Action<string>? Log;

        /// <summary>A new LobbyState or Players arrived.</summary>
        public event Action? LobbyChanged;

        /// <summary>A match began: <see cref="Match"/> is set.</summary>
        public event Action<MatchClient>? MatchStarted;

        /// <summary>The match ended (the lobby left phase Match): <see cref="Match"/> is null again.</summary>
        public event Action? MatchEnded;

        /// <summary>A message the client does not take itself (e.g. Reject during a match): for the caller's display.</summary>
        public event Action<Message>? Other;

        /// <summary>E29.i: the server's last notice (null before one) and the client clock when it came; the banner counts the
        /// countdown kinds down from there.</summary>
        public ServerNotice? Notice { get; private set; }

        private readonly Queue<RoomChat> _chat = new Queue<RoomChat>();
        public IReadOnlyCollection<RoomChat> Chat => _chat;
        public event Action<RoomChat>? ChatReceived;
        public LockerPreview? Preview { get; private set; }
        public void ClearPreview() => Preview = null;

        public long NoticeAtMs { get; private set; }

        /// <summary>The client clock (ms), the base of <see cref="NoticeAtMs"/>.</summary>
        public long NowMs => _clock();

        /// <summary>Raised on every <see cref="ServerNotice"/>.</summary>
        public event Action<ServerNotice>? NoticeReceived;

        /// <summary>Polls the transport, runs the handshake's timeout, pings in the lobby and runs the match (own <paramref name="pad"/>).</summary>
        public void Tick(byte pad) => TickCore(pad, null);

        /// <summary>Polls the transport even when there is no new writable input slot.</summary>
        public void Tick(Func<int, byte> sample) =>
            TickCore(0, sample ?? throw new ArgumentNullException(nameof(sample)));

        private void TickCore(byte pad, Func<int, byte>? sample)
        {
            _transport.Poll();
            long now = _clock();
            _handshake?.Tick();
            if (Stage == NetClientStage.Match && Match != null)
            {
                if (sample == null) Match.Tick(now, pad);
                else Match.Tick(now, sample);
                return;
            }

            if (Stage == NetClientStage.Lobby && now - _lastPing >= ClientTiming.PingIntervalMs)
            {
                _lastPing = now;
                Send(Timing.Request((uint)now, -1));
            }
        }

        public void Request(LobbyAction action, int a = 0, int b = 0) => Send(new LobbyRequest(action, a, b));

        /// <summary>A menu edit on the newest LobbyState's revision (a stale one is refused by the server, the next state tells).</summary>
        public void Edit(MenuEditKind kind, params byte[] payload)
        {
            if (Lobby == null) return;
            Send(new MenuEdit(kind, Lobby.Revision, payload));
        }

        /// <summary>A match command (pause, break vote, ...); a spectator sends none (E30.d: the server refuses them anyway).</summary>
        public void Command(Command command)
        {
            if (IsSpectator) return;
            Send(new CommandRequest(command));
        }

        /// <summary>Leaves on purpose (§10: the slot is freed) and closes the connection.</summary>
        public void Quit()
        {
            if (Stage == NetClientStage.Closed) return;
            Send(new Leave(Messages.CloseReason.Quit));
            _transport.Poll();
            Close("quit", null);
        }

        /// <summary>E7.w: the client loaded other content (the server's mods): its new gameplay hash and pack list go to the server
        /// (PeerInfo), which places the player when the hash is the room's.</summary>
        public void UpdateGameplay(byte[] gameplayHash, string packList)
        {
            _gameplayHash = gameplayHash ?? throw new ArgumentNullException(nameof(gameplayHash));
            _packList = packList ?? throw new ArgumentNullException(nameof(packList));
            if (Stage == NetClientStage.Lobby) Send(new PeerInfo(_gameplayHash, _packList));
        }

        public void Send(Message message)
        {
            if (_server < 0 || Stage == NetClientStage.Closed) return;
            _transport.Send(_server, message.Channel, MessageCodec.ToBytes(message));
        }

        public void Dispose()
        {
            _transport.Connected -= OnConnected;
            _transport.Disconnected -= OnDisconnected;
            _transport.Received -= OnReceived;
            _transport.Dispose();
        }

        private MednafenRecovery? BeginHandoff(bool elected)
        {
            if (Stage == NetClientStage.Closed || Lobby == null) return null;
            MednafenRecovery? recovery = null;
            if (elected && SameGameplay && (Lobby.Phase != LobbyPhase.Match || Match != null))
                recovery = new MednafenRecovery(Lobby, LastStart, Match?.Session.CaptureConfirmed());
            _role = IsSpectator ? HelloRole.Watch : HelloRole.Play;
            bool playing = Match != null;
            _server = -1;
            _handshake = null;
            _reconnectToken = null;
            _early = null;
            _lastPing = -ClientTiming.PingIntervalMs;
            Timing = new ClientTiming();
            _pings = null;
            Match = null;
            Lobby = null;
            Players = null;
            LastStart = null;
            Stage = NetClientStage.Connecting;
            if (playing) MatchEnded?.Invoke();
            LobbyChanged?.Invoke();
            return recovery;
        }

        private void OnConnected(int peer)
        {
            if (_server >= 0) return;
            _server = peer;
            _handshake = new ClientHandshake(_transport, peer, _key, _gameVersion, Name, _clock, role: _role, platform: _platform);
            _handshake.Finished += h =>
            {
                if (h.State != HandshakeState.Welcomed)
                {
                    CloseReason = h.RejectReason;
                    Close("handshake failed: " + h.Failure, h.RejectReason);
                    return;
                }

                Stage = NetClientStage.Lobby;
                Log?.Invoke($"welcomed as player {h.PlayerId} in room {h.RoomId}");
                Send(new PeerInfo(_gameplayHash, _packList));
                if (_reconnectToken != null) Send(new Reconnect(_reconnectToken, -1));
            };
            _handshake.Begin();
        }

        private void OnDisconnected(int peer, string reason)
        {
            if (peer != _server) return;
            if (reason == "net.med.left" && _handshake?.State == HandshakeState.AwaitChallenge &&
                _transport is MednafenRoom room && room.RetryLogin())
            {
                _server = -1;
                _handshake = null;
                return;
            }
            _handshake?.OnDisconnected(peer);
            if (Stage != NetClientStage.Closed) Close(CloseReason != null ? $"server left: {CloseReason}" : $"disconnected: {reason}", CloseReason);
        }

        private void OnReceived(int peer, int channel, ReadOnlyMemory<byte> data)
        {
            if (peer != _server) return;
            if (_handshake != null && _handshake.OnReceived(peer, data.Span))
            {
                if (_handshake.State == HandshakeState.Failed && Stage != NetClientStage.Closed)
                    Close("handshake failed: " + _handshake.Failure, _handshake.RejectReason);
                return;
            }

            Message m;
            try { m = MessageCodec.Read(data.Span); }
            catch (FormatException e)
            {
                Log?.Invoke("malformed message: " + e.Message);
                return;
            }

            long now = _clock();
            if (Match != null && Match.OnMessage(m, now)) return;
            switch (m)
            {
                case LobbyState lobby:
                    if (Lobby?.Phase != lobby.Phase) ClearPreview();
                    Lobby = lobby;
                    if (Match != null && lobby.Phase != LobbyPhase.Match) EndMatch();
                    else if (Match?.Session.Human == 0 && HumanNumber > 0)
                    {
                        Match.Session.JoinFromStands(HumanNumber);
                        _role = HelloRole.Play;
                    }
                    LobbyChanged?.Invoke();
                    break;
                case Players players:
                    Players = players;
                    _pingRoster &= ConnectedIds(players);
                    LobbyChanged?.Invoke();
                    break;
                case Ping ping:
                    Timing.OnPong(ping.EchoTimeMs, ping.SenderTimeMs, (uint)now, ping.SenderStep, -1);
                    break;
                case PlayerPings pings:
                    if (_pings == null || unchecked((int)(pings.TimeMs - _pings.TimeMs)) > 0)
                    {
                        _pings = pings;
                        _pingsAt = now;
                        _pingRoster = ConnectedIds(Players);
                    }
                    break;
                case Start start:
                    BeginMatch(start, now);
                    break;
                case State state when Match == null:
                    _early = state;
                    break;
                case RoomChat line:
                    if (_chat.Count >= 100) _chat.Dequeue();
                    _chat.Enqueue(line);
                    ChatReceived?.Invoke(line);
                    break;
                case LockerPreview preview:
                    Preview = preview;
                    break;
                case ServerNotice notice:
                    Notice = notice;
                    NoticeAtMs = now;
                    Log?.Invoke($"server notice: {notice.Kind} {notice.Seconds} s {notice.Text}");
                    NoticeReceived?.Invoke(notice);
                    break;
                case Leave leave:
                    CloseReason = leave.Reason;
                    Close($"the server ended the connection: {leave.Reason}", leave.Reason);
                    break;
                case Reject reject:
                    Log?.Invoke($"refused: {reject.Reason}: {reject.Text}");
                    Other?.Invoke(reject);
                    break;
                default:
                    Other?.Invoke(m);
                    break;
            }
        }

        private void BeginMatch(Start start, long now)
        {
            LastStart = start;
            INetMatch match = _matchFactory(start);
            MatchClient client;
            try { client = new MatchClient(match, start, HumanNumber, Timing, now, Send,
                repeatInputs: !(_transport is MednafenTransport || _transport is MednafenRoom)); }
            catch (InvalidOperationException e)
            {
                Log?.Invoke("start refused: " + e.Message);
                Send(new Leave(Messages.CloseReason.StartMismatch));
                Close("the match does not start as the server's (another game build or pack)", Messages.CloseReason.StartMismatch);
                return;
            }

            client.Log += line => Log?.Invoke(line);
            Match = client;
            Stage = NetClientStage.Match;
            Log?.Invoke($"match started: seed {start.Seed}, human {client.Session.Human}");
            if (_early != null)
            {
                client.OnMessage(_early, now);
                _early = null;
            }

            MatchStarted?.Invoke(client);
        }

        private void EndMatch()
        {
            Match = null;
            Stage = NetClientStage.Lobby;
            MatchEnded?.Invoke();
        }

        private void Close(string text, CloseReason? reason)
        {
            if (Stage == NetClientStage.Closed) return;
            bool inMatch = Match != null;
            Stage = NetClientStage.Closed;
            CloseText = text;
            CloseReason ??= reason;
            Log?.Invoke(text);
            if (_server >= 0) _transport.Disconnect(_server);
            if (inMatch) { Match = null; MatchEnded?.Invoke(); }
        }
    }
}
