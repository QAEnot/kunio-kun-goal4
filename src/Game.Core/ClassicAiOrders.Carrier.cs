using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// The ball-carrier cluster of 03:8339: order $0F (8AC8, dribble along a route from tbl_B76E and
    /// choose run/pass/shot actions), the shared exits it jumps into (8BCE direction search, 8D04 run
    /// direction, 8DA2 team-type reaction tables via 9812, 8FBB pass search, 903E/920B shots) and the
    /// small orders $10..$1F and $23 that are entries into the same code.
    /// </summary>
    public static partial class ClassicAiOrders
    {
        /// <summary>8AC8 (order $0F).</summary>
        private static void Carry(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.Mode & 3) == 0 && NesRandom.Next(ram) < 4)
            {
                SetKickAction(ram, x, 0x0A);
                cpu.Team((x & 1)).Request = 0x10;
                return;
            }
            cpu.Scratch[0x2C] = (byte)(((cpu.Team((x & 1)).Formation & 3) << 4) | (x & 0x0E));
            int y = ((cpu.Scratch[0x2C] | (cpu.Slot(x).Health & 1)) << 1) & 0xFF;
            cpu.Scratch[0x2C] = B3(rom, 0xB76E + y); cpu.Scratch[0x2D] = B3(rom, 0xB76F + y);
            cpu.Scratch[0x2E] = (byte)(cpu.Slot(x).Control & 0x0F);
            int a = (cpu.Slot(x).Health & 7) - 3 + cpu.Scratch[0x2E];
            a = a < 0 ? 0 : a >= 0x10 ? 0x0F : a;
            cpu.Scratch[0x2E] = (byte)((a >> 1) & 0xFE);
            y = ((cpu.Slot(x).Behavior & 0xC0) >> 3) | cpu.Scratch[0x2E];
            cpu.Scratch[0x2E] = Read(ram, rom, 0x2C, y); cpu.Scratch[0x2F] = Read(ram, rom, 0x2C, y + 1);
            y = 0;
            byte first = Read(ram, rom, 0x2E, y);
            if (first >= 0x80)
            {
                cpu.Scratch[0x2E] = B3(rom, 0xB926); cpu.Scratch[0x2F] = B3(rom, 0xB927);
                int step = cpu.Slot(x).Health & 0x1F;
                if (step >= 0x1C) step = 0x1B;
                y = (step << 2) & 0xFF;
                first = Read(ram, rom, 0x2E, y);
                if (first >= 0x80) throw new NotSupportedException("03:8B48 loops forever on a negative fallback route entry.");
            }
            cpu.Slot(x).TargetXHigh = first;
            cpu.Slot(x).TargetXLow = Read(ram, rom, 0x2E, y + 1);
            cpu.Slot(x).TargetYHigh = Read(ram, rom, 0x2E, y + 2);
            cpu.Slot(x).TargetYLow = Read(ram, rom, 0x2E, y + 3);
            if ((x & 1) != 0) MirrorSlot(ram, x);
            ClassicAiTeam.SlotOffset(ram, x);
            cpu.Scratch[0x1E] = cpu.Scratch[0x1F] = 0x10;
            ClassicAiTeam.SteerToward(ram, x, rom);
            if ((cpu.Slot(x).Control & 0x40) != 0) { ShotLine(ram, x, rom); return; }
            ClassicAiTeam.ObstacleMasks(ram, x, rom);
            cpu.Scratch[0x1C] = B3(rom, 0x9AAE + (cpu.Slot(x).NewAngle >> 5));
            if (ClassicAiTeam.MaskTest(ram, x) == 0)
            {
                ClassicAiTeam.BendMask(ram, x);
                RunDirection(ram, x, rom);
                return;
            }
            BlockingSide(ram, x);
            Blocked(ram, x, rom);
        }

        /// <summary>9ABA: $2A = sign of (angle − X's new angle) for the first $2C triple within $20 of it.</summary>
        internal static void BlockingSide(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            // 03:9ABC uses absolute,Y. Only Y wraps (three INYs at 9AD0), so $0100..$012C
            // are ordinary data below ClassicCpuSpace.StackFloor. All 256 offsets occur once.
            for (int y = 0, n = 0; n < 256; y = (y + 3) & 0xFF, n++)
            {
                int d = (cpu.AiCandidateByte(y + 1) - cpu.Slot(x).NewAngle) & 0xFF;
                cpu.Scratch[0x1E] = (byte)d;
                int abs = d >= 0x80 ? (-d) & 0xFF : d;
                if (abs >= 0x21) continue;
                cpu.Scratch[0x2A] = d >= 0x80 ? (byte)0xFF : (byte)0;
                return;
            }
            throw new NotSupportedException("03:9ABA exhausted all offsets without a matching angle.");
        }

        /// <summary>8BCE..8D01: rotate the $1C mask away from the blocking side until 8F70 passes, then 8D04.</summary>
        private static void SearchDirection(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            // Each step: +n rotates right by n when $2A is positive (left when negative); −n the other way.
            ReadOnlySpan<sbyte> steps = stackalloc sbyte[] { 1, -2, 3, -4, 5, -6, -1 };
            foreach (sbyte step in steps)
            {
                bool right = (step > 0) == (cpu.Scratch[0x2A] < 0x80);
                int n = step > 0 ? step : -step;
                int m = cpu.Scratch[0x1C];
                cpu.Scratch[0x1C] = (byte)(right ? (m >> n | m << (8 - n)) : (m << n | m >> (8 - n)));
                if (ClassicAiTeam.MaskTest(ram, x) == 0) { RunDirection(ram, x, rom); return; }
            }
            throw new NotSupportedException("03:8D01 hangs when every direction is blocked.");
        }

        /// <summary>8D04: unless an opponent close behind closes in (then 8FBB), run toward the lowest mask bit.</summary>
        private static void RunDirection(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x2B] = cpu.Scratch[0x1C];
            int other = (x & 1) ^ 1;
            if (cpu.Team(other).Distance < 0x18 && ClassicAiTeam.MovingAway(ram, x, cpu.Team(other).Nearest) && (cpu.Team((x & 1)).Tactics & 3) == 0)
            {
                PassSearch(ram, x, rom);
                return;
            }
            cpu.Scratch[0x1C] = cpu.Scratch[0x2B];
            cpu.Scratch[0x1D] = (byte)(NesRandom.Next(ram) & 7);
            cpu.Slot(x).AiTimer = (byte)((cpu.Slot(x).AiTimer & 0xF0) | cpu.Scratch[0x1D] | 1);
            cpu.Scratch[0x1D] = 0;
            if (cpu.Scratch[0x1C] == 0) throw new NotSupportedException("03:8D47 loops forever on an empty direction mask.");
            while ((cpu.Scratch[0x1C] & 1) == 0) { cpu.Scratch[0x1C] >>= 1; cpu.Scratch[0x1D] += 0x20; }
            cpu.Slot(x).NewAngle = cpu.Scratch[0x1D];
            RunAction(ram, x, cpu.Scratch[0x1D]);
        }

        /// <summary>8D5E: run action for angle A ($0F while sprinting straight, $30 in a low jump, $20/$21).</summary>
        private static void RunAction(Span<byte> ram, int x, byte angle)
        {
            var cpu = ClassicImage.From(ram);
            bool jumping = (cpu.Slot(x).StateFlags & 0x20) != 0 && cpu.Slot(x).ZLow < 0xF0;
            byte action;
            if ((angle & 0x60) == 0)
                action = (cpu.Slot(x).Movement & 0x7F) == 0x21 ? (byte)0x0F : jumping ? (byte)0x30 : (byte)0x20;
            else
                action = jumping ? (byte)0x30 : Flow.T358Bots.Action(ram, x, 0x21, Flow.T358Bots.ForPlayer(x));   // E28.a: 07:A985 at 8D9E
            cpu.Slot(x).QueuedAction = action;
        }

        /// <summary>8DA2: reaction when the route is blocked, by difficulty, ability bits and the team-type table.</summary>
        private static void Blocked(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.Mode & 3) == 0) { SearchDirection(ram, x, rom); return; }
            if ((cpu.Slot(x).Skill & 4) != 0 && (cpu.Slot(x).VelocityXHigh | cpu.Slot(x).VelocityYHigh) != 0) { MoveOrJump(ram, x, rom); return; }
            if ((cpu.Slot(x).Skill & 0x80) != 0 && (cpu.Slot(x).MovementAngle & 0x60) != 0) { Dodge(ram, x); return; }
            int y = x & 1;
            if ((cpu.Team(y).Tactics & 3) == 0) { PassUnlessMode2(ram, x, y, rom); return; }
            y = ((cpu.Team((x & 1)).Identity & 0x0F) << 1) & 0xFF;
            TeamRecord? record = TeamRecord.Current(x & 1);                     // E7.i
            cpu.Scratch[0x1D] = record?.CarrierAi0 ?? B3(rom, 0x8DF5 + y); cpu.Scratch[0x1E] = record?.CarrierAi1 ?? B3(rom, 0x8DF6 + y);
            // 9812
            cpu.Scratch[0x1F] = (byte)((cpu.Slot(x).Behavior & 0xC0) >> 4);
            cpu.Scratch[0x20] = (byte)((cpu.RandomLow & 7) - 4);
            y = ((((cpu.Slot(x).Control + cpu.Scratch[0x20]) & 0x0F) >> 2 | cpu.Scratch[0x1F]) << 1) & 0xFF;
            cpu.Scratch[0x1F] = Read(ram, rom, 0x1D, y); cpu.Scratch[0x20] = Read(ram, rom, 0x1D, y + 1);
            y = (y + 1) & 0xFF;
            switch (cpu.Scratch[0x1F] | cpu.Scratch[0x20] << 8)
            {
                case 0x8EB5: SearchDirection(ram, x, rom); break;
                case 0x8EB8: PassUnlessMode2(ram, x, y, rom); break;
                case 0x8EC7: ShootUnlessMode8(ram, x, y, rom); break;
                case 0x8ED6: RunDirection(ram, x, rom); break;
                case 0x8ED9: cpu.Slot(x).QueuedAction = 0x10; break;
                case 0x8EDF: Dodge(ram, x); break;
                case 0x8F06: cpu.Slot(x).QueuedAction = 0x0F; break;
                case 0x8F0C: cpu.Slot(x).QueuedAction = 0x0D; break;
                case 0x8F12: MoveOrJump(ram, x, rom); break;
                case 0x8F2E: cpu.Slot(x).NewAngle += 0x80; RunAction(ram, x, cpu.Slot(x).NewAngle); break;
                case 0x8F3A: AirAction(ram, x, y, rom); break;
                default: throw new NotSupportedException($"03:983E target ${cpu.Scratch[0x1F] | cpu.Scratch[0x20] << 8:X4} is not ported.");
            }
        }

        /// <summary>8EB8: with ($05D3+Y &amp; 3) = 2 search a direction (8BCE), else the pass search 8FBB.</summary>
        private static void PassUnlessMode2(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.Team(y).Tactics & 3) == 2) SearchDirection(ram, x, rom);
            else PassSearch(ram, x, rom);
        }

        /// <summary>8EC7: with ($05D3+Y &amp; $0C) = 8 search a direction (8BCE), else the shot 920B.</summary>
        private static void ShootUnlessMode8(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.Team(y).Tactics & 0x0C) == 8) SearchDirection(ram, x, rom);
            else Shoot(ram, x, rom);
        }

        /// <summary>8EDF: action $24 with angle 0 or $80 by the side of object $2C (16-bit Y difference).</summary>
        private static void Dodge(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            int y = cpu.Scratch[0x2C];
            int d = (cpu.Slot(y).Y) - (cpu.Slot(x).Y);
            cpu.Slot(x).NewAngle = (d & 0x8000) != 0 ? (byte)0 : (byte)0x80;
            cpu.Slot(x).QueuedAction = 0x24;
        }

        /// <summary>8F12: $10 with state bit 4, 8BCE when the facing is $FF, else $30.</summary>
        private static void MoveOrJump(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.Slot(x).StateFlags & 0x10) != 0) { cpu.Slot(x).QueuedAction = 0x10; return; }
            if (cpu.Slot(x).MovementAngle == 0xFF) { SearchDirection(ram, x, rom); return; }
            cpu.Slot(x).QueuedAction = 0x30;
        }

        /// <summary>8F3A: 8BCE for mode 2; on the ground $10/$30; high in the air $39; else nothing.</summary>
        private static void AirAction(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.Team(y).Tactics & 3) == 2) { SearchDirection(ram, x, rom); return; }
            if (cpu.Slot(x).ZHigh >= 0x80 || cpu.Slot(x).ZLow == 0)
                cpu.Slot(x).QueuedAction = (cpu.Slot(x).StateFlags & 0x10) != 0 ? (byte)0x10 : (byte)0x30;
            else if (cpu.Slot(x).ZLow >= 0x0A) SetKickAction(ram, x, 0x39);
        }

        /// <summary>
        /// 8FBB (orders $11..$13): near the touch lines mark the side in $067E+X (X-indexed); else pass
        /// to the first teammate found in the $80 window that is not busy (actions 4, 5, $2D, $2E, $3C),
        /// starting at the second when $45 is negative; none → order 0 (83B1). Pending action $0A.
        /// </summary>
        private static void PassSearch(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            bool r5 = ClassicAiTeam.R5Player(ram, x);
            bool edge;
            if (cpu.Slot(x).YHigh == 0) edge = cpu.Slot(x).YLow < 0x40;
            else edge = cpu.Slot(x).YLow >= 0x50;
            if (edge)
            {
                cpu.Team(x).Request = cpu.Slot(x).YHigh == 0 ? (byte)0x80 : (byte)0;
                PassAction(ram, x, r5);
                return;
            }
            cpu.Scratch[0x21] = 0x80;
            ClassicAiTeam.FindInWindow(ram, x, x & 1, rom);
            int y = cpu.RandomLow >= 0x80 ? 3 : 0;
            // 07:AA95 retries the other initial candidate once before scanning.
            if (r5 && cpu.Scratch[0x2C + y] >= 0x80) y ^= 3;
            while (true)
            {
                byte o = ClassicCpuSpace.Read(ram, rom, 0x2C + y, 3);
                if (o >= 0x80) { Idle(ram, x); return; }
                cpu.Scratch[0x44] = (byte)y;
                int m = cpu.Slot(o).Movement & 0x7F;
                if (!ClassicAiTeam.Busy(m, r5)) break;
                y = (y + 3) & 0xFF;
                if (r5 && y >= 13) { Idle(ram, x); return; }
            }
            cpu.Scratch[0x1C] = ClassicCpuSpace.Read(ram, rom, 0x2C + y, 3);
            cpu.Team((x & 1)).Request = (byte)(cpu.Scratch[0x1C] | 0x10);
            PassAction(ram, x, r5);
        }

        // 07:AA20, AD0D. An airborne pass has a different action in R5.
        private static void PassAction(Span<byte> ram, int x, bool r5)
        {
            var cpu = ClassicImage.From(ram);
            SetKickAction(ram, x, r5 && cpu.Slot(x).StateFlags >= 0x80 ? (byte)0x3A : (byte)0x0A);
        }

        /// <summary>903E/920B prologue: direction to the goal point tbl_90AF+4·team, mirrored for odd teams; true when in [$20, $60).</summary>
        private static bool FacingGoal(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int y = (x & 1) << 2;
            for (int i = 0; i < 4; i++) cpu.Scratch[0x2E + i] = B3(rom, 0x90AF + y + i);
            cpu.Scratch[0x1C] = ClassicTargetGeometry.DirectionToPoint(ram, x, (byte)(y + 3), rom);
            if ((x & 1) != 0) cpu.Scratch[0x1C] = (byte)-cpu.Scratch[0x1C];
            return cpu.Scratch[0x1C] >= 0x20 && cpu.Scratch[0x1C] < 0x60;
        }

        /// <summary>903E (order $14): on the goal line facing the goal, action 9 (no facing); else 8FBB.</summary>
        private static void ShotLine(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            bool line = FacingGoal(ram, x, rom) && ((x & 1) == 0 ? cpu.Slot(x).XHigh == 3 : cpu.Slot(x).XLow == 0);
            if (!line || (cpu.Team((x & 1)).Tactics & 0x0C) == 8) { PassSearch(ram, x, rom); return; }
            Stand(ram, x);
        }

        /// <summary>920B (order $23): shot action by class (tbl_9263, address left in $2C/$2D); 1/4 of shots fall back to 8FBB.</summary>
        private static void Shoot(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            bool r5 = ClassicAiTeam.R5Player(ram, x);
            // 07:AA05 bypasses the goal angle test on a requested shot.
            bool requested = r5 && cpu.Team((x & 1)).Command == 1;
            if (!requested && !FacingGoal(ram, x, rom)) { PassSearch(ram, x, rom); return; }
            int y = (cpu.Slot(x).Behavior & 0xC0) >> 5;
            cpu.Scratch[0x2C] = B3(rom, 0x9263 + y); cpu.Scratch[0x2D] = B3(rom, 0x9264 + y);
            bool strong = y >= 4;
            if (!strong && (cpu.Slot(x).Skill & 4) != 0 && (cpu.Slot(x).Movement & 0x7F) == 0x21) strong = true;
            byte action;
            if (!strong)
            {
                if (cpu.Slot(x).StateFlags >= 0x80)
                {
                    if (cpu.Slot(x).ZLow < 0x12) return;
                    action = 0x37;
                }
                else if ((cpu.Slot(x).Control & 0x0F) >= 0x0E) { ShootStrong(ram, x, rom, r5, requested); return; }
                else action = 9;
                SetKickAction(ram, x, action);
                cpu.Slot(x).NewAngle = 0xFF;
                // 06:929A exits without an RNG draw.
                if (!r5 && NesRandom.Next(ram) < 0x40) PassSearch(ram, x, rom);
                return;
            }
            ShootStrong(ram, x, rom, r5, requested);
        }

        /// <summary>92AD: in the air $37/$38/$46 by $46 (then 1/4 to 8FBB); on the ground $10/$30.</summary>
        private static void ShootStrong(Span<byte> ram, int x, ClassicPrgRom rom, bool r5, bool requested)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Slot(x).StateFlags < 0x80)
            {
                cpu.Slot(x).QueuedAction = (cpu.Slot(x).StateFlags & 0x10) != 0 ? (byte)0x10 : (byte)0x30;
                return;
            }
            cpu.Slot(x).QueuedAction = cpu.RandomHigh >= 0x80 ? (byte)0x37 : cpu.RandomHigh >= 0x40 ? (byte)0x38 : (byte)0x46;
            cpu.Slot(x).NewAngle = 0xFF;
            if (requested) cpu.Team((x & 1)).Command = 0xFF; // 07:AA7A returns directly.
            else if (NesRandom.Next(ram) < (r5 ? 0x30 : 0x40)) PassSearch(ram, x, rom);
        }

        /// <summary>8FAB (order $10): run ($20) in the team's pass direction $067C.</summary>
        private static void PassDirection(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).NewAngle = cpu.Team((x & 1)).Direction;
            cpu.Slot(x).QueuedAction = 0x20;
        }

        /// <summary>90B7 (orders $15, $18, $1C): chase the ball; $068A++ once it is owned.</summary>
        private static void ChaseForSetPiece(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1F] = 0x0C;
            OffsetToObject(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
            if ((cpu.Ball.StateFlags & 0x40) != 0) cpu.RestartTimer++;
        }

        /// <summary>90CC (orders $16, $19, $1E): go to the set-piece point $0517..$051A; $068A++ on arrival.</summary>
        private static void GoToSetPiecePoint(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x32] = cpu.SenderXLow; cpu.Scratch[0x33] = cpu.SenderXHigh; cpu.Scratch[0x34] = cpu.SenderYLow; cpu.Scratch[0x35] = cpu.SenderYHigh;
            ClassicAiTeam.TargetOffset(ram, x);
            ArriveStep(ram, x, rom);
        }

        /// <summary>90F7 (orders $1A, $1F): action $1A and team pass mark $067E = team | $10.</summary>
        private static void SetPieceKick(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).QueuedAction = 0x1A;
            cpu.Team((x & 1)).Request = (byte)((x & 1) | 0x10);
        }

        /// <summary>9106 (order $1B): slot (own X, ball Y); $068A++ on arrival.</summary>
        private static void AlignWithBall(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).TargetXLow = cpu.Slot(x).XLow; cpu.Slot(x).TargetXHigh = cpu.Slot(x).XHigh;
            cpu.Slot(x).TargetYLow = cpu.Ball.YLow; cpu.Slot(x).TargetYHigh = cpu.Ball.YHigh;
            ClassicAiTeam.SlotOffset(ram, x);
            ArriveStep(ram, x, rom);
        }

        /// <summary>912F (order $1D): slot (set-piece X $0517/$0518, own Y); $068A++ on arrival.</summary>
        private static void AlignWithSetPiece(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).TargetYLow = cpu.Slot(x).YLow; cpu.Slot(x).TargetYHigh = cpu.Slot(x).YHigh;
            cpu.Slot(x).TargetXLow = cpu.SenderXLow; cpu.Slot(x).TargetXHigh = cpu.SenderXHigh;
            ClassicAiTeam.SlotOffset(ram, x);
            ArriveStep(ram, x, rom);
        }

        private static void ArriveStep(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicAiTeam.ChaseAction(ram, x, rom);
            if (cpu.Slot(x).NewAngle == 0xFF) cpu.RestartTimer++;
        }
    }
}
