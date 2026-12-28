using System;
using System.Collections.Generic;

namespace Kunio.Game.Net.Messages
{
    /// <summary>What a client wishes to be in the room (Hello tail field 2, E30.b).</summary>
    public enum HelloRole : byte
    {
        Play = 0,
        Watch = 1,
    }

    /// <summary>0x01 C→S: U16 protocol, S game version, S player name (NETPLAY.md §4), then the tail (E30.b, protocol 8, frozen):
    /// 1 U16 simulation version, 2 B role wish, 3 S platform (each optional: absent = not said).</summary>
    public sealed class Hello : FrozenMessage
    {
        /// <summary>Protocol 1 of NETPLAY.md.</summary>
        public const ushort CurrentProtocol = 17; // E44.c: MatchConfig v8 replay timing. E44.a: MatchConfig v7 and replay clock. E42.ae: room chat and locker preview. E22.af: MatchConfig v6, series target. E36.f: shared squad and checkpoints. E36.e: 12, co-op campaign. E39.a: 11, local music references in LobbyState. E38.a: 10, MatchConfig v5. E32.f: 9, MatchConfig v4 (skill rule) in Start and LobbyState; E30.b: 8, the frozen floor, update and spectator messages (E29.i: 7, ServerNotice, Banned/Locked; E25.s: 6, captains' music; E7.w: 5, mod transfer; E7.m: 4, mod teams; E24: 3, the captains' draft; E20.k: 2, kit picks)

        /// <summary>E30.b: the first protocol with the frozen handshake floor (docs/UPDATES.md §2).</summary>
        public const ushort FloorProtocol = 8;

        public const byte SimulationField = 1, RoleField = 2, PlatformField = 3, ReportsField = 4;
        internal const byte MednafenField = 5;

        /// <summary>E5.l: the game version a Hello carries; the dedicated server and the client (E5.m) use this one, so both builds
        /// of one commit match. E30.c (developer 2026-12-17): informational; the match's results are guarded by the protocol and
        /// <see cref="Kunio.Game.Core.SimulationVersion"/>, so another game version may play.</summary>
        public const string CurrentGameVersion = "0.9.1";   // the release's tag without "v" (docs/BUILD.md): updates and the newest start compare it

        public Hello(ushort protocol, string gameVersion, string playerName, ushort? simulationVersion = null, HelloRole? role = null,
            string? platform = null, MessageTail? tail = null) : base(tail)
        {
            Protocol = protocol;
            GameVersion = Wire.CheckString(gameVersion, nameof(gameVersion));
            PlayerName = Wire.CheckString(playerName, nameof(playerName));
            if (role is HelloRole r) Wire.Range((int)r, (int)HelloRole.Play, (int)HelloRole.Watch, nameof(role));
            if (platform != null) Wire.CheckString(platform, nameof(platform));
            if (Tail.Has(SimulationField) || Tail.Has(RoleField) || Tail.Has(PlatformField))
                throw new ArgumentException("Known fields are typed, not in the tail.", nameof(tail));
            SimulationVersion = simulationVersion;
            Role = role;
            Platform = platform;
        }

        public override MessageType Type => MessageType.Hello;
        public ushort Protocol { get; }
        public string GameVersion { get; }
        public string PlayerName { get; }
        public ushort? SimulationVersion { get; }
        public HelloRole? Role { get; }
        public string? Platform { get; }

        private protected override void WritePrefix(ref SpanWriter w)
        {
            w.U16(Protocol);
            w.String(GameVersion);
            w.String(PlayerName);
        }

        private protected override IEnumerable<KeyValuePair<byte, byte[]>> KnownFields()
        {
            if (SimulationVersion is ushort v) yield return MessageTail.Field(SimulationField, new[] { (byte)v, (byte)(v >> 8) });
            if (Role is HelloRole r) yield return MessageTail.Field(RoleField, new[] { (byte)r });
            if (Platform != null) yield return MessageTail.Field(PlatformField, Wire.Utf8.GetBytes(Platform));
        }

        internal static Hello ReadBody(ref SpanReader r)
        {
            ushort protocol = r.U16();
            string version = r.String(), name = r.String();
            MessageTail tail = MessageTail.Read(ref r);
            ushort? simulation = null;
            HelloRole? role = null;
            string? platform = null;
            if (tail.Get(SimulationField) is byte[] s)
            {
                if (s.Length != 2) throw new FormatException("Hello simulation version is 2 bytes.");
                simulation = (ushort)(s[0] | s[1] << 8);
            }

            if (tail.Get(RoleField) is byte[] o)
            {
                if (o.Length != 1) throw new FormatException("Hello role is 1 byte.");
                role = (HelloRole)o[0];
            }

            if (tail.Get(PlatformField) is byte[] p)
            {
                if (p.Length > Wire.MaxStringBytes) throw new FormatException("Hello platform is at most 32 bytes.");
                platform = Wire.Utf8.GetString(p);
            }

            return new Hello(protocol, version, name, simulation, role, platform,
                tail.Without(id => id == SimulationField || id == RoleField || id == PlatformField));
        }
    }

    /// <summary>0x02 S→C: 16-byte server nonce, U32 room id, tail (E30.b).</summary>
    public sealed class Challenge : FrozenMessage
    {
        public const int NonceSize = 16;
        private readonly byte[] _nonce;

        public Challenge(ReadOnlySpan<byte> serverNonce, uint roomId, MessageTail? tail = null) : base(tail)
        {
            _nonce = Wire.CheckBytes(serverNonce, NonceSize, nameof(serverNonce));
            RoomId = roomId;
        }

        public override MessageType Type => MessageType.Challenge;
        public ReadOnlySpan<byte> ServerNonce => _nonce;
        public uint RoomId { get; }

        private protected override void WritePrefix(ref SpanWriter w)
        {
            w.Bytes(_nonce);
            w.U32(RoomId);
        }

        internal static Challenge ReadBody(ref SpanReader r) => new Challenge(r.Bytes(NonceSize), r.U32(), MessageTail.Read(ref r));
    }

    /// <summary>0x03 C→S: 16-byte client nonce, 32-byte HMAC proof, tail (E30.b).</summary>
    public sealed class Auth : FrozenMessage
    {
        public const int ProofSize = 32;
        private readonly byte[] _nonce, _proof;

        public Auth(ReadOnlySpan<byte> clientNonce, ReadOnlySpan<byte> proof, MessageTail? tail = null) : base(tail)
        {
            _nonce = Wire.CheckBytes(clientNonce, Challenge.NonceSize, nameof(clientNonce));
            _proof = Wire.CheckBytes(proof, ProofSize, nameof(proof));
        }

        public override MessageType Type => MessageType.Auth;
        public ReadOnlySpan<byte> ClientNonce => _nonce;
        public ReadOnlySpan<byte> Proof => _proof;

        private protected override void WritePrefix(ref SpanWriter w)
        {
            w.Bytes(_nonce);
            w.Bytes(_proof);
        }

        internal static Auth ReadBody(ref SpanReader r) => new Auth(r.Bytes(Challenge.NonceSize), r.Bytes(ProofSize), MessageTail.Read(ref r));
    }

    /// <summary>0x04 S→C: B player id (1..64), 32-byte server proof, 16-byte reconnect token, tail (E30.b).</summary>
    public sealed class Welcome : FrozenMessage
    {
        /// <summary>E30.b: the highest player id (players and spectators, docs/UPDATES.md §5).</summary>
        public const int MaxPlayerId = 64, TokenSize = 16;

        /// <summary>E30.b: the most players in the list and on positions (spectators come on top, up to 64 ids).</summary>
        public const int MaxPlayers = 32;
        private readonly byte[] _proof, _token;

        public Welcome(int playerId, ReadOnlySpan<byte> serverProof, ReadOnlySpan<byte> reconnectToken, MessageTail? tail = null) : base(tail)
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

        private protected override void WritePrefix(ref SpanWriter w)
        {
            w.U8(PlayerId);
            w.Bytes(_proof);
            w.Bytes(_token);
        }

        internal static Welcome ReadBody(ref SpanReader r) => new Welcome(r.U8(), r.Bytes(Auth.ProofSize), r.Bytes(TokenSize), MessageTail.Read(ref r));
    }

    /// <summary>0x05 S→C: B reason (1..11), S text, tail (E30.b).</summary>
    public sealed class Reject : FrozenMessage
    {
        public Reject(CloseReason reason, string text, MessageTail? tail = null) : base(tail)
        {
            Wire.Range((int)reason, (int)CloseReason.VersionMismatch, (int)CloseReason.Locked, nameof(reason));
            Reason = reason;
            Text = Wire.CheckString(text, nameof(text));
        }

        public override MessageType Type => MessageType.Reject;
        public CloseReason Reason { get; }
        public string Text { get; }

        private protected override void WritePrefix(ref SpanWriter w)
        {
            w.U8((byte)Reason);
            w.String(Text);
        }

        internal static Reject ReadBody(ref SpanReader r) => new Reject((CloseReason)r.U8(), r.String(), MessageTail.Read(ref r));
    }
}
