using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 03:8339: per-player order handlers selected by $065C+X (jump table tbl_8359, 44 entries).
    /// Handlers are ported one by one; <see cref="Run"/> rejects an order whose handler is not.
    /// Each handler leaves the pending action in $0479+X and/or the movement angle in $04B0+X.
    /// </summary>
    public static partial class ClassicAiOrders
    {
        /// <summary>
        /// 03:8339 for player X: only when no action is pending ($0479+X negative) and the player is
        /// computer controlled ($0650+X negative). JMP ($2C) leaves the handler address in $2C/$2D.
        /// </summary>
        public static void Run(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, x);
            if (ram[0x479 + x] < 0x80 || ram[0x650 + x] < 0x80) return;
            int order = ram[0x65C + x];
            int y = (order << 1) & 0xFF;
            ram[0x2C] = B3(rom, 0x8359 + y); ram[0x2D] = B3(rom, 0x835A + y);
            Handler(ram, x, order, rom);
        }

        /// <summary>True when the order's handler is ported.</summary>
        public static bool Supports(int order) =>
            order <= 0x2B;

        /// <summary>The handler for <paramref name="order"/> without the 8339 gate (for verification).</summary>
        public static void Handler(Span<byte> ram, int x, int order, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, x);
            switch (order)
            {
                case 0x00: Idle(ram, x); break;
                case 0x01: FollowSlot(ram, x, rom); break;
                case 0x02: Hold(ram, x); break;
                case 0x03: case 0x06: Challenge(ram, x, rom); break;
                case 0x04: Stand(ram, x); break;
                case 0x05: KeeperIntercept(ram, x, rom); break;
                case 0x07: case 0x21: Mark(ram, x, rom); break;
                case 0x08: Press(ram, x, rom); break;
                case 0x09: Tackle(ram, x, rom); break;
                case 0x0A: Formation(ram, x, rom); break;
                case 0x0B: SetPiecePosition(ram, x, rom); break;
                case 0x0C: Support(ram, x, rom); break;
                case 0x0D: KeeperPosition(ram, x, rom); break;
                case 0x0E: KeeperDive(ram, x, rom); break;
                case 0x0F: Carry(ram, x, rom); break;
                case 0x10: PassDirection(ram, x); break;
                case 0x11: case 0x12: case 0x13: PassSearch(ram, x, rom); break;
                case 0x14: ShotLine(ram, x, rom); break;
                case 0x15: case 0x18: case 0x1C: ChaseForSetPiece(ram, x, rom); break;
                case 0x16: case 0x19: case 0x1E: GoToSetPiecePoint(ram, x, rom); break;
                case 0x17: ram[0x479 + x] = 0x16; break;
                case 0x1A: case 0x1F: SetPieceKick(ram, x); break;
                case 0x1B: AlignWithBall(ram, x, rom); break;
                case 0x1D: AlignWithSetPiece(ram, x, rom); break;
                case 0x20: case 0x22: GoalSide(ram, x, rom); break;
                case 0x23: Shoot(ram, x, rom); break;
                case 0x24: ChaseBall(ram, x, rom); break;
                case 0x25: ChaseShot(ram, x, rom); break;
                case 0x26: SprintUpfield(ram, x, rom); break;
                case 0x27: KeeperToSpot(ram, x, rom); break;
                case 0x28: KeeperRunOut(ram, x, rom); break;
                case 0x29: KeepInField(ram, x, rom); break;
                case 0x2A: PressDeepOwner(ram, x, rom); break;
                case 0x2B: SpecialMode(ram, x, rom); break;
                default: throw new NotSupportedException($"AI order ${order:X2} is not ported.");
            }
        }

        /// <summary>83B1 (order 0): stop ($0F while sprinting, else 1); angle $FF.</summary>
        private static void Idle(Span<byte> ram, int x)
        {
            ram[0x479 + x] = (ram[0x459 + x] & 0x7F) == 0x21 ? (byte)0x0F : (byte)1;
            ram[0x4B0 + x] = 0xFF;
        }

        /// <summary>8734 (order 4): action 9, angle $FF.</summary>
        private static void Stand(Span<byte> ram, int x)
        {
            ram[0x479 + x] = 9;
            ram[0x4B0 + x] = 0xFF;
        }

        /// <summary>873F (order 2): action $39 (negative state) or $0A; team pass mark $067E from $067C (or team|$10).</summary>
        private static void Hold(Span<byte> ram, int x)
        {
            ram[0x479 + x] = ram[0x486 + x] >= 0x80 ? (byte)0x39 : (byte)0x0A;
            int y = x & 1;
            byte a = ram[0x67C + y];
            if (a == 0xFF) a = (byte)(y | 0x10);
            ram[0x67E + y] = a;
        }

        /// <summary>84B9 (orders 7, $21): chase the owner, or for order $21 the object from tbl_84C7+X.</summary>
        private static void Mark(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int y = ram[0x65C + x] == 0x21 ? B3(rom, 0x84C7 + x) : ram[0x4D6];
            ClassicAiTeam.ChaseObject(ram, x, y, rom);
        }

        /// <summary>Shared prelude of 84D1/8529: on difficulty 0 with $57 bit 7, side-1 players mostly just mark.</summary>
        private static bool HandicapMark(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if ((ram[0x57] & 3) != 0 || (ram[0x57] & 0x80) == 0 || (x & 1) == 0) return false;
            if (NesRandom.Next(ram) < 0x30) return false;
            Mark(ram, x, rom);
            return true;
        }

        /// <summary>84D1 (order 8): close in on the owner; beyond tbl_8525 by class, mark; else $42/$23 or 9B57.</summary>
        private static void Press(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if (HandicapMark(ram, x, rom)) return;
            int owner = ram[0x4D6];
            ram[0x1C] = ClassicAiMath.Distance(ram, x, owner);
            int y = ClassicAiTeam.TopBits(ram, x);
            if (ram[0x1C] >= B3(rom, 0x8525 + y)) { Mark(ram, x, rom); return; }
            if ((ram[0x4FD + x] & 0xC0) != 0xC0 && ram[0x486 + y] < 0x80) { ram[0x479 + x] = 0x23; return; }
            if (ram[0x486 + x] >= 0x80) ram[0x479 + x] = 0x42;
            else RunOrFace(ram, x);
        }

        /// <summary>8529 (order 9): tackle attempts gated by the $04F1+X ability bits, distance and class.</summary>
        private static void Tackle(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if (HandicapMark(ram, x, rom)) return;
            if ((ram[0x4F1 + x] & 0x40) != 0 && Close(ram, x))
            {
                ram[0x479 + x] = 0x19;
                return;
            }
            if ((ram[0x4F1 + x] & 0x02) != 0 && Close(ram, x))
            {
                ram[0x1E] = ram[0x1F] = 0;
                ClassicAiTeam.SteerToward(ram, x, rom);
                ram[0x479 + x] = 0x30;
                return;
            }
            int owner = ram[0x4D6];
            ram[0x1C] = ClassicAiMath.Distance(ram, x, owner);
            int y = ClassicAiTeam.TopBits(ram, x);
            if (ram[0x1C] >= B3(rom, 0x85A8 + y)) { Mark(ram, x, rom); return; }
            bool strong = (ram[0x4FD + x] & 0xC0) == 0xC0 || (ram[0x650 + x] & 0x0F) >= 0x0C;
            if (!strong)
            {
                if ((ram[0x4F1 + x] & 0x02) != 0) { RunOrFace(ram, x); return; }
                if ((ram[0x4F1 + x] & 0x08) == 0 && ram[0x486 + x] < 0x80) { ram[0x479 + x] = 0x22; return; }
            }
            if (ram[0x486 + x] >= 0x80) ram[0x479 + x] = 0x3B;
            else RunOrFace(ram, x);
        }

        /// <summary>85AC/85CD: owner within $30 × $20 ahead (offset via AE1A).</summary>
        private static bool Close(Span<byte> ram, int x)
        {
            ram[0x1F] = ram[0x4D6];
            OffsetToObject(ram, x);
            return ram[0x2A] < 0x30 && ram[0x2B] < 0x20 && ram[0x29] < 0x80;
        }

        /// <summary>85F7 (orders 3, 6): chase the ball unless an opponent is near and conditions send it to order $24.</summary>
        private static void Challenge(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x22] = (byte)x; ram[0x23] = (byte)((x ^ 1) & 1);
            ram[0x27] = 6; ram[0x28] = 0x0A; ram[0x29] = 2;
            ClassicAiMath.Nearest(ram);
            if (ram[0x2D] < 0x40)
            {
                if ((ram[0x3F4] | ram[0x410]) == 0 || (ram[0x650 + x] & 0x0F) >= 0x0E || ClassicAiTeam.TopBits(ram, x) >= 2)
                {
                    ChaseBall(ram, x, rom);
                    return;
                }
            }
            ClassicAiTeam.ChaseObject(ram, x, 0x0C, rom);
        }

        /// <summary>8636 (order $0A): formation slot from the team table (shifted $C0 forward when a teammate owns the ball deep), mirrored for odd teams.</summary>
        private static void Formation(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int index = (ram[0x530 + (x & 1)] & 3) << 1;
            ram[0x2C] = B3(rom, 0x86E6 + index); ram[0x2D] = B3(rom, 0x86E7 + index);
            int y = x >> 1;
            ram[0x620 + x] = Read(ram, rom, 0x2C, y); y += 6;
            ram[0x62C + x] = Read(ram, rom, 0x2C, y); y += 6;
            ram[0x638 + x] = Read(ram, rom, 0x2C, y); y += 6;
            ram[0x644 + x] = Read(ram, rom, 0x2C, y);
            if (((x ^ ram[0x4D6]) & 1) == 0 && (ram[0x492] & 0x40) != 0)
            {
                bool deep = ram[0x327 + ram[0x4D6]] >= 2;
                if ((x & 1) == 0 ? deep : !deep)
                {
                    int p = (ram[0x620 + x] | ram[0x62C + x] << 8) + 0xC0;
                    ram[0x620 + x] = (byte)p; ram[0x62C + x] = (byte)(p >> 8);
                }
            }
            if ((x & 1) != 0) MirrorSlot(ram, x);
            FollowSlot(ram, x, rom);
        }

        /// <summary>86C4 (order 1): steer to the slot; at rest, a 1/8 chance of a random walk direction.</summary>
        private static void FollowSlot(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
            if (ram[0x4B0 + x] != 0xFF) return;
            if (NesRandom.Next(ram) >= 0x20) return;
            ram[0x4B0 + x] = (byte)(NesRandom.Next(ram) & 0xE0);
            ram[0x479 + x] = 0x20;
        }

        /// <summary>8763 (order $0B): set-piece slot from tbl_B1F8 by the team's $0530.</summary>
        private static void SetPiecePosition(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x1C] = ram[0x530 + (x & 1)];
            int y = (ram[0x1C] & 3) << 1;
            ram[0x2C] = B3(rom, 0xB1F8 + y); ram[0x2D] = B3(rom, 0xB1F9 + y);
            y = ((ram[0x1C] >> 2) << 1) & 0xFF;
            ram[0x2E] = Read(ram, rom, 0x2C, y);
            ram[0x2F] = Read(ram, rom, 0x2C, (y + 1) & 0xFF);
            y = ((x >> 1) << 2) & 0xFF;
            for (int i = 0; i < 4; i++) ram[0x1C + i] = Read(ram, rom, 0x2E, (y + i) & 0xFF);
            if ((x & 1) != 0)
            {
                bool carry = false;
                ram[0x1D] = (byte)ClassicCpuSpace.Adc(ram[0x1D] ^ 0xFF, 1, ref carry);
                ram[0x1C] = (byte)ClassicCpuSpace.Adc(ram[0x1C] ^ 0xFF, 4, ref carry);
            }
            ram[0x62C + x] = ram[0x1C]; ram[0x620 + x] = ram[0x1D];
            ram[0x644 + x] = ram[0x1E]; ram[0x638 + x] = ram[0x1F];
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>
        /// 9158 (orders $20, $22): slot = position of the target (the ball, or tbl_84C7+X for $22)
        /// plus an offset from tbl_91CB.. picked by the direction (07:F691) from the target towards
        /// the team's goal anchor tbl_89D5...
        /// </summary>
        private static void GoalSide(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x1C] = ram[0x65C + x] == 0x22 ? B3(rom, 0x84C7 + x) : (byte)0x0C;
            int team = x & 1;
            ram[0x2E] = B3(rom, 0x89D5 + team); ram[0x2F] = B3(rom, 0x89D7 + team);
            ram[0x30] = B3(rom, 0x89D9 + team); ram[0x31] = B3(rom, 0x89DB + team);
            int t = ram[0x1C];
            if (t > 0x0C) throw new NotSupportedException("Order $22 target from tbl_84C7 is defined only for players 6..9.");
            int y = ClassicTargetGeometry.DirectionToPoint(ram, t, (byte)team, rom) >> 4;
            int px = (ram[0x314 + t] | ram[0x327 + t] << 8) + (B3(rom, 0x91CB + y) | B3(rom, 0x91DB + y) << 8);
            int py = (ram[0x34D + t] | ram[0x360 + t] << 8) + (B3(rom, 0x91EB + y) | B3(rom, 0x91FB + y) << 8);
            ram[0x2E] = (byte)px; ram[0x2F] = (byte)(px >> 8); ram[0x30] = (byte)py; ram[0x31] = (byte)(py >> 8);
            ram[0x620 + x] = ram[0x2E]; ram[0x62C + x] = ram[0x2F];
            ram[0x638 + x] = ram[0x30]; ram[0x644 + x] = ram[0x31];
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>87D1 (order $0C): slot = owner position + offset from tbl_9841, Y clamped to $30..$160.</summary>
        private static void Support(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int index = (ram[0x530 + (x & 1)] & 3) << 1;
            ram[0x2C] = B3(rom, 0x9841 + index); ram[0x2D] = B3(rom, 0x9842 + index);
            int y = (x << 2) & 0xFF;
            for (int i = 0; i < 4; i++) ram[0x1C + i] = Read(ram, rom, 0x2C, (y + i) & 0xFF);
            int owner = ram[0x4D6];
            int px = (ram[0x314 + owner] | ram[0x327 + owner] << 8) + (ram[0x1D] | ram[0x1C] << 8);
            ram[0x620 + x] = (byte)px; ram[0x62C + x] = (byte)(px >> 8);
            int py = (ram[0x34D + owner] | ram[0x360 + owner] << 8) + (ram[0x1F] | ram[0x1E] << 8);
            ram[0x638 + x] = (byte)py; ram[0x644 + x] = (byte)(py >> 8);
            byte hi = ram[0x644 + x];
            if (hi >= 0x80 || (hi == 0 && ram[0x638 + x] < 0x30)) { ram[0x644 + x] = 0; ram[0x638 + x] = 0x30; }
            else if (hi != 0 && ram[0x638 + x] >= 0x60) { ram[0x644 + x] = 1; ram[0x638 + x] = 0x60; }
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>
        /// 8858 (order $0D, keepers): the ball direction seen from the keeper's anchor (tbl_89D5.., the
        /// keeper position replaced temporarily) picks a slot row from tbl_8901 by class; a keeper
        /// below ground (Z low below $FB) gets action $30.
        /// </summary>
        private static void KeeperPosition(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            byte xl = ram[0x314 + x], xh = ram[0x327 + x], yl = ram[0x34D + x], yh = ram[0x360 + x];
            ram[0x314 + x] = B3(rom, 0x89CB + x); ram[0x327 + x] = B3(rom, 0x89CD + x);
            ram[0x34D + x] = B3(rom, 0x89CF + x); ram[0x360 + x] = B3(rom, 0x89D1 + x);
            ram[0x1C] = ClassicTargetGeometry.DirectionToObject(ram, x, 0x0C, rom);
            ram[0x360 + x] = yh; ram[0x34D + x] = yl; ram[0x327 + x] = xh; ram[0x314 + x] = xl;
            if (x != 0x0A) ram[0x1C] = (byte)((ram[0x1C] ^ 0xFF) + 1);
            int a = ram[0x1C] >= 0x80 ? 0x7F : ram[0x1C];
            ram[0x1C] = (byte)(a >> 4);
            int t = (x & 1) << 1;
            ram[0x2C] = B3(rom, 0x8901 + t); ram[0x2D] = B3(rom, 0x8902 + t);
            int y = (Flow.BotKeepers.Class(ram, x, ClassicAiTeam.TopBits(ram, x)) << 1) & 0xFF;   // E28.c
            ram[0x2E] = Read(ram, rom, 0x2C, y);
            ram[0x2F] = Read(ram, rom, 0x2C, (y + 1) & 0xFF);
            y = (ram[0x1C] << 2) & 0xFF;
            ram[0x62C + x] = Read(ram, rom, 0x2E, y);
            ram[0x620 + x] = Read(ram, rom, 0x2E, (y + 1) & 0xFF);
            ram[0x644 + x] = Read(ram, rom, 0x2E, (y + 2) & 0xFF);
            ram[0x638 + x] = Read(ram, rom, 0x2E, (y + 3) & 0xFF);
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
            if (ram[0x399 + x] >= 0x80 && ram[0x386 + x] < 0xFB) ram[0x479 + x] = 0x30;
        }

        /// <summary>
        /// 83CA (order 5, keepers): intercept the ball's line (<see cref="InterceptY"/>); a keeper whose
        /// intercept is off its box falls back to order $0D.
        /// </summary>
        private static void KeeperIntercept(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            InterceptY(ram, x);
            if (x >= 0x0A && (ram[0x22] != 0 || ram[0x21] < 0x90)) { KeeperPosition(ram, x, rom); return; }
            ram[0x638 + x] = ram[0x21]; ram[0x644 + x] = ram[0x22];
            if (x == 0x0A) { ram[0x620 + x] = 0xA0; ram[0x62C + x] = 0; }
            else { ram[0x620 + x] = 0x60; ram[0x62C + x] = 3; }
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>
        /// 840D: the ball's Y where it reaches player X's column: steps = X distance / |vx| (07:F4C1),
        /// then Y ± |vy| × steps (07:F59B) into $21/$22. Keeper $0A uses the reversed direction.
        /// </summary>
        public static void InterceptY(Span<byte> ram, int x)
        {
            ClassicActionTransition.Validate(ram, x);
            int dx, vx;
            if (x == 0x0A)
            {
                dx = (ram[0x320] | ram[0x333] << 8) - (ram[0x314 + x] | ram[0x327 + x] << 8);
                vx = (-(ram[0x3F4] | ram[0x402] << 8)) & 0xFFFF;
            }
            else
            {
                dx = (ram[0x314 + x] | ram[0x327 + x] << 8) - (ram[0x320] | ram[0x333] << 8);
                vx = ram[0x3F4] | ram[0x402] << 8;
            }
            ram[0x1D] = (byte)dx; ram[0x1E] = (byte)(dx >> 8);
            ram[0x2C] = (byte)vx; ram[0x2D] = (byte)(vx >> 8);
            ram[0x1C] = 0;
            ClassicUnsignedMath.Divide24By16(ram);
            ram[0x1F] = ram[0x1C];
            if (ram[0x41E] < 0x80) { ram[0x1D] = ram[0x41E]; ram[0x1C] = ram[0x410]; ram[0x1E] = 0; }
            else
            {
                int vy = (-(ram[0x410] | ram[0x41E] << 8)) & 0xFFFF;
                ram[0x1C] = (byte)vy; ram[0x1D] = (byte)(vy >> 8);
            }
            ClassicAiMath.Multiply24By8(ram);
            int by = ram[0x359] | ram[0x36C] << 8, d = ram[0x21] | ram[0x22] << 8;
            int r = ram[0x41E] < 0x80 ? by + d : by - d;
            ram[0x21] = (byte)r; ram[0x22] = (byte)(r >> 8);
        }

        /// <summary>
        /// 92EC (order $24): chase the ball. A low ball uses a distance-based prediction; otherwise the
        /// $0524 lead minus the class step, or (on a negative RNG roll with the ball within $30) a direct
        /// approach that faces the ball (action $30 when aligned).
        /// </summary>
        private static void ChaseBall(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            const int ball = 0x0C;
            bool low = ram[0x399 + ball] >= 0x80 || (ram[0x399 + ball] | ram[0x386 + ball]) < 0x18;
            if (low)
            {
                ram[0x1C] = (byte)(ClassicAiMath.Distance(ram, x, ball) >> 3);
                ClassicAiTeam.PredictPosition(ram, ball);
                ClassicAiTeam.TargetOffset(ram, x);
                ClassicAiTeam.ChaseAction(ram, x, rom);
                return;
            }
            int y = ClassicAiTeam.TopBits(ram, x);
            ram[0x1C] = (byte)y;
            bool direct = B3(rom, 0x936E + y) >= ram[0x524] && NesRandom.Next(ram) >= 0x80
                          && ClassicAiMath.Distance(ram, x, ball) < 0x30;
            if (!direct)
            {
                int lead = ram[0x524] - ram[0x1C];
                ram[0x1C] = (byte)((lead & 0x80) != 0 ? 0 : lead);
                ClassicAiTeam.PredictPosition(ram, ball);
                ClassicAiTeam.HandicapTarget(ram, x);
                ClassicAiTeam.TargetOffset(ram, x);
                ClassicAiTeam.ChaseAction(ram, x, rom);
                return;
            }
            ram[0x1F] = ball;
            OffsetToObject(ram, x);
            ClassicAiTeam.SteerToward(ram, x, rom);
            ram[0x1F] = ram[0x1E] = B3(rom, 0x9372 + ball);
            ClassicAiTeam.SteerToward(ram, x, rom);
            byte angle = ram[0x4B0 + x];
            if (angle == 0xFF || angle == ram[0x496 + x]) ram[0x479 + x] = 0x30;
            else RunOrFace(ram, x);
        }

        /// <summary>9B57: action $30 when already facing the target angle, else run ($21 off-axis, $20).</summary>
        private static void RunOrFace(Span<byte> ram, int x)
        {
            byte angle = ram[0x4B0 + x];
            if (angle == ram[0x496 + x]) ram[0x479 + x] = 0x30;
            else ram[0x479 + x] = (angle & 0x70) != 0 ? (byte)0x21 : (byte)0x20;
        }

        /// <summary>AE1A: target = position of object $1F, then 03:AE4B for X (Y preserved).</summary>
        private static void OffsetToObject(Span<byte> ram, int x)
        {
            int o = ram[0x1F];
            ram[0x32] = ram[0x314 + o]; ram[0x33] = ram[0x327 + o];
            ram[0x34] = ram[0x34D + o]; ram[0x35] = ram[0x360 + o];
            ClassicAiTeam.TargetOffset(ram, x);
        }

        /// <summary>86AF..86C1: slot X mirrored: lo = -lo, hi = ~hi + 4 + carry.</summary>
        private static void MirrorSlot(Span<byte> ram, int x)
        {
            bool carry = false;
            ram[0x620 + x] = (byte)ClassicCpuSpace.Adc(ram[0x620 + x] ^ 0xFF, 1, ref carry);
            ram[0x62C + x] = (byte)ClassicCpuSpace.Adc(ram[0x62C + x] ^ 0xFF, 4, ref carry);
        }

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int zp, int y) =>
            ClassicCpuSpace.Read(ram, rom, (ram[zp] | ram[zp + 1] << 8) + (y & 0xFF), 3);

        private static byte B3(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(3, (ushort)address));
    }
}
