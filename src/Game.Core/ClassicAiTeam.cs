using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Pieces of far call $00 (03:8015, team/computer logic), ported bottom-up. Each method is one
    /// original routine; return values are the registers its callers use. Gameplay meaning of the
    /// RAM involved is noted only where the code makes it explicit.
    /// </summary>
    public static partial class ClassicAiTeam
    {
        private static bool OpenPlay(ClassicImageReader cpu) => cpu.Subscreen == 2 && (cpu.Mode & 0x20) == 0;

        internal static bool R5OpenPlay(ReadOnlySpan<byte> ram, int side) =>
            OpenPlay(ClassicImage.From(ram)) && ClassicStepState.Current?.Rules?.R5Team(side) == true;

        internal static bool R5Player(ReadOnlySpan<byte> ram, int obj) =>
            OpenPlay(ClassicImage.From(ram)) && Flow.T358Bots.ForPlayer(obj) == Flow.BotSpeed.R5;

        /// <summary>03:8194: ball X/Y ← $32..$35.</summary>
        public static void SetBallPosition(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Ball.XLow = cpu.Scratch[0x32]; cpu.Ball.XHigh = cpu.Scratch[0x33];
            cpu.Ball.YLow = cpu.Scratch[0x34]; cpu.Ball.YHigh = cpu.Scratch[0x35];
        }

        /// <summary>03:826B: for Y, Y+2, … below $0B, $065C+Y ← $1C/$1D/$1E/$1F by bits 4-5 of $0650+Y. Returns Y.</summary>
        public static int AssignByRole(Span<byte> ram, int y)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            do
            {
                int role = cpu.Slot(y).Control & 0x30;
                cpu.Slot(y).AiOrder = role == 0 ? cpu.Scratch[0x1C] : role == 0x10 ? cpu.Scratch[0x1D] : role == 0x20 ? cpu.Scratch[0x1E] : cpu.Scratch[0x1F];
                y = (y + 2) & 0xFF;
            } while (y < 0x0B);
            return y;
        }

        /// <summary>03:9B4C: returns Y = $04FD+X &gt;&gt; 6.</summary>
        public static int TopBits(Span<byte> ram, int x) => ClassicImage.From(ram).Slot(x).Behavior >> 6;

        /// <summary>03:A520: eight-way direction code of object Y's velocity in $1C ($FF when at rest). Returns A.</summary>
        public static byte VelocityDirection(Span<byte> ram, int y)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            bool xZero = (cpu.Slot(y).VelocityXHigh | cpu.Slot(y).VelocityXLow) == 0, yZero = (cpu.Slot(y).VelocityYHigh | cpu.Slot(y).VelocityYLow) == 0;
            bool up = cpu.Slot(y).VelocityYHigh >= 0x80;
            byte code;
            if (xZero && yZero) code = 0xFF;
            else if (xZero) code = up ? (byte)0x00 : (byte)0x80;
            else if (cpu.Slot(y).VelocityXHigh >= 0x80) code = yZero ? (byte)0xC0 : up ? (byte)0xE0 : (byte)0xA0;
            else code = yZero ? (byte)0x40 : up ? (byte)0x20 : (byte)0x60;
            return cpu.Scratch[0x1C] = code;
        }

        /// <summary>03:B12D: bits 4-5 of $0650 for the six players of Y's team from the formation table of $0530+Y.</summary>
        public static void ApplyFormationRoles(Span<byte> ram, int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x1C] = (byte)(y & 1);
            int index = (cpu.Team(y).Formation & 3) << 1;
            cpu.Scratch[0x2C] = B3(rom, 0xB15D + index); cpu.Scratch[0x2D] = B3(rom, 0xB15E + index);
            for (int i = 0, x = cpu.Scratch[0x1C]; i < 6; i++, x += 2)
                cpu.Slot(x).Control = (byte)((cpu.Slot(x).Control & 0xCF) | Read(ram, rom, 0x2C, i));
        }

        /// <summary>
        /// 03:821F: walk objects $2C, $2E, … $36; the first whose movement is not 04/05/2D/2E/3C gets
        /// $065C = 5 when the ball is in movement 05, otherwise 6. Returns Y: the last object examined.
        /// </summary>
        public static int MarkFirstFree(Span<byte> ram) => MarkFirstFree(ram, false);

        // R5 07:AB30 is shared by the chase and pass searches.
        internal static bool Busy(int move, bool r5) =>
            move == 4 || move == 5 || move == 0x2D || move == 0x2E || move == 0x3C ||
            (r5 && (move == 2 || move == 6 || move == 0x3D || move == 0x55 || move == 0x59 || move == 0x5A));

        private static int MarkFirstFree(Span<byte> ram, bool r5)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            int y = 0;
            for (int x = 0; x < 0x0C; x += 2)
            {
                y = cpu.Scratch[(0x2C + x) & 0xFF];
                int m = cpu.Slot(y).Movement & 0x7F;
                if (Busy(m, r5)) continue;
                cpu.Slot(y).AiOrder = (byte)((cpu.Ball.Movement & 0x7F) == 5 ? 5 : 6);
                return y;
            }
            return y;
        }

        /// <summary>
        /// 03:B0D7: field band of object Y. $FF outside Y 0x61..0x120; otherwise 1 or 0 by X against
        /// edges that narrow with depth ($1C = (Ylo - $60) &gt;&gt; 3), else $FF. Returns A.
        /// </summary>
        public static byte FieldBand(Span<byte> ram, int y)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            int py = cpu.Slot(y).Y, px = cpu.Slot(y).X;
            if (((0x60 - py) & 0x8000) == 0) return 0xFF;
            if (((0x120 - py) & 0x8000) != 0) return 0xFF;
            cpu.Scratch[0x1C] = (byte)(((cpu.Slot(y).YLow - 0x60) & 0xFF) >> 3);
            cpu.Scratch[0x1D] = (byte)(8 + cpu.Scratch[0x1C]);
            if ((((0x300 | cpu.Scratch[0x1D]) - px) & 0x8000) != 0) return 1;
            cpu.Scratch[0x1D] = (byte)(0xF8 - cpu.Scratch[0x1C]);
            if (((cpu.Scratch[0x1D] - px) & 0x8000) != 0) return 0xFF;
            return 0;
        }

        /// <summary>03:8F70: $FF when $1C hits mask $0689, or mask $0688 together with <see cref="RoomForSkill"/>; else 0.</summary>
        public static byte MaskTest(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if ((cpu.Scratch[0x1C] & cpu.BlockedDirections) != 0) return 0xFF;
            if ((cpu.Scratch[0x1C] & cpu.OccupiedDirections) == 0) return 0;
            return RoomForSkill(ram, x) != 0 ? (byte)0xFF : (byte)0;
        }

        /// <summary>
        /// 03:8F8F: $FF when the control nibble of $0650+X is nonzero and nibble + ($04FD+X &gt;&gt; 4)
        /// stays below $10. The fourth LSR leaves bit 3 in carry, which the ADC adds.
        /// </summary>
        public static byte RoomForSkill(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            int nibble = cpu.Slot(x).Control & 0x0F;
            if (nibble == 0) return 0;
            cpu.Scratch[0x1D] = (byte)nibble;
            int value = cpu.Slot(x).Behavior;
            int sum = (value >> 4) + nibble + ((value >> 3) & 1);
            return (sum & 0xFF) >= 0x10 ? (byte)0 : (byte)0xFF;
        }

        /// <summary>
        /// 03:9AE4: possibly shift the $1C direction mask one step toward the target ($2C object,
        /// $2D angle, $2E distance) unless the shifted bit is blocked in $0689.
        /// </summary>
        public static void BendMask(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if ((cpu.Mode & 3) == 0 && (x & 1) != 0) return;
            if ((cpu.Scratch[0x1C] & 0x44) == 0 || cpu.Scratch[0x2C] >= 0x80) return;
            int a = (cpu.Scratch[0x2D] + 0x20) & 0xFF;
            cpu.Scratch[0x29] = (byte)a;
            if (a >= 0x80) a = (a + 0x80) & 0xFF;
            if (a >= 0x41 || cpu.Scratch[0x2E] >= 0x30) return;
            bool down = (cpu.Scratch[0x29] >= 0x80) == ((cpu.Scratch[0x1C] & 0x40) == 0);
            if (down)
            {
                cpu.Scratch[0x1C] >>= 1;
                if ((cpu.Scratch[0x1C] & cpu.BlockedDirections) != 0) cpu.Scratch[0x1C] <<= 1;
            }
            else
            {
                cpu.Scratch[0x1C] <<= 1;
                if ((cpu.Scratch[0x1C] & cpu.BlockedDirections) != 0) cpu.Scratch[0x1C] >>= 1;
            }
        }

        /// <summary>03:9E3D: $067C+X ← tbl_A007[pad hold $04+X &amp; $0F].</summary>
        public static void PadToKeeperControl(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Team(x).Direction = B3(rom, 0xA007 + (cpu.PadHold(x) & 0x0F));
        }

        /// <summary>03:A0D7: $FF when the ball is owned (state bit 6) by the other team than X; else 0.</summary>
        public static byte OpponentHasBall(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            return (cpu.Ball.StateFlags & 0x40) != 0 && ((x ^ cpu.LastOwner) & 1) != 0 ? (byte)0xFF : (byte)0;
        }

        /// <summary>
        /// 03:9E4A: $1D ← tbl_9FF3[(pass target's $04FD bits 6-7 &gt;&gt; 4) | (clamp(HP&amp;7 - 3 + control nibble) &gt;&gt; 2)];
        /// 0 on the lowest difficulty.
        /// </summary>
        public static void PassSkill(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if ((cpu.Mode & 3) == 0) { cpu.Scratch[0x1D] = 0; return; }
            int target = cpu.Team(x).PassDirection & 0x0F;
            cpu.Scratch[0x1D] = (byte)((cpu.Slot(target).Behavior & 0xC0) >> 4);
            cpu.Scratch[0x1E] = (byte)(cpu.Slot(x).Control & 0x0F);
            bool carry = true;
            int a = ClassicCpuSpace.Sbc(cpu.Slot(x).Health & 7, 3, ref carry);
            carry = false;
            a = ClassicCpuSpace.Adc(a, cpu.Scratch[0x1E], ref carry);
            a = a >= 0x80 ? 0 : a >= 0x10 ? 0x0F : a;
            cpu.Scratch[0x1D] = B3(rom, 0x9FF3 + ((a >> 2) | cpu.Scratch[0x1D]));
        }

        /// <summary>
        /// 03:A301: side X's goal point (tbl_90AF) as seen from object Y through 07:F691 (angle in $1C,
        /// negated for side 1). Within angle $18..$67 and when the owner is close enough to that side's
        /// line, a random ($45, or $FF for a negative-state owner) chance against tbl_A2FB by the owner's
        /// $04FD class. Returns the original carry.
        /// </summary>
        public static bool ShotChance(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            int t = (x << 2) & 0xFF;
            cpu.Scratch[0x2E] = B3(rom, 0x90AF + t); cpu.Scratch[0x2F] = B3(rom, 0x90B0 + t);
            cpu.Scratch[0x30] = B3(rom, 0x90B1 + t); cpu.Scratch[0x31] = B3(rom, 0x90B2 + t);
            cpu.Scratch[0x1C] = ClassicTargetGeometry.DirectionToPoint(ram, y, (byte)y, rom);
            if (x != 0) cpu.Scratch[0x1C] = (byte)((cpu.Scratch[0x1C] ^ 0xFF) + 1);
            if (cpu.Scratch[0x1C] < 0x18 || cpu.Scratch[0x1C] >= 0x68) return false;
            int owner = cpu.LastOwner;
            int px = cpu.Slot(owner).X;
            int d = (owner & 1) == 0 ? (0x388 - px) & 0xFFFF : (px - 0x78) & 0xFFFF;
            cpu.Scratch[0x1C] = (byte)d;
            if ((d >> 8) != 0) return false;
            cpu.Scratch[0x1C] = (byte)((cpu.Scratch[0x1C] ^ 0xFF) + 1);
            cpu.Scratch[0x1D] = cpu.Slot(owner).StateFlags >= 0x80 ? (byte)0xFF : cpu.RandomLow;
            int sum = cpu.Scratch[0x1C] + B3(rom, 0xA2FB + (cpu.Slot(owner).Behavior >> 6));
            if (sum > 0xFF) return true;
            return (sum & 0xFF) + cpu.Scratch[0x1D] > 0xFF;
        }

        /// <summary>
        /// 03:A4A8: $065C for object $2C. By its team's $05D3 bits 4-5 and its $04FD class: a random 8/9,
        /// or (from $05D3+X, the frame-step bits of $0300 and the owner's X high byte against tbl_A587)
        /// one of 9, $20 or 7.
        /// </summary>
        public static void ChooseSupportOrder(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            int target = cpu.Scratch[0x2C];
            int mode = cpu.Team((target & 1)).Tactics & 0x30;
            bool random = mode == 0;
            if (mode == 0x10)
            {
                int c = cpu.Slot(target).Behavior & 0xC0;
                random = c == 0 || c == 0xC0;
            }
            byte order;
            if (random) order = NesRandom.Next(ram) >= 0xC0 ? (byte)8 : (byte)9;
            else if ((cpu.Team(x).Tactics & 0x30) != 0x20 && (cpu.Frame & 0x60) == 0x60) order = 9;
            else
            {
                int owner = cpu.LastOwner;
                cpu.Scratch[0x1C] = cpu.Slot(owner).XHigh;
                if (B3(rom, 0xA587 + (owner & 1)) != cpu.Scratch[0x1C]) order = 0x20;
                else order = (cpu.Team(0).Tactics & 0x30) == 0x10 ? (byte)9 : (byte)7;
            }
            cpu.Slot(cpu.Scratch[0x2C]).AiOrder = order;
        }

        /// <summary>
        /// 03:AF38: direction byte from object X to object Y. Both absolute differences are shifted
        /// right until they fit in 5 bits, then left while neither has bit 4 set; tbl_B014 by their
        /// difference gives the offset from $60, then the result is mirrored by the signs ($2A/$2B).
        /// Stored in $1F and returned; Y is preserved.
        /// </summary>
        public static byte DirectionBetween(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            var from = cpu.Slot(x);
            var to = cpu.Slot(y);
            var dx = cpu.ScratchWord(0x1C);
            var dy = cpu.ScratchWord(0x1E);
            cpu.Scratch[0x2A] = Difference(to.X - from.X, dx);
            cpu.Scratch[0x2B] = Difference(to.Y - from.Y, dy);
            while ((dx.High | dy.High) != 0 || ((dx.Low | dy.Low) & 0xE0) != 0)
            {
                dx.Write(dx.Value >> 1);
                dy.Write(dy.Value >> 1);
            }
            cpu.Scratch[0x1D] = cpu.Scratch[0x1E];
            while ((cpu.Scratch[0x1C] | cpu.Scratch[0x1D]) != 0 && ((cpu.Scratch[0x1C] | cpu.Scratch[0x1D]) & 0x10) == 0)
            {
                cpu.Scratch[0x1C] <<= 1; cpu.Scratch[0x1D] <<= 1;
            }
            int d = (cpu.Scratch[0x1C] - cpu.Scratch[0x1D]) & 0xFF;
            if (d >= 0x80) d = ((d ^ 0xFF) + 1) & 0xFF;
            cpu.Scratch[0x1F] = B3(rom, 0xB014 + d);
            if (cpu.Scratch[0x1C] == cpu.Scratch[0x1D]) cpu.Scratch[0x1F] = 0x60;
            else if (cpu.Scratch[0x1C] > cpu.Scratch[0x1D]) cpu.Scratch[0x1F] = (byte)(0x60 - cpu.Scratch[0x1F]);
            else cpu.Scratch[0x1F] = (byte)(0x60 + cpu.Scratch[0x1F]);
            if (cpu.Scratch[0x2B] >= 0x80) cpu.Scratch[0x1F] = (byte)((((cpu.Scratch[0x1F] - 0x40) & 0xFF) ^ 0xFF) + 0x41);
            if (cpu.Scratch[0x2A] >= 0x80) cpu.Scratch[0x1F] = (byte)((cpu.Scratch[0x1F] ^ 0xFF) + 1);
            return cpu.Scratch[0x1F];
        }

        /// <summary>
        /// 03:B034: up to six visible objects Y, Y+2, … below 12 (excluding X) whose direction from X
        /// is within $21 of $20, as (object, direction, distance) triples at $2C.. sorted by the
        /// 07:FA6D distance ($FF when empty).
        /// </summary>
        public static void FindInWindow(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x43] = (byte)x;
            for (int i = 0; i < 0x12; i++) cpu.Scratch[0x2C + i] = 0xFF;
            for (; y < 0x0C; y += 2)
            {
                if (cpu.Slot(y).Visibility == 0) continue;
                cpu.Scratch[0x3F] = (byte)x;
                if (y == cpu.Scratch[0x3F]) continue;
                int a = (DirectionBetween(ram, x, y, rom) - cpu.Scratch[0x20]) & 0xFF;
                if (a >= 0x80) a = ((a ^ 0xFF) + 1) & 0xFF;
                if (a > cpu.Scratch[0x21]) continue;
                ClassicAiMath.Distance(ram, x, y);
                cpu.Scratch[0x44] = (byte)y;
                for (int k = 0x0F; k >= 0; k -= 3)
                {
                    if (cpu.Scratch[0x24] > cpu.Scratch[0x2E + k]) break;
                    if (k != 0x0F)
                    {
                        cpu.Scratch[0x2F + k] = cpu.Scratch[0x2C + k]; cpu.Scratch[0x30 + k] = cpu.Scratch[0x2D + k]; cpu.Scratch[0x31 + k] = cpu.Scratch[0x2E + k];
                    }
                    cpu.Scratch[0x2E + k] = cpu.Scratch[0x24]; cpu.Scratch[0x2D + k] = cpu.Scratch[0x1F]; cpu.Scratch[0x2C + k] = cpu.Scratch[0x44];
                }
                y = cpu.Scratch[0x44];
            }
        }

        /// <summary>03:B0AE: keepers ($0A/$0B) inside their own field band get $067C = 0, otherwise $80 (0 when $57 bit 5).</summary>
        public static void KeeperZones(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            for (int y = 0x0A; y < 0x0C; y++)
            {
                byte band = FieldBand(ram, y);
                bool own = false;
                if (band < 0x80) { cpu.Scratch[0x1C] = band; own = ((y & 1) ^ cpu.Scratch[0x1C]) == 0; }
                cpu.Team(y - 0x0A).KeeperInArea = own || (cpu.Mode & 0x20) != 0 ? (byte)0 : (byte)0x80;
            }
        }

        /// <summary>AF3E..AF90: |pos[Y] - pos[X]| into target/target+1; returns $FF when negative.</summary>
        private static byte Difference(int difference, ClassicWord target)
        {
            int d = difference & 0xFFFF;
            byte sign = 0;
            if (d >= 0x8000) { sign = 0xFF; d = (-d) & 0xFFFF; }
            target.Write(d);
            return sign;
        }

        /// <summary>
        /// 03:98D0: predicted position of object Y after $1C steps into $32..$35 (X/Y). Each axis adds the
        /// high byte of |velocity| × $1C (07:F564) with the velocity's sign; the Y axis uses $1C/2 when Z
        /// velocity is zero. An axis with zero velocity copies the position.
        /// </summary>
        public static void PredictPosition(Span<byte> ram, int y)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            var slot = cpu.Slot(y);
            PredictAxis(ram, slot.VelocityXWord, slot.XWord, cpu.ScratchWord(0x32), cpu.Scratch[0x1C]);
            byte factor = (slot.VelocityZHigh | slot.VelocityZLow) == 0 ? (byte)(cpu.Scratch[0x1C] >> 1) : cpu.Scratch[0x1C];
            PredictAxis(ram, slot.VelocityYWord, slot.YWord, cpu.ScratchWord(0x34), factor);
        }

        private static void PredictAxis(Span<byte> ram, ClassicWord velocity, ClassicWord position, ClassicWord target, byte factor)
        {
            if ((velocity.High | velocity.Low) == 0)
            {
                target.Low = position.Low;
                target.High = position.High;
                return;
            }
            var cpu = ClassicImage.From(ram);
            int v = velocity.Value;
            if (velocity.High >= 0x80) v = (-v) & 0xFFFF;
            cpu.Scratch.Write16(0x2C, v);
            cpu.Scratch[0x2F] = 0; cpu.Scratch[0x2E] = factor;
            ClassicAiMath.Multiply16(ram);
            int p = position.Value;
            target.Write(velocity.High >= 0x80 ? p - cpu.Scratch[0x31] : p + cpu.Scratch[0x31]);
        }

        /// <summary>03:9B75: on difficulty 0 with $57 bit 7, for side-1 objects, offset the target $32..$35 by HP-derived amounts.</summary>
        public static void HandicapTarget(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if ((cpu.Mode & 3) != 0 || cpu.Mode < 0x80 || (x & 1) == 0) return;
            int dx = (cpu.Slot(x).Health & 0x1F) - 0x10, dy = (cpu.Slot(x).Health >> 3) - 0x10;
            cpu.Scratch.Write16(0x3C, dx);
            cpu.Scratch.Write16(0x3E, dy);
            var tx = cpu.ScratchWord(0x32);
            var ty = cpu.ScratchWord(0x34);
            tx.Write(tx.Value + cpu.Scratch.Read16(0x3C));
            ty.Write(ty.Value + cpu.Scratch.Read16(0x3E));
        }

        /// <summary>
        /// 03:AE4B: offsets from object X to the target $32..$35, clamped to signed bytes ($1C, $1D) with
        /// magnitudes in $2A/$2B; $28 = X high difference, $29 = $28 xor $0074+X.
        /// </summary>
        public static void TargetOffset(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            var slot = cpu.Slot(x);
            var scratch = cpu.Scratch;
            int hi = Clamp(cpu.Scratch.Read16(0x32) - slot.X, ref scratch[0x1E], ref scratch[0x1C], ref scratch[0x2A]);
            scratch[0x28] = (byte)hi;
            scratch[0x29] = (byte)(scratch[0x28] ^ slot.Animation);
            Clamp(cpu.Scratch.Read16(0x34) - slot.Y, ref scratch[0x1E], ref scratch[0x1D], ref scratch[0x2B]);
        }

        private static int Clamp(int difference, ref byte low, ref byte value, ref byte magnitude)
        {
            int d = difference & 0xFFFF;
            low = (byte)d;
            int hi = d >> 8;
            int a;
            if (hi >= 0x80) a = hi == 0xFF && low >= 0x80 ? low : 0x80;
            else a = hi != 0 || low >= 0x80 ? 0x7F : low;
            value = (byte)a;
            magnitude = (byte)(a >= 0x80 ? ((a ^ 0xFF) + 1) & 0xFF : a);
            return hi;
        }

        /// <summary>
        /// 03:B175: direction class from the offsets against thresholds $1E/$1F (bits 0-1 horizontal,
        /// 2-3 vertical; a dominant vertical offset drops the horizontal part); $04B0+X from tbl_B1ED,
        /// with $0650+X bit 6 set when the result is $FF.
        /// </summary>
        public static void SteerToward(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x20] = cpu.Scratch[0x2A] == 0 || cpu.Scratch[0x2A] < cpu.Scratch[0x1E] ? (byte)0 : cpu.Scratch[0x1C] >= 0x80 ? (byte)2 : (byte)1;
            int vertical = 0;
            if (cpu.Scratch[0x2B] != 0 && cpu.Scratch[0x2B] >= cpu.Scratch[0x1F])
            {
                if (cpu.Scratch[0x20] != 0 && cpu.Scratch[0x2A] < cpu.Scratch[0x2B]) cpu.Scratch[0x20] = 0;
                vertical = cpu.Scratch[0x1D] >= 0x80 ? 8 : 4;
            }
            cpu.Scratch[0x20] = (byte)(cpu.Scratch[0x20] | vertical);
            byte angle = B3(rom, 0xB1ED + cpu.Scratch[0x20]);
            cpu.Slot(x).NewAngle = angle;
            cpu.Slot(x).Control = angle == 0xFF ? (byte)(cpu.Slot(x).Control | 0x40) : (byte)(cpu.Slot(x).Control & 0xBF);
        }

        /// <summary>
        /// 03:985F: thresholds from tbl_9BC2 by $0668+X (halved for the second unless movement $21),
        /// <see cref="SteerToward"/>, then the pending action $0479+X: $20/$21 (run), $0F or $01.
        /// </summary>
        public static void ChaseAction(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x1E] = cpu.Scratch[0x1F] = B3(rom, 0x9BC2 + (cpu.Slot(x).AiTimer >> 4));
            bool sprint = (cpu.Slot(x).Movement & 0x7F) == 0x21;
            if (!sprint) cpu.Scratch[0x1F] >>= 1;
            SteerToward(ram, x, rom);
            byte action;
            int angle = cpu.Slot(x).NewAngle;
            if (angle == 0xFF) action = sprint ? (byte)0x0F : (byte)0x01;
            else if ((angle & 0x7F) == 0 || cpu.Scratch[0x29] >= 0x80) action = sprint ? (byte)0x0F : (byte)0x20;
            else if (sprint) action = cpu.Scratch[0x2A] >= 0x10 ? (byte)0x21 : (byte)0x0F;
            else action = cpu.Scratch[0x2A] >= 0x20 ? (byte)0x21 : (byte)0x20;
            cpu.Slot(x).QueuedAction = Flow.T358Bots.Action(ram, x, action, Flow.T358Bots.ForPlayer(x));   // E28.a: T358's 07:A985 at 98CC, not in the ROM
        }

        /// <summary>
        /// 03:99B5: chase object Y. A grounded Y without vertical speed uses (distance >> 4) steps of
        /// prediction; otherwise $0524 steps plus <see cref="HandicapTarget"/>.
        /// </summary>
        public static void ChaseObject(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            bool high = cpu.Slot(y).ZHigh < 0x80 && cpu.Slot(y).ZLow >= 0x18;
            if (!high && (cpu.Slot(y).VelocityZHigh | cpu.Slot(y).VelocityZLow) == 0)
            {
                cpu.Scratch[0x1C] = (byte)(ClassicAiMath.Distance(ram, x, y) >> 4);
                PredictPosition(ram, y);
            }
            else
            {
                cpu.Scratch[0x1C] = cpu.FlightTimer;
                PredictPosition(ram, y);
                HandicapTarget(ram, x);
            }
            TargetOffset(ram, x);
            ChaseAction(ram, x, rom);
        }

        /// <summary>
        /// 03:99F4: direction masks for object X. $0688: eighths (tbl_9AAE) toward opponents found by
        /// <see cref="FindInWindow"/> (window $80 around $20) closer than the class threshold
        /// (tbl_9AB6 by $04FD+X bits 6-7, $60 for class 0). $0689: field-edge eighths blocked by the
        /// position (top/bottom by Y, left/right by X).
        /// </summary>
        public static void ObstacleMasks(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x21] = 0x80;
            FindInWindow(ram, x, (x ^ 1) & 1, rom);
            int c = cpu.Slot(x).Behavior >> 6;
            cpu.Scratch[0x1C] = c == 0 ? (byte)0x60 : B3(rom, 0x9AB6 + c);
            cpu.Scratch[0x43] = (byte)x;
            cpu.OccupiedDirections = 0;
            for (int k = 0; k < 0x12; k += 3)
            {
                if (cpu.Scratch[0x2D + k] == 0xFF) break;
                if (cpu.Scratch[0x2E + k] >= cpu.Scratch[0x1C]) continue;
                cpu.OccupiedDirections |= B3(rom, 0x9AAE + ((((cpu.Scratch[0x2D + k] + 0x10) & 0xFF) & 0xE0) >> 5));
            }
            x = cpu.Scratch[0x43];
            cpu.BlockedDirections = 0;
            if (cpu.Slot(x).YHigh == 0) { if (cpu.Slot(x).YLow < 0x40) cpu.BlockedDirections |= 0x83; }
            else if (cpu.Slot(x).YLow >= 0x40) cpu.BlockedDirections |= 0x38;
            if (cpu.Slot(x).XHigh == 0) { if (cpu.Slot(x).XLow < 0xC0) cpu.BlockedDirections |= 0xE0; }
            else if (cpu.Slot(x).XHigh == 3) { if (cpu.Slot(x).XLow >= 0x40) cpu.BlockedDirections |= 0x0E; }
        }

        /// <summary>03:AE37: target $32..$35 from the per-object slots $0620/$062C/$0638/$0644+X, then <see cref="TargetOffset"/>.</summary>
        public static void SlotOffset(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x32] = cpu.Slot(x).TargetXLow; cpu.Scratch[0x33] = cpu.Slot(x).TargetXHigh;
            cpu.Scratch[0x34] = cpu.Slot(x).TargetYLow; cpu.Scratch[0x35] = cpu.Slot(x).TargetYHigh;
            TargetOffset(ram, x);
        }

        /// <summary>
        /// 03:AEBF: carry set when Y is X, or when Y's velocity points away from X on both axes (sign
        /// bits of the high position differences against the velocity high bytes; a zero velocity high
        /// byte counts as away). $1C = (|vx hi|+1 or 0) + (|vy hi|+1 or 0). Returns the original carry.
        /// </summary>
        public static bool MovingAway(Span<byte> ram, int x, int y)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x1C] = (byte)x;
            if (y == cpu.Scratch[0x1C]) return true;
            cpu.Scratch[0x1C] = (byte)((((cpu.Slot(y).X) - (cpu.Slot(x).X)) >> 8) & 0xFF);
            cpu.Scratch[0x1D] = (byte)((((cpu.Slot(y).Y) - (cpu.Slot(x).Y)) >> 8) & 0xFF);
            cpu.Scratch[0x1C] = cpu.Slot(y).VelocityXHigh != 0 ? (byte)(cpu.Slot(y).VelocityXHigh ^ cpu.Scratch[0x1C]) : (byte)0x80;
            int vy = cpu.Slot(y).VelocityYHigh != 0 ? cpu.Slot(y).VelocityYHigh ^ cpu.Scratch[0x1D] : 0x80;
            cpu.Scratch[0x1D] = (byte)(vy & cpu.Scratch[0x1C]);
            cpu.Scratch[0x1C] = Speed(cpu.Slot(y).VelocityXHigh, cpu.Slot(y).VelocityXLow);
            cpu.Scratch[0x1C] = (byte)(Speed(cpu.Slot(y).VelocityYHigh, cpu.Slot(y).VelocityYLow) + cpu.Scratch[0x1C]);
            return cpu.Scratch[0x1D] >= 0x80;
        }

        /// <summary>AF03..AF16: 0 for zero velocity, else |high byte| + 1 (8-bit).</summary>
        private static byte Speed(byte hi, byte lo)
        {
            if ((hi | lo) == 0) return 0;
            int a = hi >= 0x80 ? ((hi ^ 0xFF) + 1) & 0xFF : hi;
            return (byte)(a + 1);
        }

        /// <summary>03:9F31: add signed $2C to the control nibble of $0650+Y, clamped to 0..15 ($2D holds the result).</summary>
        public static void AdjustNibble(Span<byte> ram, int y)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            int a = ((cpu.Slot(y).Control & 0x0F) + cpu.Scratch[0x2C]) & 0xFF;
            a = a >= 0x80 ? 0 : a >= 0x10 ? 0x0F : a;
            cpu.Scratch[0x2D] = (byte)a;
            cpu.Slot(y).Control = (byte)((cpu.Slot(y).Control & 0xF0) | cpu.Scratch[0x2D]);
        }

        /// <summary>
        /// 03:9E94: cue $0680+X for team X. Without a request ($1C = 0) and with $067C+X = $FF it comes
        /// from tbl_A003 by the controlled player's class; otherwise tbl_9F53 by RNG bits, $1C, the
        /// controlled player's class and the pass target's side of the field.
        /// </summary>
        public static void TeamCue(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            byte cue;
            if (cpu.Scratch[0x1C] == 0 && cpu.Team(x).Direction == 0xFF)
                cue = B3(rom, 0xA003 + (cpu.Slot(cpu.Assignment(x)).Behavior >> 6));
            else
            {
                cpu.Scratch[0x1E] = (byte)(cpu.RandomLow & 3);
                cpu.Scratch[0x1E] = (byte)(((cpu.Scratch[0x1C] << 2) & 0xFF) | cpu.Scratch[0x1E]);
                cpu.Scratch[0x1E] = (byte)(((cpu.Slot(cpu.Assignment(x)).Behavior & 0xC0) >> 2) | cpu.Scratch[0x1E]);
                int target = cpu.Team(x).PassDirection & 0x0F;
                bool near = cpu.Slot(target).XHigh < 2;
                int side = x == 1 ? (near ? 0 : 0x40) : (near ? 0x40 : 0);
                cue = B3(rom, 0x9F53 + (side | cpu.Scratch[0x1E]));
            }
            cpu.Team(x).Cue = (byte)(cue | 0x80);
        }

        /// <summary>03:9F02 ($1E = $10) / 03:9F09 ($1E = 0): cue $0682+X from tbl_9FD3 by the pass target's class and RNG bits of $46.</summary>
        public static void TargetCue(Span<byte> ram, int x, bool alternate, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x1E] = alternate ? (byte)0x10 : (byte)0;
            int target = cpu.Team(x).PassDirection & 0x0F;
            cpu.Scratch[0x1E] = (byte)(((cpu.Slot(target).Behavior & 0xC0) >> 4) | cpu.Scratch[0x1E]);
            cpu.Team(x).TargetCue = (byte)(B3(rom, 0x9FD3 + ((cpu.RandomHigh & 3) | cpu.Scratch[0x1E])) | 0x80);
        }

        /// <summary>
        /// 03:9D86: candidate receivers for team X while the ball is free. The ball position is replaced
        /// by its $0524-step prediction for the duration (then restored). If the controlled player is
        /// within $40 of it, $2C = X; otherwise the nearest 5 (6 with $0686+X negative) of X, X+2, … 9
        /// to the ball (07:F9DE).
        /// </summary>
        public static void ReceiversForFreeBall(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            byte bx = cpu.Ball.XLow, bxh = cpu.Ball.XHigh, by = cpu.Ball.YLow, byh = cpu.Ball.YHigh;
            if (cpu.FlightTimer != 0)
            {
                cpu.Scratch[0x1C] = cpu.FlightTimer;
                PredictPosition(ram, 0x0C);
                cpu.Ball.XLow = cpu.Scratch[0x32]; cpu.Ball.XHigh = cpu.Scratch[0x33]; cpu.Ball.YLow = cpu.Scratch[0x34]; cpu.Ball.YHigh = cpu.Scratch[0x35];
            }
            Receivers(ram, x, 0x0C);
            cpu.Ball.YHigh = byh; cpu.Ball.YLow = by; cpu.Ball.XHigh = bxh; cpu.Ball.XLow = bx;
        }

        /// <summary>03:9E03: candidate receivers for team X around the ball owner, as in <see cref="ReceiversForFreeBall"/>.</summary>
        public static void ReceiversForOwner(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            Receivers(ram, x, cpu.LastOwner);
        }

        private static void Receivers(Span<byte> ram, int x, int reference)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x2C] = ClassicAiMath.Distance(ram, cpu.Assignment(x), reference);
            if (cpu.Scratch[0x2C] < 0x40)
            {
                // R5 07:A953/A95C keep the controlled object for a close receiver.
                cpu.Scratch[0x2C] = R5OpenPlay(ram, x) ? cpu.Assignment(x) : (byte)x;
                return;
            }
            cpu.Scratch[0x22] = (byte)reference; cpu.Scratch[0x23] = (byte)x;
            cpu.Scratch[0x27] = cpu.Team(x).KeeperInArea >= 0x80 ? (byte)6 : (byte)5;
            cpu.Scratch[0x28] = 9; cpu.Scratch[0x29] = 2;
            ClassicAiMath.Nearest(ram);
        }

        /// <summary>
        /// 03:9CB4: request $1C (0..3) for team X. A repeated request lowers the pass target's control
        /// nibble by 2; then the request's branch (JMP ($2C) through tbl_9CD9 leaves its address in
        /// $2C/$2D) plays sound $34 and sets the alternate target cue, or plays $33, records the request
        /// in $0678+X, sets the target cue and the pass mark $067E+X.
        /// </summary>
        public static void TeamRequest(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var team = cpu.Team(x);
            ClassicRam.Validate(ram);
            if (team.Command == cpu.Scratch[0x1C])
            {
                cpu.Scratch[0x2C] = 0xFE;
                AdjustNibble(ram, team.PassDirection & 0x0F);
            }
            int request = cpu.Scratch[0x1C];
            int y = (request << 1) & 0xFF;
            cpu.Scratch[0x2C] = B3(rom, 0x9CD9 + y); cpu.Scratch[0x2D] = B3(rom, 0x9CDA + y);
            if (request > 3) throw new NotSupportedException("Team request outside the original jump table.");
            if (request == 1)
            {
                cpu.Scratch[0x2C] = 2;
                AdjustNibble(ram, team.PassDirection & 0x0F);
            }
            TeamCue(ram, x, rom);
            PassSkill(ram, x, rom);
            int mask = request == 0 ? 1 : request == 1 ? 2 : request == 2 ? 4 : 8;
            if ((cpu.Scratch[0x1D] & mask) != 0)
            {
                ClassicSoundEffects.Request(ram, 0x34, rom);
                TargetCue(ram, x, true, rom);
                return;
            }
            ClassicSoundEffects.Request(ram, 0x33, rom);
            team.Command = cpu.Scratch[0x1C];
            TargetCue(ram, x, false, rom);
            if (request != 0 || team.Direction != 0xFF) { team.Request = team.Direction; return; }
            int target = team.PassDirection & 0x0F;
            if (B3(rom, 0x9D2A + x) == cpu.Slot(target).XHigh)
            {
                cpu.Scratch[0x2C] = 0xFC;
                AdjustNibble(ram, target);
            }
            team.Request = (byte)(cpu.Assignment(x) | 0x10);
        }

        /// <summary>
        /// 03:9BE4: team X's pass target ($067A+X: previous in the high nibble, new in the low nibble,
        /// $0F = none) on its half of the step parity or when pad gestures $0570+X bits 5-6 are set,
        /// then the pad-driven request: bit 6 → 0/2, bit 5 → 1/3 (+2 when the opponents own the ball).
        /// </summary>
        public static void TeamPassTarget(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (((x ^ cpu.Frame) & 1) == 0 || (cpu.ActionEdge(x) & 0x60) != 0) SelectTarget(ram, x);
            if ((cpu.Team(x).PassDirection & 0x0F) == 0x0F || cpu.ActionEdge(x) >= 0x80) return;
            // 07:AA3A permits the receiver update but ignores another call
            // while our current request or kick is being executed.
            if (R5OpenPlay(ram, x) && cpu.Team(x).SideFlags >= 0x80)
            {
                if (cpu.Team(x).Command != 0xFF) return;
                int move = cpu.Slot(cpu.LastOwner).Movement & 0x7F;
                if (move == 9 || move == 10 || move == 0x38 || move == 0x39 || move == 0x3A || move == 0x46) return;
            }
            int request;
            if ((cpu.ActionEdge(x) & 0x40) != 0) request = 0;
            else if ((cpu.ActionEdge(x) & 0x20) != 0) request = 1;
            else return;
            PadToKeeperControl(ram, x, rom);
            if ((cpu.Ball.StateFlags & 0x40) != 0 && ((x ^ cpu.LastOwner) & 1) != 0) request += 2;
            cpu.Scratch[0x1C] = (byte)request;
            TeamRequest(ram, x, rom);
        }

        private static void SelectTarget(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            bool none = false;
            if ((cpu.Ball.StateFlags & 0x40) != 0)
            {
                if (((x ^ cpu.LastOwner) & 1) != 0) ReceiversForOwner(ram, x);
                else
                {
                    int owner = cpu.LastOwner;
                    // R5 06:9C12 uses the side in Z. Classic uses the keeper in Y.
                    if (owner >= 0x0A && (R5OpenPlay(ram, x) ? cpu.Team(x).Direction : cpu.Team(owner - 0x0A).KeeperInArea) < 0x80) none = true;
                    else cpu.Scratch[0x2C] = (byte)owner;
                }
            }
            else ReceiversForFreeBall(ram, x);
            int a = 0x0F;
            if (!none)
            {
                int y = cpu.Scratch[0x2C];
                if (cpu.Slot(y).Control >= 0x80 && !((cpu.Mode & 0xF0) == 0 && cpu.Scratch[0x2C] < 2) && !(cpu.Team(x).Identity >= 0x80 && y == 1))
                    a = y;
            }
            cpu.Scratch[0x1C] = (byte)a;
            StoreTarget(ram, x, cpu.Scratch[0x1C]);
        }

        private static void StoreTarget(Span<byte> ram, int side, byte target)
        {
            var team = ClassicImage.From(ram).Team(side);
            team.PassDirection = (byte)((team.PassDirection << 4) | target);
        }

        // 6D8C leaves the first pad's player selected. 08:B4C9 skips an
        // already queued action. Each eligible pad routed through 8870 then
        // selects its captain. Observe the queue before input can change it.
        internal static int R5RestartSide(ReadOnlySpan<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (ClassicStepState.CurrentPasses?.SetPiece != true ||
                (!R5OpenPlay(ram, 0) && !R5OpenPlay(ram, 1))) return -1;
            int selected = -1;
            for (int side = 0; side < 2; side++)
            {
                int captain = cpu.Assignment(side);
                if (captain >= 12) continue;
                if (selected < 0) selected = side;
                if (cpu.Slot(captain).Control >= 0x80 || cpu.Slot(captain).QueuedAction < 0x80) continue;
                if ((cpu.MatchFlags & 0x41) != 0 || (cpu.Slot(captain).StateFlags & 1) != 0) continue;
                int owner = cpu.LastOwner;
                if (owner >= 10 && (cpu.Ball.StateFlags & 0x40) != 0 && cpu.Team(owner - 10).KeeperInArea < 0x80) continue;
                // PC captains may occupy a different position. Only index
                // the two side slots, never an adjacent gameplay byte.
                selected = side;
            }
            return selected;
        }

        /// <summary>03:9BD2: <see cref="TeamPassTarget"/> for both teams during play ($59 = 2).</summary>
        public static void PassTargets(Span<byte> ram, ClassicPrgRom rom) => PassTargets(ram, rom, -1);

        private static void PassTargets(Span<byte> ram, ClassicPrgRom rom, int restartSide)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (cpu.Subscreen != 2) return;
            for (int x = 0; x < 2; x++)
            {
                if (R5OpenPlay(ram, x))
                {
                    if (cpu.Assignment(x) >= 0x80) continue; // BC70: no active controller
                    if (restartSide >= 0)
                    {
                        // BC88 bypasses the side reload. Both visits push
                        // "none" into the same history at 06:9C43.
                        if (R5OpenPlay(ram, restartSide)) StoreTarget(ram, restartSide, 0x0F);
                        continue;
                    }
                }
                TeamPassTarget(ram, x, rom);
            }
        }

        /// <summary>03:A0EC: 0 without an owned ball, 1 when team X's pass target owns it, else $FF.</summary>
        public static byte TargetOwnsBall(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if ((cpu.Ball.StateFlags & 0x40) == 0) return 0;
            return (cpu.Team(x).PassDirection & 0x0F) == cpu.LastOwner ? (byte)1 : (byte)0xFF;
        }

        /// <summary>
        /// 03:A022: carry out team X's request $0678+X on its pass target's $065C order (2/6, $23/$25
        /// with $0668 low nibble 1, 8, 9), cancelling it ($FF) when no longer applicable.
        /// </summary>
        public static void ExecuteRequest(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var team = cpu.Team(x);
            ClassicRam.Validate(ram);
            bool r5 = R5OpenPlay(ram, x);
            if ((cpu.Ball.StateFlags & 0x40) != 0 && cpu.LastOwner >= 0x0A && cpu.Team((r5 ? x : 0)).KeeperInArea < 0x80) team.Command = 0xFF;
            int request = team.Command;
            // 07:A217 and A229. A nonzero flight timer acts as request 0
            // for the loose ball only. It never writes a new human request.
            if (r5 && request == 0xFF && cpu.FlightTimer != 0 && (cpu.Ball.StateFlags & 0x40) == 0)
            {
                // R5 writes order 6 even for target $0F, which aliases player 3's
                // timer. Keep this quirk within R5 in a mixed-profile match.
                if ((team.PassDirection & 15) == 15 && !R5OpenPlay(ram, 1)) return;
                request = 0;
            }
            if (request == 0xFF) return;
            int y = (request << 1) & 0xFF;
            cpu.Scratch[0x2C] = B3(rom, 0xA055 + y); cpu.Scratch[0x2D] = B3(rom, 0xA056 + y);
            if (request > 3) throw new NotSupportedException("Team request outside the original jump table.");
            int target = team.PassDirection & 0x0F;
            switch (request)
            {
                case 0:
                {
                    byte r = TargetOwnsBall(ram, x);
                    if (r == 0) cpu.Slot(target).AiOrder = 6;
                    else if (r < 0x80) cpu.Slot(target).AiOrder = 2;
                    else team.Command = 0xFF;
                    return;
                }
                case 1:
                {
                    byte r = TargetOwnsBall(ram, x);
                    if (r >= 0x80 && r != 0) { team.Command = 0xFF; return; }
                    cpu.Slot(target).AiOrder = r == 0 ? (byte)0x25 : (byte)0x23;
                    cpu.Slot(target).AiTimer = (byte)((cpu.Slot(target).AiTimer & 0xF0) | 1);
                    return;
                }
                default:
                    if (OpponentHasBall(ram, x) < 0x80) { team.Command = 0xFF; return; }
                    cpu.Slot(target).AiOrder = request == 2 ? (byte)8 : (byte)9;
                    return;
            }
        }

        /// <summary>03:A017: <see cref="ExecuteRequest"/> for both teams.</summary>
        public static void ExecuteRequests(Span<byte> ram, ClassicPrgRom rom)
        {
            for (int x = 0; x < 2; x++) ExecuteRequest(ram, x, rom);
        }

        /// <summary>
        /// 03:A7A1: status-bar text for both teams' pass target and cues ($0680/$0682 with timer
        /// $0684) into the buffers addressed by tbl_AB7C, flagging $05AB. Not during sub-screens 1/3
        /// or with $57 bit 5.
        /// </summary>
        public static void CueText(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (cpu.Subscreen == 1 || cpu.Subscreen == 3 || (cpu.Mode & 0x20) != 0) return;
            for (int x = 0; x < 2; x++)
            {
                cpu.Scratch[0x43] = (byte)x;
                var team = cpu.Team(x);
                int y = (x << 1) & 0xFF;
                cpu.Scratch[0x2C] = B3(rom, 0xAB7C + y); cpu.Scratch[0x2D] = B3(rom, 0xAB7D + y);
                cpu.Scratch[0x1C] = (byte)(team.PassDirection >> 4);
                int target = team.PassDirection & 0x0F;
                if (target != cpu.Scratch[0x1C])
                {
                    if (target == 0x0F)
                    {
                        // R5 skips the classic HUD call at 06:8167. Keep the
                        // PC text update independent from the pending request.
                        if (!R5OpenPlay(ram, x)) team.Command = 0xFF;
                        y = ClearText(ram, x);
                    }
                    else y = TargetText(ram, x, rom);
                    FlagUpdate(ram, x);
                }
                if (team.CueTimer == 0) team.Cue = team.TargetCue = 0xC0;
                if (team.Cue >= 0x80) { CueWord(ram, x, y, rom); FlagUpdate(ram, x); }
                if (team.TargetCue >= 0x80) { TargetWord(ram, x, rom); FlagUpdate(ram, x); }
                team.CueTimer--;
                if (team.CueTimer >= 0x80) team.CueTimer = 0xFF;
            }
        }

        /// <summary>03:A82D: blank team X's text ($0F, then five $FA). Returns the final Y.</summary>
        private static int ClearText(Span<byte> ram, int x)
        {
            var menu = new ClassicMenuState(ram);
            var buffer = x == 0 ? menu.First : menu.Second;
            for (int i = 0; i < 0x14; i++) buffer.Tile(6 + i) = 0x0F;
            for (int i = 0; i < 5; i++) buffer.Tile(6 + i) = 0xFA;
            return x == 0 ? 5 : 0x23 + 5;
        }

        /// <summary>03:A859: the pass target's name (from the team tables via 07:C000), number and role mark. Returns the final Y.</summary>
        private static int TargetText(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int y = (x << 1) & 0xFF;
            cpu.Scratch[0x2C] = B3(rom, 0xAB7C + y); cpu.Scratch[0x2D] = B3(rom, 0xAB7D + y);
            TeamTables(ram, x, rom);
            int target = cpu.Team(x).PassDirection & 0x0F;
            cpu.Scratch[0x2B] = cpu.Roster(target);
            int name = (cpu.Scratch[0x2E] | cpu.Scratch[0x2F] << 8) + B3(rom, 0xAB4B + cpu.Scratch[0x2B]);
            cpu.Scratch[0x2E] = (byte)name; cpu.Scratch[0x2F] = (byte)(name >> 8);
            cpu.Scratch[0x2B] <<= 1;
            int number = (cpu.Scratch[0x32] | cpu.Scratch[0x33] << 8) + cpu.Scratch[0x2B];
            cpu.Scratch[0x32] = (byte)number; cpu.Scratch[0x33] = (byte)(number >> 8);
            Glyphs(ram, rom);
            for (int i = 0; i < 0x0D; i++) Store(ram, 0x2C, B3(rom, 0xAB6F + i), cpu.Scratch[0x1C + i]);
            int role = (cpu.Slot(target).Control & 0x30) >> 3;
            cpu.Scratch[0x1C] = B3(rom, 0xAB80 + role); cpu.Scratch[0x1D] = B3(rom, 0xAB81 + role);
            for (int i = 0; i < 2; i++) Store(ram, 0x2C, 0x13 + i, cpu.Scratch[0x1C + i]);
            Store(ram, 0x2C, 0x10, 0x4C);
            Store(ram, 0x2C, 0x19, 0x0F);
            for (int i = 0; i < 3; i++) Store(ram, 0x2C, 0x15 + i, B3(rom, 0xAB63 + i));
            return 0x18;
        }

        /// <summary>03:AADC: $2E/$2F = team X's name table (pointer table at 07:C000), $32/$33 = number table (tbl_AD4F).</summary>
        private static void TeamTables(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x32] = rom.ReadByte(ClassicRomAddress.Source(7, 0xC000));
            cpu.Scratch[0x33] = rom.ReadByte(ClassicRomAddress.Source(7, 0xC001));
            int y = ((cpu.Team(x).Identity & 0x0F) << 1) & 0xFF;
            cpu.Scratch[0x2E] = Read(ram, rom, 0x32, y);
            y = (y + 1) & 0xFF;
            cpu.Scratch[0x2F] = Read(ram, rom, 0x32, y);
            cpu.Scratch[0x32] = B3(rom, 0xAD4E + y); cpu.Scratch[0x33] = B3(rom, 0xAD4F + y);
        }

        /// <summary>03:AB01: five name bytes from ($2E) into tile pairs $1C..$25 and the number tiles $26..$28 from ($32).</summary>
        private static void Glyphs(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            for (int i = 4; i >= 0; i--) cpu.Scratch[0x1C + i] = 0xFA;
            for (int y = 0; y < 5; y++)
            {
                int a = Read(ram, rom, 0x2E, y);
                if (a < 0x50) { cpu.Scratch[0x2B] = (byte)(a + 0x80); cpu.Scratch[0x1C + y] = 0xFB; }
                else if (a < 0x80) { cpu.Scratch[0x2B] = (byte)(a + 0x50); cpu.Scratch[0x1C + y] = 0xFC; }
                else cpu.Scratch[0x2B] = (byte)a;
                cpu.Scratch[0x21 + y] = cpu.Scratch[0x2B];
            }
            cpu.Scratch[0x26] = Read(ram, rom, 0x32, 0);
            cpu.Scratch[0x27] = (byte)(cpu.Scratch[0x26] + 1);
            cpu.Scratch[0x28] = Read(ram, rom, 0x32, 1);
        }

        /// <summary>03:A8F0: team X's cue word ($0680) with its icon; <paramref name="y"/> is the Y register left by the caller.</summary>
        private static void CueWord(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var team = cpu.Team(x);
            byte icon;
            if (team.Cue == 0xC0) { team.CueTimer = 0xFF; icon = 0xFF; }
            else
            {
                team.CueTimer = 0x20;
                int index = team.Direction == 0xFF ? 8 : team.Direction >> 5;
                icon = B3(rom, 0xAB66 + index);
                y = 0;
            }
            Store(ram, 0x2C, y, icon);
            int cue = team.Cue & 0x7F;
            if (cue >= 0x40) cue = 0x40;
            team.Cue = (byte)cue;
            int t = (cue << 1) & 0xFF;
            cpu.Scratch[0x2E] = B3(rom, 0xAB88 + t); cpu.Scratch[0x2F] = B3(rom, 0xAB89 + t);
            for (int k = 0; k < 5; k++) Store(ram, 0x2C, k + 1, Read(ram, rom, 0x2E, k));
        }

        /// <summary>03:A945: the pass target's cue word ($0682) at offset $1A of team X's text.</summary>
        private static void TargetWord(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Team(x).CueTimer = 0x20;
            int cue = cpu.Team(x).TargetCue & 0x7F;
            if (cue >= 0x40) cue = 0x40;
            cpu.Team(x).TargetCue = (byte)cue;
            int t = (cue << 1) & 0xFF;
            cpu.Scratch[0x2E] = B3(rom, 0xAB88 + t); cpu.Scratch[0x2F] = B3(rom, 0xAB89 + t);
            for (int k = 0; k < 5; k++) cpu.Scratch[0x1C + k] = Read(ram, rom, 0x2E, k);
            for (int k = 0; k < 5; k++) Store(ram, 0x2C, 0x1A + k, cpu.Scratch[0x1C + k]);
        }

        /// <summary>03:A981: $05AB |= $20 (team 0) or $10 (team 1).</summary>
        private static void FlagUpdate(Span<byte> ram, int x) => ClassicImage.From(ram).UploadFlags |= x == 0 ? (byte)0x20 : (byte)0x10;

        /// <summary>STA (zp),Y into RAM; pointers outside RAM are rejected.</summary>
        private static void Store(Span<byte> ram, int zp, int y, byte value)
        {
            var cpu = ClassicImage.From(ram);
            int address = (cpu.Scratch.Read16(zp) + (y & 0xFF)) & 0xFFFF;
            if (address >= 0x2000) throw new NotSupportedException($"Indirect store ${address:X4} outside RAM.");
            cpu.Mirrored(address) = value;
        }

        /// <summary>03:8261: $065C+Y ← A for Y, Y+2, … below $0B. Returns Y.</summary>
        public static int FillOrders(Span<byte> ram, int y, byte a)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            do { cpu.Slot(y).AiOrder = a; y = (y + 2) & 0xFF; } while (y < 0x0B);
            return y;
        }

        /// <summary>03:A2E6: team X score minus the other team's (8-bit; callers test the sign).</summary>
        public static byte ScoreLead(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            return (byte)(cpu.Team(x).Score - cpu.Team((x ^ 1) & 0xFF).Score);
        }

        /// <summary>
        /// 03:A106: orders for team X while it has the ball. The owner is temporarily replaced by
        /// $04CA+owner when its state bit 0 is set (restored at the end). By the owner's depth
        /// (mirrored for odd teams; the facing-adjusted copy in $2E/$2F only for even teams) the team
        /// gets uniform orders or a zone row for $0530 (07:F469 divisions); the owner gets $0F.
        /// Formation reset for some team types, shot order $23 (<see cref="ShotChance"/>), order 4 when
        /// no opponent is ahead near the goal line, and the keeper/field owner extras.
        /// </summary>
        public static void AttackOrders(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            byte saved = cpu.LastOwner;
            int y = cpu.LastOwner;
            if ((cpu.Slot(y).StateFlags & 1) != 0) cpu.LastOwner = cpu.Slot(y).Partner;
            y = cpu.LastOwner;
            bool r5 = R5OpenPlay(ram, x);
            if ((y & 1) != 0)
            {
                cpu.Scratch[0x2C] = (byte)((cpu.Slot(y).XLow ^ 0xFF) + 1);
                cpu.Scratch[0x2D] = (byte)((cpu.Slot(y).XHigh ^ 0xFF) + 4);
            }
            else
            {
                cpu.Scratch[0x2C] = cpu.Slot(y).XLow;
                cpu.Scratch[0x2D] = cpu.Slot(y).XHigh;
            }
            // 07:A9D5 copies the mirrored depth into both pairs before A147.
            if ((y & 1) == 0 || r5)
            {
                int p = cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8;
                // R5 A147 reads the pose id ($7A20), separate from the
                // facing bit ($7B70) packed into the classic pose byte.
                p = !r5 && cpu.Slot(y).Animation >= 0x80 ? p - 0x20 : p + 0x20;
                cpu.Scratch[0x2E] = (byte)p; cpu.Scratch[0x2F] = (byte)(p >> 8);
            }
            if (cpu.Scratch[0x2F] == 0) FillOrders(ram, cpu.LastOwner & 1, 0x0A);
            else if (cpu.Scratch[0x2F] == 1)
            {
                cpu.Scratch[0x1C] = cpu.Scratch[0x1D] = 0x0C; cpu.Scratch[0x1E] = cpu.Scratch[0x1F] = 0x0A;
                AssignByRole(ram, cpu.LastOwner & 1);
            }
            else
            {
                int a = (cpu.Scratch[0x2D] - 2) & 0xFF;
                if (a >= 0x80) { a = 0; cpu.Scratch[0x2C] = 0; }
                cpu.Scratch[0x2D] = (byte)a;
                cpu.Scratch[0x2E] = 0x42; cpu.Scratch[0x2F] = 0;
                ClassicAiMath.Divide16(ram);
                cpu.Scratch[0x1D] = cpu.Scratch[0x2C];
                int d = ((cpu.Slot(y).Y) - 0x30) & 0xFFFF;
                cpu.Scratch[0x2C] = (byte)d;
                int hi = d >> 8;
                if (hi >= 0x80) { hi = 0; cpu.Scratch[0x2C] = 0; }
                cpu.Scratch[0x2D] = (byte)hi;
                cpu.Scratch[0x2F] = 0; cpu.Scratch[0x2E] = 0x22;
                ClassicAiMath.Divide16(ram);
                cpu.Scratch[0x1D] = (byte)(((B3(rom, 0xA2F2 + cpu.Scratch[0x2C]) + cpu.Scratch[0x1D]) << 2) & 0xFF);
                int team = cpu.LastOwner & 1;
                cpu.Team(team).Formation = (byte)((cpu.Team(team).Formation & 3) | cpu.Scratch[0x1D]);
                cpu.Scratch[0x1C] = cpu.Scratch[0x1D] = 0x0B; cpu.Scratch[0x1E] = cpu.Scratch[0x1F] = 0x0A;
                AssignByRole(ram, cpu.LastOwner & 1);
            }
            y = cpu.LastOwner;
            cpu.Slot(y).AiOrder = 0x0F;
            if (!r5 && ForcesFormation1(ram, x))                               // 07:A212 jumps past the classic formation change.
            {
                cpu.Team(x).Formation = (byte)((cpu.Team(x).Formation & 0xFC) | 1);
                ApplyFormationRoles(ram, x, rom);
                y = 6;
            }
            if ((cpu.Team(x).Tactics & 0x0C) != 8)
            {
                if (ShotChance(ram, x, y, rom)) cpu.Slot(cpu.LastOwner).AiOrder = 0x23;
                int owner = cpu.LastOwner;
                if (B3(rom, 0xA2FF + x) == cpu.Slot(owner).XHigh)
                {
                    int t = (x << 2) & 0xFF;
                    cpu.Scratch[0x2E] = B3(rom, 0x90AF + t); cpu.Scratch[0x2F] = B3(rom, 0x90B0 + t);
                    cpu.Scratch[0x30] = B3(rom, 0x90B1 + t); cpu.Scratch[0x31] = B3(rom, 0x90B2 + t);
                    cpu.Scratch[0x20] = ClassicTargetGeometry.DirectionToPoint(ram, owner, (byte)t, rom);
                    cpu.Scratch[0x21] = 0x10;
                    FindInWindow(ram, owner, (owner ^ 1) & 1, rom);
                    if (cpu.Scratch[0x2C] >= 0x80) cpu.Slot(owner).AiOrder = 4;
                }
            }
            int holder = cpu.LastOwner;
            if (holder < 0x0A) cpu.Slot(10 + x).AiOrder = 0x0A;
            else
            {
                int mode = cpu.Team(x).Tactics & 0xC0;
                bool shoot;
                if (mode == 0) shoot = false;
                else if (mode == 0x80) shoot = true;
                else
                {
                    int c = cpu.Slot(holder).Behavior & 0xC0;
                    if (c < 0x80) shoot = true;
                    else if (c == 0xC0) shoot = ScoreLead(ram, x) >= 0x80;
                    else shoot = ScoreLead(ram, x) < 0x80;
                }
                cpu.Slot(holder).AiOrder = shoot ? (byte)0x27 : (byte)0x0F;
            }
            cpu.LastOwner = saved;
        }

        /// <summary>
        /// 03:A39C: orders for team X when the other team's field player has the ball (a controlled
        /// keeper owner goes to 03:A589 instead): role-based orders, support orders for the nearest
        /// teammates in the owner's direction window, a marking search, default order $0A for idle
        /// players, keeper orders $28/$0D from the distance to the nearest opponent, and the formation
        /// reset for some team types.
        /// </summary>
        public static void DefenceOrders(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            int owner = cpu.LastOwner;
            if (owner >= 0x0A && cpu.Team(owner - 0x0A).KeeperInArea < 0x80)
            {
                if (R5Player(ram, x + 10)) cpu.Slot(10 + x).AiOrder = 0x0D; // 07:AD80
                for (int y = x; y < 0x0A; y += 2) cpu.Slot(y).AiOrder = 0x0A; // 03:A589 stops below $0A
                return;
            }
            cpu.Scratch[0x1C] = cpu.Scratch[0x1D] = 0; cpu.Scratch[0x1F] = 0x0D; cpu.Scratch[0x1E] = 0x22;
            AssignByRole(ram, x);
            cpu.Scratch[0x21] = 0x80;
            FindInWindow(ram, owner, x, rom);
            if (cpu.Scratch[0x2C] < 0x0A && cpu.Scratch[0x2E] < 0x40) ChooseSupportOrder(ram, owner, rom);
            VelocityDirection(ram, cpu.LastOwner);
            bool search = true;
            if (cpu.Scratch[0x1C] != 0xFF)
            {
                int o = cpu.LastOwner;
                cpu.Scratch[0x20] = cpu.Scratch[0x1C]; cpu.Scratch[0x21] = 0x50;
                FindInWindow(ram, o, (o ^ 1) & 1, rom);
                search = cpu.Scratch[0x2C] >= 0x0A;
            }
            if (search)
            {
                cpu.Scratch[0x22] = cpu.LastOwner; cpu.Scratch[0x23] = (byte)x;
                cpu.Scratch[0x27] = 5; cpu.Scratch[0x28] = 9; cpu.Scratch[0x29] = 2;
                ClassicAiMath.Nearest(ram);
            }
            ChooseSupportOrder(ram, x, rom);
            for (int y = (cpu.LastOwner ^ 1) & 1; y < 0x0A; y += 2)
                if (cpu.Slot(y).AiOrder == 0 && (cpu.Slot(y).Control & 0x30) == 0) cpu.Slot(y).AiOrder = 0x0A;
            if ((cpu.Team(x).Formation & 3) == 1) cpu.Slot(8 + x).AiOrder = 0x2A;
            int keeper = x + 0x0A;
            int nearest = cpu.Team(((keeper ^ 1) & 1)).Nearest;
            cpu.Scratch[0x1C] = ClassicAiMath.Distance(ram, keeper, nearest);
            bool r5 = R5Player(ram, keeper);
            byte limit = B3(rom, 0xA597 + TopBits(ram, r5 ? keeper : x));
            bool runOut = r5 ? Flow.R5Keepers.RunsOut(ram, x, cpu.Scratch[0x1C], limit) : limit >= cpu.Scratch[0x1C];
            cpu.Slot(10 + x).AiOrder = runOut ? (byte)0x28 : (byte)0x0D;
            if (!r5 && ForcesFormation1(ram, x))                               // R5 returns at A4A1.
            {
                cpu.Team(x).Formation = (byte)((cpu.Team(x).Formation & 0xFC) | 2);
                ApplyFormationRoles(ram, x, rom);
            }
        }

        /// <summary>
        /// 03:A59B: orders for team X with a free or opposing ball: default $0A, the nearest free
        /// player to the predicted ball gets 5/6 (<see cref="MarkFirstFree"/>) and possibly the shot
        /// order $25, then the keeper's reaction $0666+X from the ball's course, height and RNG.
        /// The ball position is replaced by its prediction during the searches and restored.
        /// </summary>
        public static void LooseBallOrders(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            for (int y = x; y < 0x0C; y += 2) cpu.Slot(y).AiOrder = 0x0A;
            cpu.Scratch[0x1C] = cpu.FlightTimer;
            PredictPosition(ram, 0x0C);
            byte bx = cpu.Ball.XLow, bxh = cpu.Ball.XHigh, by = cpu.Ball.YLow, byh = cpu.Ball.YHigh;
            SetBallPosition(ram);
            cpu.Scratch[0x22] = 0x0C; cpu.Scratch[0x23] = (byte)x; cpu.Scratch[0x28] = 9; cpu.Scratch[0x29] = 2; cpu.Scratch[0x27] = 5;
            ClassicAiMath.Nearest(ram);
            int free = MarkFirstFree(ram, R5OpenPlay(ram, x));
            cpu.Scratch[0x1C] = (byte)free;
            cpu.Ball.YHigh = byh; cpu.Ball.YLow = by; cpu.Ball.XHigh = bxh; cpu.Ball.XLow = bx;
            byte savedOwner = cpu.LastOwner;
            cpu.LastOwner = cpu.Scratch[0x1C];
            if (ShotChance(ram, x, free, rom) && (cpu.Team(x).Tactics & 0x0C) != 8) cpu.Slot(cpu.LastOwner).AiOrder = 0x25;
            cpu.LastOwner = savedOwner;
            KeeperReaction(ram, x, rom);
            if (cpu.Slot(10 + x).AiOrder == 0) cpu.Slot(10 + x).AiOrder = 0x0A;
        }

        /// <summary>A613..A790 of 03:A59B: the keeper order $0666+X (unchanged when no branch applies).</summary>
        private static void KeeperReaction(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int other = (x ^ 1) & 0xFF;
            cpu.Scratch[0x44] = (byte)other;
            int opponent = cpu.Team(other).Nearest;
            if (cpu.Slot(opponent).StateFlags >= 0x80)
            {
                int m = cpu.Slot(opponent).Movement & 0x7F;
                bool shooting = m == 0x32 || m == 0x33 || m == 0x34;
                if (!shooting && (cpu.Team(cpu.Scratch[0x44]).Distance >= 0x20 || cpu.FlightTimer == 0 || cpu.FlightTimer >= 0x10)) { }
                else
                {
                    int o = cpu.Team(other).Nearest;
                    if (cpu.Team(o).Distance < 0x30 && cpu.Slot(o).YHigh == 0 && cpu.Slot(o).YLow >= 0x90 && cpu.Slot(o).YLow < 0xF0)
                    {
                        cpu.Slot(10 + x).AiOrder = 0x28;
                        return;
                    }
                }
            }
            int vx = cpu.Ball.VelocityXHigh;
            bool r5 = Flow.T358Bots.ForPlayer(x + 10) == Flow.BotSpeed.R5;
            bool incoming = r5 ? Flow.R5Keepers.Incoming(ram, x) : (cpu.Ball.Movement & 0x7F) == 5;
            if (!incoming && (vx >= 0x80 ? ((vx ^ 0xFF) + 1) & 0xFF : vx) < 4)
            {
                cpu.Scratch[0x1C] = cpu.Ball.StateFlags >= 0x80 ? cpu.FlightTimer : (byte)0;
                PredictPosition(ram, 0x0C);
                byte bx = cpu.Ball.XLow, bxh = cpu.Ball.XHigh, by = cpu.Ball.YLow, byh = cpu.Ball.YHigh;
                SetBallPosition(ram);
                cpu.Scratch[0x1C] = FieldBand(ram, 0x0C);
                bool looseRebound = R5Player(ram, x + 10) && cpu.Scratch[0x1C] >= 0x80 && (cpu.Ball.Movement & 0x7F) == 7;
                if (x == cpu.Scratch[0x1C])
                {
                    bool deep = cpu.Ball.YHigh != 0 ? cpu.Ball.YLow < 0x20 : cpu.Ball.YLow >= 0x70;
                    if (deep) cpu.Slot(10 + x).AiOrder = 0x24;
                }
                cpu.Ball.YHigh = byh; cpu.Ball.YLow = by; cpu.Ball.XHigh = bxh; cpu.Ball.XLow = bx;
                // FE:D51A restores the actual ball before jumping back to A6E0.
                if (looseRebound) Flow.R5Keepers.React(ram, x);
                return;
            }
            if (r5)
            {
                Flow.R5Keepers.React(ram, x);
                return;
            }
            if (cpu.Ball.VelocityXHigh < 0x80)
            {
                if (x != 1) return;
                int d = ((cpu.Slot(11).X) - (cpu.Ball.X)) & 0xFFFF;
                cpu.Scratch[0x1C] = (byte)d;
                int hi = d >> 8;
                if (hi != 0)
                {
                    if (hi < 0x80) return;
                    if (cpu.Scratch[0x1C] >= 0xE8) { cpu.Slot(10 + x).AiOrder = 0x26; return; }
                    return; // falls to A705, which requires side 0
                }
            }
            else
            {
                if (x != 0) return;
                int d = ((cpu.Ball.X) - (cpu.Slot(10).X)) & 0xFFFF;
                cpu.Scratch[0x1C] = (byte)d;
                int hi = d >> 8;
                if (hi != 0)
                {
                    if (hi < 0x80) return;
                    if (cpu.Scratch[0x1C] < 0xE8) { cpu.Slot(10 + x).AiOrder = 0x26; return; }
                }
            }
            if (cpu.Ball.ZHigh < 0x80)
            {
                cpu.Scratch[0x1E] = cpu.Ball.ZLow >= 0x28 ? (byte)0x28 : cpu.Ball.ZLow;
                int r = cpu.Scratch[0x1C] - cpu.Scratch[0x1E];
                cpu.Scratch[0x1C] = (byte)(r < 0 ? 0 : r);
            }
            int y = cpu.Team(x).Identity < 0x80 ? 1 : cpu.Mode & 3;
            int sum = (NesRandom.Next(ram) & B3(rom, 0xA79E + y)) + cpu.Scratch[0x1C];
            byte order;
            if (sum <= 0xFF && sum < 0x10) order = cpu.Team(x).KeeperInArea >= 0x80 ? (byte)0x26 : (byte)0x0E;
            else if ((cpu.Mode & 3) == 0 && x == 1 && NesRandom.Next(ram) < 0xA0) order = 0;
            else order = 5;
            cpu.Slot(10 + x).AiOrder = order;
        }

        /// <summary>
        /// Far call $00 = 03:8015, the team step: keeper zones, pass targets, the six objects nearest the
        /// (predicted, when airborne) ball with each team's nearest in $0674/$0675 and distance in
        /// $0676/$0677, decision-timer ranks in $0668, team orders (03:81A9), requests and status text,
        /// then each player's order handler (03:8339) when its decision timer expires.
        /// Throws <see cref="NotSupportedException"/> when an unported order handler is reached.
        /// </summary>
        public static void TeamStep(Span<byte> ram, ClassicPrgRom rom) => TeamStep(ram, rom, -1);

        internal static void TeamStep(Span<byte> ram, ClassicPrgRom rom, int restartSide)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            KeeperZones(ram);
            if (ClassicStepState.Current is { Rules: { } }) Flow.Penalties.KickingKeeper(ram);   // E25.i: not in the ROM
            PassTargets(ram, rom, restartSide);
            var timers = cpu.PlayerAiTimers;
            var orders = cpu.PlayerAiOrders;
            for (int x = timers.Length - 1; x >= 0; x--) { timers[x] |= 0xF0; orders[x] = 0; }
            byte bx = 0, bxh = 0, by = 0, byh = 0;
            if (cpu.Ball.StateFlags >= 0x80)
            {
                cpu.Scratch[0x1C] = cpu.FlightTimer;
                PredictPosition(ram, 0x0C);
                bx = cpu.Ball.XLow; bxh = cpu.Ball.XHigh; by = cpu.Ball.YLow; byh = cpu.Ball.YHigh;
                SetBallPosition(ram);
            }
            cpu.Scratch[0x22] = 0x0C; cpu.Scratch[0x23] = 0; cpu.Scratch[0x27] = 6; cpu.Scratch[0x28] = 0x0B; cpu.Scratch[0x29] = 1;
            ClassicAiMath.Nearest(ram);
            if (cpu.Ball.StateFlags >= 0x80) { cpu.Ball.YHigh = byh; cpu.Ball.YLow = by; cpu.Ball.XHigh = bxh; cpu.Ball.XLow = bx; }
            cpu.Team(0).Nearest = NearestOfTeam(cpu, 0);
            cpu.Team(1).Nearest = NearestOfTeam(cpu, 1);
            cpu.Scratch[0x1C] = 0x10; cpu.Scratch[0x1D] = 1;
            for (int k = 0; k < 0x0C; k += 2)
            {
                if (cpu.Scratch[0x2D + k] == 0xFF) break;
                int y = cpu.Scratch[0x2C + k];
                ref byte timer = ref cpu.Slot(y).AiTimer;
                int a = timer & 0x0F;
                if (a >= cpu.Scratch[0x1D] && y != cpu.LastOwner) a = cpu.Scratch[0x1D];
                timer = (byte)(a | cpu.Scratch[0x1C]);
                cpu.Scratch[0x1C] += 0x10;
                cpu.Scratch[0x1D]++;
            }
            if ((timers[10] & 0x0F) >= 2) timers[10] = 0x22;
            if ((timers[11] & 0x0F) >= 2) timers[11] = 0x22;
            if (cpu.Subscreen == 1)
            {
                if ((cpu.MatchFlags & 0x20) != 0) cpu.Slot((cpu.Team(0).SideFlags & 1)).AiOrder = 6;
            }
            else
            {
                TeamOrders(ram, rom);
                Flow.BotTactics.Apply(ram);                                      // E28.e: not in the ROM
                ExecuteRequests(ram, rom);
                CueText(ram, rom);
            }
            for (int x = 0; x < timers.Length; x++)
            {
                ref byte timer = ref timers[x];
                timer--;
                if ((timer & 0x0F) != 0) continue;
                ClassicAiOrders.Run(ram, x, rom);
                timer = (byte)((timer >> 4) | timer);
            }
            Flow.BotKeepers.ReadShots(ram, rom);                                 // E28.c: not in the ROM
        }

        /// <summary>8082..80F0: nearest object of a team (owner when it holds the ball), saving the team's distance.</summary>
        private static byte NearestOfTeam(ClassicImage cpu, int team)
        {
            var side = cpu.Team(team);
            if ((cpu.Ball.StateFlags & 0x40) != 0 && (cpu.LastOwner & 1) == team) { side.Distance = 0; return cpu.LastOwner; }
            for (int k = 0, guard = 0; guard < 128; k = (k + 2) & 0xFF, guard++)
            {
                byte a = cpu.Scratch[(0x2C + k) & 0xFF];
                if (a == 0xFF) { side.Distance = 0xFF; return (byte)team; }
                if ((a & 1) == team) { side.Distance = cpu.Scratch[(0x2D + k) & 0xFF]; return cpu.Scratch[(0x2C + k) & 0xFF]; }
            }
            throw new NotSupportedException("Nearest-object list has no terminator.");
        }

        /// <summary>03:81A9: team orders by ball state (03:81DD per team), set pieces on sub-screen 6, the $57 bit-5 mode order $2B.</summary>
        public static void TeamOrders(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (cpu.Subscreen == 3) return;
            if (cpu.Subscreen == 6) { SetPieceOrders(ram, rom); return; }
            byte owner = cpu.LastOwner;
            for (int x = 0; x < 2; x++) OrdersForTeam(ram, x, rom);
            cpu.LastOwner = owner;
            if ((cpu.Mode & 0x20) != 0) cpu.Slot((cpu.ShootoutCounter & 0x7F)).AiOrder = 0x2B;
        }

        /// <summary>03:81DD.</summary>
        private static void OrdersForTeam(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            bool ours = ((x ^ cpu.LastOwner) & 1) == 0;
            if ((cpu.Ball.StateFlags & 0x40) == 0)
            {
                int m = cpu.Ball.Movement & 0x7F;
                if ((m == 4 || m == 0x15 || (m == 0x0A && !R5OpenPlay(ram, x))) && ours) AttackOrders(ram, x, rom);
                else LooseBallOrders(ram, x, rom);
            }
            else if (ours) AttackOrders(ram, x, rom);
            else { DefenceOrders(ram, x, rom); return; }
            // R5 07:BEE5 after attack and loose-ball decisions. The last
            // toucher alone does not establish possession.
            if (R5OpenPlay(ram, x) && (cpu.LastOwner & 1) == x &&
                cpu.Team(x).SideFlags >= 0x80 && cpu.LastOwner < 10)
                cpu.Slot(10 + x).AiOrder = 0x0D;
        }

        /// <summary>03:8298: set-piece orders ($59 = 6): kicking team $0A, others $0A/$29; the owner's order from tbl_832E/8331/8334 by $068A.</summary>
        private static void SetPieceOrders(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Team(0).Command = cpu.Team(1).Command = 0xFF;
            for (int y = cpu.RestartOwner & 1; y < 0x0C; y += 2) cpu.Slot(y).AiOrder = 0x0A;
            for (int y = (cpu.RestartOwner & 1) ^ 1; y < 0x0C; y += 2) cpu.Slot(y).AiOrder = y < 0x0A ? (byte)0x29 : (byte)0x0A;
            int x = cpu.LastOwner;
            int table;
            if ((cpu.MatchFlags & 4) != 0) table = 0x832E;
            else if (cpu.SenderYHigh != 0 ? cpu.SenderYLow == 0x58 : cpu.SenderYLow == 0x30) table = 0x8331;
            else table = 0x8334;
            cpu.Slot(x).AiOrder = B3(rom, table + cpu.RestartTimer);
            cpu.Slot(x).AiTimer = (byte)((cpu.Slot(x).AiTimer & 0xF0) | 1);
        }

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int zp, int y) =>
            ClassicCpuSpace.Read(ram, rom, ClassicImage.From(ram).ScratchWord(zp).Value + y, 3);

        private static byte B3(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(3, (ushort)address));

        // E7.i: the side's record, else the original's id test.
        private static bool ForcesFormation1(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            if (TeamRecord.Current(x) is { } record) return record.ForceFormation1;
            int type = cpu.Team(x).Identity & 0x0F;
            return type == 6 || type == 0x0E || type == 9 || type == 0x0A || type == 0x0B;
        }
    }
}
