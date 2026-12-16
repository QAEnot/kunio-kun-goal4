using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E28.c: the keepers of the bot levels (developer, 2026-12-15/16), not in the ROM or in T358. They apply to every keeper the AI plays
    /// ($0A/$0B with <c>$0650+X</c> bit 7, <c>$067C+X</c> clear) at Medium and Hard in a match with <see cref="MatchRules"/>. The keeper reads
    /// a powered shot (ball movement 5, <c>$04F0</c>/<c>$04C9</c> set): it walks to the point where the ball crosses its X and, <see cref="Lead"/>
    /// steps before the ball gets there, jumps ($54: a human keeper's B in the air, 04:B737 context 5 class 1, and the close save of the
    /// original's best-class keepers at 03:89DD) or dives toward the point ($3E: A+B with up/down). Both are contact category 7 of 06:B097:
    /// 06:AF36 knocks the ball away (movement $10) with no power duel and no HP lost when the keeper faces the ball, while a catch (category
    /// 6, 06:AEAA) goes through the duel 06:AF63 and costs HP. Whether the keeper keeps the original's catch is the level's regulator
    /// (<see cref="CatchMargin"/>). The lead and the jump/dive split are tuned by measurement (tasks/E28-bot-levels/c-keeper-decisions/NOTES.md).
    /// </summary>
    internal static class BotKeepers
    {
        /// <summary>Research only (BotKeeperTests): the keepers' level by side (index <c>X &amp; 1</c>) apart from the match's.</summary>
        [ThreadStatic] internal static BotSpeed[]? t_sides;

        /// <summary>Research only: the lead in steps, the action (0 = the rule) and the catch margin (0 = the level's) instead of the tuned values.</summary>
        [ThreadStatic] internal static int t_lead, t_action, t_margin, t_near;

        /// <summary>The level of keeper <paramref name="x"/>: Normal for a field player, a keeper a human plays, or a match without rules.</summary>
        internal static BotSpeed Level(ReadOnlySpan<byte> ram, int x)
        {
            if (x < 0x0A || x > 0x0B || ram[0x650 + x] < 0x80) return BotSpeed.Normal;
            return t_sides is { } sides ? sides[x & 1] : T358Bots.Current;
        }

        private const int Ball = 0x0C;

        /// <summary>A powered shot (ball movement 5) coming at keeper <paramref name="x"/> within 64 steps, or null: steps to the keeper's X,
        /// the ball's Y then, the X velocity's sign.</summary>
        internal static (int Steps, int Y, bool Leftward)? Incoming(ReadOnlySpan<byte> ram, int x)
        {
            if ((ram[0x459 + Ball] & 0x7F) != 5 || (ram[0x4F0] | ram[0x4C9]) == 0) return null;
            int vx = (short)(ram[0x3E8 + Ball] | ram[0x3F6 + Ball] << 8);
            int dx = (ram[0x314 + x] | ram[0x327 + x] << 8) - (ram[0x314 + Ball] | ram[0x327 + Ball] << 8);
            if (vx == 0 || (dx < 0) != (vx < 0)) return null;
            int adx = dx < 0 ? -dx : dx, avx = vx < 0 ? -vx : vx;
            int steps = (adx << 8) / avx;
            if (steps > 64) return null;
            int vy = (short)(ram[0x404 + Ball] | ram[0x412 + Ball] << 8);
            int y = (ram[0x34D + Ball] | ram[0x360 + Ball] << 8) + ((vy * steps) >> 8);
            return (steps, y, vx < 0);
        }

        /// <summary>After the order handlers of 03:8015: the shot reading of the Medium and Hard keepers.</summary>
        internal static void ReadShots(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0x59] != 2) return;
            for (int x = 0x0A; x <= 0x0B; x++)
            {
                BotSpeed level = Level(ram, x);
                if (level == BotSpeed.Normal || ram[0x67C + x] >= 0x80) continue;     // the keeper's own play (06:AD41 category by $067C+X)
                if (!(Incoming(ram, x) is { } a)) continue;
                ReadShot(ram, x, a, level, rom);
            }
        }

        /// <summary>The steps before the ball reaches the keeper's X when it jumps or dives (tuned, NOTES.md: 2 and 4 concede more).</summary>
        internal const int Lead = 3;

        /// <summary>The Y distance to the ball's crossing point within which the keeper jumps ($54) rather than dives ($3E).</summary>
        internal const int Near = 12;

        /// <summary>
        /// The catch regulator (developer, 2026-12-16: catching costs the keeper HP, so the keeper catches only in the extreme case and the
        /// catches set the level). Medium keeps the original's catch while its power duel (06:AF63, 06:AFD2: 06:B03C by skill + HP against the
        /// power <c>$04F0</c>) is lost by at most 24; Hard never catches a powered ball. Measured (NOTES.md): the more catches, the more goals.
        /// </summary>
        internal static int CatchMargin(BotSpeed level) => level == BotSpeed.Hard ? 0x7FFF : -24;

        /// <summary>The keeper keeps the original's catch of this ball (<see cref="CatchMargin"/>).</summary>
        internal static bool Catches(ReadOnlySpan<byte> ram, int x, ClassicPrgRom rom, BotSpeed level)
        {
            int margin = t_margin != 0 ? t_margin : CatchMargin(level);
            int duel = ClassicCpuSpace.Bank06(rom, 0xB03C + (ram[0x4FD + x] & 3)) + ram[0x4E4 + x] - ram[0x4F0];
            return duel >= margin;
        }

        private static void ReadShot(Span<byte> ram, int x, (int Steps, int Y, bool Leftward) a, BotSpeed level, ClassicPrgRom rom)
        {
            int movement = ram[0x459 + x] & 0x7F;
            if (Deflecting(movement)) return;
            if (Catches(ram, x, rom, level)) return;
            int ky = ram[0x34D + x] | ram[0x360 + x] << 8;
            int dy = a.Y - ky;
            byte face = a.Leftward ? (byte)0x40 : (byte)0xC0;                      // 04:B727: right $40, left $C0
            int lead = t_lead != 0 ? t_lead : Lead;
            if (a.Steps <= lead)
            {
                int near = t_near != 0 ? t_near : Near;
                int action = t_action != 0 ? t_action : (dy < near && dy > -near ? 0x54 : 0x3E);
                ram[0x479 + x] = (byte)action;
                ram[0x4B0 + x] = action == 0x28 || action == 0x3E ? (dy < 0 ? (byte)0x00 : (byte)0x80) : face;
                return;
            }
            ram[0x620 + x] = ram[0x314 + x]; ram[0x62C + x] = ram[0x327 + x];
            ram[0x638 + x] = (byte)a.Y; ram[0x644 + x] = (byte)(a.Y >> 8);
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>The keeper movements of contact category 7 (06:B097, keeper column): the ball is knocked away.</summary>
        internal static bool Deflecting(int movement) =>
            movement == 0x19 || movement == 0x22 || movement == 0x28 || movement == 0x2B || movement == 0x3B || movement == 0x3E ||
            movement == 0x41 || movement == 0x54 || movement == 0x5C;
    }
}
