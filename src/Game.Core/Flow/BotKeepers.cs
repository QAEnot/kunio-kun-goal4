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
    /// E28.d (the blind spots, tasks/E28-bot-levels/d-keeper-blind-spots/NOTES.md): the keeper meets the ball <see cref="Aim"/> pixels off
    /// its centre so the knock-away goes wide, not back to the shooter; it acts within <see cref="Reach"/> pixels whatever the ball's
    /// speed; at Hard it also knocks away a free ball rolling into the goal (<see cref="Rolling"/>).
    /// </summary>
    internal static class BotKeepers
    {
        /// <summary>Research only (BotKeeperTests): the keepers' level by side (index <c>X &amp; 1</c>) apart from the match's.</summary>
        [ThreadStatic] internal static BotSpeed[]? t_sides;

        /// <summary>Research only: the lead in steps, the action (0 = the rule) and the catch margin (0 = the level's) instead of the tuned values.</summary>
        [ThreadStatic] internal static int t_lead, t_action, t_margin, t_near, t_aim, t_reach, t_roll;

        /// <summary>The level of keeper <paramref name="x"/>: Normal for a field player, a keeper a human plays, or a match without rules.</summary>
        internal static BotSpeed Level(ReadOnlySpan<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            if (x < 0x0A || x > 0x0B || cpu.Slot(x).Control < 0x80) return BotSpeed.Normal;
            return t_sides is { } sides ? sides[x & 1] : T358Bots.Coaching(x);
        }

        private const int Ball = 0x0C;

        /// <summary>A powered shot (ball movement 5) coming at keeper <paramref name="x"/> within 64 steps, or null: steps to the keeper's X,
        /// the ball's Y then, the X velocity's sign.</summary>
        internal static (int Steps, int Y, bool Leftward)? Incoming(ReadOnlySpan<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.Slot(Ball).Movement & 0x7F) != 5 || (cpu.Ball.Health | cpu.Ball.ActionTimer) == 0) return null;
            int vx = (short)(cpu.Slot(Ball).VelocityX);
            int dx = (cpu.Slot(x).X) - (cpu.Slot(Ball).X);
            if (vx == 0 || (dx < 0) != (vx < 0)) return null;
            int adx = dx < 0 ? -dx : dx, avx = vx < 0 ? -vx : vx;
            int steps = (adx << 8) / avx;
            if (steps > 64) return null;
            int vy = (short)(cpu.Slot(Ball).VelocityY);
            int y = (cpu.Slot(Ball).Y) + ((vy * steps) >> 8);
            return (steps, y, vx < 0);
        }

        /// <summary>
        /// E28.d: a free ball without power (not owned, not a powered movement 5) that rolls or flies into keeper <paramref name="x"/>'s
        /// goal: its course crosses the goal line (06:BB89: X $70 / $390) between the posts (Y $95..$F3) within 64 steps. As
        /// <see cref="Incoming"/>, at the keeper's X.
        /// </summary>
        internal static (int Steps, int Y, bool Leftward)? Rolling(ReadOnlySpan<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.Ball.StateFlags & 0x40) != 0) return null;
            if ((cpu.Slot(Ball).Movement & 0x7F) == 5 && (cpu.Ball.Health | cpu.Ball.ActionTimer) != 0) return null;
            int vx = (short)(cpu.Slot(Ball).VelocityX);
            bool left = (x & 1) == 0;                                            // side 0 defends low X
            if (vx == 0 || (vx < 0) != left) return null;
            int bx = cpu.Slot(Ball).X, by = cpu.Slot(Ball).Y;
            int vy = (short)(cpu.Slot(Ball).VelocityY);
            int avx = vx < 0 ? -vx : vx;
            int line = left ? 0x70 : 0x390;
            int toLine = left ? bx - line : line - bx;
            if (toLine < 0) return null;
            int steps = (toLine << 8) / avx;
            if (steps > 64) return null;
            int y = by + ((vy * steps) >> 8);
            if (y < 0x95 || y > 0xF3) return null;
            int kx = cpu.Slot(x).X;
            int toKeeper = left ? bx - kx : kx - bx;
            if (toKeeper < 0) return null;
            int k = (toKeeper << 8) / avx;
            return (k, by + ((vy * k) >> 8), vx < 0);
        }

        /// <summary>After the order handlers of 03:8015: the shot reading of the Medium and Hard keepers.</summary>
        internal static void ReadShots(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Subscreen != 2) return;
            for (int x = 0x0A; x <= 0x0B; x++)
            {
                BotSpeed level = Level(ram, x);
                if (level == BotSpeed.Normal || cpu.Team(x).Direction >= 0x80) continue;     // the keeper's own play (06:AD41 category by $067C+X)
                if (Incoming(ram, x) is { } a) { ReadShot(ram, x, a, level, rom); continue; }
                int roll = t_roll != 0 ? t_roll : Roll;
                if (level != BotSpeed.Hard || roll < 0 || !(Rolling(ram, x) is { } b)) continue;
                if (roll == 1) ReadShot(ram, x, b, level, rom);
                else if (roll == 2) WalkTo(ram, x, b.Y, rom);
            }
        }

        /// <summary>The steps before the ball reaches the keeper's X when it jumps or dives (tuned, NOTES.md: 2 and 4 concede more).</summary>
        internal const int Lead = 3;

        /// <summary>
        /// E28.d: the keeper meets the ball off its centre by this many pixels, on the goal-middle side, so the knock-away 06:92D4 (Y velocity
        /// from the ball's Y less the keeper's, X velocity cut by twice that) sends the ball wide of the mouth instead of back to the shooter.
        /// </summary>
        internal const int Aim = 7;   // measured: 4 → 4.82, 7 → 3.38, 8 → 3.30, 9 → 4.36, 12 → 9.60 goals per 10k (0: 6.35)

        /// <summary>
        /// E28.d: the X distance at which the keeper jumps or dives whatever the ball's speed: a slow ball meets the keeper's contact box
        /// before <see cref="Lead"/> steps are left (a ball at 4 px per step hit the keeper 16 px out, movement $59).
        /// </summary>
        internal const int Reach = 24;

        /// <summary>E28.d, Hard: a free ball without power rolling into the goal (<see cref="Rolling"/>): 1 read as a shot, 2 walked to, -1 left to the original.</summary>
        internal const int Roll = 1;

        /// <summary>The middle of the goal mouth (06:BB89: Y $A4..$E4).</summary>
        private const int MouthMiddle = 0xC4;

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
            var cpu = ClassicImage.From(ram);
            int margin = t_margin != 0 ? t_margin : CatchMargin(level);
            int duel = ClassicCpuSpace.Bank06(rom, 0xB03C + (cpu.Slot(x).Behavior & 3)) + cpu.Slot(x).Health - cpu.Ball.Health;
            return duel >= margin;
        }

        private static void ReadShot(Span<byte> ram, int x, (int Steps, int Y, bool Leftward) a, BotSpeed level, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int movement = cpu.Slot(x).Movement & 0x7F;
            if (Deflecting(movement)) return;
            if (Catches(ram, x, rom, level)) return;
            int ky = cpu.Slot(x).Y;
            int aim = t_aim != 0 ? (t_aim < 0 ? 0 : t_aim) : Aim;
            int target = a.Y < MouthMiddle ? a.Y + aim : a.Y - aim;
            int dy = target - ky;
            byte face = a.Leftward ? (byte)0x40 : (byte)0xC0;                      // 04:B727: right $40, left $C0
            int lead = t_lead != 0 ? t_lead : Lead;
            int reach = t_reach != 0 ? (t_reach < 0 ? 0 : t_reach) : Reach;
            int gap = (cpu.Slot(x).X) - (cpu.Slot(Ball).X);
            if (a.Steps <= lead || (gap < 0 ? -gap : gap) <= reach)
            {
                int near = t_near != 0 ? t_near : Near;
                int action = t_action != 0 ? t_action : (dy < near && dy > -near ? 0x54 : 0x3E);
                cpu.Slot(x).QueuedAction = (byte)action;
                cpu.Slot(x).NewAngle = action == 0x28 || action == 0x3E ? (dy < 0 ? (byte)0x00 : (byte)0x80) : face;
                return;
            }
            WalkTo(ram, x, target, rom);
        }

        /// <summary>The keeper walks along its X to <paramref name="y"/> (the slot $0620.. and 03:AE37 / 03:985F).</summary>
        private static void WalkTo(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).TargetXLow = cpu.Slot(x).XLow; cpu.Slot(x).TargetXHigh = cpu.Slot(x).XHigh;
            cpu.Slot(x).TargetYLow = (byte)y; cpu.Slot(x).TargetYHigh = (byte)(y >> 8);
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>The keeper movements of contact category 7 (06:B097, keeper column): the ball is knocked away.</summary>
        internal static bool Deflecting(int movement) =>
            movement == 0x19 || movement == 0x22 || movement == 0x28 || movement == 0x2B || movement == 0x3B || movement == 0x3E ||
            movement == 0x41 || movement == 0x54 || movement == 0x5C;
    }
}
