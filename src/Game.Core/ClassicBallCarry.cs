using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Ball movement 03 (06:8D6A): the ball attached to its owner ($04D6), including
    /// the bank-04 offset routine 04:AF94 (far call $0C) and the dribble nudge, plus
    /// 06:9FE0, which releases the ball when the owner loses contact.
    /// Ball movement 02 (06:8D43): on entry 9927 and 9856 (power reset); then only far $0C
    /// (04:AF94) and the roll animation 9642 — held without surface, height or dribble handling.
    /// </summary>
    public static class ClassicBallCarry
    {
        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            byte movement = ram[0x459 + x];
            if ((movement & 0x7F) == 2)
            {
                // 8D43
                if (movement < 0x80)
                {
                    ClassicActionTransition.InitializeMovement(ram, x, movement);
                    ClassicBallMotion.ResetPower(ram);
                }
                AttachToOwner(ram, x, rom);
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x0C);
                ClassicBallMotion.AnimateRoll(ram, x, rom);
                return;
            }
            if ((movement & 0x7F) == 9) { Lift(ram, x, movement, rom); return; }
            if ((movement & 0x7F) == 0x14) { Toward(ram, x, movement, rom); return; }
            if ((movement & 0x7F) == 0x0C) { Release0C(ram, x, movement, rom); return; }
            if ((movement & 0x7F) == 0x15) { Juggle(ram, x, movement, rom); return; }
            if ((movement & 0x7F) == 0x13)
            {
                // 8D55: on entry 9927, 9856; far $0D (fixed offset row 1); animation = facing.
                if (movement < 0x80) { ClassicActionTransition.InitializeMovement(ram, x, movement); ClassicBallMotion.ResetPower(ram); }
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x0D);
                AttachFixed(ram, x, rom);
                ram[0x74 + x] = ram[0x4A3 + x];
                return;
            }
            if ((movement & 0x7F) != 3) throw new NotSupportedException("Only ball movements 02/03/09/0C/13/14/15 are implemented by this handler.");
            if (movement < 0x80) ClassicActionTransition.InitializeMovement(ram, x, movement);
            ClassicBallPass.UpdateSurface(ram, x, rom);
            ClassicBallPass.UpdateWetTimer(ram, x);
            ram[0x513] = ram[0x386 + x]; ram[0x514] = ram[0x399 + x];
            AttachToOwner(ram, x, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x0C);
            ram[0x420 + x] = ram[0x42E + x] = 0;
            if (ram[0x399 + x] >= 0x80)
            {
                if (ram[0x513] >= 0x80) { ram[0x386 + x] = ram[0x513]; ram[0x399 + x] = ram[0x514]; }
                else ram[0x386 + x] = ram[0x399 + x] = 0;
            }
            ram[0x2C] = ram[0x2D] = 0;
            int owner = ram[0x4D6];
            ClassicActionTransition.Validate(ram, owner);
            int ownerMovement = ram[0x459 + owner] & 0x7F;
            if (ram[0x486 + owner] < 0x80 && ownerMovement > 0x20 && ownerMovement != 0x2F && ram[0x399 + x] < 0x80)
            {
                // Running dribble: a 0..3 pixel lead cycling with the frame counter, with a sound on 0.
                ram[0x2C] = (byte)((ram[0x300] & 7) >> 1);
                if (ram[0x2C] == 0) ClassicSoundEffects.Request(ram, 0x24, rom);
            }
            if (ram[0x4A3 + x] >= 0x80 && ram[0x2C] != 0)
            {
                ram[0x2C] = (byte)((ram[0x2C] ^ 0xFF) + 1);
                ram[0x2D] = 0xFF;
            }
            int position = (ram[0x314 + x] | ram[0x327 + x] << 8) + (ram[0x2C] | ram[0x2D] << 8);
            ram[0x314 + x] = (byte)position; ram[0x327 + x] = (byte)(position >> 8);
            if (ram[0x130 + x] != 2 && ram[0x399 + x] >= 0x80)
                ram[0x373 + x] = ram[0x386 + x] = ram[0x399 + x] = 0;
            ClassicBallMotion.AnimateRoll(ram, x, rom);
        }

        /// <summary>
        /// 04:AF94: copy the owner's velocity, position and facing, then add the per-animation offset
        /// (mirrored for a left-facing owner through the original EOR/carry negation).
        /// </summary>
        public static void AttachToOwner(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, owner = ram[0x4D6];
            ClassicActionTransition.Validate(ram, owner);
            int a = Bank04(ram, rom, 0xB07C + (ram[0x459 + owner] & 0x7F));
            if (a >= 0x80)
            {
                int y = (a << 1) & 0xFF;
                ram[0x2C] = Bank04(ram, rom, 0xB0D8 + y);
                ram[0x2D] = Bank04(ram, rom, 0xB0D9 + y);
                a = Indirect(ram, rom, ram[0x46C + owner]);
            }
            ram[0x1D] = (byte)a;
            AttachWithOffset(ram, x, owner, rom);
        }

        /// <summary>far $0D = 04:AF8D: <see cref="AttachToOwner"/> entered at AFB9 with the offset row $1D = 1.</summary>
        public static void AttachFixed(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int owner = ram[0x4D6];
            ClassicActionTransition.Validate(ram, owner);
            ram[0x1D] = 1;
            AttachWithOffset(ram, objectIndex, owner, rom);
        }

        // AFB9
        private static void AttachWithOffset(Span<byte> ram, int x, int owner, ClassicPrgRom rom)
        {
            ram[0x1C] = ram[0x2F] = ram[0x31] = ram[0x33] = 0;
            foreach (int field in Copied) ram[field + x] = ram[field + owner];
            if (ram[0x4A3 + x] >= 0x80) ram[0x1C] = 0xFF;
            int table = (ram[0x1D] << 1) & 0xFF;
            ram[0x2C] = Bank04(ram, rom, 0xB0EF + table);
            ram[0x2D] = Bank04(ram, rom, 0xB0F0 + table);
            // B029: ASL then ADC without CLC, so bit 7 of the frame number enters as carry.
            int frame = ram[0x94 + owner];
            bool carry = (frame & 0x80) != 0;
            int index = ClassicCpuSpace.Adc((frame << 1) & 0xFF, frame, ref carry);

            carry = ram[0x1C] >= 0x80;
            int offset = Indirect(ram, rom, index);
            if (offset >= 0x80) ram[0x2F] = 0xFF;
            int lo = ClassicCpuSpace.Adc(offset ^ ram[0x1C], ram[0x314 + x], ref carry);
            ram[0x314 + x] = (byte)lo;
            ram[0x327 + x] = (byte)ClassicCpuSpace.Adc(ram[0x2F] ^ ram[0x1C], ram[0x327 + x], ref carry);

            AddSigned(ram, rom, (index + 1) & 0xFF, 0x31, 0x34D + x, 0x360 + x);
            AddSigned(ram, rom, (index + 2) & 0xFF, 0x33, 0x386 + x, 0x399 + x);
        }

        /// <summary>06:9FE0: the owner lost the ball; choose the next ball request by height.</summary>
        public static void Release(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x41E] = ram[0x410] = 0;
            if (ram[0x3A5] >= 0x80) { ram[0x485] = 1; return; }
            if ((ram[0x3A5] | ram[0x392]) == 0) { ram[0x485] = 7; return; }
            ram[0x456] = 0; ram[0x448] = 0x80;
            ram[0x485] = 6;
        }

        private static readonly int[] Copied =
            { 0x3E8, 0x3F6, 0x404, 0x412, 0x420, 0x42E, 0x314, 0x327, 0x34D, 0x360, 0x386, 0x399, 0x4A3 };

        private static void AddSigned(Span<byte> ram, ClassicPrgRom rom, int y, int sign, int lo, int hi)
        {
            bool carry = false;
            int offset = Indirect(ram, rom, y);
            if (offset >= 0x80) ram[sign] = 0xFF;
            ram[lo] = (byte)ClassicCpuSpace.Adc(offset, ram[lo], ref carry);
            ram[hi] = (byte)ClassicCpuSpace.Adc(ram[sign], ram[hi], ref carry);
        }

        private static byte Indirect(Span<byte> ram, ClassicPrgRom rom, int y) =>
            ClassicCpuSpace.Read(ram, rom, (ram[0x2C] | ram[0x2D] << 8) + y, 4);

        private static byte Bank04(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicCpuSpace.Read(ram, rom, address, 4);
    
        /// <summary>
        /// 06:90DA, ball movement 09: rises with the carrier $04D6. On entry 9927, Z velocity =
        /// carrier's + $0080, gravity from 06:94D7 (94B2), power reset (9856). Every step: 97C6 with
        /// A = 0 (carrier's planar velocity, X pulled towards the carrier's front), integrate (9B95),
        /// Y = carrier Y + 1; when the ball is below the carrier it takes the carrier's height, and
        /// below the carrier or with negative height it animates (9642) and becomes movement 3.
        /// </summary>
        private static void Lift(Span<byte> ram, int x, byte movement, ClassicPrgRom rom)
        {
            int y;
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                y = ram[0x4D6];
                int z = (ram[0x420 + y] | ram[0x42E + y] << 8) + 0x80;
                ram[0x420 + x] = (byte)z;
                ram[0x42E + x] = (byte)(z >> 8);
                ram[0x43C + x] = Bank06(rom, 0x94D7);                          // 94B2
                ram[0x44A + x] = Bank06(rom, 0x94D8);
                ClassicBallMotion.ResetPower(ram);                              // 9856
            }
            FollowCarrier(ram, x, 0, rom);                                      // 97C6
            ClassicMotionIntegrator.Integrate(ram, x);                          // 9B95
            y = ram[0x4D6];
            int py = (ram[0x34D + y] | ram[0x360 + y] << 8) + 1;
            ram[0x34D + x] = (byte)py;
            ram[0x360 + x] = (byte)(py >> 8);
            y = ram[0x4D6];
            int dz = ((ram[0x386 + x] | ram[0x399 + x] << 8) - (ram[0x386 + y] | ram[0x399 + y] << 8)) & 0xFFFF;
            if (dz >= 0x8000)
            {
                ram[0x386 + x] = ram[0x386 + y];
                ram[0x399 + x] = ram[0x399 + y];
            }
            else if (ram[0x399 + x] < 0x80) return;
            ClassicBallMotion.AnimateRoll(ram, x, rom);                         // 9642
            ram[0x459 + x] = 3;
        }

        /// <summary>
        /// 06:9147, ball movement $14: on entry 9927, the position is saved in $1E..$23, far $0C
        /// (04:AF94) attaches the ball to the carrier, and the velocity is set to reach the saved
        /// point from there: X/Y velocity −= (saved − attached low byte) · 32 (signed, three
        /// ASL/ROR/ROR), Z velocity = $0400 − (saved Z − attached Z + 8) · 32, gravity $0080; then the
        /// saved position is restored. Every step: 9642, 9B95 and the landing 8F97.
        /// </summary>
        private static void Toward(Span<byte> ram, int x, byte movement, ClassicPrgRom rom)
        {
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                ram[0x1E] = ram[0x314 + x]; ram[0x1F] = ram[0x327 + x];
                ram[0x20] = ram[0x34D + x]; ram[0x21] = ram[0x360 + x];
                ram[0x22] = ram[0x386 + x]; ram[0x23] = ram[0x399 + x];
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x0C);                 // C28F
                AttachToOwner(ram, x, rom);
                int v = Scaled(ram, ram[0x1E] - ram[0x314 + x]);
                Subtract(ram, 0x3E8 + x, 0x3F6 + x, v);
                v = Scaled(ram, ram[0x20] - ram[0x34D + x]);
                Subtract(ram, 0x404 + x, 0x412 + x, v);
                v = Scaled(ram, ram[0x22] - ram[0x386 + x] + 8);
                int z = (0x0400 - v) & 0xFFFF;
                ram[0x420 + x] = (byte)z;
                ram[0x42E + x] = (byte)(z >> 8);
                ram[0x44A + x] = 0;
                ram[0x43C + x] = 0x80;
                ram[0x314 + x] = ram[0x1E]; ram[0x327 + x] = ram[0x1F];
                ram[0x34D + x] = ram[0x20]; ram[0x360 + x] = ram[0x21];
                ram[0x386 + x] = ram[0x22]; ram[0x399 + x] = ram[0x23];
            }
            ClassicBallMotion.AnimateRoll(ram, x, rom);                         // 921D: 9642
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicBallPass.Land(ram, x, rom);                                  // 8F97
        }

        /// <summary>
        /// 06:935A, ball movement $0C: on entry 9927, facing and new angle from the carrier ($04A3,
        /// $0496), 9CC9 stop, planar velocity 93D1 with A = 2, vertical profile 3 (949C), flight timer
        /// (98D3). Every step: 9642, 9B95, then movement 6.
        /// </summary>
        private static void Release0C(Span<byte> ram, int x, byte movement, ClassicPrgRom rom)
        {
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                int y = ram[0x4D6];
                ram[0x4A3 + x] = ram[0x4A3 + y];
                ram[0x4B0 + x] = ram[0x496 + y];
                ClassicBallMotion.Stop(ram, x);
                AngleVelocity(ram, x, 2, rom);
                ClassicBallMotion.SetVerticalProfile(ram, x, 3, rom);
                ClassicBallMotion.PredictFlightTimer(ram, x);
            }
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ram[0x459 + x] = 6;
        }

        /// <summary>
        /// 06:938D, ball movement $15: on entry 9927, $0526 = 0 (A after 9927), vertical profile 5.
        /// Every step: 97C6 with A = 1, 9642, 9B95, Y = carrier Y + 1, contact search B1D3,
        /// $0526++ and movement 6 from 14 on; then the landing 8F97.
        /// </summary>
        private static void Juggle(Span<byte> ram, int x, byte movement, ClassicPrgRom rom)
        {
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                ram[0x526] = 0;
                ClassicBallMotion.SetVerticalProfile(ram, x, 5, rom);
            }
            FollowCarrier(ram, x, 1, rom);
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            int y = ram[0x4D6];
            int py = (ram[0x34D + y] | ram[0x360 + y] << 8) + 1;
            ram[0x34D + x] = (byte)py;
            ram[0x360 + x] = (byte)(py >> 8);
            ClassicBallCollision.FindContact(ram, x, rom);
            ram[0x526]++;
            if (ram[0x526] >= 0x0E)
            {
                // E32.l: settle at the feet for a pending kick. Preserve a new contact
                // on the expiry step and let normal carrier checks handle movement 3.
                if (ClassicStepState.CurrentSkills == null || !Flow.T358Skills.FinishingJuggle(ram, y))
                    ram[0x459 + x] = 6;
                else if (ram[0x459 + x] == 0x95 && ram[0x4D6] == y)
                    ram[0x459 + x] = 3;
            }
            ClassicBallPass.Land(ram, x, rom);
        }

        /// <summary>
        /// 06:93D1 with A = factor: X/Y velocity = 06:9435[(new angle &amp; $F0) / 4] (X word, Y word)
        /// times (factor + factor / 2 + carry), by shift-and-add over the bits of that multiplier.
        /// </summary>
        internal static void AngleVelocity(Span<byte> ram, int x, int factor, ClassicPrgRom rom)
        {
            ram[0x1C] = (byte)(factor + (factor >> 1) + (factor & 1));
            int y = (ram[0x4B0 + x] & 0xF0) >> 2;
            int vx = Word(rom, 0x9435 + y), vy = Word(rom, 0x9437 + y);
            int sx = 0, sy = 0;
            ram[0x3E8 + x] = ram[0x3F6 + x] = ram[0x404 + x] = ram[0x412 + x] = 0;
            do
            {
                bool bit = (ram[0x1C] & 1) != 0;
                ram[0x1C] >>= 1;
                if (bit) { sx = (sx + vx) & 0xFFFF; sy = (sy + vy) & 0xFFFF; }
                vx = (vx << 1) & 0xFFFF;
                vy = (vy << 1) & 0xFFFF;
            } while (ram[0x1C] != 0);
            ram[0x3E8 + x] = (byte)sx; ram[0x3F6 + x] = (byte)(sx >> 8);
            ram[0x404 + x] = (byte)sy; ram[0x412 + x] = (byte)(sy >> 8);
            ram[0x2C] = (byte)vx; ram[0x2D] = (byte)(vx >> 8);
            ram[0x2E] = (byte)vy; ram[0x2F] = (byte)(vy >> 8);
        }

        // $1D = low byte difference, $1C = 0, then three ASL A / ROR $1D / ROR $1C: the signed byte · 32.
        private static int Scaled(Span<byte> ram, int difference)
        {
            int v = ((sbyte)(byte)difference) * 32 & 0xFFFF;
            ram[0x1C] = (byte)v;
            ram[0x1D] = (byte)(v >> 8);
            return v;
        }

        private static void Subtract(Span<byte> ram, int lo, int hi, int value)
        {
            int r = ((ram[lo] | ram[hi] << 8) - value) & 0xFFFF;
            ram[lo] = (byte)r;
            ram[hi] = (byte)(r >> 8);
        }

        /// <summary>
        /// 06:97C6 with A = profile: the ball takes the carrier's planar velocity; its target X is the
        /// carrier's X plus 06:982F[4·A (+2 facing left)]; unless the low bytes of target and ball X are
        /// equal, the X velocity gets 06:9837[4·A (+2 when the ball is right of the target)].
        /// </summary>
        internal static void FollowCarrier(Span<byte> ram, int x, int profile, ClassicPrgRom rom)
        {
            ram[0x1C] = (byte)(profile << 2);
            int y = ram[0x4D6];
            ram[0x3E8 + x] = ram[0x3E8 + y];
            ram[0x3F6 + x] = ram[0x3F6 + y];
            ram[0x404 + x] = ram[0x404 + y];
            ram[0x412 + x] = ram[0x412 + y];
            int i = ram[0x1C];
            if (ram[0x4A3 + y] >= 0x80) i += 2;
            int target = ((ram[0x314 + y] | ram[0x327 + y] << 8) + Word(rom, 0x982F + i)) & 0xFFFF;
            ram[0x2C] = (byte)target;
            ram[0x2D] = (byte)(target >> 8);
            i = ram[0x1C];
            if (((target & 0xFF) - ram[0x314 + x]) == 0) return;               // BEQ after the low byte
            int diff = (target - (ram[0x314 + x] | ram[0x327 + x] << 8)) & 0xFFFF;
            if (diff >= 0x8000) i += 2;
            int vx = ((ram[0x3E8 + x] | ram[0x3F6 + x] << 8) + Word(rom, 0x9837 + i)) & 0xFFFF;
            ram[0x3E8 + x] = (byte)vx;
            ram[0x3F6 + x] = (byte)(vx >> 8);
        }

        private static int Word(ClassicPrgRom rom, int address) => Bank06(rom, address) | Bank06(rom, address + 1) << 8;

        private static byte Bank06(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));
}

    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R8D6A = Add(0x8D6A, ClassicBallCarry.RunHandler);
        private static readonly bool R8D43 = Add(0x8D43, ClassicBallCarry.RunHandler);
        private static readonly bool R90DA = Add(0x90DA, ClassicBallCarry.RunHandler);
        private static readonly bool R9147 = Add(0x9147, ClassicBallCarry.RunHandler);
        private static readonly bool R935A = Add(0x935A, ClassicBallCarry.RunHandler);
        private static readonly bool R938D = Add(0x938D, ClassicBallCarry.RunHandler);
        private static readonly bool R8D55 = Add(0x8D55, ClassicBallCarry.RunHandler);
    }
}
