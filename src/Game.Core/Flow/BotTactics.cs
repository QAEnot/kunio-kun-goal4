using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E28.e: the bots read the game and change tactics by level (developer, 2026-12-16), not in the ROM or in T358. Runs after the team
    /// orders of 03:8015 (03:81A9) and before the requests (03:A017), so a human's request still wins, at Medium and Hard in a match with
    /// <see cref="MatchRules"/>, on field players the AI plays (<c>$0650+X</c> bit 7) and never on keepers. It only picks among the
    /// original's orders (03:8339) and shortens the original's decision timers <c>$0668+X</c>:
    /// <list type="bullet">
    /// <item>a dangerous carrier (an opponent field player with the ball in the team's half, Medium: its third) draws the nearest free
    /// teammates to tackle ($09), one more than the original at Medium, two at Hard;</item>
    /// <item>the closer the end of the second half (or of overtime), the shorter the timers' reload nibble (Medium −1, Hard up to −2),
    /// and at Hard one more tackler in the last quarter;</item>
    /// <item>a team ahead drops back: idle players take the goal side of the ball ($20) and at Hard the forwards' second line stays in
    /// formation ($0A) while the team attacks; a team behind attacks regardless of positions: every field player supports the carrier
    /// ($0C), at Medium the forwards' lines only.</item>
    /// </list>
    /// Medium reads the score only in the second half's last half, Hard from the second half's start. The numbers are own rules tuned by
    /// measurement (tasks/E28-bot-levels/e-tactics/NOTES.md).
    /// </summary>
    internal static class BotTactics
    {
        /// <summary>Research only (BotTacticsTests): the tactics' level by side apart from the match's; Normal switches them off.</summary>
        [ThreadStatic] internal static BotSpeed[]? t_sides;

        /// <summary>Research only: rules switched off (1 tacklers, 2 timers, 4 dropping back, 8 attacking).</summary>
        [ThreadStatic] internal static int t_off;

        private const int Tackle = 0x09, GoalSide = 0x20, Formation = 0x0A, Support = 0x0C, SetPieceSlot = 0x0B;

        /// <summary>The X of the goal side <paramref name="team"/> defends: side 0 plays toward high X (03:A106 reads depth from X).</summary>
        private static int OwnGoalX(int team) => team == 0 ? 0x70 : 0x390;

        internal static BotSpeed Level(int team) => t_sides is { } sides ? sides[team] : T358Bots.Coaching(team);

        /// <summary>0 in the first half, 1 in the second half's (or overtime's) last half, 2 in its last quarter. Clock digits 07:D6E7.</summary>
        internal static int Stage(ReadOnlySpan<byte> ram)
        {
            if (!(ClassicStepState.Current is { Rules: { } rules }) || ram[0x559] == 0) return 0;
            int left = ram[0x5C1] * 60 + ram[0x5C0] * 10 + ram[0x5BF];
            int total = ram[0x559] < 2 ? rules.HalfSeconds : rules.OvertimeSeconds;
            if (left * 4 <= total) return 2;
            return left * 2 <= total ? 1 : 0;
        }

        /// <summary>Goals of <paramref name="team"/> minus the other's (the scores are BCD).</summary>
        internal static int Lead(ReadOnlySpan<byte> ram, int team) => Bcd(ram[0x52E + team]) - Bcd(ram[0x52E + (team ^ 1)]);

        private static int Bcd(byte v) => (v >> 4) * 10 + (v & 0x0F);

        /// <summary>After 03:81A9 in 03:8015 (play only, <c>$59</c> = 2).</summary>
        internal static void Apply(Span<byte> ram)
        {
            if (ram[0x59] != 2) return;
            int stage = Stage(ram);
            for (int team = 0; team < 2; team++)
            {
                BotSpeed level = Level(team);
                if (level == BotSpeed.Normal) continue;
                bool hard = level == BotSpeed.Hard;
                int own = hard ? stage : Min(stage, 1);
                if ((t_off & 2) == 0) Timers(ram, team, own);
                bool score = hard ? ram[0x559] != 0 : stage != 0;
                int lead = score ? Lead(ram, team) : 0;
                bool owned = (ram[0x492] & 0x40) != 0;
                int owner = ram[0x4D6];
                bool ours = owned && (owner & 1) == team;
                if ((t_off & 1) == 0 && owned && !ours && owner < 0x0A && Dangerous(ram, owner, team, hard))
                    Press(ram, team, owner, (hard ? 2 : 1) + (hard && stage == 2 ? 1 : 0) + (lead < 0 ? 1 : 0));
                if (lead > 0 && (t_off & 4) == 0) DropBack(ram, team, ours, hard);
                else if (lead < 0 && ours && (t_off & 8) == 0) Attack(ram, team, owner, hard);
            }
        }

        /// <summary>The reload nibble of <c>$0668+X</c> (the rank 03:8015 gave) less <paramref name="cut"/>, at least 1; the count capped at it.</summary>
        private static void Timers(Span<byte> ram, int team, int cut)
        {
            if (cut == 0) return;
            for (int x = team; x < 0x0A; x += 2)
            {
                if (ram[0x650 + x] < 0x80) continue;
                int reload = Max(1, (ram[0x668 + x] >> 4) - cut);
                int count = Min(ram[0x668 + x] & 0x0F, reload);
                ram[0x668 + x] = (byte)(reload << 4 | count);
            }
        }

        /// <summary>The carrier is in <paramref name="team"/>'s half (Medium: its third, $110 of the $320 between the goal lines).</summary>
        private static bool Dangerous(ReadOnlySpan<byte> ram, int owner, int team, bool hard)
        {
            int depth = Abs(X(ram, owner) - OwnGoalX(team));
            return depth <= (hard ? 0x190 : 0x110);
        }

        /// <summary>Teammates on the carrier (orders 3, 6, 7, 8, 9, $2A) made up to 1 + <paramref name="helpers"/> by the nearest free ones.</summary>
        private static void Press(Span<byte> ram, int team, int owner, int helpers)
        {
            int engaged = 0;
            for (int x = team; x < 0x0A; x += 2)
            {
                byte o = ram[0x65C + x];
                if (o == 3 || o == 6 || o == 7 || o == 8 || o == 9 || o == 0x2A) engaged++;
            }
            for (int want = 1 + helpers; engaged < want; engaged++)
            {
                int best = -1, bestDistance = int.MaxValue;
                for (int x = team; x < 0x0A; x += 2)
                {
                    if (ram[0x650 + x] < 0x80 || !Free(ram[0x65C + x])) continue;
                    int d = Distance(ram, x, owner);
                    if (d < bestDistance) { best = x; bestDistance = d; }
                }
                if (best < 0) return;
                ram[0x65C + best] = Tackle;
            }
        }

        private static bool Free(byte order) => order == 0 || order == Formation || order == GoalSide || order == Support || order == SetPieceSlot || order == 0x22;

        /// <summary>Ahead: idle players to the goal side of the ball; at Hard, while attacking, the second line ($0650 role $10) holds the formation.</summary>
        private static void DropBack(Span<byte> ram, int team, bool ours, bool hard)
        {
            for (int x = team; x < 0x0A; x += 2)
            {
                if (ram[0x650 + x] < 0x80) continue;
                int role = ram[0x650 + x] & 0x30;
                byte o = ram[0x65C + x];
                if (ours)
                {
                    if (hard && role == 0x10 && (o == Support || o == SetPieceSlot)) ram[0x65C + x] = Formation;
                }
                else if (o == Formation && (hard || role != 0)) ram[0x65C + x] = GoalSide;
            }
        }

        /// <summary>Behind, with the ball: field players in formation or at a slot support the carrier ($0C); Medium: roles 0 and $10 only.</summary>
        private static void Attack(Span<byte> ram, int team, int owner, bool hard)
        {
            for (int x = team; x < 0x0A; x += 2)
            {
                if (x == owner || ram[0x650 + x] < 0x80) continue;
                int role = ram[0x650 + x] & 0x30;
                byte o = ram[0x65C + x];
                if ((o == Formation || o == SetPieceSlot) && (hard || role < 0x20)) ram[0x65C + x] = Support;
            }
        }

        private static int X(ReadOnlySpan<byte> ram, int o) => ram[0x314 + o] | ram[0x327 + o] << 8;

        private static int Y(ReadOnlySpan<byte> ram, int o) => ram[0x34D + o] | ram[0x360 + o] << 8;

        /// <summary>max + min/2 of the axis distances (integer; RAM scratch untouched).</summary>
        private static int Distance(ReadOnlySpan<byte> ram, int a, int b)
        {
            int dx = Abs(X(ram, a) - X(ram, b)), dy = Abs(Y(ram, a) - Y(ram, b));
            return Max(dx, dy) + Min(dx, dy) / 2;
        }

        private static int Abs(int v) => v < 0 ? -v : v;

        private static int Min(int a, int b) => a < b ? a : b;

        private static int Max(int a, int b) => a > b ? a : b;
    }
}
