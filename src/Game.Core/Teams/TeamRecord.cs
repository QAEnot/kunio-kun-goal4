using System;
using System.Collections.Generic;

namespace Kunio.Game.Core
{
    /// <summary>
    /// E7.i: the gameplay data of the team of one side (research/notes/TEAM_DATA.md §3). Core reads the original's team-indexed tables
    /// through it when the match has records (<see cref="ClassicStepState.Teams"/>), so a team is not limited to the ROM's 16 ids and the
    /// same team may play on both sides. Every value is the byte the original reads; the scratch RAM the original writes on the way
    /// (pointers, indexes) still comes from the side's team byte <c>$052C/$052D</c>, so a classic team's record
    /// (<see cref="FromClassic"/>) leaves the RAM byte-equal to the original. Constant for a match: a setting, not in snapshots.
    /// E7.n: the screen tables the team's art will give (E7.g: faces 05:BDF6/BE16, half-time title 05:9313 and line-up screen 05:98A8,
    /// score-screen poses 02:B4FF/B501, victory scene 02:B63F) are still read by <see cref="EngineId"/>; a custom team's
    /// <see cref="EngineId"/> is its template's, so it shows the template's screens until E7.g.
    /// </summary>
    public sealed class TeamRecord
    {
        /// <summary>Roster rows a record holds: the values of <c>$0532</c> (Japan's 12 characters; other teams use 0-5).</summary>
        public const int Rows = 12;

        /// <summary>Bytes of one roster row: HP, speed class, contact and AI class, skills (01:BC12).</summary>
        public const int RowSize = 4;

        private byte[] _roster = new byte[Rows * RowSize];
        private byte[] _supers = new byte[Rows * 2];
        private Shots.CustomSuper?[] _custom = new Shots.CustomSuper?[Rows];
        public IReadOnlyList<Flow.CustomSkill> CustomSkills { get; private set; } = Array.Empty<Flow.CustomSkill>();

        public void SetCustomSkills(IEnumerable<Flow.CustomSkill> skills)
        {
            var list = new List<Flow.CustomSkill>(skills);
            Flow.CustomSkill.ValidateSet(list);
            CustomSkills = list.AsReadOnly();
        }

        /// <summary>The original's team id written to the low nibble of <c>$052C/$052D</c>.</summary>
        public byte EngineId { get; private set; }

        /// <summary>01:BD18[2·id]: the roster pointer the original leaves in <c>$2C/$2D</c>.</summary>
        public ushort RosterPointer { get; private set; }

        /// <summary>Roster rows read (a classic roster may end before <see cref="Rows"/> where the ROM ranges end).</summary>
        public int RosterRows { get; private set; }

        /// <summary>00:BEF6[id]: ORed into <c>$052D</c> at kickoff (right side only, as the original).</summary>
        public byte KickoffFlag { get; set; }

        /// <summary>03:8DF5/8DF6[2·id]: the ball carrier's AI pair <c>$1D/$1E</c>.</summary>
        public byte CarrierAi0 { get; set; }

        /// <inheritdoc cref="CarrierAi0"/>
        public byte CarrierAi1 { get; set; }

        /// <summary>0-3: the AI table of 03:BAA1 (the original: <c>(id &amp; $0C) &gt;&gt; 2</c>).</summary>
        public byte AiGroup { get; set; }

        /// <summary>The AI's formation rule of the original's ids 6, 9, $A, $B, $E (03 AI team, <c>$0530</c> := 1).</summary>
        public bool ForceFormation1 { get; set; }

        /// <summary>05:BD18/BD19[2·id]: a computer side's tactics <c>$05D3</c> and formation <c>$0530</c> at the second half.</summary>
        public byte SecondHalfTactics { get; set; }

        /// <inheritdoc cref="SecondHalfTactics"/>
        public byte SecondHalfFormation { get; set; }

        /// <summary>E7.n: 05:BDD6/BDD7[2·id]: the original view's sprite palette sets (<c>$05AF</c> left; <c>$05B0/$05B1</c> right).</summary>
        public byte Palette0 { get; set; }

        /// <inheritdoc cref="Palette0"/>
        public byte Palette1 { get; set; }

        /// <summary>E7.n: false skips the scripted pose of goal and half-end scripts (02:A242; the original's team $F).</summary>
        public bool ScriptPose { get; set; }

        /// <summary>E7.n: 0-3, the field background group of <c>$05AD</c> (07:D01F; the original: <c>(id &amp; $0C) &gt;&gt; 2</c>).</summary>
        public byte FieldGroup { get; set; }

        /// <summary>E7.n: 05:BA8E[g]: the stadium <c>$0529</c> of a match where this team plays on the right (05:B9C4).</summary>
        public byte Stadium { get; set; }

        /// <summary>E7.n: 05:BA92[id]: the weather row ORed with the random 0-3 to pick the ground (05:BAA2) and the weather.</summary>
        public byte WeatherRow { get; set; }

        /// <summary>E7.n: 05:A6D1[<see cref="Stadium"/>]: the match song <c>$055A</c>.</summary>
        public byte Music { get; set; }

        /// <summary>Byte <paramref name="index"/> (0-3) of roster row <paramref name="row"/>.</summary>
        public byte Roster(int row, int index)
        {
            if ((uint)index >= RowSize) throw new ArgumentOutOfRangeException(nameof(index));
            if ((uint)row >= RosterRows) throw new InvalidOperationException($"Roster row {row} is not in the team record ({RosterRows} rows).");
            return _roster[row * RowSize + index];
        }

        /// <summary>Sets byte <paramref name="index"/> of roster row <paramref name="row"/>.</summary>
        public void SetRoster(int row, int index, byte value)
        {
            if ((uint)index >= RowSize) throw new ArgumentOutOfRangeException(nameof(index));
            if ((uint)row >= Rows) throw new ArgumentOutOfRangeException(nameof(row));
            _roster[row * RowSize + index] = value;
            if (row >= RosterRows) RosterRows = row + 1;
        }

        /// <summary>04:BD12[2·k]: the super of the character in roster row <paramref name="row"/> (k = $10 + row for the original's id 0,
        /// the id otherwise).</summary>
        public byte SuperId(int row) => _supers[Check(row) * 2];

        /// <summary>04:BD13[2·k]: the power the super adds.</summary>
        public byte SuperPower(int row) => _supers[Check(row) * 2 + 1];

        /// <summary>Sets the super and its power of roster row <paramref name="row"/>.</summary>
        public void SetSuper(int row, byte id, byte power)
        {
            _supers[Check(row) * 2] = id;
            _supers[row * 2 + 1] = power;
            _custom[row] = null;
        }

        /// <summary>E27.f: the custom super of roster row <paramref name="row"/> (null: <see cref="SuperId"/> names a classic super).
        /// The match gives it an id from $31 (<see cref="Shots.SuperTable"/>); <see cref="SuperPower"/> is its power.</summary>
        public Shots.CustomSuper? CustomSuper(int row) => _custom[Check(row)];

        /// <summary>E27.f: sets a custom super (or clears it with null) and its power for roster row <paramref name="row"/>.</summary>
        public void SetCustomSuper(int row, Shots.CustomSuper? super, byte power)
        {
            _custom[Check(row)] = super;
            _supers[row * 2 + 1] = power;
        }

        /// <summary>The super id the chooser (04:BA1B) takes for roster row <paramref name="row"/>: the custom super's first id in the
        /// match's table, else <see cref="SuperId"/>.</summary>
        internal byte MatchSuperId(int row) =>
            _custom[Check(row)] is { } s && ClassicStepState.Current?.CustomSupers?.IdOf(s.Key) is int id && id >= 0 ? (byte)id : SuperId(row);

        /// <summary>The record of the original's team <paramref name="engineId"/> (0-15), every value read from the ROM rows.</summary>
        public static TeamRecord FromClassic(ClassicPrgRom rom, int engineId)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if ((uint)engineId > 15) throw new ArgumentOutOfRangeException(nameof(engineId));
            int y = engineId << 1;
            var r = new TeamRecord
            {
                EngineId = (byte)engineId,
                RosterPointer = (ushort)(Read(rom, 1, 0xBD18 + y) | Read(rom, 1, 0xBD19 + y) << 8),
                KickoffFlag = Read(rom, 0, 0xBEF6 + engineId),
                CarrierAi0 = Read(rom, 3, 0x8DF5 + y),
                CarrierAi1 = Read(rom, 3, 0x8DF6 + y),
                AiGroup = (byte)((engineId & 0x0C) >> 2),
                ForceFormation1 = engineId == 6 || engineId == 0x0E || engineId == 9 || engineId == 0x0A || engineId == 0x0B,
                SecondHalfTactics = Read(rom, 5, 0xBD18 + y),
                SecondHalfFormation = Read(rom, 5, 0xBD19 + y),
                Palette0 = Read(rom, 5, 0xBDD6 + y),
                Palette1 = Read(rom, 5, 0xBDD7 + y),
                ScriptPose = engineId != 0x0F,
                FieldGroup = (byte)((engineId & 0x0C) >> 2),
                Stadium = Read(rom, 5, 0xBA8E + (engineId >> 2)),
                WeatherRow = Read(rom, 5, 0xBA92 + engineId),
            };
            r.Music = Read(rom, 5, 0xA6D1 + r.Stadium);
            for (int row = 0; row < Rows; row++)
            {
                try
                {
                    for (int i = 0; i < RowSize; i++) r.SetRoster(row, i, RosterByte(rom, r.RosterPointer + row * RowSize + i));
                }
                catch (ClassicDataMissingException) { break; }
            }
            for (int row = 0; row < Rows; row++)
            {
                int k = (engineId == 0 ? 0x10 + row : engineId) << 1 & 0xFF;      // 04:BA1B: ADC #$10 with the carry clear, ASL
                r.SetSuper(row, Read(rom, 4, 0xBD12 + k), Read(rom, 4, 0xBD13 + k));
            }
            return r;
        }

        /// <summary>E7.j: a copy with every value (a mod team starts from its template's record).</summary>
        public TeamRecord Clone()
        {
            var r = (TeamRecord)MemberwiseClone();
            r._roster = (byte[])_roster.Clone();
            r._supers = (byte[])_supers.Clone();
            r._custom = (Shots.CustomSuper?[])_custom.Clone();
            return r;
        }

        /// <summary>E7.j: the record's values in a fixed order, for the gameplay hash (docs/CONTENT_PACKS.md §6) and comparisons.</summary>
        public byte[] Canonical()
        {
            var b = new List<byte> { EngineId, (byte)RosterPointer, (byte)(RosterPointer >> 8), (byte)RosterRows };
            b.AddRange(_roster);
            b.AddRange(_supers);
            b.AddRange(new[] { KickoffFlag, CarrierAi0, CarrierAi1, AiGroup, (byte)(ForceFormation1 ? 1 : 0), SecondHalfTactics,
                SecondHalfFormation, Palette0, Palette1, (byte)(ScriptPose ? 1 : 0), FieldGroup, Stadium, WeatherRow, Music });
            for (int row = 0; row < Rows; row++)
                if (_custom[row] is { } s) { b.Add((byte)row); b.AddRange(s.Canonical()); }    // E27.f: nothing for a classic record
            if (CustomSkills.Count > 0)
            {
                b.Add(0xFF); // outside the range of custom super roster rows
                b.Add((byte)CustomSkills.Count);
                foreach (var skill in CustomSkills) skill.Canonical(b);
            }
            return b.ToArray();
        }

        /// <summary>The record of side <paramref name="side"/> (0 left, 1 right) of the step running on this thread; null when the match
        /// has no records (the original's tables are read).</summary>
        internal static TeamRecord? Current(int side) => ClassicStepState.Current?.Teams is { } teams ? teams[side & 1] : null;

        private static int Check(int row) => (uint)row < Rows ? row : throw new ArgumentOutOfRangeException(nameof(row));

        private static byte Read(ClassicPrgRom rom, int bank, int address) => rom.ReadByte(ClassicRomAddress.Source(bank, (ushort)address));

        // ClassicTeamStats.Read for a ROM address: $8000-$BFFF is bank 01, $C000- the fixed bank.
        private static byte RosterByte(ClassicPrgRom rom, int address)
        {
            address &= 0xFFFF;
            if (address >= 0x8000 && address < 0xC000) return Read(rom, 1, address);
            if (address >= 0xC000) return Read(rom, 7, address);
            throw new InvalidOperationException($"Roster pointer ${address:X4} is not ROM.");
        }
    }
}
