using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>A field side in the current CPU image. Map a logical team through HostTeam before indexing.
    /// The roster index includes Japan's second group of six. Controller numbers are separate.</summary>
    public readonly ref struct ClassicTeamState
    {
        private readonly ReadOnlySpan<byte> _side;

        public ClassicTeamState(ReadOnlySpan<byte> ram, int side)
        {
            if (ram.Length != ClassicMatch.StateSize) throw new ArgumentException("Expected a complete CPU image.", nameof(ram));
            CheckSide(side);
            _side = ram.Slice(side);
        }

        internal const int SideFlagsOffset = ClassicLayout.Side.SideFlags, Identity = ClassicLayout.Side.Identity, Shape = ClassicLayout.Side.Formation, Plan = ClassicLayout.Side.Tactics;

        internal static void CheckSide(int side)
        {
            if ((uint)side > 1) throw new ArgumentOutOfRangeException(nameof(side));
        }

        internal static int RosterOffset(int position)
        {
            if ((uint)position >= TeamLineup.Positions) throw new ArgumentOutOfRangeException(nameof(position));
            return ClassicLayout.Table.Roster + 2 * position;
        }

        // The formation table uses the whole byte. Bit 0 marks the defending
        // side at kickoff. After a shootout these bytes mark the winner.
        internal byte SideFlags => _side[SideFlagsOffset];
        internal static int KickingSide(ReadOnlySpan<byte> ram) => ram[SideFlagsOffset] & 1;
        public int EngineTeam => _side[Identity] & 15;
        // $052C bit 7 selects lineup defaults and supplies the CPU bit in 00:BC68.
        internal byte SetupControlBit => (byte)(_side[Identity] & 0x80);
        public bool UsesStockLineup => SetupControlBit != 0;
        public Formation Formation => (Formation)_side[Shape];
        public byte Tactics => _side[Plan];
        public byte RosterIndex(int position) => _side[RosterOffset(position)];
    }

    /// <summary>Edits one side without touching interleaved opponents, scores or pad assignments.</summary>
    public readonly ref struct ClassicTeamEditor
    {
        private readonly Span<byte> _side;

        public ClassicTeamEditor(Span<byte> ram, int side)
        {
            ClassicRam.Validate(ram);
            ClassicTeamState.CheckSide(side);
            _side = ram.Slice(side);
        }

        internal void Initialize(int team, bool stock, TeamLineup lineup)
        {
            _side[ClassicTeamState.Identity] = (byte)(Teams.EngineTeam(team) | (stock ? 0x80 : 0));
            SetLineup(lineup, Teams.FirstCharacter(team));
        }

        internal void SetSideFlags(byte flags) => _side[ClassicTeamState.SideFlagsOffset] = flags;
        internal void ApplyKickoffFlag(byte flag) => _side[ClassicTeamState.Identity] |= flag;
        public void SetTactics(byte plan) => _side[ClassicTeamState.Plan] = plan;
        internal void SetRosterIndex(int position, byte character) => _side[ClassicTeamState.RosterOffset(position)] = character;

        internal void SetLineup(TeamLineup lineup, byte firstCharacter)
        {
            if (lineup is null) throw new ArgumentNullException(nameof(lineup));
            _side[ClassicTeamState.Shape] = (byte)lineup.Formation;
            for (int p = 0; p < TeamLineup.Positions; p++)
                SetRosterIndex(p, unchecked((byte)(firstCharacter + lineup.Characters[p])));
        }
    }
}
