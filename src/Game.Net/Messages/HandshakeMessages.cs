using System;

namespace Kunio.Game.Net.Messages
{
    /// <summary>0x01 C→S: U16 protocol, S game version, S player name (NETPLAY.md §4).</summary>
    public sealed class Hello : Message
    {
        /// <summary>Protocol 1 of NETPLAY.md.</summary>
        public const ushort CurrentProtocol = 7;                         // E29.i: ServerNotice, Banned/Locked (E25.s: 6, captains' music (E7.w: 5,: mod transfer (E7.m: 4, mod teams; E24: 3, the captains' draft; E20.k: 2, kit picks)

        /// <summary>E5.l: the game version a Hello carries; the dedicated server and the client (E5.m) use this one, so both builds
        /// of one commit match. Change it when the code changes a match's result without changing the gameplay hash.</summary>
        public const string CurrentGameVersion = "0.1.1";   // E5.r: the network match takes the room's view rule

        public Hello(ushort protocol, string gameVersion, string playerName)
        {
            Protocol = protocol;
            GameVersion = Wire.CheckString(gameVersion, nameof(gameVersion));
            PlayerName = Wire.CheckString(playerName, nameof(playerName));
        }

        public override MessageType Type => MessageType.Hello;
        public ushort Protocol { get; }
        public string GameVersion { get; }
        public string PlayerName { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U16(Protocol);
            w.String(GameVersion);
            w.String(PlayerName);
        }

        internal static Hello ReadBody(ref SpanReader r) => new Hello(r.U16(), r.String(), r.String());
    }

    /// <summary>0x02 S→C: 16-byte server nonce, U32 room id.</summary>
    public sealed class Challenge : Message
    {
        public const int NonceSize = 16;
        private readonly byte[] _nonce;

        public Challenge(ReadOnlySpan<byte> serverNonce, uint roomId)
        {
            _nonce = Wire.CheckBytes(serverNonce, NonceSize, nameof(serverNonce));
            RoomId = roomId;
        }

        public override MessageType Type => MessageType.Challenge;
        public ReadOnlySpan<byte> ServerNonce => _nonce;
        public uint RoomId { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.Bytes(_nonce);
            w.U32(RoomId);
        }

        internal static Challenge ReadBody(ref SpanReader r) => new Challenge(r.Bytes(NonceSize), r.U32());
    }

    /// <summary>0x03 C→S: 16-byte client nonce, 32-byte HMAC proof.</summary>
    public sealed class Auth : Message
    {
        public const int ProofSize = 32;
        private readonly byte[] _nonce, _proof;

        public Auth(ReadOnlySpan<byte> clientNonce, ReadOnlySpan<byte> proof)
        {
            _nonce = Wire.CheckBytes(clientNonce, Challenge.NonceSize, nameof(clientNonce));
            _proof = Wire.CheckBytes(proof, ProofSize, nameof(proof));
        }

        public override MessageType Type => MessageType.Auth;
        public ReadOnlySpan<byte> ClientNonce => _nonce;
        public ReadOnlySpan<byte> Proof => _proof;

        internal override void WriteBody(ref SpanWriter w)
        {
            w.Bytes(_nonce);
            w.Bytes(_proof);
        }

        internal static Auth ReadBody(ref SpanReader r) => new Auth(r.Bytes(Challenge.NonceSize), r.Bytes(ProofSize));
    }

    /// <summary>0x04 S→C: B player id (1..32), 32-byte server proof, 16-byte reconnect token.</summary>
    public sealed class Welcome : Message
    {
        public const int MaxPlayerId = 32, TokenSize = 16;
        private readonly byte[] _proof, _token;

        public Welcome(int playerId, ReadOnlySpan<byte> serverProof, ReadOnlySpan<byte> reconnectToken)
        {
            Wire.Range(playerId, 1, MaxPlayerId, nameof(playerId));
            PlayerId = (byte)playerId;
            _proof = Wire.CheckBytes(serverProof, Auth.ProofSize, nameof(serverProof));
            _token = Wire.CheckBytes(reconnectToken, TokenSize, nameof(reconnectToken));
        }

        public override MessageType Type => MessageType.Welcome;
        public byte PlayerId { get; }
        public ReadOnlySpan<byte> ServerProof => _proof;
        public ReadOnlySpan<byte> ReconnectToken => _token;

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8(PlayerId);
            w.Bytes(_proof);
            w.Bytes(_token);
        }

        internal static Welcome ReadBody(ref SpanReader r) => new Welcome(r.U8(), r.Bytes(Auth.ProofSize), r.Bytes(TokenSize));
    }

    /// <summary>0x05 S→C: B reason (1..9), S text.</summary>
    public sealed class Reject : Message
    {
        public Reject(CloseReason reason, string text)
        {
            Wire.Range((int)reason, (int)CloseReason.VersionMismatch, (int)CloseReason.Locked, nameof(reason));
            Reason = reason;
            Text = Wire.CheckString(text, nameof(text));
        }

        public override MessageType Type => MessageType.Reject;
        public CloseReason Reason { get; }
        public string Text { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8((byte)Reason);
            w.String(Text);
        }

        internal static Reject ReadBody(ref SpanReader r) => new Reject((CloseReason)r.U8(), r.String());
    }
}
