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
        /// <summary>03:8194: ball X/Y ← $32..$35.</summary>
        public static void SetBallPosition(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x320] = ram[0x32]; ram[0x333] = ram[0x33];
            ram[0x359] = ram[0x34]; ram[0x36C] = ram[0x35];
        }

        /// <summary>03:826B: for Y, Y+2, … below $0B, $065C+Y ← $1C/$1D/$1E/$1F by bits 4-5 of $0650+Y. Returns Y.</summary>
        public static int AssignByRole(Span<byte> ram, int y)
        {
            ClassicRam.Validate(ram);
            do
            {
                int role = ram[0x650 + y] & 0x30;
                ram[0x65C + y] = role == 0 ? ram[0x1C] : role == 0x10 ? ram[0x1D] : role == 0x20 ? ram[0x1E] : ram[0x1F];
                y = (y + 2) & 0xFF;
            } while (y < 0x0B);
            return y;
        }

        /// <summary>03:9B4C: returns Y = $04FD+X &gt;&gt; 6.</summary>
        public static int TopBits(Span<byte> ram, int x) => ram[0x4FD + x] >> 6;

        /// <summary>03:A520: eight-way direction code of object Y's velocity in $1C ($FF when at rest). Returns A.</summary>
        public static byte VelocityDirection(Span<byte> ram, int y)
        {
            ClassicRam.Validate(ram);
            bool xZero = (ram[0x3F6 + y] | ram[0x3E8 + y]) == 0, yZero = (ram[0x412 + y] | ram[0x404 + y]) == 0;
            bool up = ram[0x412 + y] >= 0x80;
            byte code;
            if (xZero && yZero) code = 0xFF;
            else if (xZero) code = up ? (byte)0x00 : (byte)0x80;
            else if (ram[0x3F6 + y] >= 0x80) code = yZero ? (byte)0xC0 : up ? (byte)0xE0 : (byte)0xA0;
            else code = yZero ? (byte)0x40 : up ? (byte)0x20 : (byte)0x60;
            return ram[0x1C] = code;
        }

        /// <summary>03:B12D: bits 4-5 of $0650 for the six players of Y's team from the formation table of $0530+Y.</summary>
        public static void ApplyFormationRoles(Span<byte> ram, int y, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            ram[0x1C] = (byte)(y & 1);
            int index = (ram[0x530 + y] & 3) << 1;
            ram[0x2C] = B3(rom, 0xB15D + index); ram[0x2D] = B3(rom, 0xB15E + index);
            for (int i = 0, x = ram[0x1C]; i < 6; i++, x += 2)
                ram[0x650 + x] = (byte)((ram[0x650 + x] & 0xCF) | Read(ram, rom, 0x2C, i));
        }

        /// <summary>
        /// 03:821F: walk objects $2C, $2E, … $36; the first whose movement is not 04/05/2D/2E/3C gets
        /// $065C = 5 when the ball is in movement 05, otherwise 6. Returns Y: the last object examined.
        /// </summary>
        public static int MarkFirstFree(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            int y = 0;
            for (int x = 0; x < 0x0C; x += 2)
            {
                y = ram[(0x2C + x) & 0xFF];
                int m = ram[0x459 + y] & 0x7F;
                if (m == 4 || m == 5 || m == 0x2D || m == 0x2E || m == 0x3C) continue;
                ram[0x65C + y] = (byte)((ram[0x465] & 0x7F) == 5 ? 5 : 6);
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
            ClassicRam.Validate(ram);
            int py = ram[0x34D + y] | ram[0x360 + y] << 8, px = ram[0x314 + y] | ram[0x327 + y] << 8;
            if (((0x60 - py) & 0x8000) == 0) return 0xFF;
            if (((0x120 - py) & 0x8000) != 0) return 0xFF;
            ram[0x1C] = (byte)(((ram[0x34D + y] - 0x60) & 0xFF) >> 3);
            ram[0x1D] = (byte)(8 + ram[0x1C]);
            if ((((0x300 | ram[0x1D]) - px) & 0x8000) != 0) return 1;
            ram[0x1D] = (byte)(0xF8 - ram[0x1C]);
            if (((ram[0x1D] - px) & 0x8000) != 0) return 0xFF;
            return 0;
        }

        /// <summary>03:8F70: $FF when $1C hits mask $0689, or mask $0688 together with <see cref="RoomForSkill"/>; else 0.</summary>
        public static byte MaskTest(Span<byte> ram, int x)
        {
            ClassicRam.Validate(ram);
            if ((ram[0x1C] & ram[0x689]) != 0) return 0xFF;
            if ((ram[0x1C] & ram[0x688]) == 0) return 0;
            return RoomForSkill(ram, x) != 0 ? (byte)0xFF : (byte)0;
        }

        /// <summary>
        /// 03:8F8F: $FF when the control nibble of $0650+X is nonzero and nibble + ($04FD+X &gt;&gt; 4)
        /// stays below $10. The fourth LSR leaves bit 3 in carry, which the ADC adds.
        /// </summary>
        public static byte RoomForSkill(Span<byte> ram, int x)
        {
            ClassicRam.Validate(ram);
            int nibble = ram[0x650 + x] & 0x0F;
            if (nibble == 0) return 0;
            ram[0x1D] = (byte)nibble;
            int value = ram[0x4FD + x];
            int sum = (value >> 4) + nibble + ((value >> 3) & 1);
            return (sum & 0xFF) >= 0x10 ? (byte)0 : (byte)0xFF;
        }

        /// <summary>
        /// 03:9AE4: possibly shift the $1C direction mask one step toward the target ($2C object,
        /// $2D angle, $2E distance) unless the shifted bit is blocked in $0689.
        /// </summary>
        public static void BendMask(Span<byte> ram, int x)
        {
            ClassicRam.Validate(ram);
            if ((ram[0x57] & 3) == 0 && (x & 1) != 0) return;
            if ((ram[0x1C] & 0x44) == 0 || ram[0x2C] >= 0x80) return;
            int a = (ram[0x2D] + 0x20) & 0xFF;
            ram[0x29] = (byte)a;
            if (a >= 0x80) a = (a + 0x80) & 0xFF;
            if (a >= 0x41 || ram[0x2E] >= 0x30) return;
            bool down = (ram[0x29] >= 0x80) == ((ram[0x1C] & 0x40) == 0);
            if (down)
            {
                ram[0x1C] >>= 1;
                if ((ram[0x1C] & ram[0x689]) != 0) ram[0x1C] <<= 1;
            }
            else
            {
                ram[0x1C] <<= 1;
                if ((ram[0x1C] & ram[0x689]) != 0) ram[0x1C] >>= 1;
            }
        }

        /// <summary>03:9E3D: $067C+X ← tbl_A007[pad hold $04+X &amp; $0F].</summary>
        public static void PadToKeeperControl(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            ram[0x67C + x] = B3(rom, 0xA007 + (ram[0x04 + x] & 0x0F));
        }

        /// <summary>03:A0D7: $FF when the ball is owned (state bit 6) by the other team than X; else 0.</summary>
        public static byte OpponentHasBall(Span<byte> ram, int x) =>
            (ram[0x492] & 0x40) != 0 && ((x ^ ram[0x4D6]) & 1) != 0 ? (byte)0xFF : (byte)0;

        /// <summary>
        /// 03:9E4A: $1D ← tbl_9FF3[(pass target's $04FD bits 6-7 &gt;&gt; 4) | (clamp(HP&amp;7 - 3 + control nibble) &gt;&gt; 2)];
        /// 0 on the lowest difficulty.
        /// </summary>
        public static void PassSkill(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if ((ram[0x57] & 3) == 0) { ram[0x1D] = 0; return; }
            int target = ram[0x67A + x] & 0x0F;
            ram[0x1D] = (byte)((ram[0x4FD + target] & 0xC0) >> 4);
            ram[0x1E] = (byte)(ram[0x650 + x] & 0x0F);
            bool carry = true;
            int a = ClassicCpuSpace.Sbc(ram[0x4E4 + x] & 7, 3, ref carry);
            carry = false;
            a = ClassicCpuSpace.Adc(a, ram[0x1E], ref carry);
            a = a >= 0x80 ? 0 : a >= 0x10 ? 0x0F : a;
            ram[0x1D] = B3(rom, 0x9FF3 + ((a >> 2) | ram[0x1D]));
        }

        /// <summary>
        /// 03:A301: side X's goal point (tbl_90AF) as seen from object Y through 07:F691 (angle in $1C,
        /// negated for side 1). Within angle $18..$67 and when the owner is close enough to that side's
        /// line, a random ($45, or $FF for a negative-state owner) chance against tbl_A2FB by the owner's
        /// $04FD class. Returns the original carry.
        /// </summary>
        public static bool ShotChance(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            int t = (x << 2) & 0xFF;
            ram[0x2E] = B3(rom, 0x90AF + t); ram[0x2F] = B3(rom, 0x90B0 + t);
            ram[0x30] = B3(rom, 0x90B1 + t); ram[0x31] = B3(rom, 0x90B2 + t);
            ram[0x1C] = ClassicTargetGeometry.DirectionToPoint(ram, y, (byte)y, rom);
            if (x != 0) ram[0x1C] = (byte)((ram[0x1C] ^ 0xFF) + 1);
            if (ram[0x1C] < 0x18 || ram[0x1C] >= 0x68) return false;
            int owner = ram[0x4D6];
            int px = ram[0x314 + owner] | ram[0x327 + owner] << 8;
            int d = (owner & 1) == 0 ? (0x388 - px) & 0xFFFF : (px - 0x78) & 0xFFFF;
            ram[0x1C] = (byte)d;
            if ((d >> 8) != 0) return false;
            ram[0x1C] = (byte)((ram[0x1C] ^ 0xFF) + 1);
            ram[0x1D] = ram[0x486 + owner] >= 0x80 ? (byte)0xFF : ram[0x45];
            int sum = ram[0x1C] + B3(rom, 0xA2FB + (ram[0x4FD + owner] >> 6));
            if (sum > 0xFF) return true;
            return (sum & 0xFF) + ram[0x1D] > 0xFF;
        }

        /// <summary>
        /// 03:A4A8: $065C for object $2C. By its team's $05D3 bits 4-5 and its $04FD class: a random 8/9,
        /// or (from $05D3+X, the frame-step bits of $0300 and the owner's X high byte against tbl_A587)
        /// one of 9, $20 or 7.
        /// </summary>
        public static void ChooseSupportOrder(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            int target = ram[0x2C];
            int mode = ram[0x5D3 + (target & 1)] & 0x30;
            bool random = mode == 0;
            if (mode == 0x10)
            {
                int c = ram[0x4FD + target] & 0xC0;
                random = c == 0 || c == 0xC0;
            }
            byte order;
            if (random) order = NesRandom.Next(ram) >= 0xC0 ? (byte)8 : (byte)9;
            else if ((ram[0x5D3 + x] & 0x30) != 0x20 && (ram[0x300] & 0x60) == 0x60) order = 9;
            else
            {
                int owner = ram[0x4D6];
                ram[0x1C] = ram[0x327 + owner];
                if (B3(rom, 0xA587 + (owner & 1)) != ram[0x1C]) order = 0x20;
                else order = (ram[0x5D3] & 0x30) == 0x10 ? (byte)9 : (byte)7;
            }
            ram[0x65C + ram[0x2C]] = order;
        }

        /// <summary>
        /// 03:AF38: direction byte from object X to object Y. Both absolute differences are shifted
        /// right until they fit in 5 bits, then left while neither has bit 4 set; tbl_B014 by their
        /// difference gives the offset from $60, then the result is mirrored by the signs ($2A/$2B).
        /// Stored in $1F and returned; Y is preserved.
        /// </summary>
        public static byte DirectionBetween(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            ram[0x2A] = Difference(ram, 0x314, 0x327, x, y, 0x1C);
            ram[0x2B] = Difference(ram, 0x34D, 0x360, x, y, 0x1E);
            while ((ram[0x1D] | ram[0x1F]) != 0 || ((ram[0x1C] | ram[0x1E]) & 0xE0) != 0)
            {
                int a = (ram[0x1C] | ram[0x1D] << 8) >> 1; ram[0x1C] = (byte)a; ram[0x1D] = (byte)(a >> 8);
                int b = (ram[0x1E] | ram[0x1F] << 8) >> 1; ram[0x1E] = (byte)b; ram[0x1F] = (byte)(b >> 8);
            }
            ram[0x1D] = ram[0x1E];
            while ((ram[0x1C] | ram[0x1D]) != 0 && ((ram[0x1C] | ram[0x1D]) & 0x10) == 0)
            {
                ram[0x1C] <<= 1; ram[0x1D] <<= 1;
            }
            int d = (ram[0x1C] - ram[0x1D]) & 0xFF;
            if (d >= 0x80) d = ((d ^ 0xFF) + 1) & 0xFF;
            ram[0x1F] = B3(rom, 0xB014 + d);
            if (ram[0x1C] == ram[0x1D]) ram[0x1F] = 0x60;
            else if (ram[0x1C] > ram[0x1D]) ram[0x1F] = (byte)(0x60 - ram[0x1F]);
            else ram[0x1F] = (byte)(0x60 + ram[0x1F]);
            if (ram[0x2B] >= 0x80) ram[0x1F] = (byte)((((ram[0x1F] - 0x40) & 0xFF) ^ 0xFF) + 0x41);
            if (ram[0x2A] >= 0x80) ram[0x1F] = (byte)((ram[0x1F] ^ 0xFF) + 1);
            return ram[0x1F];
        }

        /// <summary>
        /// 03:B034: up to six visible objects Y, Y+2, … below 12 (excluding X) whose direction from X
        /// is within $21 of $20, as (object, direction, distance) triples at $2C.. sorted by the
        /// 07:FA6D distance ($FF when empty).
        /// </summary>
        public static void FindInWindow(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            ram[0x43] = (byte)x;
            for (int i = 0; i < 0x12; i++) ram[0x2C + i] = 0xFF;
            for (; y < 0x0C; y += 2)
            {
                if (ram[0xD9 + y] == 0) continue;
                ram[0x3F] = (byte)x;
                if (y == ram[0x3F]) continue;
                int a = (DirectionBetween(ram, x, y, rom) - ram[0x20]) & 0xFF;
                if (a >= 0x80) a = ((a ^ 0xFF) + 1) & 0xFF;
                if (a > ram[0x21]) continue;
                ClassicAiMath.Distance(ram, x, y);
                ram[0x44] = (byte)y;
                for (int k = 0x0F; k >= 0; k -= 3)
                {
                    if (ram[0x24] > ram[0x2E + k]) break;
                    if (k != 0x0F)
                    {
                        ram[0x2F + k] = ram[0x2C + k]; ram[0x30 + k] = ram[0x2D + k]; ram[0x31 + k] = ram[0x2E + k];
                    }
                    ram[0x2E + k] = ram[0x24]; ram[0x2D + k] = ram[0x1F]; ram[0x2C + k] = ram[0x44];
                }
                y = ram[0x44];
            }
        }

        /// <summary>03:B0AE: keepers ($0A/$0B) inside their own field band get $067C = 0, otherwise $80 (0 when $57 bit 5).</summary>
        public static void KeeperZones(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            for (int y = 0x0A; y < 0x0C; y++)
            {
                byte band = FieldBand(ram, y);
                bool own = false;
                if (band < 0x80) { ram[0x1C] = band; own = ((y & 1) ^ ram[0x1C]) == 0; }
                ram[0x67C + y] = own || (ram[0x57] & 0x20) != 0 ? (byte)0 : (byte)0x80;
            }
        }

        /// <summary>AF3E..AF90: |pos[Y] - pos[X]| into target/target+1; returns $FF when negative.</summary>
        private static byte Difference(Span<byte> ram, int lo, int hi, int x, int y, int target)
        {
            int d = ((ram[lo + y] | ram[hi + y] << 8) - (ram[lo + x] | ram[hi + x] << 8)) & 0xFFFF;
            byte sign = 0;
            if (d >= 0x8000) { sign = 0xFF; d = (-d) & 0xFFFF; }
            ram[target] = (byte)d; ram[target + 1] = (byte)(d >> 8);
            return sign;
        }

        /// <summary>
        /// 03:98D0: predicted position of object Y after $1C steps into $32..$35 (X/Y). Each axis adds the
        /// high byte of |velocity| × $1C (07:F564) with the velocity's sign; the Y axis uses $1C/2 when Z
        /// velocity is zero. An axis with zero velocity copies the position.
        /// </summary>
        public static void PredictPosition(Span<byte> ram, int y)
        {
            ClassicRam.Validate(ram);
            PredictAxis(ram, y, 0x3E8, 0x3F6, 0x314, 0x327, 0x32, ram[0x1C]);
            byte factor = (ram[0x42E + y] | ram[0x420 + y]) == 0 ? (byte)(ram[0x1C] >> 1) : ram[0x1C];
            PredictAxis(ram, y, 0x404, 0x412, 0x34D, 0x360, 0x34, factor);
        }

        private static void PredictAxis(Span<byte> ram, int y, int vlo, int vhi, int plo, int phi, int target, byte factor)
        {
            if ((ram[vhi + y] | ram[vlo + y]) == 0)
            {
                ram[target] = ram[plo + y]; ram[target + 1] = ram[phi + y];
                return;
            }
            int v = ram[vlo + y] | ram[vhi + y] << 8;
            if (ram[vhi + y] >= 0x80) v = (-v) & 0xFFFF;
            ram[0x2C] = (byte)v; ram[0x2D] = (byte)(v >> 8);
            ram[0x2F] = 0; ram[0x2E] = factor;
            ClassicAiMath.Multiply16(ram);
            int p = ram[plo + y] | ram[phi + y] << 8;
            p = ram[vhi + y] >= 0x80 ? p - ram[0x31] : p + ram[0x31];
            ram[target] = (byte)p; ram[target + 1] = (byte)(p >> 8);
        }

        /// <summary>03:9B75: on difficulty 0 with $57 bit 7, for side-1 objects, offset the target $32..$35 by HP-derived amounts.</summary>
        public static void HandicapTarget(Span<byte> ram, int x)
        {
            ClassicRam.Validate(ram);
            if ((ram[0x57] & 3) != 0 || ram[0x57] < 0x80 || (x & 1) == 0) return;
            int dx = (ram[0x4E4 + x] & 0x1F) - 0x10, dy = (ram[0x4E4 + x] >> 3) - 0x10;
            ram[0x3C] = (byte)dx; ram[0x3D] = (byte)(dx >> 8);
            ram[0x3E] = (byte)dy; ram[0x3F] = (byte)(dy >> 8);
            int tx = (ram[0x32] | ram[0x33] << 8) + (ram[0x3C] | ram[0x3D] << 8);
            ram[0x32] = (byte)tx; ram[0x33] = (byte)(tx >> 8);
            int ty = (ram[0x34] | ram[0x35] << 8) + (ram[0x3E] | ram[0x3F] << 8);
            ram[0x34] = (byte)ty; ram[0x35] = (byte)(ty >> 8);
        }

        /// <summary>
        /// 03:AE4B: offsets from object X to the target $32..$35, clamped to signed bytes ($1C, $1D) with
        /// magnitudes in $2A/$2B; $28 = X high difference, $29 = $28 xor $0074+X.
        /// </summary>
        public static void TargetOffset(Span<byte> ram, int x)
        {
            ClassicRam.Validate(ram);
            int hi = Clamp(ram, 0x32, 0x33, 0x314 + x, 0x327 + x, 0x1C, 0x2A);
            ram[0x28] = (byte)hi;
            ram[0x29] = (byte)(ram[0x28] ^ ram[0x74 + x]);
            Clamp(ram, 0x34, 0x35, 0x34D + x, 0x360 + x, 0x1D, 0x2B);
        }

        private static int Clamp(Span<byte> ram, int tlo, int thi, int plo, int phi, int value, int magnitude)
        {
            int d = ((ram[tlo] | ram[thi] << 8) - (ram[plo] | ram[phi] << 8)) & 0xFFFF;
            ram[0x1E] = (byte)d;
            int hi = d >> 8;
            int a;
            if (hi >= 0x80) a = hi == 0xFF && ram[0x1E] >= 0x80 ? ram[0x1E] : 0x80;
            else a = hi != 0 || ram[0x1E] >= 0x80 ? 0x7F : ram[0x1E];
            ram[value] = (byte)a;
            ram[magnitude] = (byte)(a >= 0x80 ? ((a ^ 0xFF) + 1) & 0xFF : a);
            return hi;
        }

        /// <summary>
        /// 03:B175: direction class from the offsets against thresholds $1E/$1F (bits 0-1 horizontal,
        /// 2-3 vertical; a dominant vertical offset drops the horizontal part); $04B0+X from tbl_B1ED,
        /// with $0650+X bit 6 set when the result is $FF.
        /// </summary>
        public static void SteerToward(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            ram[0x20] = ram[0x2A] == 0 || ram[0x2A] < ram[0x1E] ? (byte)0 : ram[0x1C] >= 0x80 ? (byte)2 : (byte)1;
            int vertical = 0;
            if (ram[0x2B] != 0 && ram[0x2B] >= ram[0x1F])
            {
                if (ram[0x20] != 0 && ram[0x2A] < ram[0x2B]) ram[0x20] = 0;
                vertical = ram[0x1D] >= 0x80 ? 8 : 4;
            }
            ram[0x20] = (byte)(ram[0x20] | vertical);
            byte angle = B3(rom, 0xB1ED + ram[0x20]);
            ram[0x4B0 + x] = angle;
            ram[0x650 + x] = angle == 0xFF ? (byte)(ram[0x650 + x] | 0x40) : (byte)(ram[0x650 + x] & 0xBF);
        }

        /// <summary>
        /// 03:985F: thresholds from tbl_9BC2 by $0668+X (halved for the second unless movement $21),
        /// <see cref="SteerToward"/>, then the pending action $0479+X: $20/$21 (run), $0F or $01.
        /// </summary>
        public static void ChaseAction(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            ram[0x1E] = ram[0x1F] = B3(rom, 0x9BC2 + (ram[0x668 + x] >> 4));
            bool sprint = (ram[0x459 + x] & 0x7F) == 0x21;
            if (!sprint) ram[0x1F] >>= 1;
            SteerToward(ram, x, rom);
            byte action;
            int angle = ram[0x4B0 + x];
            if (angle == 0xFF) action = sprint ? (byte)0x0F : (byte)0x01;
            else if ((angle & 0x7F) == 0 || ram[0x29] >= 0x80) action = sprint ? (byte)0x0F : (byte)0x20;
            else if (sprint) action = ram[0x2A] >= 0x10 ? (byte)0x21 : (byte)0x0F;
            else action = ram[0x2A] >= 0x20 ? (byte)0x21 : (byte)0x20;
            ram[0x479 + x] = Flow.T358Bots.Action(ram, x, action, Flow.T358Bots.ForSide(x & 1));   // E28.a: T358's 07:A985 at 98CC, not in the ROM
        }

        /// <summary>
        /// 03:99B5: chase object Y. A grounded Y without vertical speed uses (distance >> 4) steps of
        /// prediction; otherwise $0524 steps plus <see cref="HandicapTarget"/>.
        /// </summary>
        public static void ChaseObject(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            bool high = ram[0x399 + y] < 0x80 && ram[0x386 + y] >= 0x18;
            if (!high && (ram[0x42E + y] | ram[0x420 + y]) == 0)
            {
                ram[0x1C] = (byte)(ClassicAiMath.Distance(ram, x, y) >> 4);
                PredictPosition(ram, y);
            }
            else
            {
                ram[0x1C] = ram[0x524];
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
            ClassicRam.Validate(ram);
            ram[0x21] = 0x80;
            FindInWindow(ram, x, (x ^ 1) & 1, rom);
            int c = ram[0x4FD + x] >> 6;
            ram[0x1C] = c == 0 ? (byte)0x60 : B3(rom, 0x9AB6 + c);
            ram[0x43] = (byte)x;
            ram[0x688] = 0;
            for (int k = 0; k < 0x12; k += 3)
            {
                if (ram[0x2D + k] == 0xFF) break;
                if (ram[0x2E + k] >= ram[0x1C]) continue;
                ram[0x688] |= B3(rom, 0x9AAE + ((((ram[0x2D + k] + 0x10) & 0xFF) & 0xE0) >> 5));
            }
            x = ram[0x43];
            ram[0x689] = 0;
            if (ram[0x360 + x] == 0) { if (ram[0x34D + x] < 0x40) ram[0x689] |= 0x83; }
            else if (ram[0x34D + x] >= 0x40) ram[0x689] |= 0x38;
            if (ram[0x327 + x] == 0) { if (ram[0x314 + x] < 0xC0) ram[0x689] |= 0xE0; }
            else if (ram[0x327 + x] == 3) { if (ram[0x314 + x] >= 0x40) ram[0x689] |= 0x0E; }
        }

        /// <summary>03:AE37: target $32..$35 from the per-object slots $0620/$062C/$0638/$0644+X, then <see cref="TargetOffset"/>.</summary>
        public static void SlotOffset(Span<byte> ram, int x)
        {
            ClassicRam.Validate(ram);
            ram[0x32] = ram[0x620 + x]; ram[0x33] = ram[0x62C + x];
            ram[0x34] = ram[0x638 + x]; ram[0x35] = ram[0x644 + x];
            TargetOffset(ram, x);
        }

        /// <summary>
        /// 03:AEBF: carry set when Y is X, or when Y's velocity points away from X on both axes (sign
        /// bits of the high position differences against the velocity high bytes; a zero velocity high
        /// byte counts as away). $1C = (|vx hi|+1 or 0) + (|vy hi|+1 or 0). Returns the original carry.
        /// </summary>
        public static bool MovingAway(Span<byte> ram, int x, int y)
        {
            ClassicRam.Validate(ram);
            ram[0x1C] = (byte)x;
            if (y == ram[0x1C]) return true;
            ram[0x1C] = (byte)((((ram[0x314 + y] | ram[0x327 + y] << 8) - (ram[0x314 + x] | ram[0x327 + x] << 8)) >> 8) & 0xFF);
            ram[0x1D] = (byte)((((ram[0x34D + y] | ram[0x360 + y] << 8) - (ram[0x34D + x] | ram[0x360 + x] << 8)) >> 8) & 0xFF);
            ram[0x1C] = ram[0x3F6 + y] != 0 ? (byte)(ram[0x3F6 + y] ^ ram[0x1C]) : (byte)0x80;
            int vy = ram[0x412 + y] != 0 ? ram[0x412 + y] ^ ram[0x1D] : 0x80;
            ram[0x1D] = (byte)(vy & ram[0x1C]);
            ram[0x1C] = Speed(ram[0x3F6 + y], ram[0x3E8 + y]);
            ram[0x1C] = (byte)(Speed(ram[0x412 + y], ram[0x404 + y]) + ram[0x1C]);
            return ram[0x1D] >= 0x80;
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
            ClassicRam.Validate(ram);
            int a = ((ram[0x650 + y] & 0x0F) + ram[0x2C]) & 0xFF;
            a = a >= 0x80 ? 0 : a >= 0x10 ? 0x0F : a;
            ram[0x2D] = (byte)a;
            ram[0x650 + y] = (byte)((ram[0x650 + y] & 0xF0) | ram[0x2D]);
        }

        /// <summary>
        /// 03:9E94: cue $0680+X for team X. Without a request ($1C = 0) and with $067C+X = $FF it comes
        /// from tbl_A003 by the controlled player's class; otherwise tbl_9F53 by RNG bits, $1C, the
        /// controlled player's class and the pass target's side of the field.
        /// </summary>
        public static void TeamCue(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            byte cue;
            if (ram[0x1C] == 0 && ram[0x67C + x] == 0xFF)
                cue = B3(rom, 0xA003 + (ram[0x4FD + ram[0x568 + x]] >> 6));
            else
            {
                ram[0x1E] = (byte)(ram[0x45] & 3);
                ram[0x1E] = (byte)(((ram[0x1C] << 2) & 0xFF) | ram[0x1E]);
                ram[0x1E] = (byte)(((ram[0x4FD + ram[0x568 + x]] & 0xC0) >> 2) | ram[0x1E]);
                int target = ram[0x67A + x] & 0x0F;
                bool near = ram[0x327 + target] < 2;
                int side = x == 1 ? (near ? 0 : 0x40) : (near ? 0x40 : 0);
                cue = B3(rom, 0x9F53 + (side | ram[0x1E]));
            }
            ram[0x680 + x] = (byte)(cue | 0x80);
        }

        /// <summary>03:9F02 ($1E = $10) / 03:9F09 ($1E = 0): cue $0682+X from tbl_9FD3 by the pass target's class and RNG bits of $46.</summary>
        public static void TargetCue(Span<byte> ram, int x, bool alternate, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            ram[0x1E] = alternate ? (byte)0x10 : (byte)0;
            int target = ram[0x67A + x] & 0x0F;
            ram[0x1E] = (byte)(((ram[0x4FD + target] & 0xC0) >> 4) | ram[0x1E]);
            ram[0x682 + x] = (byte)(B3(rom, 0x9FD3 + ((ram[0x46] & 3) | ram[0x1E])) | 0x80);
        }

        /// <summary>
        /// 03:9D86: candidate receivers for team X while the ball is free. The ball position is replaced
        /// by its $0524-step prediction for the duration (then restored). If the controlled player is
        /// within $40 of it, $2C = X; otherwise the nearest 5 (6 with $0686+X negative) of X, X+2, … 9
        /// to the ball (07:F9DE).
        /// </summary>
        public static void ReceiversForFreeBall(Span<byte> ram, int x)
        {
            ClassicRam.Validate(ram);
            byte bx = ram[0x320], bxh = ram[0x333], by = ram[0x359], byh = ram[0x36C];
            if (ram[0x524] != 0)
            {
                ram[0x1C] = ram[0x524];
                PredictPosition(ram, 0x0C);
                ram[0x320] = ram[0x32]; ram[0x333] = ram[0x33]; ram[0x359] = ram[0x34]; ram[0x36C] = ram[0x35];
            }
            Receivers(ram, x, 0x0C);
            ram[0x36C] = byh; ram[0x359] = by; ram[0x333] = bxh; ram[0x320] = bx;
        }

        /// <summary>03:9E03: candidate receivers for team X around the ball owner, as in <see cref="ReceiversForFreeBall"/>.</summary>
        public static void ReceiversForOwner(Span<byte> ram, int x)
        {
            ClassicRam.Validate(ram);
            Receivers(ram, x, ram[0x4D6]);
        }

        private static void Receivers(Span<byte> ram, int x, int reference)
        {
            ram[0x2C] = ClassicAiMath.Distance(ram, ram[0x568 + x], reference);
            if (ram[0x2C] < 0x40) { ram[0x2C] = (byte)x; return; }
            ram[0x22] = (byte)reference; ram[0x23] = (byte)x;
            ram[0x27] = ram[0x686 + x] >= 0x80 ? (byte)6 : (byte)5;
            ram[0x28] = 9; ram[0x29] = 2;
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
            ClassicRam.Validate(ram);
            if (ram[0x678 + x] == ram[0x1C])
            {
                ram[0x2C] = 0xFE;
                AdjustNibble(ram, ram[0x67A + x] & 0x0F);
            }
            int request = ram[0x1C];
            int y = (request << 1) & 0xFF;
            ram[0x2C] = B3(rom, 0x9CD9 + y); ram[0x2D] = B3(rom, 0x9CDA + y);
            if (request > 3) throw new NotSupportedException("Team request outside the original jump table.");
            if (request == 1)
            {
                ram[0x2C] = 2;
                AdjustNibble(ram, ram[0x67A + x] & 0x0F);
            }
            TeamCue(ram, x, rom);
            PassSkill(ram, x, rom);
            int mask = request == 0 ? 1 : request == 1 ? 2 : request == 2 ? 4 : 8;
            if ((ram[0x1D] & mask) != 0)
            {
                ClassicSoundEffects.Request(ram, 0x34, rom);
                TargetCue(ram, x, true, rom);
                return;
            }
            ClassicSoundEffects.Request(ram, 0x33, rom);
            ram[0x678 + x] = ram[0x1C];
            TargetCue(ram, x, false, rom);
            if (request != 0 || ram[0x67C + x] != 0xFF) { ram[0x67E + x] = ram[0x67C + x]; return; }
            int target = ram[0x67A + x] & 0x0F;
            if (B3(rom, 0x9D2A + x) == ram[0x327 + target])
            {
                ram[0x2C] = 0xFC;
                AdjustNibble(ram, target);
            }
            ram[0x67E + x] = (byte)(ram[0x568 + x] | 0x10);
        }

        /// <summary>
        /// 03:9BE4: team X's pass target ($067A+X: previous in the high nibble, new in the low nibble,
        /// $0F = none) on its half of the step parity or when pad gestures $0570+X bits 5-6 are set,
        /// then the pad-driven request: bit 6 → 0/2, bit 5 → 1/3 (+2 when the opponents own the ball).
        /// </summary>
        public static void TeamPassTarget(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (((x ^ ram[0x300]) & 1) == 0 || (ram[0x570 + x] & 0x60) != 0) SelectTarget(ram, x);
            if ((ram[0x67A + x] & 0x0F) == 0x0F || ram[0x570 + x] >= 0x80) return;
            int request;
            if ((ram[0x570 + x] & 0x40) != 0) request = 0;
            else if ((ram[0x570 + x] & 0x20) != 0) request = 1;
            else return;
            PadToKeeperControl(ram, x, rom);
            if ((ram[0x492] & 0x40) != 0 && ((x ^ ram[0x4D6]) & 1) != 0) request += 2;
            ram[0x1C] = (byte)request;
            TeamRequest(ram, x, rom);
        }

        private static void SelectTarget(Span<byte> ram, int x)
        {
            bool none = false;
            if ((ram[0x492] & 0x40) != 0)
            {
                if (((x ^ ram[0x4D6]) & 1) != 0) ReceiversForOwner(ram, x);
                else
                {
                    int owner = ram[0x4D6];
                    if (owner >= 0x0A && ram[0x67C + owner] < 0x80) none = true;
                    else ram[0x2C] = (byte)owner;
                }
            }
            else ReceiversForFreeBall(ram, x);
            int a = 0x0F;
            if (!none)
            {
                int y = ram[0x2C];
                if (ram[0x650 + y] >= 0x80 && !((ram[0x57] & 0xF0) == 0 && ram[0x2C] < 2) && !(ram[0x52C + x] >= 0x80 && y == 1))
                    a = y;
            }
            ram[0x1C] = (byte)a;
            ram[0x67A + x] = (byte)((ram[0x67A + x] << 4) | ram[0x1C]);
        }

        /// <summary>03:9BD2: <see cref="TeamPassTarget"/> for both teams during play ($59 = 2).</summary>
        public static void PassTargets(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (ram[0x59] != 2) return;
            for (int x = 0; x < 2; x++) TeamPassTarget(ram, x, rom);
        }

        /// <summary>03:A0EC: 0 without an owned ball, 1 when team X's pass target owns it, else $FF.</summary>
        public static byte TargetOwnsBall(Span<byte> ram, int x)
        {
            ClassicRam.Validate(ram);
            if ((ram[0x492] & 0x40) == 0) return 0;
            return (ram[0x67A + x] & 0x0F) == ram[0x4D6] ? (byte)1 : (byte)0xFF;
        }

        /// <summary>
        /// 03:A022: carry out team X's request $0678+X on its pass target's $065C order (2/6, $23/$25
        /// with $0668 low nibble 1, 8, 9), cancelling it ($FF) when no longer applicable.
        /// </summary>
        public static void ExecuteRequest(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if ((ram[0x492] & 0x40) != 0 && ram[0x4D6] >= 0x0A && ram[0x686] < 0x80) ram[0x678 + x] = 0xFF;
            int request = ram[0x678 + x];
            if (request == 0xFF) return;
            int y = (request << 1) & 0xFF;
            ram[0x2C] = B3(rom, 0xA055 + y); ram[0x2D] = B3(rom, 0xA056 + y);
            if (request > 3) throw new NotSupportedException("Team request outside the original jump table.");
            int target = ram[0x67A + x] & 0x0F;
            switch (request)
            {
                case 0:
                {
                    byte r = TargetOwnsBall(ram, x);
                    if (r == 0) ram[0x65C + target] = 6;
                    else if (r < 0x80) ram[0x65C + target] = 2;
                    else ram[0x678 + x] = 0xFF;
                    return;
                }
                case 1:
                {
                    byte r = TargetOwnsBall(ram, x);
                    if (r >= 0x80 && r != 0) { ram[0x678 + x] = 0xFF; return; }
                    ram[0x65C + target] = r == 0 ? (byte)0x25 : (byte)0x23;
                    ram[0x668 + target] = (byte)((ram[0x668 + target] & 0xF0) | 1);
                    return;
                }
                default:
                    if (OpponentHasBall(ram, x) < 0x80) { ram[0x678 + x] = 0xFF; return; }
                    ram[0x65C + target] = request == 2 ? (byte)8 : (byte)9;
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
            ClassicRam.Validate(ram);
            if (ram[0x59] == 1 || ram[0x59] == 3 || (ram[0x57] & 0x20) != 0) return;
            for (int x = 0; x < 2; x++)
            {
                ram[0x43] = (byte)x;
                int y = (x << 1) & 0xFF;
                ram[0x2C] = B3(rom, 0xAB7C + y); ram[0x2D] = B3(rom, 0xAB7D + y);
                ram[0x1C] = (byte)(ram[0x67A + x] >> 4);
                int target = ram[0x67A + x] & 0x0F;
                if (target != ram[0x1C])
                {
                    if (target == 0x0F) { ram[0x678 + x] = 0xFF; y = ClearText(ram, x); }
                    else y = TargetText(ram, x, rom);
                    FlagUpdate(ram, x);
                }
                if (ram[0x684 + x] == 0) ram[0x680 + x] = ram[0x682 + x] = 0xC0;
                if (ram[0x680 + x] >= 0x80) { CueWord(ram, x, y, rom); FlagUpdate(ram, x); }
                if (ram[0x682 + x] >= 0x80) { TargetWord(ram, x, rom); FlagUpdate(ram, x); }
                ram[0x684 + x]--;
                if (ram[0x684 + x] >= 0x80) ram[0x684 + x] = 0xFF;
            }
        }

        /// <summary>03:A82D: blank team X's text ($0F, then five $FA). Returns the final Y.</summary>
        private static int ClearText(Span<byte> ram, int x)
        {
            int y = x == 0 ? 0 : 0x23;
            for (int i = 0; i < 0x14; i++, y++) ram[(0x69C + y) & 0x7FF] = 0x0F;
            y -= 0x14;
            for (int i = 0; i < 5; i++, y++) ram[(0x69C + y) & 0x7FF] = 0xFA;
            return y & 0xFF;
        }

        /// <summary>03:A859: the pass target's name (from the team tables via 07:C000), number and role mark. Returns the final Y.</summary>
        private static int TargetText(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int y = (x << 1) & 0xFF;
            ram[0x2C] = B3(rom, 0xAB7C + y); ram[0x2D] = B3(rom, 0xAB7D + y);
            TeamTables(ram, x, rom);
            int target = ram[0x67A + x] & 0x0F;
            ram[0x2B] = ram[0x532 + target];
            int name = (ram[0x2E] | ram[0x2F] << 8) + B3(rom, 0xAB4B + ram[0x2B]);
            ram[0x2E] = (byte)name; ram[0x2F] = (byte)(name >> 8);
            ram[0x2B] <<= 1;
            int number = (ram[0x32] | ram[0x33] << 8) + ram[0x2B];
            ram[0x32] = (byte)number; ram[0x33] = (byte)(number >> 8);
            Glyphs(ram, rom);
            for (int i = 0; i < 0x0D; i++) Store(ram, 0x2C, B3(rom, 0xAB6F + i), ram[0x1C + i]);
            int role = (ram[0x650 + target] & 0x30) >> 3;
            ram[0x1C] = B3(rom, 0xAB80 + role); ram[0x1D] = B3(rom, 0xAB81 + role);
            for (int i = 0; i < 2; i++) Store(ram, 0x2C, 0x13 + i, ram[0x1C + i]);
            Store(ram, 0x2C, 0x10, 0x4C);
            Store(ram, 0x2C, 0x19, 0x0F);
            for (int i = 0; i < 3; i++) Store(ram, 0x2C, 0x15 + i, B3(rom, 0xAB63 + i));
            return 0x18;
        }

        /// <summary>03:AADC: $2E/$2F = team X's name table (pointer table at 07:C000), $32/$33 = number table (tbl_AD4F).</summary>
        private static void TeamTables(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x32] = rom.ReadByte(ClassicRomAddress.Source(7, 0xC000));
            ram[0x33] = rom.ReadByte(ClassicRomAddress.Source(7, 0xC001));
            int y = ((ram[0x52C + x] & 0x0F) << 1) & 0xFF;
            ram[0x2E] = Read(ram, rom, 0x32, y);
            y = (y + 1) & 0xFF;
            ram[0x2F] = Read(ram, rom, 0x32, y);
            ram[0x32] = B3(rom, 0xAD4E + y); ram[0x33] = B3(rom, 0xAD4F + y);
        }

        /// <summary>03:AB01: five name bytes from ($2E) into tile pairs $1C..$25 and the number tiles $26..$28 from ($32).</summary>
        private static void Glyphs(Span<byte> ram, ClassicPrgRom rom)
        {
            for (int i = 4; i >= 0; i--) ram[0x1C + i] = 0xFA;
            for (int y = 0; y < 5; y++)
            {
                int a = Read(ram, rom, 0x2E, y);
                if (a < 0x50) { ram[0x2B] = (byte)(a + 0x80); ram[0x1C + y] = 0xFB; }
                else if (a < 0x80) { ram[0x2B] = (byte)(a + 0x50); ram[0x1C + y] = 0xFC; }
                else ram[0x2B] = (byte)a;
                ram[0x21 + y] = ram[0x2B];
            }
            ram[0x26] = Read(ram, rom, 0x32, 0);
            ram[0x27] = (byte)(ram[0x26] + 1);
            ram[0x28] = Read(ram, rom, 0x32, 1);
        }

        /// <summary>03:A8F0: team X's cue word ($0680) with its icon; <paramref name="y"/> is the Y register left by the caller.</summary>
        private static void CueWord(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            byte icon;
            if (ram[0x680 + x] == 0xC0) { ram[0x684 + x] = 0xFF; icon = 0xFF; }
            else
            {
                ram[0x684 + x] = 0x20;
                int index = ram[0x67C + x] == 0xFF ? 8 : ram[0x67C + x] >> 5;
                icon = B3(rom, 0xAB66 + index);
                y = 0;
            }
            Store(ram, 0x2C, y, icon);
            int cue = ram[0x680 + x] & 0x7F;
            if (cue >= 0x40) cue = 0x40;
            ram[0x680 + x] = (byte)cue;
            int t = (cue << 1) & 0xFF;
            ram[0x2E] = B3(rom, 0xAB88 + t); ram[0x2F] = B3(rom, 0xAB89 + t);
            for (int k = 0; k < 5; k++) Store(ram, 0x2C, k + 1, Read(ram, rom, 0x2E, k));
        }

        /// <summary>03:A945: the pass target's cue word ($0682) at offset $1A of team X's text.</summary>
        private static void TargetWord(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x684 + x] = 0x20;
            int cue = ram[0x682 + x] & 0x7F;
            if (cue >= 0x40) cue = 0x40;
            ram[0x682 + x] = (byte)cue;
            int t = (cue << 1) & 0xFF;
            ram[0x2E] = B3(rom, 0xAB88 + t); ram[0x2F] = B3(rom, 0xAB89 + t);
            for (int k = 0; k < 5; k++) ram[0x1C + k] = Read(ram, rom, 0x2E, k);
            for (int k = 0; k < 5; k++) Store(ram, 0x2C, 0x1A + k, ram[0x1C + k]);
        }

        /// <summary>03:A981: $05AB |= $20 (team 0) or $10 (team 1).</summary>
        private static void FlagUpdate(Span<byte> ram, int x) => ram[0x5AB] |= x == 0 ? (byte)0x20 : (byte)0x10;

        /// <summary>STA (zp),Y into RAM; pointers outside RAM are rejected.</summary>
        private static void Store(Span<byte> ram, int zp, int y, byte value)
        {
            int address = ((ram[zp] | ram[zp + 1] << 8) + (y & 0xFF)) & 0xFFFF;
            if (address >= 0x2000) throw new NotSupportedException($"Indirect store ${address:X4} outside RAM.");
            ram[address & 0x7FF] = value;
        }

        /// <summary>03:8261: $065C+Y ← A for Y, Y+2, … below $0B. Returns Y.</summary>
        public static int FillOrders(Span<byte> ram, int y, byte a)
        {
            ClassicRam.Validate(ram);
            do { ram[0x65C + y] = a; y = (y + 2) & 0xFF; } while (y < 0x0B);
            return y;
        }

        /// <summary>03:A2E6: team X score minus the other team's (8-bit; callers test the sign).</summary>
        public static byte ScoreLead(Span<byte> ram, int x) => (byte)(ram[0x52E + x] - ram[0x52E + ((x ^ 1) & 0xFF)]);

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
            ClassicRam.Validate(ram);
            byte saved = ram[0x4D6];
            int y = ram[0x4D6];
            if ((ram[0x486 + y] & 1) != 0) ram[0x4D6] = ram[0x4CA + y];
            y = ram[0x4D6];
            if ((y & 1) != 0)
            {
                ram[0x2C] = (byte)((ram[0x314 + y] ^ 0xFF) + 1);
                ram[0x2D] = (byte)((ram[0x327 + y] ^ 0xFF) + 4);
            }
            else
            {
                ram[0x2C] = ram[0x2E] = ram[0x314 + y];
                ram[0x2D] = ram[0x2F] = ram[0x327 + y];
                int p = ram[0x2E] | ram[0x2F] << 8;
                p = ram[0x74 + y] >= 0x80 ? p - 0x20 : p + 0x20;
                ram[0x2E] = (byte)p; ram[0x2F] = (byte)(p >> 8);
            }
            if (ram[0x2F] == 0) FillOrders(ram, ram[0x4D6] & 1, 0x0A);
            else if (ram[0x2F] == 1)
            {
                ram[0x1C] = ram[0x1D] = 0x0C; ram[0x1E] = ram[0x1F] = 0x0A;
                AssignByRole(ram, ram[0x4D6] & 1);
            }
            else
            {
                int a = (ram[0x2D] - 2) & 0xFF;
                if (a >= 0x80) { a = 0; ram[0x2C] = 0; }
                ram[0x2D] = (byte)a;
                ram[0x2E] = 0x42; ram[0x2F] = 0;
                ClassicAiMath.Divide16(ram);
                ram[0x1D] = ram[0x2C];
                int d = ((ram[0x34D + y] | ram[0x360 + y] << 8) - 0x30) & 0xFFFF;
                ram[0x2C] = (byte)d;
                int hi = d >> 8;
                if (hi >= 0x80) { hi = 0; ram[0x2C] = 0; }
                ram[0x2D] = (byte)hi;
                ram[0x2F] = 0; ram[0x2E] = 0x22;
                ClassicAiMath.Divide16(ram);
                ram[0x1D] = (byte)(((B3(rom, 0xA2F2 + ram[0x2C]) + ram[0x1D]) << 2) & 0xFF);
                int team = ram[0x4D6] & 1;
                ram[0x530 + team] = (byte)((ram[0x530 + team] & 3) | ram[0x1D]);
                ram[0x1C] = ram[0x1D] = 0x0B; ram[0x1E] = ram[0x1F] = 0x0A;
                AssignByRole(ram, ram[0x4D6] & 1);
            }
            y = ram[0x4D6];
            ram[0x65C + y] = 0x0F;
            if (ForcesFormation1(ram, x))                                       // E7.i: the original's ids 6, 9, $A, $B, $E
            {
                ram[0x530 + x] = (byte)((ram[0x530 + x] & 0xFC) | 1);
                ApplyFormationRoles(ram, x, rom);
                y = 6;
            }
            if ((ram[0x5D3 + x] & 0x0C) != 8)
            {
                if (ShotChance(ram, x, y, rom)) ram[0x65C + ram[0x4D6]] = 0x23;
                int owner = ram[0x4D6];
                if (B3(rom, 0xA2FF + x) == ram[0x327 + owner])
                {
                    int t = (x << 2) & 0xFF;
                    ram[0x2E] = B3(rom, 0x90AF + t); ram[0x2F] = B3(rom, 0x90B0 + t);
                    ram[0x30] = B3(rom, 0x90B1 + t); ram[0x31] = B3(rom, 0x90B2 + t);
                    ram[0x20] = ClassicTargetGeometry.DirectionToPoint(ram, owner, (byte)t, rom);
                    ram[0x21] = 0x10;
                    FindInWindow(ram, owner, (owner ^ 1) & 1, rom);
                    if (ram[0x2C] >= 0x80) ram[0x65C + owner] = 4;
                }
            }
            int holder = ram[0x4D6];
            if (holder < 0x0A) ram[0x666 + x] = 0x0A;
            else
            {
                int mode = ram[0x5D3 + x] & 0xC0;
                bool shoot;
                if (mode == 0) shoot = false;
                else if (mode == 0x80) shoot = true;
                else
                {
                    int c = ram[0x4FD + holder] & 0xC0;
                    if (c < 0x80) shoot = true;
                    else if (c == 0xC0) shoot = ScoreLead(ram, x) >= 0x80;
                    else shoot = ScoreLead(ram, x) < 0x80;
                }
                ram[0x65C + holder] = shoot ? (byte)0x27 : (byte)0x0F;
            }
            ram[0x4D6] = saved;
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
            ClassicRam.Validate(ram);
            int owner = ram[0x4D6];
            if (owner >= 0x0A && ram[0x67C + owner] < 0x80)
            {
                for (int y = x; y < 0x0A; y += 2) ram[0x65C + y] = 0x0A; // 03:A589 stops below $0A
                return;
            }
            ram[0x1C] = ram[0x1D] = 0; ram[0x1F] = 0x0D; ram[0x1E] = 0x22;
            AssignByRole(ram, x);
            ram[0x21] = 0x80;
            FindInWindow(ram, owner, x, rom);
            if (ram[0x2C] < 0x0A && ram[0x2E] < 0x40) ChooseSupportOrder(ram, owner, rom);
            VelocityDirection(ram, ram[0x4D6]);
            bool search = true;
            if (ram[0x1C] != 0xFF)
            {
                int o = ram[0x4D6];
                ram[0x20] = ram[0x1C]; ram[0x21] = 0x50;
                FindInWindow(ram, o, (o ^ 1) & 1, rom);
                search = ram[0x2C] >= 0x0A;
            }
            if (search)
            {
                ram[0x22] = ram[0x4D6]; ram[0x23] = (byte)x;
                ram[0x27] = 5; ram[0x28] = 9; ram[0x29] = 2;
                ClassicAiMath.Nearest(ram);
            }
            ChooseSupportOrder(ram, x, rom);
            for (int y = (ram[0x4D6] ^ 1) & 1; y < 0x0A; y += 2)
                if (ram[0x65C + y] == 0 && (ram[0x650 + y] & 0x30) == 0) ram[0x65C + y] = 0x0A;
            if ((ram[0x530 + x] & 3) == 1) ram[0x664 + x] = 0x2A;
            int keeper = x + 0x0A;
            int nearest = ram[0x674 + ((keeper ^ 1) & 1)];
            ram[0x1C] = ClassicAiMath.Distance(ram, keeper, nearest);
            ram[0x666 + x] = B3(rom, 0xA597 + TopBits(ram, x)) >= ram[0x1C] ? (byte)0x28 : (byte)0x0D;
            if (ForcesFormation1(ram, x))                                       // E7.i: the original's ids 6, 9, $A, $B, $E
            {
                ram[0x530 + x] = (byte)((ram[0x530 + x] & 0xFC) | 2);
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
            ClassicRam.Validate(ram);
            for (int y = x; y < 0x0C; y += 2) ram[0x65C + y] = 0x0A;
            ram[0x1C] = ram[0x524];
            PredictPosition(ram, 0x0C);
            byte bx = ram[0x320], bxh = ram[0x333], by = ram[0x359], byh = ram[0x36C];
            SetBallPosition(ram);
            ram[0x22] = 0x0C; ram[0x23] = (byte)x; ram[0x28] = 9; ram[0x29] = 2; ram[0x27] = 5;
            ClassicAiMath.Nearest(ram);
            int free = MarkFirstFree(ram);
            ram[0x1C] = (byte)free;
            ram[0x36C] = byh; ram[0x359] = by; ram[0x333] = bxh; ram[0x320] = bx;
            byte savedOwner = ram[0x4D6];
            ram[0x4D6] = ram[0x1C];
            if (ShotChance(ram, x, free, rom) && (ram[0x5D3 + x] & 0x0C) != 8) ram[0x65C + ram[0x4D6]] = 0x25;
            ram[0x4D6] = savedOwner;
            KeeperReaction(ram, x, rom);
            if (ram[0x666 + x] == 0) ram[0x666 + x] = 0x0A;
        }

        /// <summary>A613..A790 of 03:A59B: the keeper order $0666+X (unchanged when no branch applies).</summary>
        private static void KeeperReaction(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int other = (x ^ 1) & 0xFF;
            ram[0x44] = (byte)other;
            int opponent = ram[0x674 + other];
            if (ram[0x486 + opponent] >= 0x80)
            {
                int m = ram[0x459 + opponent] & 0x7F;
                bool shooting = m == 0x32 || m == 0x33 || m == 0x34;
                if (!shooting && (ram[0x676 + ram[0x44]] >= 0x20 || ram[0x524] == 0 || ram[0x524] >= 0x10)) { }
                else
                {
                    int o = ram[0x674 + other];
                    if (ram[0x676 + o] < 0x30 && ram[0x360 + o] == 0 && ram[0x34D + o] >= 0x90 && ram[0x34D + o] < 0xF0)
                    {
                        ram[0x666 + x] = 0x28;
                        return;
                    }
                }
            }
            int vx = ram[0x402];
            bool r5 = Flow.T358Bots.ForSide(x & 1) == Flow.BotSpeed.R5;
            bool incoming = r5 ? Flow.R5Keepers.Incoming(ram, x) : (ram[0x465] & 0x7F) == 5;
            if (!incoming && (vx >= 0x80 ? ((vx ^ 0xFF) + 1) & 0xFF : vx) < 4)
            {
                ram[0x1C] = ram[0x492] >= 0x80 ? ram[0x524] : (byte)0;
                PredictPosition(ram, 0x0C);
                byte bx = ram[0x320], bxh = ram[0x333], by = ram[0x359], byh = ram[0x36C];
                SetBallPosition(ram);
                ram[0x1C] = FieldBand(ram, 0x0C);
                if (x == ram[0x1C])
                {
                    bool deep = ram[0x36C] != 0 ? ram[0x359] < 0x20 : ram[0x359] >= 0x70;
                    if (deep) ram[0x666 + x] = 0x24;
                }
                ram[0x36C] = byh; ram[0x359] = by; ram[0x333] = bxh; ram[0x320] = bx;
                return;
            }
            if (r5)
            {
                Flow.R5Keepers.React(ram, x);
                return;
            }
            if (ram[0x402] < 0x80)
            {
                if (x != 1) return;
                int d = ((ram[0x31F] | ram[0x332] << 8) - (ram[0x320] | ram[0x333] << 8)) & 0xFFFF;
                ram[0x1C] = (byte)d;
                int hi = d >> 8;
                if (hi != 0)
                {
                    if (hi < 0x80) return;
                    if (ram[0x1C] >= 0xE8) { ram[0x666 + x] = 0x26; return; }
                    return; // falls to A705, which requires side 0
                }
            }
            else
            {
                if (x != 0) return;
                int d = ((ram[0x320] | ram[0x333] << 8) - (ram[0x31E] | ram[0x331] << 8)) & 0xFFFF;
                ram[0x1C] = (byte)d;
                int hi = d >> 8;
                if (hi != 0)
                {
                    if (hi < 0x80) return;
                    if (ram[0x1C] < 0xE8) { ram[0x666 + x] = 0x26; return; }
                }
            }
            if (ram[0x3A5] < 0x80)
            {
                ram[0x1E] = ram[0x392] >= 0x28 ? (byte)0x28 : ram[0x392];
                int r = ram[0x1C] - ram[0x1E];
                ram[0x1C] = (byte)(r < 0 ? 0 : r);
            }
            int y = ram[0x52C + x] < 0x80 ? 1 : ram[0x57] & 3;
            int sum = (NesRandom.Next(ram) & B3(rom, 0xA79E + y)) + ram[0x1C];
            byte order;
            if (sum <= 0xFF && sum < 0x10) order = ram[0x686 + x] >= 0x80 ? (byte)0x26 : (byte)0x0E;
            else if ((ram[0x57] & 3) == 0 && x == 1 && NesRandom.Next(ram) < 0xA0) order = 0;
            else order = 5;
            ram[0x666 + x] = order;
        }

        /// <summary>
        /// Far call $00 = 03:8015, the team step: keeper zones, pass targets, the six objects nearest the
        /// (predicted, when airborne) ball with each team's nearest in $0674/$0675 and distance in
        /// $0676/$0677, decision-timer ranks in $0668, team orders (03:81A9), requests and status text,
        /// then each player's order handler (03:8339) when its decision timer expires.
        /// Throws <see cref="NotSupportedException"/> when an unported order handler is reached.
        /// </summary>
        public static void TeamStep(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            KeeperZones(ram);
            if (ClassicStepState.Current is { Rules: { } }) Flow.Penalties.KickingKeeper(ram);   // E25.i: not in the ROM
            PassTargets(ram, rom);
            for (int x = 0x0B; x >= 0; x--) { ram[0x668 + x] |= 0xF0; ram[0x65C + x] = 0; }
            byte bx = 0, bxh = 0, by = 0, byh = 0;
            if (ram[0x492] >= 0x80)
            {
                ram[0x1C] = ram[0x524];
                PredictPosition(ram, 0x0C);
                bx = ram[0x320]; bxh = ram[0x333]; by = ram[0x359]; byh = ram[0x36C];
                SetBallPosition(ram);
            }
            ram[0x22] = 0x0C; ram[0x23] = 0; ram[0x27] = 6; ram[0x28] = 0x0B; ram[0x29] = 1;
            ClassicAiMath.Nearest(ram);
            if (ram[0x492] >= 0x80) { ram[0x36C] = byh; ram[0x359] = by; ram[0x333] = bxh; ram[0x320] = bx; }
            ram[0x674] = NearestOfTeam(ram, 0, 0x676);
            ram[0x675] = NearestOfTeam(ram, 1, 0x677);
            ram[0x1C] = 0x10; ram[0x1D] = 1;
            for (int k = 0; k < 0x0C; k += 2)
            {
                if (ram[0x2D + k] == 0xFF) break;
                int y = ram[0x2C + k];
                int a = ram[0x668 + y] & 0x0F;
                if (a >= ram[0x1D] && y != ram[0x4D6]) a = ram[0x1D];
                ram[0x668 + y] = (byte)(a | ram[0x1C]);
                ram[0x1C] += 0x10;
                ram[0x1D]++;
            }
            if ((ram[0x672] & 0x0F) >= 2) ram[0x672] = 0x22;
            if ((ram[0x673] & 0x0F) >= 2) ram[0x673] = 0x22;
            if (ram[0x59] == 1)
            {
                if ((ram[0x5C] & 0x20) != 0) ram[0x65C + (ram[0x52A] & 1)] = 6;
            }
            else
            {
                TeamOrders(ram, rom);
                Flow.BotTactics.Apply(ram);                                      // E28.e: not in the ROM
                ExecuteRequests(ram, rom);
                CueText(ram, rom);
            }
            for (int x = 0; x < 0x0C; x++)
            {
                ram[0x668 + x]--;
                if ((ram[0x668 + x] & 0x0F) != 0) continue;
                ClassicAiOrders.Run(ram, x, rom);
                ram[0x668 + x] = (byte)((ram[0x668 + x] >> 4) | ram[0x668 + x]);
            }
            Flow.BotKeepers.ReadShots(ram, rom);                                 // E28.c: not in the ROM
        }

        /// <summary>8082..80F0: nearest object of a team (owner when it holds the ball), its distance into <paramref name="distance"/>.</summary>
        private static byte NearestOfTeam(Span<byte> ram, int team, int distance)
        {
            if ((ram[0x492] & 0x40) != 0 && (ram[0x4D6] & 1) == team) { ram[distance] = 0; return ram[0x4D6]; }
            for (int k = 0, guard = 0; guard < 128; k = (k + 2) & 0xFF, guard++)
            {
                byte a = ram[(0x2C + k) & 0xFF];
                if (a == 0xFF) { ram[distance] = 0xFF; return (byte)team; }
                if ((a & 1) == team) { ram[distance] = ram[(0x2D + k) & 0xFF]; return ram[(0x2C + k) & 0xFF]; }
            }
            throw new NotSupportedException("Nearest-object list has no terminator.");
        }

        /// <summary>03:81A9: team orders by ball state (03:81DD per team), set pieces on sub-screen 6, the $57 bit-5 mode order $2B.</summary>
        public static void TeamOrders(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (ram[0x59] == 3) return;
            if (ram[0x59] == 6) { SetPieceOrders(ram, rom); return; }
            byte owner = ram[0x4D6];
            for (int x = 0; x < 2; x++) OrdersForTeam(ram, x, rom);
            ram[0x4D6] = owner;
            if ((ram[0x57] & 0x20) != 0) ram[0x65C + (ram[0x5CC] & 0x7F)] = 0x2B;
        }

        /// <summary>03:81DD.</summary>
        private static void OrdersForTeam(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            bool ours = ((x ^ ram[0x4D6]) & 1) == 0;
            if ((ram[0x492] & 0x40) == 0)
            {
                int m = ram[0x465] & 0x7F;
                if ((m == 4 || m == 0x0A || m == 0x15) && ours) AttackOrders(ram, x, rom);
                else LooseBallOrders(ram, x, rom);
            }
            else if (ours) AttackOrders(ram, x, rom);
            else DefenceOrders(ram, x, rom);
        }

        /// <summary>03:8298: set-piece orders ($59 = 6): kicking team $0A, others $0A/$29; the owner's order from tbl_832E/8331/8334 by $068A.</summary>
        private static void SetPieceOrders(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x678] = ram[0x679] = 0xFF;
            for (int y = ram[0x68B] & 1; y < 0x0C; y += 2) ram[0x65C + y] = 0x0A;
            for (int y = (ram[0x68B] & 1) ^ 1; y < 0x0C; y += 2) ram[0x65C + y] = y < 0x0A ? (byte)0x29 : (byte)0x0A;
            int x = ram[0x4D6];
            int table;
            if ((ram[0x5C] & 4) != 0) table = 0x832E;
            else if (ram[0x51A] != 0 ? ram[0x519] == 0x58 : ram[0x519] == 0x30) table = 0x8331;
            else table = 0x8334;
            ram[0x65C + x] = B3(rom, table + ram[0x68A]);
            ram[0x668 + x] = (byte)((ram[0x668 + x] & 0xF0) | 1);
        }

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int zp, int y) =>
            ClassicCpuSpace.Read(ram, rom, (ram[zp] | ram[zp + 1] << 8) + y, 3);

        private static byte B3(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(3, (ushort)address));

        // E7.i: the side's record, else the original's id test.
        private static bool ForcesFormation1(Span<byte> ram, int x)
        {
            if (TeamRecord.Current(x) is { } record) return record.ForceFormation1;
            int type = ram[0x52C + x] & 0x0F;
            return type == 6 || type == 0x0E || type == 9 || type == 0x0A || type == 0x0B;
        }
    }
}
