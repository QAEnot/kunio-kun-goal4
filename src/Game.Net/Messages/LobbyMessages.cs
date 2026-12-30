using System;
using System.Linq;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Simulation;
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
    /// S room name, Draft (E24, <see cref="LobbyDraft"/>). <c>Slots[i]</c> is human number i + 1. Kits (E20.e): the match's kits, <see cref="MatchKits"/> wire form (130-162 bytes).
    /// Picks (E20.k): 2 × (B field kit, B keeper kit), host interval and flags. See NETPLAY §5 for phase-specific data.
    /// </summary>
    public sealed class LobbyState : Message
    {
        public const int Humans = 12, HashSize = 32, MaxTeams = 255;
        private const byte ClashFlag = 1, OpeningFlag = 2, RetryFlag = 4;

        /// <summary>E7.m (protocol 4): config team 0's and 1's mod team (registry number from 14), -1 for a classic team.</summary>
        public int[] ModTeams { get; set; } = { -1, -1 };

        /// <summary>E25.s (protocol 6): config team 0's and 1's captain's tune for the match, 0 = none chosen.</summary>
        public CareerState? Career { get; internal set; }
        public byte[] Music { get; set; } = { 0, 0 };
        public string[] Tracks { get; set; } = { "", "" };
        public string MatchTrack { get; set; } = "";

        // The key is opaque to the server and is never a filename.
        internal static bool ValidTrack(string key) => key.Length == 28 && key[24] == '-' &&
            key.Take(24).All(c => c >= '0' && c <= '9' || c >= 'A' && c <= 'F') &&
            key.Skip(25).All(c => c >= '0' && c <= '9') && byte.TryParse(key.Substring(25), out byte n) && n > 0;

        /// <summary>E7.m: the teams the room offers (registry numbers 0..count-1; CONTENT_PACKS.md §3.19).</summary>
        public int TeamCount { get; set; } = MatchConfig.TeamCount;

        internal static void WriteModTeams(ref SpanWriter w, int[] mods)
        {
            foreach (int m in mods) w.U8((byte)(m < 0 ? 0xFF : m));
        }

        internal static int[] ReadModTeams(ref SpanReader r)
        {
            var mods = new int[2];
            for (int i = 0; i < 2; i++)
            {
                byte b = r.U8();
                if (b != 0xFF && b < MatchConfig.TeamCount) throw new FormatException("A mod team's number is 14 or more.");
                mods[i] = b == 0xFF ? -1 : b;
            }
            return mods;
        }
        private readonly LobbySlot[] _slots;
        private readonly byte[] _hash, _config, _series;

        /// <param name="kits">E20.e: the match's kits (null: <see cref="MatchKits.Original"/>).</param>
        public LobbyState(ushort revision, IReadOnlyList<LobbySlot> slots, int hostPlayerId, ReadOnlySpan<byte> gameplayHash,
            MatchConfig config, Series series, LobbyPhase phase, string roomName, MatchKits? kits = null, KitPick[]? picks = null,
            bool kitClash = false, LobbyDraft? draft = null)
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
            Draft = draft ?? LobbyDraft.Empty;
        }

        private readonly KitPick[] _picks;

        /// <summary>E24: the captains' draft (protocol 3).</summary>
        public LobbyDraft Draft { get; }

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

        /// <summary>Completed Minibattle games per turn. Zero keeps the room owner's settings.</summary>
        public int HostInterval { get; internal set; } = Series.DefaultHostInterval;

        /// <summary>Captain who made the pending proposal. Zero means no pending request.</summary>
        public int ReturnAskedBy { get; internal set; }
        internal ulong Guests { get; set; }
        public bool CanInvite(int id) => id >= 1 && id <= Welcome.MaxPlayerId && (Guests & (1UL << (id - 1))) != 0;
        public SeatInvite? Invitation { get; internal set; }
        public ReturnAction RequestedAction { get; internal set; }
        public bool RematchRequested => RequestedAction == ReturnAction.Rematch;
        public bool EndedEarly { get; internal set; }
        public bool SeriesOver => EndedEarly || Config.SeriesComplete(Series);

        public bool CanEndSeries(int playerId)
        {
            if (playerId <= 0 || Career != null || EndedEarly || !_slots.Any(s => s.PlayerId == playerId && s.Captain)) return false;
            var config = Config;
            var series = Series;
            return config.Mode == MatchMode.Minibattle && (Phase != LobbyPhase.Room || series.Games > 0) &&
                !config.SeriesComplete(series);
        }

        public bool Reselecting { get; internal set; }
        internal MatchOpening? Opening { get; set; }

        public bool CanRequestReturn(int playerId)
        {
            if (playerId <= 0 || Phase != LobbyPhase.Match || Career != null || Config.Mode != MatchMode.Minibattle) return false;
            return _slots.Any(s => s.PlayerId == playerId && s.Captain);
        }

        /// <summary>Only the home captain can change match conditions before picking a team.
        /// The owner acts for a computer side. This grants no room administration rights.</summary>
        public bool CanEditConditions(int playerId)
        {
            if (playerId == 0 || Phase != LobbyPhase.TeamSelect || Career != null) return false;
            MatchConfig config = Config;
            int team = config.HostTeam;
            if (config.Mode != MatchMode.Minibattle || Series.Pick(team) >= 0) return false;
            if (HostInterval == 0) return Reselecting && playerId == HostPlayerId;
            int captain = config.Lineup(team).Captain;
            return captain == 0 ? playerId == HostPlayerId : _slots[captain - 1].PlayerId == playerId;
        }

        /// <summary>The last pick can come from the owner on behalf of the computer, after all humans
        /// are ready. Only the human captain should then confirm the completed selection.</summary>
        public bool NeedsComputerConfirmation(int playerId)
        {
            if (playerId == 0 || Phase != LobbyPhase.TeamSelect || KitClash ||
                _slots.Any(slot => slot.PlayerId != 0 && !slot.Ready)) return false;
            MatchConfig config = Config;
            int captain = config.Lineup(0).Captain;
            if (captain == 0 || _slots[captain - 1].PlayerId != playerId || config.Humans(1) != 0) return false;
            Series series = Series;
            return series.Pick(0) >= 0 && series.Pick(1) >= 0;
        }

        public ReadOnlySpan<byte> GameplayHash => _hash;
        public MatchConfig Config => MatchConfig.Read(_config);
        /// <summary>A fresh copy of the series each time.</summary>
        public Series Series => Series.Read(_series);
        public LobbyPhase Phase { get; }
        /// <summary>The team's current look and registry number, or null until picked. During team
        /// selection Config still describes the last match, even if a captain has already picked.</summary>
        public (int Look, int Number)? SelectedTeam(int side)
        {
            int look = Phase == LobbyPhase.TeamSelect ? Series.Pick(side) : Config.Team(side);
            if (look < 0) return null;
            return (look, ModTeams[side] >= 0 ? ModTeams[side] : look);
        }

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
            w.U8((byte)HostInterval);
            w.U8((byte)((KitClash ? ClashFlag : 0) | (Opening != null ? OpeningFlag : 0) | (Reselecting ? RetryFlag : 0)));
            w.U8((byte)Phase);
            // The initial draft has no active series and keeps its original layout.
            if (Phase != LobbyPhase.Room || Series.Games > 0)
            {
                w.U8((byte)ReturnAskedBy);
                if (ReturnAskedBy != 0) w.U8((byte)RequestedAction);
            }
            if (Phase == LobbyPhase.Result) w.U8((byte)(EndedEarly ? 1 : 0));
            if (Phase == LobbyPhase.Match)
            {
                w.U64(Guests);
                w.U8((byte)(Invitation?.Guest ?? 0));
                if (Invitation is SeatInvite offer)
                    w.U8((byte)(2 * offer.Position + offer.Team + (offer.Accepted ? 128 : 0)));
            }
            Opening?.Write(ref w, _config);
            w.String(RoomName);
            Draft.Write(ref w);
            WriteModTeams(ref w, ModTeams);
            w.U8((byte)TeamCount);
            w.U8(Music[0]);
            w.U8(Music[1]);
            if (Career != null || Tracks[0].Length + Tracks[1].Length + MatchTrack.Length != 0)
            {
                w.String(Tracks[0]);
                w.String(Tracks[1]);
                w.String(MatchTrack);
                Career?.Write(ref w);
            }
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
            int interval = r.U8();
            if (interval > Series.MaxHostInterval) throw new FormatException("Invalid host interval.");
            byte flags = r.U8();
            if ((flags & ~(ClashFlag | OpeningFlag | RetryFlag)) != 0) throw new FormatException("Unknown lobby flags.");
            var phase = (LobbyPhase)r.U8();
            int requester = phase != LobbyPhase.Room || series.Games > 0 ? r.U8() : 0;
            var requested = requester == 0 ? ReturnAction.Request : (ReturnAction)r.U8();
            int ended = phase == LobbyPhase.Result ? r.U8() : 0;
            if (ended > 1 || ended != 0 && (config.Mode != MatchMode.Minibattle || series.Games == 0 ||
                config.SeriesComplete(series) || requester != 0))
                throw new FormatException("Invalid early series completion.");
            SeatInvite? invitation = null;
            ulong guests = phase == LobbyPhase.Match ? r.U64() : 0;
            int guest = phase == LobbyPhase.Match ? r.U8() : 0;
            if (guest != 0)
            {
                int bits = r.U8(), team = bits & 1, position = (bits & 127) >> 1;
                int captain = config.Lineup(team).Captain;
                if (guest > Welcome.MaxPlayerId || position >= TeamLineup.Positions || captain == 0 ||
                    slots[captain - 1].PlayerId == 0 || slots.Any(s => s.PlayerId == guest) ||
                    config.Mode != MatchMode.Minibattle || config.Lineup(team).Controllers[position] != 0)
                    throw new FormatException("Invalid spectator invitation.");
                invitation = new SeatInvite(slots[captain - 1].PlayerId, guest, team, position, (bits & 128) != 0);
            }
            bool reselect = (flags & RetryFlag) != 0;
            if (reselect && (config.Mode != MatchMode.Minibattle ||
                phase != LobbyPhase.Room && phase != LobbyPhase.TeamSelect && phase != LobbyPhase.Tactics))
                throw new FormatException("Invalid retry phase.");
            if ((flags & OpeningFlag) != 0 && phase != LobbyPhase.Match) throw new FormatException("Invalid restart phase.");
            var opening = (flags & OpeningFlag) != 0 ? MatchOpening.Read(ref r, config) : null;
            string room = r.String();
            LobbyDraft draft = LobbyDraft.Read(ref r);
            int[] mods = ReadModTeams(ref r);
            int count = r.U8();
            if (count < MatchConfig.TeamCount || mods.Any(m => m >= count)) throw new FormatException("Bad team count.");
            byte[] music = { r.U8(), r.U8() };
            if (music[0] > MatchCommands.MaxTune || music[1] > MatchCommands.MaxTune) throw new FormatException("A tune is 0-127.");
            var result = new LobbyState(revision, slots, host, hash, config, series, phase, room, kits, picks, (flags & ClashFlag) != 0, draft)
                { ModTeams = mods, TeamCount = count, Music = music, HostInterval = interval,
                    Guests = guests, Invitation = invitation, ReturnAskedBy = requester, RequestedAction = requested, EndedEarly = ended != 0,
                    Reselecting = reselect, Opening = opening };
            if (!r.Rest.IsEmpty)
            {
                result.Tracks = new[] { r.String(), r.String() };
                result.MatchTrack = r.String();
                if (result.Tracks.Append(result.MatchTrack).Any(key => key.Length > 0 && !ValidTrack(key)))
                    throw new FormatException("Invalid NSF track key.");
                if (!r.Rest.IsEmpty) result.Career = CareerState.Read(ref r);
            }
            if (requester != 0)
            {
                bool allowed = requested switch
                {
                    ReturnAction.EndSeries => result.CanEndSeries(requester),
                    ReturnAction.Request => result.CanRequestReturn(requester),
                    ReturnAction.Rematch => result.CanRequestReturn(requester),
                    _ => false
                };
                if (!allowed) throw new FormatException("Invalid captain request.");
            }
            return result;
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

    /// <summary>0x11 C→S (protocol 3, E24): B action (1..12, E30.b), B argument <see cref="A"/>, B argument <see cref="B"/> (both 0..64;
    /// their meaning by action: NETPLAY.md §3).</summary>
    public sealed class LobbyRequest : Message
    {
        public LobbyRequest(LobbyAction action, int a = 0, int b = 0)
        {
            Wire.Range((int)action, (int)LobbyAction.Select, (int)LobbyAction.ToList, nameof(action));
            Wire.Range(a, 0, Welcome.MaxPlayerId, nameof(a));
            Wire.Range(b, 0, Welcome.MaxPlayerId, nameof(b));
            Action = action;
            A = (byte)a;
            B = (byte)b;
        }

        public override MessageType Type => MessageType.LobbyRequest;
        public LobbyAction Action { get; }
        public byte A { get; }
        public byte B { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8((byte)Action);
            w.U8(A);
            w.U8(B);
        }

        internal static LobbyRequest ReadBody(ref SpanReader r) => new LobbyRequest((LobbyAction)r.U8(), r.U8(), r.U8());
    }

    /// <summary>
    /// E24 (protocol 3, NETPLAY.md §3/§5): the captains' draft of the Room phase, the last part of LobbyState: B list count n (0..32),
    /// n × B player id (the common list), 2 × 6 × B player id or 0 (side 0's positions, then side 1's; 5 = keeper), 2 × B captain
    /// player id, B turn (0/1), 2 × B owed picks (0..12), 2 × B selected player id, B flags (bit0/bit1 side 0/1 captain ready,
    /// bits 2-3 reset asked: 0 none, 1 by side 0, 2 by side 1). 21 + n bytes.
    /// </summary>
    public sealed class LobbyDraft
    {
        public const int Positions = 6, MaxList = Welcome.MaxPlayers;
        private readonly byte[] _list, _at, _captain, _owed, _selected;

        public LobbyDraft(IReadOnlyList<int> list, int[,] at, int captain0, int captain1, int turn, int owed0, int owed1,
            int selected0, int selected1, bool ready0, bool ready1, int resetAskedBy)
        {
            if (list is null) throw new ArgumentNullException(nameof(list));
            if (at is null) throw new ArgumentNullException(nameof(at));
            if (list.Count > MaxList) throw new ArgumentException($"At most {MaxList} players in the list.", nameof(list));
            if (at.GetLength(0) != 2 || at.GetLength(1) != Positions) throw new ArgumentException("2 x 6 positions.", nameof(at));
            _list = new byte[list.Count];
            for (int i = 0; i < list.Count; i++) _list[i] = Id(list[i], nameof(list));
            _at = new byte[2 * Positions];
            for (int side = 0; side < 2; side++)
                for (int p = 0; p < Positions; p++) _at[side * Positions + p] = Id(at[side, p], nameof(at));
            _captain = new[] { Id(captain0, nameof(captain0)), Id(captain1, nameof(captain1)) };
            Wire.Range(turn, 0, 1, nameof(turn));
            Wire.Range(owed0, 0, 2 * Positions, nameof(owed0));
            Wire.Range(owed1, 0, 2 * Positions, nameof(owed1));
            Wire.Range(resetAskedBy, -1, 1, nameof(resetAskedBy));
            Turn = turn;
            _owed = new[] { (byte)owed0, (byte)owed1 };
            _selected = new[] { Id(selected0, nameof(selected0)), Id(selected1, nameof(selected1)) };
            _ready = new[] { ready0, ready1 };
            ResetAskedBy = resetAskedBy;
        }

        private readonly bool[] _ready;

        private static byte Id(int id, string name)
        {
            Wire.Range(id, 0, Welcome.MaxPlayerId, name);
            return (byte)id;
        }

        /// <summary>No players: an empty draft.</summary>
        public static LobbyDraft Empty { get; } = new LobbyDraft(Array.Empty<int>(), new int[2, Positions], 0, 0, 0, 0, 0, 0, 0, false, false, -1);

        /// <summary>The common list (player ids, in order).</summary>
        public IReadOnlyList<byte> List => _list;
        /// <summary>The player at <paramref name="side"/>'s position <paramref name="position"/> (0-5, 5 the keeper), 0 = empty (the AI).</summary>
        public int At(int side, int position) => _at[side * Positions + position];
        public int Captain(int side) => _captain[side];
        /// <summary>The side whose captain picks next from the list.</summary>
        public int Turn { get; }
        public int Owed(int side) => _owed[side];
        public int Selected(int side) => _selected[side];
        public bool Ready(int side) => _ready[side];
        /// <summary>The side whose captain asked for a reset, -1 when none.</summary>
        public int ResetAskedBy { get; }

        /// <summary>The side and position of <paramref name="playerId"/>, or (-1, -1) when the player is not placed.</summary>
        public (int Side, int Position) Place(int playerId)
        {
            for (int i = 0; i < _at.Length; i++)
                if (playerId != 0 && _at[i] == playerId) return (i / Positions, i % Positions);
            return (-1, -1);
        }

        internal void Write(ref SpanWriter w)
        {
            w.U8((byte)_list.Length);
            w.Bytes(_list);
            w.Bytes(_at);
            w.Bytes(_captain);
            w.U8((byte)Turn);
            w.Bytes(_owed);
            w.Bytes(_selected);
            w.U8((byte)((_ready[0] ? 1 : 0) | (_ready[1] ? 2 : 0) | (ResetAskedBy + 1) << 2));
        }

        internal static LobbyDraft Read(ref SpanReader r)
        {
            int n = r.U8();
            if (n > MaxList) throw new FormatException("Draft list too long.");
            var list = new int[n];
            for (int i = 0; i < n; i++) list[i] = r.U8();
            var at = new int[2, Positions];
            for (int side = 0; side < 2; side++)
                for (int p = 0; p < Positions; p++) at[side, p] = r.U8();
            int c0 = r.U8(), c1 = r.U8(), turn = r.U8(), o0 = r.U8(), o1 = r.U8(), s0 = r.U8(), s1 = r.U8(), flags = r.U8();
            if (flags >> 2 > 2) throw new FormatException("Unknown draft flags.");
            try
            {
                return new LobbyDraft(list, at, c0, c1, turn, o0, o1, s0, s1, (flags & 1) != 0, (flags & 2) != 0, (flags >> 2) - 1);
            }
            catch (ArgumentException e)
            {
                throw new FormatException(e.Message);
            }
        }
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

        /// <summary>The rotation belongs to the lobby, outside the recorded match configuration.</summary>
        public static byte[] SettingsPayload(MatchConfig config, int hostInterval)
        {
            Wire.Range(hostInterval, 0, Series.MaxHostInterval, nameof(hostInterval));
            var bytes = new byte[MatchConfig.Size + 1];
            config.Write(bytes);
            bytes[MatchConfig.Size] = (byte)hostInterval;
            return bytes;
        }
        private readonly byte[] _payload;

        public MenuEdit(MenuEditKind kind, ushort baseRevision, ReadOnlySpan<byte> payload)
        {
            Wire.Range((int)kind, (int)MenuEditKind.Settings, (int)MenuEditKind.SeatInvite, nameof(kind));
            Wire.Range(payload.Length, 0, kind == MenuEditKind.Career ? CareerBook.Limit + 1 : MaxPayload, nameof(payload));
            if (kind == MenuEditKind.Career)
            {
                int length = payload.IsEmpty ? -1 : (CareerAction)payload[0] switch
                {
                    CareerAction.Enter => 1,
                    CareerAction.Leave => 1,
                    CareerAction.Previous => 1,
                    CareerAction.Next => 1,
                    CareerAction.Accept => 1,
                    CareerAction.Decline => 1,
                    CareerAction.New => 1,
                    CareerAction.Position => 2,
                    CareerAction.Talk => 2,
                    CareerAction.Call => 2,
                    CareerAction.Favorite => 2,
                    CareerAction.Give => 3,
                    CareerAction.Swap => 3,
                    CareerAction.Tactics => 3,
                    CareerAction.Load when payload.Length > 1 => payload.Length,
                    _ => -1,
                };
                if (payload.Length != length) throw new ArgumentException("Invalid career command.", nameof(payload));
            }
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
            if (Kind == MenuEditKind.Career) w.U16((ushort)_payload.Length);
            else w.U8((byte)_payload.Length);
            w.Bytes(_payload);
        }

        internal static MenuEdit ReadBody(ref SpanReader r)
        {
            var kind = (MenuEditKind)r.U8();
            ushort revision = r.U16();
            return new MenuEdit(kind, revision, r.Bytes(kind == MenuEditKind.Career ? r.U16() : r.U8()));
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

        /// <summary>E7.m (protocol 4): config team 0's and 1's mod team (registry number from 14), -1 for a classic team: the server and
        /// every client build the match's team records from their registry (same gameplay hash, same registry).</summary>
        public int[] ModTeams { get; set; } = { -1, -1 };
        /// <summary>E20.e: the match's kits (presentation only: not in the start state hash).</summary>
        public MatchKits Kits { get; }
        public MatchConfig Config => MatchConfig.Read(_config);
        /// <summary>A fresh copy of the series each time.</summary>
        public Series Series => Series.Read(_series);
        public JapanSquad? Squad { get; set; }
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
            LobbyState.WriteModTeams(ref w, ModTeams);
            if (Squad != null) w.Bytes(Squad.Data);
        }

        internal static Start ReadBody(ref SpanReader r)
        {
            MatchConfig config = MatchConfig.Read(r.Bytes(MatchConfig.Size));
            Series series = Series.Read(r.Bytes(Series.Size));
            MatchKits kits = LobbyState.ReadKits(ref r);
            KitPick[] picks = LobbyState.ReadPicks(ref r);
            ushort seed = r.U16();
            ulong hash = r.U64();
            uint t0 = r.U32();
            return new Start(config, series, seed, hash, t0, kits, picks) { ModTeams = LobbyState.ReadModTeams(ref r),
                Squad = r.Rest.IsEmpty ? null : new JapanSquad(r.Bytes(JapanSquad.Size)) };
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

        /// <summary>Flag bit 4 (E30.b, protocol 8): a spectator (not in the list, never drafted; docs/UPDATES.md §5).</summary>
        public const byte SpectatorFlag = 16;

        public const byte MaxFlags = 31;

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
        public bool Spectator => (Flags & SpectatorFlag) != 0;
    }

    /// <summary>0x15 S→C (E5.f, developer 2026-12-09): the players in the room, so clients can show who holds a number and who watches:
    /// B count (0..64, E30.b), count × (B player id, B flags, S name), player ids ascending and distinct. Sent whenever it changes.</summary>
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
