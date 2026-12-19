using System;
using System.Security.Cryptography;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Transport;

namespace Kunio.Game.Net.Authentication
{
    public enum HandshakeState
    {
        /// <summary>Not begun.</summary>
        Idle,
        AwaitChallenge,
        AwaitWelcome,
        /// <summary>Welcomed and the server's proof checked.</summary>
        Welcomed,
        Failed,
    }

    /// <summary>
    /// The client side of NETPLAY.md §4 (E5.d): after the transport connects, <see cref="Begin"/> sends Hello; Challenge is answered
    /// with Auth; Welcome is accepted only with the right server proof (mutual authentication: a server without the key fails here).
    /// The owner forwards <see cref="OnReceived"/>/<see cref="OnDisconnected"/> and calls <see cref="Tick"/>. On failure the client
    /// disconnects; <see cref="Failure"/> and <see cref="RejectReason"/> say why.
    /// </summary>
    public sealed class ClientHandshake
    {
        public const int TimeoutMs = ServerHandshake.TimeoutMs;

        private readonly ITransport _transport;
        private readonly int _server;
        private readonly RoomKey _key;
        private readonly string _gameVersion, _name;
        private readonly Func<long> _clock;
        private readonly Action<byte[]> _random;
        private byte[] _serverNonce = Array.Empty<byte>(), _clientNonce = Array.Empty<byte>();
        private long _deadline;
        private readonly HelloRole _role;
        private readonly ushort _simulation, _protocol;
        private readonly string? _platform;

        public ClientHandshake(ITransport transport, int serverPeer, RoomKey key, string gameVersion, string playerName, Func<long> clock,
            Action<byte[]>? random = null, HelloRole role = HelloRole.Play, ushort simulationVersion = Kunio.Game.Core.SimulationVersion.Current,
            string? platform = null, ushort protocol = Hello.CurrentProtocol)
        {
            _platform = platform;                                                // E30.g: the server offers its packages for it
            _protocol = protocol;
            _role = role;                                                        // E30.c: the role wish (E30.d: the join screen's choice)
            _simulation = simulationVersion;
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _server = serverPeer;
            _key = key ?? throw new ArgumentNullException(nameof(key));
            _gameVersion = gameVersion ?? throw new ArgumentNullException(nameof(gameVersion));
            _name = playerName ?? throw new ArgumentNullException(nameof(playerName));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _random = random ?? (b => { using var rng = RandomNumberGenerator.Create(); rng.GetBytes(b); });
        }

        public HandshakeState State { get; private set; }
        public byte PlayerId { get; private set; }
        public uint RoomId { get; private set; }
        public byte[] ReconnectToken { get; private set; } = Array.Empty<byte>();
        public CloseReason? RejectReason { get; private set; }
        public string? Failure { get; private set; }

        /// <summary>Raised once, when <see cref="State"/> becomes <see cref="HandshakeState.Welcomed"/> or <see cref="HandshakeState.Failed"/>.</summary>
        public event Action<ClientHandshake>? Finished;

        public void Begin()
        {
            if (State != HandshakeState.Idle) throw new InvalidOperationException("The handshake has begun.");
            State = HandshakeState.AwaitChallenge;
            _deadline = _clock() + TimeoutMs;
            var tail = new MessageTail(new[] { MessageTail.Field(Hello.ReportsField, new byte[] { 1 }) });
            if (_transport is MednafenRoom room && room.Candidate is string candidate)
                tail = tail.With(new[] { MessageTail.Field(Hello.MednafenField, System.Text.Encoding.ASCII.GetBytes(candidate)) });
            Send(new Hello(_protocol, _gameVersion, _name, _simulation, _role, _platform, tail));
        }

        /// <summary>Handles a packet from the server while the handshake runs; false otherwise (not the handshake's).</summary>
        public bool OnReceived(int peer, ReadOnlySpan<byte> data)
        {
            if (peer != _server || State != HandshakeState.AwaitChallenge && State != HandshakeState.AwaitWelcome) return false;
            Message message;
            try
            {
                message = MessageCodec.Read(data);
            }
            catch (FormatException e)
            {
                Fail("malformed: " + e.Message);
                return true;
            }

            switch (message)
            {
                case Challenge challenge when State == HandshakeState.AwaitChallenge:
                    _serverNonce = challenge.ServerNonce.ToArray();
                    _clientNonce = new byte[Challenge.NonceSize];
                    _random(_clientNonce);
                    RoomId = challenge.RoomId;
                    State = HandshakeState.AwaitWelcome;
                    Send(new Auth(_clientNonce, _key.ClientProof(_serverNonce, _clientNonce, _name)));
                    break;

                case Welcome welcome when State == HandshakeState.AwaitWelcome:
                    if (!RoomKey.Same(_key.ServerProof(_clientNonce, _serverNonce), welcome.ServerProof))
                    {
                        Fail("the server does not know the room key");
                        break;
                    }

                    PlayerId = welcome.PlayerId;
                    ReconnectToken = welcome.ReconnectToken.ToArray();
                    State = HandshakeState.Welcomed;
                    Finished?.Invoke(this);
                    break;

                case Reject reject:
                    RejectReason = reject.Reason;
                    Fail($"{reject.Reason}: {reject.Text}");
                    break;

                default:
                    Fail($"unexpected {message.Type}");
                    break;
            }

            return true;
        }

        public void OnDisconnected(int peer)
        {
            if (peer == _server && (State == HandshakeState.AwaitChallenge || State == HandshakeState.AwaitWelcome))
                Fail("disconnected", disconnect: false);
        }

        public void Tick()
        {
            if ((State == HandshakeState.AwaitChallenge || State == HandshakeState.AwaitWelcome) && _clock() >= _deadline) Fail("timeout");
        }

        private void Fail(string why, bool disconnect = true)
        {
            State = HandshakeState.Failed;
            Failure = why;
            if (disconnect) _transport.Disconnect(_server);
            Finished?.Invoke(this);
        }

        private void Send(Message message) => _transport.Send(_server, message.Channel, MessageCodec.ToBytes(message));
    }
}
