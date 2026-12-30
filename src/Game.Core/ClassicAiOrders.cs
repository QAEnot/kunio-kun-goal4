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
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).QueuedAction < 0x80 || cpu.Slot(x).Control < 0x80) return;
            int order = cpu.Slot(x).AiOrder;
            int y = (order << 1) & 0xFF;
            cpu.Scratch[0x2C] = B3(rom, 0x8359 + y); cpu.Scratch[0x2D] = B3(rom, 0x835A + y);
            Handler(ram, x, order, rom);
        }

        /// <summary>True when the order's handler is ported.</summary>
        public static bool Supports(int order) =>
            order <= 0x2B;

        /// <summary>The handler for <paramref name="order"/> without the 8339 gate (for verification).</summary>
        public static void Handler(Span<byte> ram, int x, int order, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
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
                case 0x17: cpu.Slot(x).QueuedAction = 0x16; break;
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
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).QueuedAction = (cpu.Slot(x).Movement & 0x7F) == 0x21 ? (byte)0x0F : (byte)1;
            cpu.Slot(x).NewAngle = 0xFF;
        }

        // R5 07:AD0A consumes the side's request when the kick is committed.
        // Classic only cancels request 2 on the two order $25 exits (93DF/9455).
        private static void SetKickAction(Span<byte> ram, int x, byte action, bool chaseShot = false)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).QueuedAction = action;
            int side = x & 1;
            if (ClassicAiTeam.R5Player(ram, x) || (chaseShot && cpu.Team(side).Command == 2))
                cpu.Team(side).Command = 0xFF;
        }

        /// <summary>8734 (order 4): action 9, angle $FF.</summary>
        private static void Stand(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            SetKickAction(ram, x, 9);
            cpu.Slot(x).NewAngle = 0xFF;
        }

        /// <summary>873F (order 2): action $39 (negative state) or $0A; team pass mark $067E from $067C (or team|$10).</summary>
        private static void Hold(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            SetKickAction(ram, x, cpu.Slot(x).StateFlags >= 0x80 ? (byte)0x39 : (byte)0x0A);
            int y = x & 1;
            byte a = cpu.Team(y).Direction;
            // AD4C falls back to the controlled player if the caller supplied no direction.
            if (a == 0xFF && ClassicAiTeam.R5Player(ram, x) && cpu.Assignment(y) < 12)
                a = (byte)(cpu.Assignment(y) | 0x10);
            if (a == 0xFF) a = (byte)(y | 0x10);
            cpu.Team(y).Request = a;
        }

        /// <summary>84B9 (orders 7, $21): chase the owner, or for order $21 the object from tbl_84C7+X.</summary>
        private static void Mark(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int y = cpu.Slot(x).AiOrder == 0x21 ? B3(rom, 0x84C7 + x) : cpu.LastOwner;
            ClassicAiTeam.ChaseObject(ram, x, y, rom);
        }

        /// <summary>Shared prelude of 84D1/8529: on difficulty 0 with $57 bit 7, side-1 players mostly just mark.</summary>
        private static bool HandicapMark(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.Mode & 3) != 0 || (cpu.Mode & 0x80) == 0 || (x & 1) == 0) return false;
            if (NesRandom.Next(ram) < 0x30) return false;
            Mark(ram, x, rom);
            return true;
        }

        /// <summary>84D1 (order 8): close in on the owner; beyond tbl_8525 by class, mark; else $42/$23 or 9B57.</summary>
        private static void Press(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (HandicapMark(ram, x, rom)) return;
            int owner = cpu.LastOwner;
            cpu.Scratch[0x1C] = ClassicAiMath.Distance(ram, x, owner);
            int y = ClassicAiTeam.TopBits(ram, x);
            if (cpu.Scratch[0x1C] >= B3(rom, 0x8525 + y)) { Mark(ram, x, rom); return; }
            if ((cpu.Slot(x).Behavior & 0xC0) != 0xC0 && cpu.Slot(y).StateFlags < 0x80) { cpu.Slot(x).QueuedAction = 0x23; return; }
            if (cpu.Slot(x).StateFlags >= 0x80) cpu.Slot(x).QueuedAction = 0x42;
            else RunOrFace(ram, x);
        }

        /// <summary>8529 (order 9): tackle attempts gated by the $04F1+X ability bits, distance and class.</summary>
        private static void Tackle(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (HandicapMark(ram, x, rom)) return;
            if ((cpu.Slot(x).Skill & 0x40) != 0 && Close(ram, x))
            {
                cpu.Slot(x).QueuedAction = 0x19;
                return;
            }
            if ((cpu.Slot(x).Skill & 0x02) != 0 && Close(ram, x))
            {
                cpu.Scratch[0x1E] = cpu.Scratch[0x1F] = 0;
                ClassicAiTeam.SteerToward(ram, x, rom);
                cpu.Slot(x).QueuedAction = 0x30;
                return;
            }
            int owner = cpu.LastOwner;
            cpu.Scratch[0x1C] = ClassicAiMath.Distance(ram, x, owner);
            int y = ClassicAiTeam.TopBits(ram, x);
            if (cpu.Scratch[0x1C] >= B3(rom, 0x85A8 + y)) { Mark(ram, x, rom); return; }
            bool strong = (cpu.Slot(x).Behavior & 0xC0) == 0xC0 || (cpu.Slot(x).Control & 0x0F) >= 0x0C;
            if (!strong)
            {
                if ((cpu.Slot(x).Skill & 0x02) != 0) { RunOrFace(ram, x); return; }
                if ((cpu.Slot(x).Skill & 0x08) == 0 && cpu.Slot(x).StateFlags < 0x80) { cpu.Slot(x).QueuedAction = 0x22; return; }
            }
            if (cpu.Slot(x).StateFlags >= 0x80) cpu.Slot(x).QueuedAction = 0x3B;
            else RunOrFace(ram, x);
        }

        /// <summary>85AC/85CD: owner within $30 × $20 ahead (offset via AE1A).</summary>
        private static bool Close(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1F] = cpu.LastOwner;
            OffsetToObject(ram, x);
            return cpu.Scratch[0x2A] < 0x30 && cpu.Scratch[0x2B] < 0x20 && cpu.Scratch[0x29] < 0x80;
        }

        /// <summary>85F7 (orders 3, 6): chase the ball unless an opponent is near and conditions send it to order $24.</summary>
        private static void Challenge(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x22] = (byte)x; cpu.Scratch[0x23] = (byte)((x ^ 1) & 1);
            cpu.Scratch[0x27] = 6; cpu.Scratch[0x28] = 0x0A; cpu.Scratch[0x29] = 2;
            ClassicAiMath.Nearest(ram);
            if (cpu.Scratch[0x2D] < 0x40)
            {
                if ((cpu.Ball.VelocityXLow | cpu.Ball.VelocityYLow) == 0 || (cpu.Slot(x).Control & 0x0F) >= 0x0E || ClassicAiTeam.TopBits(ram, x) >= 2)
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
            var cpu = ClassicImage.From(ram);
            int index = (cpu.Team((x & 1)).Formation & 3) << 1;
            cpu.Scratch[0x2C] = B3(rom, 0x86E6 + index); cpu.Scratch[0x2D] = B3(rom, 0x86E7 + index);
            int y = x >> 1;
            cpu.Slot(x).TargetXLow = Read(ram, rom, 0x2C, y); y += 6;
            cpu.Slot(x).TargetXHigh = Read(ram, rom, 0x2C, y); y += 6;
            cpu.Slot(x).TargetYLow = Read(ram, rom, 0x2C, y); y += 6;
            cpu.Slot(x).TargetYHigh = Read(ram, rom, 0x2C, y);
            if (((x ^ cpu.LastOwner) & 1) == 0 && (cpu.Ball.StateFlags & 0x40) != 0)
            {
                bool deep = cpu.Slot(cpu.LastOwner).XHigh >= 2;
                if ((x & 1) == 0 ? deep : !deep)
                {
                    int p = (cpu.Slot(x).TargetX) + 0xC0;
                    cpu.Slot(x).TargetXLow = (byte)p; cpu.Slot(x).TargetXHigh = (byte)(p >> 8);
                }
            }
            if ((x & 1) != 0) MirrorSlot(ram, x);
            FollowSlot(ram, x, rom);
        }

        /// <summary>86C4 (order 1): steer to the slot; at rest, a 1/8 chance of a random walk direction.</summary>
        private static void FollowSlot(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
            if (cpu.Slot(x).NewAngle != 0xFF) return;
            if (NesRandom.Next(ram) >= 0x20) return;
            cpu.Slot(x).NewAngle = (byte)(NesRandom.Next(ram) & 0xE0);
            cpu.Slot(x).QueuedAction = 0x20;
        }

        /// <summary>8763 (order $0B): set-piece slot from tbl_B1F8 by the team's $0530.</summary>
        private static void SetPiecePosition(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = cpu.Team((x & 1)).Formation;
            int y = (cpu.Scratch[0x1C] & 3) << 1;
            cpu.Scratch[0x2C] = B3(rom, 0xB1F8 + y); cpu.Scratch[0x2D] = B3(rom, 0xB1F9 + y);
            y = ((cpu.Scratch[0x1C] >> 2) << 1) & 0xFF;
            cpu.Scratch[0x2E] = Read(ram, rom, 0x2C, y);
            cpu.Scratch[0x2F] = Read(ram, rom, 0x2C, (y + 1) & 0xFF);
            y = ((x >> 1) << 2) & 0xFF;
            for (int i = 0; i < 4; i++) cpu.Scratch[0x1C + i] = Read(ram, rom, 0x2E, (y + i) & 0xFF);
            if ((x & 1) != 0)
            {
                bool carry = false;
                cpu.Scratch[0x1D] = (byte)ClassicCpuSpace.Adc(cpu.Scratch[0x1D] ^ 0xFF, 1, ref carry);
                cpu.Scratch[0x1C] = (byte)ClassicCpuSpace.Adc(cpu.Scratch[0x1C] ^ 0xFF, 4, ref carry);
            }
            cpu.Slot(x).TargetXHigh = cpu.Scratch[0x1C]; cpu.Slot(x).TargetXLow = cpu.Scratch[0x1D];
            cpu.Slot(x).TargetYHigh = cpu.Scratch[0x1E]; cpu.Slot(x).TargetYLow = cpu.Scratch[0x1F];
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
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = cpu.Slot(x).AiOrder == 0x22 ? B3(rom, 0x84C7 + x) : (byte)0x0C;
            int team = x & 1;
            cpu.Scratch[0x2E] = B3(rom, 0x89D5 + team); cpu.Scratch[0x2F] = B3(rom, 0x89D7 + team);
            cpu.Scratch[0x30] = B3(rom, 0x89D9 + team); cpu.Scratch[0x31] = B3(rom, 0x89DB + team);
            int t = cpu.Scratch[0x1C];
            if (t > 0x0C) throw new NotSupportedException("Order $22 target from tbl_84C7 is defined only for players 6..9.");
            int y = ClassicTargetGeometry.DirectionToPoint(ram, t, (byte)team, rom) >> 4;
            int px = (cpu.Slot(t).X) + (B3(rom, 0x91CB + y) | B3(rom, 0x91DB + y) << 8);
            int py = (cpu.Slot(t).Y) + (B3(rom, 0x91EB + y) | B3(rom, 0x91FB + y) << 8);
            cpu.Scratch[0x2E] = (byte)px; cpu.Scratch[0x2F] = (byte)(px >> 8); cpu.Scratch[0x30] = (byte)py; cpu.Scratch[0x31] = (byte)(py >> 8);
            cpu.Slot(x).TargetXLow = cpu.Scratch[0x2E]; cpu.Slot(x).TargetXHigh = cpu.Scratch[0x2F];
            cpu.Slot(x).TargetYLow = cpu.Scratch[0x30]; cpu.Slot(x).TargetYHigh = cpu.Scratch[0x31];
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>87D1 (order $0C): slot = owner position + offset from tbl_9841, Y clamped to $30..$160.</summary>
        private static void Support(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int index = (cpu.Team((x & 1)).Formation & 3) << 1;
            cpu.Scratch[0x2C] = B3(rom, 0x9841 + index); cpu.Scratch[0x2D] = B3(rom, 0x9842 + index);
            int y = (x << 2) & 0xFF;
            for (int i = 0; i < 4; i++) cpu.Scratch[0x1C + i] = Read(ram, rom, 0x2C, (y + i) & 0xFF);
            int owner = cpu.LastOwner;
            int px = (cpu.Slot(owner).X) + (cpu.Scratch[0x1D] | cpu.Scratch[0x1C] << 8);
            cpu.Slot(x).TargetXLow = (byte)px; cpu.Slot(x).TargetXHigh = (byte)(px >> 8);
            int py = (cpu.Slot(owner).Y) + (cpu.Scratch[0x1F] | cpu.Scratch[0x1E] << 8);
            cpu.Slot(x).TargetYLow = (byte)py; cpu.Slot(x).TargetYHigh = (byte)(py >> 8);
            byte hi = cpu.Slot(x).TargetYHigh;
            if (hi >= 0x80 || (hi == 0 && cpu.Slot(x).TargetYLow < 0x30)) { cpu.Slot(x).TargetYHigh = 0; cpu.Slot(x).TargetYLow = 0x30; }
            else if (hi != 0 && cpu.Slot(x).TargetYLow >= 0x60) { cpu.Slot(x).TargetYHigh = 1; cpu.Slot(x).TargetYLow = 0x60; }
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>
        /// 8858 (order $0D, keepers): the ball direction seen from the keeper's anchor (tbl_89D5.., the
        /// keeper position replaced temporarily) picks a slot row from tbl_8901 by class; a keeper
        /// below ground (Z low below $FB, $F5 in R5) gets action $30.
        /// </summary>
        private static void KeeperPosition(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            byte xl = cpu.Slot(x).XLow, xh = cpu.Slot(x).XHigh, yl = cpu.Slot(x).YLow, yh = cpu.Slot(x).YHigh;
            cpu.Slot(x).XLow = B3(rom, 0x89CB + x); cpu.Slot(x).XHigh = B3(rom, 0x89CD + x);
            cpu.Slot(x).YLow = B3(rom, 0x89CF + x); cpu.Slot(x).YHigh = B3(rom, 0x89D1 + x);
            cpu.Scratch[0x1C] = ClassicTargetGeometry.DirectionToObject(ram, x, 0x0C, rom);
            cpu.Slot(x).YHigh = yh; cpu.Slot(x).YLow = yl; cpu.Slot(x).XHigh = xh; cpu.Slot(x).XLow = xl;
            if (x != 0x0A) cpu.Scratch[0x1C] = (byte)((cpu.Scratch[0x1C] ^ 0xFF) + 1);
            int a = cpu.Scratch[0x1C] >= 0x80 ? 0x7F : cpu.Scratch[0x1C];
            cpu.Scratch[0x1C] = (byte)(a >> 4);
            int t = (x & 1) << 1;
            cpu.Scratch[0x2C] = B3(rom, 0x8901 + t); cpu.Scratch[0x2D] = B3(rom, 0x8902 + t);
            bool r5 = x >= 10 && ClassicAiTeam.R5Player(ram, x);
            int kind = r5 ? Flow.R5Keepers.PositionClass(ram, x) : ClassicAiTeam.TopBits(ram, x);
            int y = kind << 1;
            cpu.Scratch[0x2E] = Read(ram, rom, 0x2C, y);
            cpu.Scratch[0x2F] = Read(ram, rom, 0x2C, (y + 1) & 0xFF);
            y = (cpu.Scratch[0x1C] << 2) & 0xFF;
            cpu.Slot(x).TargetXHigh = Read(ram, rom, 0x2E, y);
            cpu.Slot(x).TargetXLow = Read(ram, rom, 0x2E, (y + 1) & 0xFF);
            cpu.Slot(x).TargetYHigh = Read(ram, rom, 0x2E, (y + 2) & 0xFF);
            cpu.Slot(x).TargetYLow = Read(ram, rom, 0x2E, (y + 3) & 0xFF);
            if (r5) Flow.R5Keepers.AdjustPosition(ram, x, kind, y >> 2);
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
            if (cpu.Slot(x).ZHigh >= 0x80 && cpu.Slot(x).ZLow < (r5 ? 0xF5 : 0xFB)) cpu.Slot(x).QueuedAction = 0x30;
        }

        /// <summary>
        /// 83CA (order 5, keepers): intercept the ball's line (<see cref="InterceptY"/>); a keeper whose
        /// intercept is off its box falls back to order $0D.
        /// </summary>
        private static void KeeperIntercept(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            InterceptY(ram, x);
            if (x >= 0x0A && (cpu.Scratch[0x22] != 0 || cpu.Scratch[0x21] < 0x90)) { KeeperPosition(ram, x, rom); return; }
            cpu.Slot(x).TargetYLow = cpu.Scratch[0x21]; cpu.Slot(x).TargetYHigh = cpu.Scratch[0x22];
            if (x == 0x0A) { cpu.Slot(x).TargetXLow = 0xA0; cpu.Slot(x).TargetXHigh = 0; }
            else { cpu.Slot(x).TargetXLow = 0x60; cpu.Slot(x).TargetXHigh = 3; }
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>
        /// 840D: the ball's Y where it reaches player X's column: steps = X distance / |vx| (07:F4C1),
        /// then Y ± |vy| × steps (07:F59B) into $21/$22. Keeper $0A uses the reversed direction.
        /// </summary>
        public static void InterceptY(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            int dx, vx;
            if (x == 0x0A)
            {
                dx = (cpu.Ball.X) - (cpu.Slot(x).X);
                vx = (-(cpu.Ball.VelocityX)) & 0xFFFF;
            }
            else
            {
                dx = (cpu.Slot(x).X) - (cpu.Ball.X);
                vx = cpu.Ball.VelocityX;
            }
            cpu.Scratch[0x1D] = (byte)dx; cpu.Scratch[0x1E] = (byte)(dx >> 8);
            cpu.Scratch[0x2C] = (byte)vx; cpu.Scratch[0x2D] = (byte)(vx >> 8);
            cpu.Scratch[0x1C] = 0;
            ClassicUnsignedMath.Divide24By16(ram);
            cpu.Scratch[0x1F] = cpu.Scratch[0x1C];
            if (cpu.Ball.VelocityYHigh < 0x80) { cpu.Scratch[0x1D] = cpu.Ball.VelocityYHigh; cpu.Scratch[0x1C] = cpu.Ball.VelocityYLow; cpu.Scratch[0x1E] = 0; }
            else
            {
                int vy = (-(cpu.Ball.VelocityY)) & 0xFFFF;
                cpu.Scratch[0x1C] = (byte)vy; cpu.Scratch[0x1D] = (byte)(vy >> 8);
            }
            ClassicAiMath.Multiply24By8(ram);
            int by = cpu.Ball.Y, d = cpu.Scratch[0x21] | cpu.Scratch[0x22] << 8;
            int r = cpu.Ball.VelocityYHigh < 0x80 ? by + d : by - d;
            cpu.Scratch[0x21] = (byte)r; cpu.Scratch[0x22] = (byte)(r >> 8);
        }

        /// <summary>
        /// 92EC (order $24): chase the ball. A low ball uses a distance-based prediction; otherwise the
        /// $0524 lead minus the class step, or (on a negative RNG roll with the ball within $30) a direct
        /// approach that faces the ball (action $30 when aligned).
        /// </summary>
        private static void ChaseBall(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            const int ball = 0x0C;
            bool low = cpu.Slot(ball).ZHigh >= 0x80 || (cpu.Slot(ball).ZHigh | cpu.Slot(ball).ZLow) < 0x18;
            if (low)
            {
                cpu.Scratch[0x1C] = (byte)(ClassicAiMath.Distance(ram, x, ball) >> 3);
                ClassicAiTeam.PredictPosition(ram, ball);
                ClassicAiTeam.TargetOffset(ram, x);
                ClassicAiTeam.ChaseAction(ram, x, rom);
                return;
            }
            int y = ClassicAiTeam.TopBits(ram, x);
            cpu.Scratch[0x1C] = (byte)y;
            bool direct = B3(rom, 0x936E + y) >= cpu.FlightTimer && NesRandom.Next(ram) >= 0x80
                          && ClassicAiMath.Distance(ram, x, ball) < 0x30;
            if (!direct)
            {
                int lead = cpu.FlightTimer - cpu.Scratch[0x1C];
                cpu.Scratch[0x1C] = (byte)((lead & 0x80) != 0 ? 0 : lead);
                ClassicAiTeam.PredictPosition(ram, ball);
                ClassicAiTeam.HandicapTarget(ram, x);
                ClassicAiTeam.TargetOffset(ram, x);
                ClassicAiTeam.ChaseAction(ram, x, rom);
                return;
            }
            cpu.Scratch[0x1F] = ball;
            OffsetToObject(ram, x);
            AimForHighBall(ram, x, rom, chasing: true);
        }

        private static void AimForHighBall(Span<byte> ram, int x, ClassicPrgRom rom, bool chasing = false)
        {
            var cpu = ClassicImage.From(ram);
            // R5 06:934C and 946D call 9B4C to reload Y with the player's class.
            // Classic does an extra steering pass and leaves Y at the ball index.
            bool r5 = ClassicAiTeam.R5Player(ram, x);
            if (!r5) ClassicAiTeam.SteerToward(ram, x, rom);
            int index = r5 ? ClassicAiTeam.TopBits(ram, x) : 0x0C;
            cpu.Scratch[0x1F] = cpu.Scratch[0x1E] = B3(rom, 0x9372 + index);
            ClassicAiTeam.SteerToward(ram, x, rom);
            byte angle = cpu.Slot(x).NewAngle;
            if (angle != 0xFF && angle != cpu.Slot(x).MovementAngle) { RunOrFace(ram, x); return; }
            if (chasing && r5 && x >= 10 && !Flow.R5Keepers.CanJumpForBall(ram, x & 1)) return;
            cpu.Slot(x).QueuedAction = 0x30;
        }

        /// <summary>9B57: action $30 when already facing the target angle, else run ($21 off-axis, $20).</summary>
        private static void RunOrFace(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            byte angle = cpu.Slot(x).NewAngle;
            if (angle == cpu.Slot(x).MovementAngle) cpu.Slot(x).QueuedAction = 0x30;
            else cpu.Slot(x).QueuedAction = (angle & 0x70) != 0 ? (byte)0x21 : (byte)0x20;
        }

        /// <summary>AE1A: target = position of object $1F, then 03:AE4B for X (Y preserved).</summary>
        private static void OffsetToObject(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            int o = cpu.Scratch[0x1F];
            cpu.Scratch[0x32] = cpu.Slot(o).XLow; cpu.Scratch[0x33] = cpu.Slot(o).XHigh;
            cpu.Scratch[0x34] = cpu.Slot(o).YLow; cpu.Scratch[0x35] = cpu.Slot(o).YHigh;
            ClassicAiTeam.TargetOffset(ram, x);
        }

        /// <summary>86AF..86C1: slot X mirrored: lo = -lo, hi = ~hi + 4 + carry.</summary>
        private static void MirrorSlot(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            bool carry = false;
            cpu.Slot(x).TargetXLow = (byte)ClassicCpuSpace.Adc(cpu.Slot(x).TargetXLow ^ 0xFF, 1, ref carry);
            cpu.Slot(x).TargetXHigh = (byte)ClassicCpuSpace.Adc(cpu.Slot(x).TargetXHigh ^ 0xFF, 4, ref carry);
        }

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int zp, int y) =>
            ClassicCpuSpace.Read(ram, rom, ClassicImage.From(ram).ScratchWord(zp).Value + (y & 0xFF), 3);

        private static byte B3(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(3, (ushort)address));
    }
}
