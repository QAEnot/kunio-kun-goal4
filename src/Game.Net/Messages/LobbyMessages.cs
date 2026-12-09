using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Game.Net.Messages
{
    /// <summary>One human number's place in the lobby: the player holding it (0 = nobody, the AI) and flags.</summary>
    public readonly struct LobbySlot
    {
        public const byte ReadyFlag = 1, CaptainFlag = 2;

        public LobbySlot(int playerId, int flags)
        {
            Wire.Range(playerId, 0, Welcome.MaxPlayerId, nameof(playerId));
            Wire.Range(flags, 0, ReadyFlag | CaptainFlag, nameof(flags));
            PlayerId = (byte)playerId;
            Flags = (byte)flags;
        }

        public byte PlayerId { get; }
        public byte Flags { get; }
        public bool Ready => (Flags & ReadyFlag) != 0;
        public bool Captain => (Flags & CaptainFlag) != 0;
    }

    /// <summary>
    /// 0x10 S→C: U16 revision, 12 × (B player id or 0, B flags), B host player id, 32-byte gameplay hash, Cfg, Ser, Kits, Picks, B phase,
    /// S room name. <c>Slots[i]</c> is human number i + 1. Kits (E20.e): the match's kits, <see cref="MatchKits"/> wire form (130-162 bytes).
    /// Picks (E20.k): 2 × (B field kit, B keeper kit) by config team (T358 kit bytes), then B flags (bit 0: the kits clash).
    /// </summary>
    public sealed class LobbyState : Message
    {
        public const int Humans = 12, HashSize = 32;
        private readonly LobbySlot[] _slots;
        private readonly byte[] _hash, _config, _series;

        /// <param name="kits">E20.e: the match's kits (null: <see cref="MatchKits.Original"/>).</param>
        public LobbyState(ushort revision, IReadOnlyList<LobbySlot> slots, int hostPlayerId, ReadOnlySpan<byte> gameplayHash,
            MatchConfig config, Series series, LobbyPhase phase, string roomName, MatchKits? kits = null, KitPick[]? picks = null,
            bool kitClash = false)
        {
            if (slots is null) throw new ArgumentNullException(nameof(slots));
            if (slots.Count != Humans) throw new ArgumentException($"Exactly {Humans} slots.", nameof(slots));
            Wire.Range(hostPlayerId, 0, Welcome.MaxPlayerId, nameof(hostPlayerId));
            Wire.Range((int)phase, (int)LobbyPhase.Room, (int)LobbyPhase.Result, nameof(phase));
            Revision = revision;
            _slots = new LobbySlot[Humans];
            for (int i = 0; i < Humans; i++) _slots[i] = slots[i];
            HostPlayerId = (byte)hostPlayerId;
            _hash = Wire.CheckBytes(gameplayHash, HashSize, nameof(gameplayHash));
            _config = (config ?? throw new ArgumentNullException(nameof(config))).ToBytes();
            _series = (series ?? throw new ArgumentNullException(nameof(series))).ToBytes();   // a copy: Series is mutable
            Phase = phase;
            RoomName = Wire.CheckString(roomName, nameof(roomName));
            Kits = kits ?? MatchKits.Original;
            _picks = Picks2(picks);
            KitClash = kitClash;
        }

        private readonly KitPick[] _picks;

        /// <summary>E20.k: config team <paramref name="team"/>'s kit pick.</summary>
        public KitPick Pick(int team) => _picks[team];

        /// <summary>E20.k: both sides' humans chose clashing kits: no Tactics, no Start.</summary>
        public bool KitClash { get; }

        internal static KitPick[] Picks2(KitPick[]? picks)
        {
            if (picks == null) return new[] { KitPick.Default(0), KitPick.Default(1) };
            if (picks.Length != 2) throw new ArgumentException("Two kit picks.", nameof(picks));
            return new[] { picks[0], picks[1] };
        }

        internal static void WritePicks(ref SpanWriter w, KitPick[] picks)
        {
            foreach (KitPick p in picks)
            {
                w.U8(p.Field);
                w.U8(p.Keeper);
            }
        }

        internal static KitPick[] ReadPicks(ref SpanReader r)
        {
            var picks = new KitPick[2];
            for (int i = 0; i < 2; i++) picks[i] = new KitPick(r.U8(), r.U8());
            return picks;
        }

        public override MessageType Type => MessageType.LobbyState;
        /// <summary>E20.e: the match's kits (immutable).</summary>
        public MatchKits Kits { get; }
        public ushort Revision { get; }
        public IReadOnlyList<LobbySlot> Slots => _slots;
        public byte HostPlayerId { get; }
        public ReadOnlySpan<byte> GameplayHash => _hash;
        public MatchConfig Config => MatchConfig.Read(_config);
        /// <summary>A fresh copy of the series each time.</summary>
        public Series Series => Series.Read(_series);
        public LobbyPhase Phase { get; }
        public string RoomName { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U16(Revision);
            foreach (LobbySlot slot in _slots)
            {
                w.U8(slot.PlayerId);
                w.U8(slot.Flags);
            }

            w.U8(HostPlayerId);
            w.Bytes(_hash);
            w.Bytes(_config);
            w.Bytes(_series);
            WriteKits(ref w, Kits);
            WritePicks(ref w, _picks);
            w.U8((byte)(KitClash ? 1 : 0));
            w.U8((byte)Phase);
            w.String(RoomName);
        }

        internal static LobbyState ReadBody(ref SpanReader r)
        {
            ushort revision = r.U16();
            var slots = new LobbySlot[Humans];
            for (int i = 0; i < Humans; i++) slots[i] = new LobbySlot(r.U8(), r.U8());
            byte host = r.U8();
            ReadOnlySpan<byte> hash = r.Bytes(HashSize);
            MatchConfig config = MatchConfig.Read(r.Bytes(MatchConfig.Size));
            Series series = Series.Read(r.Bytes(Series.Size));
            MatchKits kits = ReadKits(ref r);
            KitPick[] picks = ReadPicks(ref r);
            byte flags = r.U8();
            if (flags > 1) throw new FormatException("Unknown kit flags.");
            return new LobbyState(revision, slots, host, hash, config, series, (LobbyPhase)r.U8(), r.String(), kits, picks, flags == 1);
        }

        internal static void WriteKits(ref SpanWriter w, MatchKits kits)
        {
            w.Bytes(kits.ToBytes());
        }

        internal static MatchKits ReadKits(ref SpanReader r)
        {
            MatchKits kits = MatchKits.Read(r.Rest, out int length);                    // FormatException on anything Write cannot make
            r.Bytes(length);
            return kits;
        }
    }

    /// <summary>0x11 C→S: B action (1..7), B human number (0..12), B player id (0..32).</summary>
    public sealed class LobbyRequest : Message
    {
        public LobbyRequest(LobbyAction action, int humanNumber, int playerId)
        {
            Wire.Range((int)action, (int)LobbyAction.TakeHumanNumber, (int)LobbyAction.StartMatch, nameof(action));
            Wire.Range(humanNumber, 0, LobbyState.Humans, nameof(humanNumber));
            Wire.Range(playerId, 0, Welcome.MaxPlayerId, nameof(playerId));
            Action = action;
            HumanNumber = (byte)humanNumber;
            PlayerId = (byte)playerId;
        }

        public override MessageType Type => MessageType.LobbyRequest;
        public LobbyAction Action { get; }
        public byte HumanNumber { get; }
        public byte PlayerId { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8((byte)Action);
            w.U8(HumanNumber);
            w.U8(PlayerId);
        }

        internal static LobbyRequest ReadBody(ref SpanReader r) => new LobbyRequest((LobbyAction)r.U8(), r.U8(), r.U8());
    }

    /// <summary>0x12 C→S: 32-byte gameplay hash, S pack list.</summary>
    public sealed class PeerInfo : Message
    {
        private readonly byte[] _hash;

        public PeerInfo(ReadOnlySpan<byte> gameplayHash, string packList)
        {
            _hash = Wire.CheckBytes(gameplayHash, LobbyState.HashSize, nameof(gameplayHash));
            PackList = Wire.CheckString(packList, nameof(packList));
        }

        public override MessageType Type => MessageType.PeerInfo;
        public ReadOnlySpan<byte> GameplayHash => _hash;
        public string PackList { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.Bytes(_hash);
            w.String(PackList);
        }

        internal static PeerInfo ReadBody(ref SpanReader r) => new PeerInfo(r.Bytes(LobbyState.HashSize), r.String());
    }

    /// <summary>0x13 C→S: B kind, U16 base revision, B length, the edit's bytes (their meaning is E5.e's).</summary>
    public sealed class MenuEdit : Message
    {
        public const int MaxPayload = 255;
        private readonly byte[] _payload;

        public MenuEdit(MenuEditKind kind, ushort baseRevision, ReadOnlySpan<byte> payload)
        {
            Wire.Range((int)kind, (int)MenuEditKind.Settings, (int)MenuEditKind.NextGame, nameof(kind));
            Wire.Range(payload.Length, 0, MaxPayload, nameof(payload));
            Kind = kind;
            BaseRevision = baseRevision;
            _payload = payload.ToArray();
        }

        public override MessageType Type => MessageType.MenuEdit;
        public MenuEditKind Kind { get; }
        public ushort BaseRevision { get; }
        public ReadOnlySpan<byte> Payload => _payload;

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8((byte)Kind);
            w.U16(BaseRevision);
            w.U8((byte)_payload.Length);
            w.Bytes(_payload);
        }

        internal static MenuEdit ReadBody(ref SpanReader r)
        {
            var kind = (MenuEditKind)r.U8();
            ushort revision = r.U16();
            return new MenuEdit(kind, revision, r.Bytes(r.U8()));
        }
    }

    /// <summary>0x14 S→C: Cfg, Ser, Kits (E20.e, as in <see cref="LobbyState"/>), Picks (E20.k: 2 × (B field, B keeper) by config
    /// team), U16 seed, U64 start state hash, U32 server time of step 0 (ms).</summary>
    public sealed class Start : Message
    {
        private readonly byte[] _config, _series;

        /// <param name="kits">E20.e: the match's kits (null: <see cref="MatchKits.Original"/>).</param>
        public Start(MatchConfig config, Series series, ushort seed, ulong startStateHash, uint stepZeroTimeMs, MatchKits? kits = null,
            KitPick[]? picks = null)
        {
            _config = (config ?? throw new ArgumentNullException(nameof(config))).ToBytes();
            _series = (series ?? throw new ArgumentNullException(nameof(series))).ToBytes();
            Seed = seed;
            StartStateHash = startStateHash;
            StepZeroTimeMs = stepZeroTimeMs;
            Kits = kits ?? MatchKits.Original;
            _picks = LobbyState.Picks2(picks);
        }

        private readonly KitPick[] _picks;

        /// <summary>E20.k: config team <paramref name="team"/>'s kit pick (a client with T358's image draws the match from them).</summary>
        public KitPick Pick(int team) => _picks[team];

        public override MessageType Type => MessageType.Start;
        /// <summary>E20.e: the match's kits (presentation only: not in the start state hash).</summary>
        public MatchKits Kits { get; }
        public MatchConfig Config => MatchConfig.Read(_config);
        /// <summary>A fresh copy of the series each time.</summary>
        public Series Series => Series.Read(_series);
        public ushort Seed { get; }
        public ulong StartStateHash { get; }
        public uint StepZeroTimeMs { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.Bytes(_config);
            w.Bytes(_series);
            LobbyState.WriteKits(ref w, Kits);
            LobbyState.WritePicks(ref w, _picks);
            w.U16(Seed);
            w.U64(StartStateHash);
            w.U32(StepZeroTimeMs);
        }

        internal static Start ReadBody(ref SpanReader r)
        {
            MatchConfig config = MatchConfig.Read(r.Bytes(MatchConfig.Size));
            Series series = Series.Read(r.Bytes(Series.Size));
            MatchKits kits = LobbyState.ReadKits(ref r);
            KitPick[] picks = LobbyState.ReadPicks(ref r);
            return new Start(config, series, r.U16(), r.U64(), r.U32(), kits, picks);
        }
    }

    /// <summary>One entry of <see cref="Players"/>.</summary>
    public readonly struct PlayerEntry
    {
        /// <summary>Flag bit 0: the player's gameplay hash is the server's (it may take a human number).</summary>
        public const byte MatchesFlag = 1;

        /// <summary>Flag bits 1-2 (E5.p): the human's health during a match (NETPLAY.md §10: 0 active, 1 stalled, 2 away,
        /// 3 disconnected; 0 outside a match and for spectators).</summary>
        public const int HealthShift = 1;

        /// <summary>Flag bit 3 (E5.k, developer 2026-12-09): the human is active again while the AI still plays its position; it
        /// joins in the next pause ("ready to join").</summary>
        public const byte WaitingFlag = 8;

        public const byte MaxFlags = 15;

        public PlayerEntry(int playerId, string name, int flags)
        {
            Wire.Range(playerId, 1, Welcome.MaxPlayerId, nameof(playerId));
            Wire.Range(flags, 0, MaxFlags, nameof(flags));
            PlayerId = (byte)playerId;
            Name = Wire.CheckString(name, nameof(name));
            Flags = (byte)flags;
        }

        public byte PlayerId { get; }
        public string Name { get; }
        public byte Flags { get; }
        public bool Matches => (Flags & MatchesFlag) != 0;
        public int Health => Flags >> HealthShift & 3;
        public bool Waiting => (Flags & WaitingFlag) != 0;
    }

    /// <summary>0x15 S→C (E5.f, developer 2026-12-09): the players in the room, so clients can show who holds a number and who watches:
    /// B count (0..32), count × (B player id, B flags, S name), player ids ascending and distinct. Sent whenever it changes.</summary>
    public sealed class Players : Message
    {
        private readonly PlayerEntry[] _entries;

        public Players(IReadOnlyList<PlayerEntry> entries)
        {
            if (entries is null) throw new ArgumentNullException(nameof(entries));
            Wire.Range(entries.Count, 0, Welcome.MaxPlayerId, nameof(entries));
            _entries = new PlayerEntry[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].PlayerId == 0) throw new ArgumentException("An entry without a player.", nameof(entries));
                if (i > 0 && entries[i].PlayerId <= entries[i - 1].PlayerId) throw new ArgumentException("Player ids ascend.", nameof(entries));
                _entries[i] = entries[i];
            }
        }

        public override MessageType Type => MessageType.Players;
        public IReadOnlyList<PlayerEntry> Entries => _entries;

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8((byte)_entries.Length);
            foreach (PlayerEntry e in _entries)
            {
                w.U8(e.PlayerId);
                w.U8(e.Flags);
                w.String(e.Name);
            }
        }

        internal static Players ReadBody(ref SpanReader r)
        {
            int count = r.U8();
            var entries = new PlayerEntry[count];
            for (int i = 0; i < count; i++)
            {
                byte id = r.U8(), flags = r.U8();
                entries[i] = new PlayerEntry(id, r.String(), flags);
            }

            return new Players(entries);
        }
    }
}
