using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Order handlers $0E and $25..$2B of 03:8339: the keeper's dive/catch choice, chasing a shot,
    /// the keeper's run-outs and the special team modes.
    /// </summary>
    public static partial class ClassicAiOrders
    {
        /// <summary>
        /// 89DD (order $0E, keepers): unless tbl_8AC4 by class is below $45 (then 83CA), from the
        /// intercept point (840D, 8A9C) pick a dive ($28/$29 for a ball low or falling fast, else
        /// $3E/$3F, or the catch $52/$54 when close); a point off the box → 8858, too far → 83CA.
        /// </summary>
        private static void KeeperDive(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            bool r5 = Flow.T358Bots.ForSide(x & 1) == Flow.BotSpeed.R5;
            int height = r5 ? Flow.R5Keepers.Height(ram) : ram[0x392];
            bool catchable = !r5 || Flow.R5Keepers.CanCatch(ram, x);
            // R5 07:AC10 bypasses the class roll on a low shot too strong to catch.
            int move = ram[0x459 + x] & 0x7F;
            bool forceHigh = r5 && !catchable && ram[0x3A5] < 0x80 && height < 0x1D &&
                move != 0x22 && move != 0x28 && move != 0x29 && move != 0x5C;
            int y = ClassicAiTeam.TopBits(ram, x);
            if (!forceHigh && B3(rom, 0x8AC4 + y) < ram[0x45]) { KeeperIntercept(ram, x, rom); return; }
            bool low = !forceHigh && (ram[0x3A5] >= 0x80 || ((height - ram[0x386 + x]) & 0xFF) < 0x20);
            if (!low && !forceHigh)
            {
                // FE:D597 checks subtype 1 before the falling-speed test.
                if (r5 && ram[0x510] == 1)
                {
                    if (ClassicAiMath.Distance(ram, 12, x) < 0x20)
                    {
                        Flow.R5Keepers.CloseSave(ram, x, height, catchable);
                        return;
                    }
                    low = true;
                }
                else low = ram[0x43A] >= 0x80 && ram[0x43A] < 0xFC;
            }
            InterceptOffset(ram, x);
            if (ram[0x22] != 0 || ram[0x21] < 0x90) { KeeperPosition(ram, x, rom); return; }
            if (ram[0x1D] != 0) { KeeperIntercept(ram, x, rom); return; }
            if (low)
            {
                if (ram[0x1C] < (r5 ? 0x14 : 6)) { KeeperIntercept(ram, x, rom); return; }
                ram[0x4B0 + x] = ram[0x1E] >= 0x80 ? (byte)0x80 : (byte)0;
                ram[0x479 + x] = (r5 ? catchable : ram[0x1C] < 0x14) ? (byte)0x29 : (byte)0x28;
                return;
            }
            if (ram[0x1C] < 0x0C)
            {
                if (r5) { Flow.R5Keepers.CloseSave(ram, x, height, catchable); return; }
                ram[0x4B0 + x] = 0xFF;
                ram[0x479 + x] = ram[0x4FD + x] >= 0x80 ? (byte)0x54 : (byte)0x52;
                return;
            }
            ram[0x4B0 + x] = ram[0x1E] >= 0x80 ? (byte)0x80 : (byte)0;
            ram[0x479 + x] = (r5 ? catchable : ram[0x1C] < 0x14) ? (byte)0x3F : (byte)0x3E;
        }

        /// <summary>8A9C: 840D, then $1C/$1D = |Y − ($21/$22)| with the signed high byte in $1E.</summary>
        private static void InterceptOffset(Span<byte> ram, int x)
        {
            InterceptY(ram, x);
            int d = ((ram[0x34D + x] | ram[0x360 + x] << 8) - (ram[0x21] | ram[0x22] << 8)) & 0xFFFF;
            ram[0x1C] = (byte)d;
            ram[0x1D] = ram[0x1E] = (byte)(d >> 8);
            if (d >= 0x8000)
            {
                d = (-d) & 0xFFFF;
                ram[0x1C] = (byte)d; ram[0x1D] = (byte)(d >> 8);
            }
        }

        /// <summary>
        /// 9376 (order $25): a low ball is chased at its predicted point, or volleyed (action $31 to
        /// the side) when it comes across in front of the player; a high ball is met by a header
        /// $32/$33/$34 when close, airborne and the ball comes in, else chased like order $24.
        /// </summary>
        private static void ChaseShot(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            const int ball = 0x0C;
            if (ram[0x399 + ball] >= 0x80 || ram[0x386 + ball] < 0x18)
            {
                ram[0x1C] = (byte)(ClassicAiMath.Distance(ram, x, ball) >> 3);
                ClassicAiTeam.PredictPosition(ram, ball);
                ClassicAiTeam.TargetOffset(ram, x);
                byte angle = 0;
                if (ram[0x2B] < 8 && ram[0x34D + x] >= 0x90)
                {
                    byte o = ram[0x1C];
                    if ((x & 1) == 0 && o < 0x80 && o >= 0x20 && o < 0x38 && ram[0x74 + x] < 0x80) angle = 0x40;
                    else if ((x & 1) != 0 && o >= 0x80 && o < 0xE0 && o >= 0xC8 && ram[0x74 + x] >= 0x80) angle = 0xC0;
                }
                if (angle == 0) { ClassicAiTeam.ChaseAction(ram, x, rom); return; }
                ram[0x4B0 + x] = angle;
                ram[0x479 + x] = 0x31;
                CancelRequest2(ram, x);
                return;
            }
            int y = ClassicAiTeam.TopBits(ram, x);
            ram[0x1C] = (byte)y;
            if (B3(rom, 0x948F + y) >= ram[0x524] && ClassicAiMath.Distance(ram, x, ball) < 0x40)
            {
                if (ram[0x486 + x] < 0x80)
                {
                    ram[0x1F] = ball;
                    OffsetToObject(ram, x);
                    ClassicAiTeam.SteerToward(ram, x, rom);
                    ram[0x1F] = ram[0x1E] = B3(rom, 0x9372 + ball);
                    ClassicAiTeam.SteerToward(ram, x, rom);
                    byte angle = ram[0x4B0 + x];
                    if (angle == 0xFF || angle == ram[0x496 + x]) ram[0x479 + x] = 0x30;
                    else RunOrFace(ram, x);
                    return;
                }
                if (ClassicAiTeam.MovingAway(ram, x, ball) && ram[0x45] >= 0x80)
                {
                    byte r = NesRandom.Next(ram);
                    ram[0x479 + x] = r >= 0xA0 ? (byte)0x33 : r >= 0x50 ? (byte)0x34 : (byte)0x32;
                    ram[0x4B0 + x] = 0xFF;
                    CancelRequest2(ram, x);
                    return;
                }
            }
            int lead = ram[0x524] - ram[0x1C];
            ram[0x1C] = (byte)((lead & 0x80) != 0 ? 0 : lead);
            ClassicAiTeam.PredictPosition(ram, ball);
            ClassicAiTeam.HandicapTarget(ram, x);
            ClassicAiTeam.TargetOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>93DF/9455: a pending team request 2 is cancelled ($FF).</summary>
        private static void CancelRequest2(Span<byte> ram, int x)
        {
            if (ram[0x678 + (x & 1)] == 2) ram[0x678 + (x & 1)] = 0xFF;
        }

        /// <summary>9493 (order $26): sprint ($21) up or down the field by team (tbl_94A3).</summary>
        private static void SprintUpfield(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x4B0 + x] = B3(rom, 0x94A3 + (x & 1));
            ram[0x479 + x] = 0x21;
        }

        /// <summary>
        /// 94A5 (order $27, keepers): walk to the goal-kick spot tbl_952B by keeper; on arrival
        /// action 1 when player (X &amp; 1) is busy, else $0A with $0674+X = team | $10.
        /// </summary>
        private static void KeeperToSpot(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int y = ((x - 0x0A) << 2) & 0xFF;
            ram[0x620 + x] = B3(rom, 0x952B + y); ram[0x62C + x] = B3(rom, 0x952C + y);
            ram[0x638 + x] = B3(rom, 0x952D + y); ram[0x644 + x] = B3(rom, 0x952E + y);
            ClassicAiTeam.SlotOffset(ram, x);
            ram[0x1E] = ram[0x1F] = 4;
            ClassicAiTeam.SteerToward(ram, x, rom);
            if (ram[0x4B0 + x] != 0xFF)
            {
                ram[0x479 + x] = (ram[0x486 + x] & 8) != 0 ? (byte)0x0F : (byte)0x20;
                return;
            }
            int m = ram[0x459 + (x & 1)] & 0x7F;
            if (m == 4 || m == 5 || m == 2 || m == 0x2D || m == 0x2E || m == 0x3C || m == 0x3D || m == 0x59 || m == 0x5A)
            {
                ram[0x479 + x] = 1;
                return;
            }
            ram[0x479 + x] = 0x0A;
            ram[0x674 + x] = (byte)((x & 1) | 0x10);
        }

        /// <summary>
        /// 9533 (order $28, keepers): against the nearest opponent Y ($44) — on the ground 8529;
        /// else from the predicted offset a slide $41/$54 or a dive $3E, otherwise follow its Y.
        /// </summary>
        private static void KeeperRunOut(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int y = ram[0x674 + ((x ^ 1) & 1)];
            ram[0x44] = (byte)y;
            if (ram[0x486 + y] < 0x80) { Tackle(ram, x, rom); return; }
            ram[0x1C] = (byte)(ClassicAiMath.Distance(ram, x, y) >> 5);
            ClassicAiTeam.PredictPosition(ram, y);
            ram[0x1F] = (byte)y;
            ClassicAiTeam.TargetOffset(ram, x);
            bool free = ram[0x67C + x] < 0x80;
            byte action = 0;
            bool roundUp = false;
            if (free && ram[0x2B] < 8 && ram[0x2A] >= 0x28 && ram[0x2A] < 0x38) action = 0x41;
            else if (free && ram[0x2B] < 8 && ram[0x2A] < 0x28) action = 0x54;
            else if (free && ram[0x2B] < 0x50 && ram[0x2A] < 0x18) { action = 0x3E; roundUp = true; }
            if (action != 0)
            {
                ram[0x1E] = ram[0x1F] = 0;
                ClassicAiTeam.SteerToward(ram, x, rom);
                byte a = ram[0x4B0 + x];
                ram[0x4B0 + x] = roundUp ? (byte)((a + 0x40) & 0x80) : (byte)((a & 0x80) + 0x40);
                ram[0x479 + x] = action;
                return;
            }
            ram[0x638 + x] = ram[0x34]; ram[0x644 + x] = ram[0x35];
            ram[0x620 + x] = ram[0x314 + x]; ram[0x62C + x] = ram[0x327 + x];
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>962F (order $29): stay inside the field: Y clamped to ≤ $FF / ≥ $92, X off the end zones.</summary>
        private static void KeepInField(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if (ram[0x360 + x] != 0) { ram[0x644 + x] = 0; ram[0x638 + x] = 0xFF; }
            else if (ram[0x34D + x] < 0x90) { ram[0x644 + x] = 0; ram[0x638 + x] = 0x92; }
            else { ram[0x638 + x] = ram[0x34D + x]; ram[0x644 + x] = ram[0x360 + x]; }
            if (ram[0x327 + x] == 0) { ram[0x62C + x] = 1; ram[0x620 + x] = 0; }
            else if (ram[0x327 + x] == 3) { ram[0x62C + x] = 2; ram[0x620 + x] = 0xFF; }
            else { ram[0x620 + x] = ram[0x314 + x]; ram[0x62C + x] = ram[0x327 + x]; }
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>
        /// 969D (order $2A): when the owner is deep in this team's half near the middle and within
        /// tbl_9729 by class, mark (84B9) or tackle (8529) by the team mode $05D3; else formation 8636.
        /// </summary>
        private static void PressDeepOwner(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int owner = ram[0x4D6];
            if ((owner & 1) == 0)
            {
                bool carry = false;
                ram[0x1C] = (byte)ClassicCpuSpace.Adc(ram[0x314 + owner] ^ 0xFF, 1, ref carry);
                ram[0x1D] = (byte)ClassicCpuSpace.Adc(ram[0x327 + owner] ^ 0xFF, 4, ref carry);
            }
            else { ram[0x1C] = ram[0x314 + owner]; ram[0x1D] = ram[0x327 + owner]; }
            bool deep = ram[0x1D] == 0 || (ram[0x1D] < 2 && ram[0x1C] < 0x80);
            bool central = ram[0x360 + owner] != 0 ? ram[0x34D + owner] < 0x20 : ram[0x34D + owner] >= 0x60;
            if (!deep || !central) { Formation(ram, x, rom); return; }
            ram[0x1C] = ClassicAiMath.Distance(ram, x, owner);
            if (ram[0x1C] >= B3(rom, 0x9729 + ClassicAiTeam.TopBits(ram, x))) { Formation(ram, x, rom); return; }
            int mode = ram[0x5D3 + (x & 1)] & 0x30;
            bool mark;
            if (mode == 0) mark = false;
            else if (mode == 0x20) mark = true;
            else mark = (ram[0x300] & 0x30) != 0x30 && ClassicAiTeam.TopBits(ram, x) < 2 && (ram[0x650 + x] & 0x0F) < 0x0E;
            if (mark) Mark(ram, x, rom);
            else Tackle(ram, x, rom);
        }

        /// <summary>
        /// 972D (order $2B, mode $57 bit 5): a free ball is chased (85F7 low, 9376 high); with the
        /// ball owned an airborne player shoots $37/$38/$46 (1/4), else it walks the $068F grid and
        /// on arrival picks $30/$10/$0E/9 at random ($068E counts the stage).
        /// </summary>
        private static void SpecialMode(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if ((ram[0x492] & 0x40) == 0)
            {
                if (ram[0x3A5] >= 0x80 || ram[0x392] < 0x18) Challenge(ram, x, rom);
                else ChaseShot(ram, x, rom);
                return;
            }
            if (ram[0x486 + x] >= 0x80)
            {
                byte r = NesRandom.Next(ram);
                if (r >= 0x40) return;
                int k = r & 3;
                ram[0x479 + x] = k == 0 ? (byte)0x46 : k == 1 ? (byte)0x38 : (byte)0x37;
                ram[0x4B0 + x] = 0xFF;
                return;
            }
            if (ram[0x68E] == 0) ram[0x68E] = 1;
            int px = 8 + ((ram[0x68F] & 0xF0) >> 2);
            ram[0x1C] = (byte)((ram[0x68F] & 0xF0) >> 2);
            ram[0x620 + x] = (byte)px; ram[0x62C + x] = (byte)(3 + (px >> 8));
            ram[0x1C] = (byte)((ram[0x68F] & 0x0F) << 3);
            int py = 0x84 + ram[0x1C];
            ram[0x638 + x] = (byte)py; ram[0x644 + x] = (byte)(py >> 8);
            ClassicAiTeam.SlotOffset(ram, x);
            ram[0x1E] = 8; ram[0x1F] = 5;
            ClassicAiTeam.SteerToward(ram, x, rom);
            byte angle = ram[0x4B0 + x];
            if (angle != 0xFF)
            {
                if ((angle & 0x70) != 0) ram[0x479 + x] = 0x21;
                else ram[0x479 + x] = (ram[0x459 + x] & 0x7F) == 0x21 ? (byte)0x20 : (byte)0x0F;
                return;
            }
            if (ram[0x68E] == 1) ram[0x68E] = 2;
            int pick = NesRandom.Next(ram) & 3;
            ram[0x479 + x] = pick == 0 ? (byte)0x30 : pick == 1 ? (byte)0x10 : pick == 2 ? (byte)0x0E : (byte)9;
        }
    }
}
