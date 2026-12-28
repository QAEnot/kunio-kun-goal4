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
            if ((ram[0x57] & 3) == 0 && NesRandom.Next(ram) < 4)
            {
                ram[0x479 + x] = 0x0A;
                ram[0x67E + (x & 1)] = 0x10;
                return;
            }
            ram[0x2C] = (byte)(((ram[0x530 + (x & 1)] & 3) << 4) | (x & 0x0E));
            int y = ((ram[0x2C] | (ram[0x4E4 + x] & 1)) << 1) & 0xFF;
            ram[0x2C] = B3(rom, 0xB76E + y); ram[0x2D] = B3(rom, 0xB76F + y);
            ram[0x2E] = (byte)(ram[0x650 + x] & 0x0F);
            int a = (ram[0x4E4 + x] & 7) - 3 + ram[0x2E];
            a = a < 0 ? 0 : a >= 0x10 ? 0x0F : a;
            ram[0x2E] = (byte)((a >> 1) & 0xFE);
            y = ((ram[0x4FD + x] & 0xC0) >> 3) | ram[0x2E];
            ram[0x2E] = Read(ram, rom, 0x2C, y); ram[0x2F] = Read(ram, rom, 0x2C, y + 1);
            y = 0;
            byte first = Read(ram, rom, 0x2E, y);
            if (first >= 0x80)
            {
                ram[0x2E] = B3(rom, 0xB926); ram[0x2F] = B3(rom, 0xB927);
                int step = ram[0x4E4 + x] & 0x1F;
                if (step >= 0x1C) step = 0x1B;
                y = (step << 2) & 0xFF;
                first = Read(ram, rom, 0x2E, y);
                if (first >= 0x80) throw new NotSupportedException("03:8B48 loops forever on a negative fallback route entry.");
            }
            ram[0x62C + x] = first;
            ram[0x620 + x] = Read(ram, rom, 0x2E, y + 1);
            ram[0x644 + x] = Read(ram, rom, 0x2E, y + 2);
            ram[0x638 + x] = Read(ram, rom, 0x2E, y + 3);
            if ((x & 1) != 0) MirrorSlot(ram, x);
            ClassicAiTeam.SlotOffset(ram, x);
            ram[0x1E] = ram[0x1F] = 0x10;
            ClassicAiTeam.SteerToward(ram, x, rom);
            if ((ram[0x650 + x] & 0x40) != 0) { ShotLine(ram, x, rom); return; }
            ClassicAiTeam.ObstacleMasks(ram, x, rom);
            ram[0x1C] = B3(rom, 0x9AAE + (ram[0x4B0 + x] >> 5));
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
            // 03:9ABC uses absolute,Y. Only Y wraps (three INYs at 9AD0), so $0100..$012C
            // are ordinary data below ClassicCpuSpace.StackFloor. All 256 offsets occur once.
            for (int y = 0, n = 0; n < 256; y = (y + 3) & 0xFF, n++)
            {
                int d = (ram[0x2D + y] - ram[0x4B0 + x]) & 0xFF;
                ram[0x1E] = (byte)d;
                int abs = d >= 0x80 ? (-d) & 0xFF : d;
                if (abs >= 0x21) continue;
                ram[0x2A] = d >= 0x80 ? (byte)0xFF : (byte)0;
                return;
            }
            throw new NotSupportedException("03:9ABA exhausted all offsets without a matching angle.");
        }

        /// <summary>8BCE..8D01: rotate the $1C mask away from the blocking side until 8F70 passes, then 8D04.</summary>
        private static void SearchDirection(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            // Each step: +n rotates right by n when $2A is positive (left when negative); −n the other way.
            ReadOnlySpan<sbyte> steps = stackalloc sbyte[] { 1, -2, 3, -4, 5, -6, -1 };
            foreach (sbyte step in steps)
            {
                bool right = (step > 0) == (ram[0x2A] < 0x80);
                int n = step > 0 ? step : -step;
                int m = ram[0x1C];
                ram[0x1C] = (byte)(right ? (m >> n | m << (8 - n)) : (m << n | m >> (8 - n)));
                if (ClassicAiTeam.MaskTest(ram, x) == 0) { RunDirection(ram, x, rom); return; }
            }
            throw new NotSupportedException("03:8D01 hangs when every direction is blocked.");
        }

        /// <summary>8D04: unless an opponent close behind closes in (then 8FBB), run toward the lowest mask bit.</summary>
        private static void RunDirection(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x2B] = ram[0x1C];
            int other = (x & 1) ^ 1;
            if (ram[0x676 + other] < 0x18 && ClassicAiTeam.MovingAway(ram, x, ram[0x674 + other]) && (ram[0x5D3 + (x & 1)] & 3) == 0)
            {
                PassSearch(ram, x, rom);
                return;
            }
            ram[0x1C] = ram[0x2B];
            ram[0x1D] = (byte)(NesRandom.Next(ram) & 7);
            ram[0x668 + x] = (byte)((ram[0x668 + x] & 0xF0) | ram[0x1D] | 1);
            ram[0x1D] = 0;
            if (ram[0x1C] == 0) throw new NotSupportedException("03:8D47 loops forever on an empty direction mask.");
            while ((ram[0x1C] & 1) == 0) { ram[0x1C] >>= 1; ram[0x1D] += 0x20; }
            ram[0x4B0 + x] = ram[0x1D];
            RunAction(ram, x, ram[0x1D]);
        }

        /// <summary>8D5E: run action for angle A ($0F while sprinting straight, $30 in a low jump, $20/$21).</summary>
        private static void RunAction(Span<byte> ram, int x, byte angle)
        {
            bool jumping = (ram[0x486 + x] & 0x20) != 0 && ram[0x386 + x] < 0xF0;
            byte action;
            if ((angle & 0x60) == 0)
                action = (ram[0x459 + x] & 0x7F) == 0x21 ? (byte)0x0F : jumping ? (byte)0x30 : (byte)0x20;
            else
                action = jumping ? (byte)0x30 : Flow.T358Bots.Action(ram, x, 0x21, Flow.T358Bots.ForSide(x & 1));   // E28.a: 07:A985 at 8D9E
            ram[0x479 + x] = action;
        }

        /// <summary>8DA2: reaction when the route is blocked, by difficulty, ability bits and the team-type table.</summary>
        private static void Blocked(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if ((ram[0x57] & 3) == 0) { SearchDirection(ram, x, rom); return; }
            if ((ram[0x4F1 + x] & 4) != 0 && (ram[0x3F6 + x] | ram[0x412 + x]) != 0) { MoveOrJump(ram, x, rom); return; }
            if ((ram[0x4F1 + x] & 0x80) != 0 && (ram[0x496 + x] & 0x60) != 0) { Dodge(ram, x); return; }
            int y = x & 1;
            if ((ram[0x5D3 + y] & 3) == 0) { PassUnlessMode2(ram, x, y, rom); return; }
            y = ((ram[0x52C + (x & 1)] & 0x0F) << 1) & 0xFF;
            TeamRecord? record = TeamRecord.Current(x & 1);                     // E7.i
            ram[0x1D] = record?.CarrierAi0 ?? B3(rom, 0x8DF5 + y); ram[0x1E] = record?.CarrierAi1 ?? B3(rom, 0x8DF6 + y);
            // 9812
            ram[0x1F] = (byte)((ram[0x4FD + x] & 0xC0) >> 4);
            ram[0x20] = (byte)((ram[0x45] & 7) - 4);
            y = ((((ram[0x650 + x] + ram[0x20]) & 0x0F) >> 2 | ram[0x1F]) << 1) & 0xFF;
            ram[0x1F] = Read(ram, rom, 0x1D, y); ram[0x20] = Read(ram, rom, 0x1D, y + 1);
            y = (y + 1) & 0xFF;
            switch (ram[0x1F] | ram[0x20] << 8)
            {
                case 0x8EB5: SearchDirection(ram, x, rom); break;
                case 0x8EB8: PassUnlessMode2(ram, x, y, rom); break;
                case 0x8EC7: ShootUnlessMode8(ram, x, y, rom); break;
                case 0x8ED6: RunDirection(ram, x, rom); break;
                case 0x8ED9: ram[0x479 + x] = 0x10; break;
                case 0x8EDF: Dodge(ram, x); break;
                case 0x8F06: ram[0x479 + x] = 0x0F; break;
                case 0x8F0C: ram[0x479 + x] = 0x0D; break;
                case 0x8F12: MoveOrJump(ram, x, rom); break;
                case 0x8F2E: ram[0x4B0 + x] += 0x80; RunAction(ram, x, ram[0x4B0 + x]); break;
                case 0x8F3A: AirAction(ram, x, y, rom); break;
                default: throw new NotSupportedException($"03:983E target ${ram[0x1F] | ram[0x20] << 8:X4} is not ported.");
            }
        }

        /// <summary>8EB8: with ($05D3+Y &amp; 3) = 2 search a direction (8BCE), else the pass search 8FBB.</summary>
        private static void PassUnlessMode2(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            if ((ram[0x5D3 + y] & 3) == 2) SearchDirection(ram, x, rom);
            else PassSearch(ram, x, rom);
        }

        /// <summary>8EC7: with ($05D3+Y &amp; $0C) = 8 search a direction (8BCE), else the shot 920B.</summary>
        private static void ShootUnlessMode8(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            if ((ram[0x5D3 + y] & 0x0C) == 8) SearchDirection(ram, x, rom);
            else Shoot(ram, x, rom);
        }

        /// <summary>8EDF: action $24 with angle 0 or $80 by the side of object $2C (16-bit Y difference).</summary>
        private static void Dodge(Span<byte> ram, int x)
        {
            int y = ram[0x2C];
            int d = (ram[0x34D + y] | ram[0x360 + y] << 8) - (ram[0x34D + x] | ram[0x360 + x] << 8);
            ram[0x4B0 + x] = (d & 0x8000) != 0 ? (byte)0 : (byte)0x80;
            ram[0x479 + x] = 0x24;
        }

        /// <summary>8F12: $10 with state bit 4, 8BCE when the facing is $FF, else $30.</summary>
        private static void MoveOrJump(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if ((ram[0x486 + x] & 0x10) != 0) { ram[0x479 + x] = 0x10; return; }
            if (ram[0x496 + x] == 0xFF) { SearchDirection(ram, x, rom); return; }
            ram[0x479 + x] = 0x30;
        }

        /// <summary>8F3A: 8BCE for mode 2; on the ground $10/$30; high in the air $39; else nothing.</summary>
        private static void AirAction(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            if ((ram[0x5D3 + y] & 3) == 2) { SearchDirection(ram, x, rom); return; }
            if (ram[0x399 + x] >= 0x80 || ram[0x386 + x] == 0)
                ram[0x479 + x] = (ram[0x486 + x] & 0x10) != 0 ? (byte)0x10 : (byte)0x30;
            else if (ram[0x386 + x] >= 0x0A) ram[0x479 + x] = 0x39;
        }

        /// <summary>
        /// 8FBB (orders $11..$13): near the touch lines mark the side in $067E+X (X-indexed); else pass
        /// to the first teammate found in the $80 window that is not busy (actions 4, 5, $2D, $2E, $3C),
        /// starting at the second when $45 is negative; none → order 0 (83B1). Pending action $0A.
        /// </summary>
        private static void PassSearch(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            bool edge;
            if (ram[0x360 + x] == 0) edge = ram[0x34D + x] < 0x40;
            else edge = ram[0x34D + x] >= 0x50;
            if (edge)
            {
                ram[0x67E + x] = ram[0x360 + x] == 0 ? (byte)0x80 : (byte)0;
                ram[0x479 + x] = 0x0A;
                return;
            }
            ram[0x21] = 0x80;
            ClassicAiTeam.FindInWindow(ram, x, x & 1, rom);
            int y = ram[0x45] >= 0x80 ? 3 : 0;
            while (true)
            {
                byte o = ClassicCpuSpace.Read(ram, rom, 0x2C + y, 3);
                if (o >= 0x80) { Idle(ram, x); return; }
                ram[0x44] = (byte)y;
                int m = ram[0x459 + o] & 0x7F;
                if (m != 4 && m != 5 && m != 0x2D && m != 0x2E && m != 0x3C) break;
                y = (y + 3) & 0xFF;
            }
            ram[0x1C] = ClassicCpuSpace.Read(ram, rom, 0x2C + y, 3);
            ram[0x67E + (x & 1)] = (byte)(ram[0x1C] | 0x10);
            ram[0x479 + x] = 0x0A;
        }

        /// <summary>903E/920B prologue: direction to the goal point tbl_90AF+4·team, mirrored for odd teams; true when in [$20, $60).</summary>
        private static bool FacingGoal(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int y = (x & 1) << 2;
            for (int i = 0; i < 4; i++) ram[0x2E + i] = B3(rom, 0x90AF + y + i);
            ram[0x1C] = ClassicTargetGeometry.DirectionToPoint(ram, x, (byte)(y + 3), rom);
            if ((x & 1) != 0) ram[0x1C] = (byte)-ram[0x1C];
            return ram[0x1C] >= 0x20 && ram[0x1C] < 0x60;
        }

        /// <summary>903E (order $14): on the goal line facing the goal, action 9 (no facing); else 8FBB.</summary>
        private static void ShotLine(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            bool line = FacingGoal(ram, x, rom) && ((x & 1) == 0 ? ram[0x327 + x] == 3 : ram[0x314 + x] == 0);
            if (!line || (ram[0x5D3 + (x & 1)] & 0x0C) == 8) { PassSearch(ram, x, rom); return; }
            ram[0x479 + x] = 9;
            ram[0x4B0 + x] = 0xFF;
        }

        /// <summary>920B (order $23): shot action by class (tbl_9263, address left in $2C/$2D); 1/4 of shots fall back to 8FBB.</summary>
        private static void Shoot(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if (!FacingGoal(ram, x, rom)) { PassSearch(ram, x, rom); return; }
            int y = (ram[0x4FD + x] & 0xC0) >> 5;
            ram[0x2C] = B3(rom, 0x9263 + y); ram[0x2D] = B3(rom, 0x9264 + y);
            bool strong = y >= 4;
            if (!strong && (ram[0x4F1 + x] & 4) != 0 && (ram[0x459 + x] & 0x7F) == 0x21) strong = true;
            byte action;
            if (!strong)
            {
                if (ram[0x486 + x] >= 0x80)
                {
                    if (ram[0x386 + x] < 0x12) return;
                    action = 0x37;
                }
                else if ((ram[0x650 + x] & 0x0F) >= 0x0E) { ShootStrong(ram, x, rom); return; }
                else action = 9;
                ram[0x479 + x] = action;
                ram[0x4B0 + x] = 0xFF;
                if (NesRandom.Next(ram) < 0x40) PassSearch(ram, x, rom);
                return;
            }
            ShootStrong(ram, x, rom);
        }

        /// <summary>92AD: in the air $37/$38/$46 by $46 (then 1/4 to 8FBB); on the ground $10/$30.</summary>
        private static void ShootStrong(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if (ram[0x486 + x] < 0x80)
            {
                ram[0x479 + x] = (ram[0x486 + x] & 0x10) != 0 ? (byte)0x10 : (byte)0x30;
                return;
            }
            ram[0x479 + x] = ram[0x46] >= 0x80 ? (byte)0x37 : ram[0x46] >= 0x40 ? (byte)0x38 : (byte)0x46;
            ram[0x4B0 + x] = 0xFF;
            if (NesRandom.Next(ram) < 0x40) PassSearch(ram, x, rom);
        }

        /// <summary>8FAB (order $10): run ($20) in the team's pass direction $067C.</summary>
        private static void PassDirection(Span<byte> ram, int x)
        {
            ram[0x4B0 + x] = ram[0x67C + (x & 1)];
            ram[0x479 + x] = 0x20;
        }

        /// <summary>90B7 (orders $15, $18, $1C): chase the ball; $068A++ once it is owned.</summary>
        private static void ChaseForSetPiece(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x1F] = 0x0C;
            OffsetToObject(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
            if ((ram[0x492] & 0x40) != 0) ram[0x68A]++;
        }

        /// <summary>90CC (orders $16, $19, $1E): go to the set-piece point $0517..$051A; $068A++ on arrival.</summary>
        private static void GoToSetPiecePoint(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x32] = ram[0x517]; ram[0x33] = ram[0x518]; ram[0x34] = ram[0x519]; ram[0x35] = ram[0x51A];
            ClassicAiTeam.TargetOffset(ram, x);
            ArriveStep(ram, x, rom);
        }

        /// <summary>90F7 (orders $1A, $1F): action $1A and team pass mark $067E = team | $10.</summary>
        private static void SetPieceKick(Span<byte> ram, int x)
        {
            ram[0x479 + x] = 0x1A;
            ram[0x67E + (x & 1)] = (byte)((x & 1) | 0x10);
        }

        /// <summary>9106 (order $1B): slot (own X, ball Y); $068A++ on arrival.</summary>
        private static void AlignWithBall(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x620 + x] = ram[0x314 + x]; ram[0x62C + x] = ram[0x327 + x];
            ram[0x638 + x] = ram[0x359]; ram[0x644 + x] = ram[0x36C];
            ClassicAiTeam.SlotOffset(ram, x);
            ArriveStep(ram, x, rom);
        }

        /// <summary>912F (order $1D): slot (set-piece X $0517/$0518, own Y); $068A++ on arrival.</summary>
        private static void AlignWithSetPiece(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x638 + x] = ram[0x34D + x]; ram[0x644 + x] = ram[0x360 + x];
            ram[0x620 + x] = ram[0x517]; ram[0x62C + x] = ram[0x518];
            ClassicAiTeam.SlotOffset(ram, x);
            ArriveStep(ram, x, rom);
        }

        private static void ArriveStep(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicAiTeam.ChaseAction(ram, x, rom);
            if (ram[0x4B0 + x] == 0xFF) ram[0x68A]++;
        }
    }
}
