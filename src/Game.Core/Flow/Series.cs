using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// A minibattle series between two sides (E13.c; a side is the MatchConfig's team 0 or 1, whatever half it plays on): series score,
    /// teams each side already played (marked red in that side's list, still selectable), teams removed by autoban for both sides for the whole series, the current
    /// picks. It has no win limit; draws do not count (developer, 2026-12-01). Deterministic: the bans come from the seed, so peers with equal state stay equal.
    /// </summary>
    /// <remarks>
    /// Binary form, version 2, <see cref="Size"/> bytes, little-endian: 0 version; 1 flags (bit 0 same team allowed); 2-3 wins; 4-5 teams
    /// side 0 played (bit = team); 6-7 banned teams; 8-9 picks (FF = none); 10-13 generator state; 14-15 finished games; 16-17 teams side 1
    /// played.
    /// </remarks>
    public sealed class Series
    {
        public const byte Version = 2;
        public const int Size = 18;

        /// <summary>The score shown has two digits a side.</summary>
        public const int MaxWins = 99;

        public const int DefaultHostInterval = 2;
        public const int MaxHostInterval = 99;

        /// <summary>The team on the left for the next Minibattle. Zero keeps team 0 there.
        /// Draws count. Editing wins or returning to setup does not advance the turn.</summary>
        public static int HostForNextGame(int completedGames, int interval)
        {
            if (completedGames < 0) throw new ArgumentOutOfRangeException(nameof(completedGames));
            if (interval < 0 || interval > MaxHostInterval) throw new ArgumentOutOfRangeException(nameof(interval));
            return interval == 0 ? 0 : (completedGames / interval) & 1;
        }

        private const int AllTeams = (1 << MatchConfig.TeamCount) - 1;
        private const byte None = 0xFF;
        private readonly int[] _wins = new int[2];
        private readonly byte[] _picks = { None, None };
        private readonly int[] _used = new int[2];
        private int _banned, _games;
        private uint _state;

        public Series(uint seed, bool allowSameTeam = false)
        {
            _state = seed == 0 ? 0x9E3779B9u : seed;                            // xorshift has no way out of 0
            AllowSameTeam = allowSameTeam;
        }

        public bool AllowSameTeam { get; }

        /// <summary>Finished games, draws included.</summary>
        public int Games => _games;

        public int Wins(int side) => _wins[Side(side)];

        /// <summary>Sets the score by hand (the statistics editor of the team screen).</summary>
        public void SetWins(int side, int wins)
        {
            if (wins < 0 || wins > MaxWins) throw new ArgumentOutOfRangeException(nameof(wins));
            _wins[Side(side)] = wins;
        }

        /// <summary>The side has played a game of the series with the team, or it was marked by hand. Only a mark of that side
        /// (developer, 2026-12-02: a side's list marks only the teams it played); both sides can still pick it.</summary>
        public bool IsUsed(int side, int team) => (_used[Side(side)] >> Team(team) & 1) != 0;

        public void SetUsed(int side, int team, bool used)
        {
            int bit = 1 << Team(team);
            if (used) _used[Side(side)] |= bit;
            else _used[Side(side)] &= ~bit;
        }

        public bool IsBanned(int team) => (_banned >> Team(team) & 1) != 0;

        /// <summary>Draws the bans of the series: <paramref name="count"/> teams (0-<see cref="MatchConfig.MaxAutoban"/>), the same for both
        /// sides. Only before the first game; replaces an earlier draw and clears the picks.</summary>
        public void DrawBans(int count)
        {
            if (count < 0 || count > MatchConfig.MaxAutoban) throw new ArgumentOutOfRangeException(nameof(count));
            if (_games != 0) throw new InvalidOperationException("Autoban is drawn before the first game of a series.");
            int pool = AllTeams;
            _banned = 0;
            _picks[0] = _picks[1] = None;
            for (int i = 0; i < count; i++)
            {
                int n = Next(Count(pool)), team = 0;
                while (true)
                {
                    if ((pool >> team & 1) != 0 && n-- == 0) break;
                    team++;
                }

                pool &= ~(1 << team);
                _banned |= 1 << team;
            }
        }

        /// <summary>The side's team for the next game, or -1.</summary>
        public int Pick(int side) => _picks[Side(side)] == None ? -1 : _picks[side];

        public bool CanPick(int side, int team) => !IsBanned(team) && (AllowSameTeam || _picks[Side(side) ^ 1] != team);

        public void SetPick(int side, int team)
        {
            if (!CanPick(side, team)) throw new InvalidOperationException($"Team {team} cannot be picked.");
            _picks[side] = (byte)team;
        }

        public void ClearPick(int side) => _picks[Side(side)] = None;

        /// <summary>Records the game of the current picks: <paramref name="winner"/> 0 or 1, or -1 for a draw. Marks each side's team
        /// for that side and clears the picks; the bans stay.</summary>
        public void FinishGame(int winner)
        {
            if (winner < -1 || winner > 1) throw new ArgumentOutOfRangeException(nameof(winner));
            if (_picks[0] == None || _picks[1] == None) throw new InvalidOperationException("Both sides need a team.");
            if (winner >= 0 && _wins[winner] < MaxWins) _wins[winner]++;
            for (int side = 0; side < 2; side++)
            {
                _used[side] |= 1 << _picks[side];
                _picks[side] = None;
            }

            if (_games < ushort.MaxValue) _games++;
        }

        public byte[] ToBytes()
        {
            var b = new byte[Size];
            b[0] = Version;
            b[1] = (byte)(AllowSameTeam ? 1 : 0);
            b[2] = (byte)_wins[0];
            b[3] = (byte)_wins[1];
            Put16(b, 4, _used[0]);
            Put16(b, 6, _banned);
            b[8] = _picks[0];
            b[9] = _picks[1];
            Put16(b, 10, (int)(_state & 0xFFFF));
            Put16(b, 12, (int)(_state >> 16));
            Put16(b, 14, _games);
            Put16(b, 16, _used[1]);
            return b;
        }

        /// <summary>Rejects with <see cref="FormatException"/> anything <see cref="ToBytes"/> cannot produce (network input).</summary>
        public static Series Read(ReadOnlySpan<byte> b)
        {
            if (b.Length != Size) throw new FormatException($"A series is {Size} bytes.");
            if (b[0] != Version) throw new FormatException($"Unknown series version {b[0]}.");
            uint state = (uint)(Get16(b, 10) | Get16(b, 12) << 16);
            if (b[1] > 1 || b[2] > MaxWins || b[3] > MaxWins || state == 0) throw new FormatException("Invalid series.");
            var s = new Series(state, b[1] != 0) { _banned = Get16(b, 6), _games = Get16(b, 14) };
            s._used[0] = Get16(b, 4);
            s._used[1] = Get16(b, 16);
            for (int side = 0; side < 2; side++)
            {
                s._wins[side] = b[2 + side];
                s._picks[side] = b[8 + side];
            }

            if (((s._used[0] | s._used[1] | s._banned) & ~AllTeams) != 0 || Count(s._banned) > MatchConfig.MaxAutoban) throw new FormatException("Invalid series: team bits.");
            for (int side = 0; side < 2; side++)
            {
                byte p = s._picks[side];
                if (p != None && (p >= MatchConfig.TeamCount || !s.CanPick(side, p))) throw new FormatException("Invalid series: pick.");
            }

            return s;
        }

        private int Next(int bound)
        {
            // xorshift32; the bias of the remainder over a bound of 14 is below one in 10^8.
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (int)(_state % (uint)bound);
        }

        private static int Count(int bits)
        {
            int n = 0;
            for (; bits != 0; bits &= bits - 1) n++;
            return n;
        }

        private static int Side(int side) => side == 0 || side == 1 ? side : throw new ArgumentOutOfRangeException(nameof(side));

        private static int Team(int team) => team >= 0 && team < MatchConfig.TeamCount ? team : throw new ArgumentOutOfRangeException(nameof(team));

        private static void Put16(byte[] b, int at, int value)
        {
            b[at] = (byte)value;
            b[at + 1] = (byte)(value >> 8);
        }

        private static int Get16(ReadOnlySpan<byte> b, int at) => b[at] | b[at + 1] << 8;
    }
}
