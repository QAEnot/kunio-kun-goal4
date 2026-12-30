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
            var cpu = ClassicImage.From(ram);
            bool r5 = Flow.T358Bots.ForPlayer(x) == Flow.BotSpeed.R5;
            int height = r5 ? Flow.R5Keepers.Height(ram) : cpu.Ball.ZLow;
            bool catchable = !r5 || Flow.R5Keepers.CanCatch(ram, x);
            // R5 07:AC10 bypasses the class roll on a low shot too strong to catch.
            int move = cpu.Slot(x).Movement & 0x7F;
            bool forceHigh = r5 && !catchable && cpu.Ball.ZHigh < 0x80 && height < 0x1D &&
                move != 0x22 && move != 0x28 && move != 0x29 && move != 0x5C;
            int y = ClassicAiTeam.TopBits(ram, x);
            if (!forceHigh && B3(rom, 0x8AC4 + y) < cpu.RandomLow) { KeeperIntercept(ram, x, rom); return; }
            bool low = !forceHigh && (cpu.Ball.ZHigh >= 0x80 || ((height - cpu.Slot(x).ZLow) & 0xFF) < 0x20);
            if (!low && !forceHigh)
            {
                // FE:D597 checks subtype 1 before the falling-speed test.
                if (r5 && cpu.ShotPhase == 1)
                {
                    if (ClassicAiMath.Distance(ram, 12, x) < 0x20)
                    {
                        Flow.R5Keepers.CloseSave(ram, x, height, catchable);
                        return;
                    }
                    low = true;
                }
                else low = cpu.Ball.VelocityZHigh >= 0x80 && cpu.Ball.VelocityZHigh < 0xFC;
            }
            InterceptOffset(ram, x);
            if (cpu.Scratch[0x22] != 0 || cpu.Scratch[0x21] < 0x90) { KeeperPosition(ram, x, rom); return; }
            if (cpu.Scratch[0x1D] != 0) { KeeperIntercept(ram, x, rom); return; }
            if (low)
            {
                if (cpu.Scratch[0x1C] < (r5 ? 0x14 : 6)) { KeeperIntercept(ram, x, rom); return; }
                cpu.Slot(x).NewAngle = cpu.Scratch[0x1E] >= 0x80 ? (byte)0x80 : (byte)0;
                cpu.Slot(x).QueuedAction = (r5 ? catchable : cpu.Scratch[0x1C] < 0x14) ? (byte)0x29 : (byte)0x28;
                return;
            }
            if (cpu.Scratch[0x1C] < 0x0C)
            {
                if (r5) { Flow.R5Keepers.CloseSave(ram, x, height, catchable); return; }
                cpu.Slot(x).NewAngle = 0xFF;
                cpu.Slot(x).QueuedAction = cpu.Slot(x).Behavior >= 0x80 ? (byte)0x54 : (byte)0x52;
                return;
            }
            cpu.Slot(x).NewAngle = cpu.Scratch[0x1E] >= 0x80 ? (byte)0x80 : (byte)0;
            cpu.Slot(x).QueuedAction = (r5 ? catchable : cpu.Scratch[0x1C] < 0x14) ? (byte)0x3F : (byte)0x3E;
        }

        /// <summary>8A9C: 840D, then $1C/$1D = |Y − ($21/$22)| with the signed high byte in $1E.</summary>
        private static void InterceptOffset(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            InterceptY(ram, x);
            int d = ((cpu.Slot(x).Y) - (cpu.Scratch[0x21] | cpu.Scratch[0x22] << 8)) & 0xFFFF;
            cpu.Scratch[0x1C] = (byte)d;
            cpu.Scratch[0x1D] = cpu.Scratch[0x1E] = (byte)(d >> 8);
            if (d >= 0x8000)
            {
                d = (-d) & 0xFFFF;
                cpu.Scratch[0x1C] = (byte)d; cpu.Scratch[0x1D] = (byte)(d >> 8);
            }
        }

        /// <summary>
        /// 9376 (order $25): a low ball is chased at its predicted point, or volleyed (action $31 to
        /// the side) when it comes across in front of the player; a high ball is met by a header
        /// $32/$33/$34 when close, airborne and the ball comes in, else chased like order $24.
        /// </summary>
        private static void ChaseShot(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            const int ball = 0x0C;
            if (cpu.Slot(ball).ZHigh >= 0x80 || cpu.Slot(ball).ZLow < 0x18)
            {
                cpu.Scratch[0x1C] = (byte)(ClassicAiMath.Distance(ram, x, ball) >> 3);
                ClassicAiTeam.PredictPosition(ram, ball);
                ClassicAiTeam.TargetOffset(ram, x);
                byte angle = 0;
                if (cpu.Scratch[0x2B] < 8 && cpu.Slot(x).YLow >= 0x90)
                {
                    byte o = cpu.Scratch[0x1C];
                    // 06:93AC/93C9 reads the frame ($7A20), not facing ($7B70).
                    // Only three R5 player scripts select a frame with bit 7 set.
                    bool highPose = cpu.Slot(x).Animation >= 0x80;
                    if (ClassicAiTeam.R5Player(ram, x))
                    {
                        int move = cpu.Slot(x).Movement & 0x7F;
                        highPose = move == 0 || move == 0x13 || move == 0x2C;
                    }
                    if ((x & 1) == 0 && o >= 0x20 && o < 0x38 && !highPose) angle = 0x40;
                    else if ((x & 1) != 0 && o >= 0xC8 && o < 0xE0 && highPose) angle = 0xC0;
                }
                if (angle == 0) { ClassicAiTeam.ChaseAction(ram, x, rom); return; }
                cpu.Slot(x).NewAngle = angle;
                SetKickAction(ram, x, 0x31, chaseShot: true);
                return;
            }
            int y = ClassicAiTeam.TopBits(ram, x);
            cpu.Scratch[0x1C] = (byte)y;
            if (B3(rom, 0x948F + y) >= cpu.FlightTimer && ClassicAiMath.Distance(ram, x, ball) < 0x40)
            {
                if (cpu.Slot(x).StateFlags < 0x80)
                {
                    cpu.Scratch[0x1F] = ball;
                    OffsetToObject(ram, x);
                    AimForHighBall(ram, x, rom);
                    return;
                }
                if (ClassicAiTeam.MovingAway(ram, x, ball) && cpu.RandomLow >= 0x80)
                {
                    byte r = NesRandom.Next(ram);
                    byte action = r >= 0xA0 ? (byte)0x33 : r >= 0x50 ? (byte)0x34 : (byte)0x32;
                    SetKickAction(ram, x, action, chaseShot: true);
                    cpu.Slot(x).NewAngle = 0xFF;
                    return;
                }
            }
            int lead = cpu.FlightTimer - cpu.Scratch[0x1C];
            cpu.Scratch[0x1C] = (byte)((lead & 0x80) != 0 ? 0 : lead);
            ClassicAiTeam.PredictPosition(ram, ball);
            ClassicAiTeam.HandicapTarget(ram, x);
            ClassicAiTeam.TargetOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>9493 (order $26): sprint ($21) up or down the field by team (tbl_94A3).</summary>
        private static void SprintUpfield(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).NewAngle = B3(rom, 0x94A3 + (x & 1));
            cpu.Slot(x).QueuedAction = 0x21;
        }

        /// <summary>
        /// 94A5 (order $27, keepers): walk to the goal-kick spot tbl_952B by keeper; on arrival
        /// action 1 when player (X &amp; 1) is busy, else $0A with $0674+X = team | $10.
        /// </summary>
        private static void KeeperToSpot(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int y = ((x - 0x0A) << 2) & 0xFF;
            cpu.Slot(x).TargetXLow = B3(rom, 0x952B + y); cpu.Slot(x).TargetXHigh = B3(rom, 0x952C + y);
            cpu.Slot(x).TargetYLow = B3(rom, 0x952D + y); cpu.Slot(x).TargetYHigh = B3(rom, 0x952E + y);
            ClassicAiTeam.SlotOffset(ram, x);
            cpu.Scratch[0x1E] = cpu.Scratch[0x1F] = 4;
            ClassicAiTeam.SteerToward(ram, x, rom);
            if (cpu.Slot(x).NewAngle != 0xFF)
            {
                cpu.Slot(x).QueuedAction = (cpu.Slot(x).StateFlags & 8) != 0 ? (byte)0x0F : (byte)0x20;
                return;
            }
            int m = cpu.Slot((x & 1)).Movement & 0x7F;
            // 06:94DE calls 07:AB30 before releasing the ball.
            bool r5 = ClassicAiTeam.R5Player(ram, x);
            if (ClassicAiTeam.Busy(m, r5) || m == 2 || m == 0x3D || m == 0x59 || m == 0x5A)
            {
                cpu.Slot(x).QueuedAction = 1;
                return;
            }
            SetKickAction(ram, x, 0x0A);
            cpu.Team(x).Nearest = (byte)((x & 1) | 0x10);
        }

        /// <summary>
        /// 9533 (order $28, keepers): against the nearest opponent Y ($44) — on the ground 8529;
        /// else from the predicted offset a slide $41/$54 or a dive $3E, otherwise follow its Y.
        /// </summary>
        private static void KeeperRunOut(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int y = cpu.Team(((x ^ 1) & 1)).Nearest;
            cpu.Scratch[0x44] = (byte)y;
            if (cpu.Slot(y).StateFlags < 0x80) { Tackle(ram, x, rom); return; }
            cpu.Scratch[0x1C] = (byte)(ClassicAiMath.Distance(ram, x, y) >> 5);
            ClassicAiTeam.PredictPosition(ram, y);
            cpu.Scratch[0x1F] = (byte)y;
            ClassicAiTeam.TargetOffset(ram, x);
            bool free = cpu.Team(x).Direction < 0x80;
            byte action = 0;
            bool roundUp = false;
            if (free && cpu.Scratch[0x2B] < 8 && cpu.Scratch[0x2A] >= 0x28 && cpu.Scratch[0x2A] < 0x38) action = 0x41;
            else if (free && cpu.Scratch[0x2B] < 8 && cpu.Scratch[0x2A] < 0x28) action = 0x54;
            else if (free && cpu.Scratch[0x2B] < 0x50 && cpu.Scratch[0x2A] < 0x18) { action = 0x3E; roundUp = true; }
            if (action != 0)
            {
                cpu.Scratch[0x1E] = cpu.Scratch[0x1F] = 0;
                ClassicAiTeam.SteerToward(ram, x, rom);
                byte a = cpu.Slot(x).NewAngle;
                cpu.Slot(x).NewAngle = roundUp ? (byte)((a + 0x40) & 0x80) : (byte)((a & 0x80) + 0x40);
                cpu.Slot(x).QueuedAction = action;
                return;
            }
            cpu.Slot(x).TargetYLow = cpu.Scratch[0x34]; cpu.Slot(x).TargetYHigh = cpu.Scratch[0x35];
            cpu.Slot(x).TargetXLow = cpu.Slot(x).XLow; cpu.Slot(x).TargetXHigh = cpu.Slot(x).XHigh;
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>962F (order $29): stay inside the field: Y clamped to ≤ $FF / ≥ $92, X off the end zones.</summary>
        private static void KeepInField(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Slot(x).YHigh != 0) { cpu.Slot(x).TargetYHigh = 0; cpu.Slot(x).TargetYLow = 0xFF; }
            else if (cpu.Slot(x).YLow < 0x90) { cpu.Slot(x).TargetYHigh = 0; cpu.Slot(x).TargetYLow = 0x92; }
            else { cpu.Slot(x).TargetYLow = cpu.Slot(x).YLow; cpu.Slot(x).TargetYHigh = cpu.Slot(x).YHigh; }
            if (cpu.Slot(x).XHigh == 0) { cpu.Slot(x).TargetXHigh = 1; cpu.Slot(x).TargetXLow = 0; }
            else if (cpu.Slot(x).XHigh == 3) { cpu.Slot(x).TargetXHigh = 2; cpu.Slot(x).TargetXLow = 0xFF; }
            else { cpu.Slot(x).TargetXLow = cpu.Slot(x).XLow; cpu.Slot(x).TargetXHigh = cpu.Slot(x).XHigh; }
            ClassicAiTeam.SlotOffset(ram, x);
            ClassicAiTeam.ChaseAction(ram, x, rom);
        }

        /// <summary>
        /// 969D (order $2A): when the owner is deep in this team's half near the middle and within
        /// tbl_9729 by class, mark (84B9) or tackle (8529) by the team mode $05D3; else formation 8636.
        /// </summary>
        private static void PressDeepOwner(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int owner = cpu.LastOwner;
            if ((owner & 1) == 0)
            {
                bool carry = false;
                cpu.Scratch[0x1C] = (byte)ClassicCpuSpace.Adc(cpu.Slot(owner).XLow ^ 0xFF, 1, ref carry);
                cpu.Scratch[0x1D] = (byte)ClassicCpuSpace.Adc(cpu.Slot(owner).XHigh ^ 0xFF, 4, ref carry);
            }
            else { cpu.Scratch[0x1C] = cpu.Slot(owner).XLow; cpu.Scratch[0x1D] = cpu.Slot(owner).XHigh; }
            bool deep = cpu.Scratch[0x1D] == 0 || (cpu.Scratch[0x1D] < 2 && cpu.Scratch[0x1C] < 0x80);
            bool central = cpu.Slot(owner).YHigh != 0 ? cpu.Slot(owner).YLow < 0x20 : cpu.Slot(owner).YLow >= 0x60;
            if (!deep || !central) { Formation(ram, x, rom); return; }
            cpu.Scratch[0x1C] = ClassicAiMath.Distance(ram, x, owner);
            if (cpu.Scratch[0x1C] >= B3(rom, 0x9729 + ClassicAiTeam.TopBits(ram, x))) { Formation(ram, x, rom); return; }
            int mode = cpu.Team((x & 1)).Tactics & 0x30;
            bool mark;
            if (mode == 0) mark = false;
            else if (mode == 0x20) mark = true;
            else mark = (cpu.Frame & 0x30) != 0x30 && ClassicAiTeam.TopBits(ram, x) < 2 && (cpu.Slot(x).Control & 0x0F) < 0x0E;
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
            var cpu = ClassicImage.From(ram);
            if ((cpu.Ball.StateFlags & 0x40) == 0)
            {
                if (cpu.Ball.ZHigh >= 0x80 || cpu.Ball.ZLow < 0x18) Challenge(ram, x, rom);
                else ChaseShot(ram, x, rom);
                return;
            }
            if (cpu.Slot(x).StateFlags >= 0x80)
            {
                byte r = NesRandom.Next(ram);
                if (r >= 0x40) return;
                int k = r & 3;
                cpu.Slot(x).QueuedAction = k == 0 ? (byte)0x46 : k == 1 ? (byte)0x38 : (byte)0x37;
                cpu.Slot(x).NewAngle = 0xFF;
                return;
            }
            if (cpu.PenaltyPhase == 0) cpu.PenaltyPhase = 1;
            int px = 8 + ((cpu.PenaltyAim & 0xF0) >> 2);
            cpu.Scratch[0x1C] = (byte)((cpu.PenaltyAim & 0xF0) >> 2);
            cpu.Slot(x).TargetXLow = (byte)px; cpu.Slot(x).TargetXHigh = (byte)(3 + (px >> 8));
            cpu.Scratch[0x1C] = (byte)((cpu.PenaltyAim & 0x0F) << 3);
            int py = 0x84 + cpu.Scratch[0x1C];
            cpu.Slot(x).TargetYLow = (byte)py; cpu.Slot(x).TargetYHigh = (byte)(py >> 8);
            ClassicAiTeam.SlotOffset(ram, x);
            cpu.Scratch[0x1E] = 8; cpu.Scratch[0x1F] = 5;
            ClassicAiTeam.SteerToward(ram, x, rom);
            byte angle = cpu.Slot(x).NewAngle;
            if (angle != 0xFF)
            {
                if ((angle & 0x70) != 0) cpu.Slot(x).QueuedAction = 0x21;
                else cpu.Slot(x).QueuedAction = (cpu.Slot(x).Movement & 0x7F) == 0x21 ? (byte)0x20 : (byte)0x0F;
                return;
            }
            if (cpu.PenaltyPhase == 1) cpu.PenaltyPhase = 2;
            int pick = NesRandom.Next(ram) & 3;
            cpu.Slot(x).QueuedAction = pick == 0 ? (byte)0x30 : pick == 1 ? (byte)0x10 : pick == 2 ? (byte)0x0E : (byte)9;
        }
    }
}
