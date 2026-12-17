using System;
using System.Collections.Generic;
using System.Text;

namespace Kunio.Game.Net.Messages
{
    /// <summary>E30.j: why the room waits (RoomInfo field 10, docs/UPDATES.md §5).</summary>
    public enum WaitingReason : byte
    {
        None = 0,
        TeamSelect = 1,
        LockerRoom = 2,
        Break = 3,
        Start = 4,
    }

    /// <summary>E30.j: one person of RoomInfo field 8: B side (0/1 the config team, <see cref="ListSide"/>, <see cref="SpectatorSide"/>),
    /// B flags, S name.</summary>
    public readonly struct RoomInfoPlayer : IEquatable<RoomInfoPlayer>
    {
        public const byte ListSide = 255, SpectatorSide = 254;
        public const byte CaptainFlag = 1, HostFlag = 2, DroppedFlag = 4, PlaysFlag = 8;

        public RoomInfoPlayer(byte side, byte flags, string name)
        {
            Side = side;
            Flags = flags;
            Name = Wire.CheckString(name, nameof(name));
        }

        public byte Side { get; }
        public byte Flags { get; }
        public string Name { get; }
        public bool Captain => (Flags & CaptainFlag) != 0;
        public bool Host => (Flags & HostFlag) != 0;
        public bool Dropped => (Flags & DroppedFlag) != 0;

        public bool Equals(RoomInfoPlayer other) => Side == other.Side && Flags == other.Flags && Name == other.Name;
        public override bool Equals(object? obj) => obj is RoomInfoPlayer p && Equals(p);
        public override int GetHashCode() => (Side * 397 ^ Flags) * 397 ^ (Name?.GetHashCode() ?? 0);
    }

    /// <summary>
    /// E30.j: the typed fields of <see cref="RoomInfo"/> (docs/UPDATES.md §5): 1 S room name, 2 B phase (<see cref="LobbyPhase"/>), 3 S server
    /// game version, 4 2 × S team names, 5 2 × B score, 6 U16 match clock (s, the half's time left), 7 B half (1-4), 8 B count ×
    /// <see cref="RoomInfoPlayer"/>, 9 B spectator count, 10 B <see cref="WaitingReason"/>, 11 2 × B team (registry number, 255 none:
    /// a client names a classic team in its own language). Teams, score and the players are by config team (0, 1). A null property is a
    /// field the server did not send. Ids this build does not know stay in <see cref="Unknown"/> (ignored, round-trip); a known id with
    /// a wrong length or a body that does not parse exactly is malformed (<see cref="FormatException"/>).
    /// </summary>
    public sealed class RoomInfoRecord
    {
        public const byte RoomNameField = 1, PhaseField = 2, GameVersionField = 3, TeamNamesField = 4, ScoreField = 5, ClockField = 6,
            HalfField = 7, PlayersField = 8, SpectatorsField = 9, WaitingField = 10, TeamsField = 11;

        public const byte NoTeam = 255;

        private static readonly UTF8Encoding Utf8 = Wire.Utf8;

        public ushort RecordVersion { get; set; } = RoomInfo.CurrentRecordVersion;
        public string? RoomName { get; set; }
        public LobbyPhase? Phase { get; set; }
        public string? GameVersion { get; set; }
        public string[]? TeamNames { get; set; }
        public int[]? Score { get; set; }
        public int? ClockSeconds { get; set; }
        public int? Half { get; set; }
        public IReadOnlyList<RoomInfoPlayer>? Players { get; set; }
        public int? Spectators { get; set; }
        public WaitingReason? Waiting { get; set; }
        public int[]? Teams { get; set; }

        /// <summary>The fields of a later record this build does not know.</summary>
        public MessageTail Unknown { get; set; } = MessageTail.Empty;

        private static bool IsKnown(byte id) => id >= RoomNameField && id <= TeamsField;

        /// <summary>Cuts <paramref name="text"/> to the 32 UTF-8 bytes of an S (whole characters).</summary>
        public static string Fit(string? text)
        {
            text ??= "";
            if (Utf8.GetByteCount(text) <= Wire.MaxStringBytes) return text;
            int n = text.Length;
            while (n > 0 && (Utf8.GetByteCount(text.Substring(0, n)) > Wire.MaxStringBytes || char.IsHighSurrogate(text[n - 1]))) n--;
            return text.Substring(0, n);
        }

        public RoomInfo ToMessage()
        {
            var fields = new List<KeyValuePair<byte, byte[]>>();
            if (RoomName != null) fields.Add(MessageTail.Field(RoomNameField, S(RoomName)));
            if (Phase is LobbyPhase phase) fields.Add(MessageTail.Field(PhaseField, new[] { (byte)phase }));
            if (GameVersion != null) fields.Add(MessageTail.Field(GameVersionField, S(GameVersion)));
            if (TeamNames != null) fields.Add(MessageTail.Field(TeamNamesField, Join(S(Pair(TeamNames, nameof(TeamNames))[0]), S(TeamNames[1]))));
            if (Score != null) fields.Add(MessageTail.Field(ScoreField, new[] { B(Pair(Score, nameof(Score))[0]), B(Score[1]) }));
            if (ClockSeconds is int clock)
            {
                Wire.Range(clock, 0, ushort.MaxValue, nameof(ClockSeconds));
                fields.Add(MessageTail.Field(ClockField, new[] { (byte)clock, (byte)(clock >> 8) }));
            }

            if (Half is int half) fields.Add(MessageTail.Field(HalfField, new[] { B(half) }));
            if (Players != null)
            {
                if (Players.Count > 255) throw new ArgumentException("At most 255 people.", nameof(Players));
                var bytes = new List<byte> { (byte)Players.Count };
                foreach (RoomInfoPlayer p in Players)
                {
                    bytes.Add(p.Side);
                    bytes.Add(p.Flags);
                    bytes.AddRange(S(p.Name ?? ""));
                }

                fields.Add(MessageTail.Field(PlayersField, bytes.ToArray()));
            }

            if (Spectators is int spectators) fields.Add(MessageTail.Field(SpectatorsField, new[] { B(spectators) }));
            if (Waiting is WaitingReason waiting) fields.Add(MessageTail.Field(WaitingField, new[] { (byte)waiting }));
            if (Teams != null) fields.Add(MessageTail.Field(TeamsField, new[] { B(Pair(Teams, nameof(Teams))[0]), B(Teams[1]) }));
            foreach (byte id in Unknown.Ids)
                if (IsKnown(id)) throw new ArgumentException($"Field {id} is typed, not unknown.", nameof(Unknown));
            return new RoomInfo(RecordVersion, Unknown.With(fields));
        }

        /// <summary>The typed fields of <paramref name="message"/>; a known field that does not parse throws <see cref="FormatException"/>.</summary>
        public static RoomInfoRecord Read(RoomInfo message)
        {
            if (message is null) throw new ArgumentNullException(nameof(message));
            MessageTail tail = message.Tail;
            var r = new RoomInfoRecord { RecordVersion = message.RecordVersion, Unknown = tail.Without(IsKnown) };
            if (tail.Get(RoomNameField) is byte[] name) r.RoomName = OneString(name, "room name");
            if (tail.Get(PhaseField) is byte[] phase) r.Phase = (LobbyPhase)Fixed(phase, 1, "phase")[0];
            if (tail.Get(GameVersionField) is byte[] version) r.GameVersion = OneString(version, "game version");
            if (tail.Get(TeamNamesField) is byte[] teams)
            {
                int at = 0;
                string a = ReadS(teams, ref at, "team name"), b = ReadS(teams, ref at, "team name");
                if (at != teams.Length) throw new FormatException("RoomInfo team names: trailing bytes.");
                r.TeamNames = new[] { a, b };
            }

            if (tail.Get(ScoreField) is byte[] score) { Fixed(score, 2, "score"); r.Score = new int[] { score[0], score[1] }; }
            if (tail.Get(ClockField) is byte[] clock) { Fixed(clock, 2, "clock"); r.ClockSeconds = clock[0] | clock[1] << 8; }
            if (tail.Get(HalfField) is byte[] half) r.Half = Fixed(half, 1, "half")[0];
            if (tail.Get(PlayersField) is byte[] people)
            {
                if (people.Length < 1) throw new FormatException("RoomInfo players: no count.");
                int count = people[0], at = 1;
                var list = new List<RoomInfoPlayer>(count);
                for (int i = 0; i < count; i++)
                {
                    if (people.Length - at < 2) throw new FormatException("RoomInfo players: truncated.");
                    byte side = people[at], flags = people[at + 1];
                    at += 2;
                    list.Add(new RoomInfoPlayer(side, flags, ReadS(people, ref at, "player name")));
                }

                if (at != people.Length) throw new FormatException("RoomInfo players: trailing bytes.");
                r.Players = list;
            }

            if (tail.Get(SpectatorsField) is byte[] spectators) r.Spectators = Fixed(spectators, 1, "spectator count")[0];
            if (tail.Get(WaitingField) is byte[] waiting) r.Waiting = (WaitingReason)Fixed(waiting, 1, "waiting reason")[0];
            if (tail.Get(TeamsField) is byte[] numbers) { Fixed(numbers, 2, "teams"); r.Teams = new int[] { numbers[0], numbers[1] }; }
            return r;
        }

        private static T[] Pair<T>(T[] two, string name) =>
            two.Length == 2 ? two : throw new ArgumentException("Two values, by config team.", name);

        private static byte B(int value)
        {
            Wire.Range(value, 0, 255, nameof(value));
            return (byte)value;
        }

        private static byte[] S(string text)
        {
            Wire.CheckString(text, nameof(text));
            byte[] bytes = Utf8.GetBytes(text);
            var s = new byte[bytes.Length + 1];
            s[0] = (byte)bytes.Length;
            bytes.CopyTo(s, 1);
            return s;
        }

        private static byte[] Join(byte[] a, byte[] b)
        {
            var all = new byte[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }

        private static byte[] Fixed(byte[] value, int length, string what) =>
            value.Length == length ? value : throw new FormatException($"RoomInfo {what} is {length} byte{(length == 1 ? "" : "s")}.");

        private static string OneString(byte[] value, string what)
        {
            int at = 0;
            string s = ReadS(value, ref at, what);
            if (at != value.Length) throw new FormatException($"RoomInfo {what}: trailing bytes.");
            return s;
        }

        private static string ReadS(byte[] data, ref int at, string what)
        {
            if (data.Length - at < 1) throw new FormatException($"RoomInfo {what}: truncated.");
            int length = data[at];
            if (length > Wire.MaxStringBytes) throw new FormatException($"RoomInfo {what}: at most {Wire.MaxStringBytes} bytes.");
            if (data.Length - at - 1 < length) throw new FormatException($"RoomInfo {what}: truncated.");
            string s;
            try { s = Utf8.GetString(data, at + 1, length); }
            catch (ArgumentException e) { throw new FormatException($"RoomInfo {what}: " + e.Message); }
            at += 1 + length;
            return s;
        }
    }
}
