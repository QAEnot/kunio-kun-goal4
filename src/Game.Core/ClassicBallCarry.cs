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
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            byte movement = cpu.Slot(x).Movement;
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
                cpu.Slot(x).Animation = cpu.Slot(x).Facing;
                return;
            }
            if ((movement & 0x7F) != 3) throw new NotSupportedException("Only ball movements 02/03/09/0C/13/14/15 are implemented by this handler.");
            if (movement < 0x80) ClassicActionTransition.InitializeMovement(ram, x, movement);
            ClassicBallPass.UpdateSurface(ram, x, rom);
            ClassicBallPass.UpdateWetTimer(ram, x);
            cpu.SavedZLow = cpu.Slot(x).ZLow; cpu.SavedZHigh = cpu.Slot(x).ZHigh;
            AttachToOwner(ram, x, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x0C);
            cpu.Slot(x).VelocityZLow = cpu.Slot(x).VelocityZHigh = 0;
            if (cpu.Slot(x).ZHigh >= 0x80)
            {
                if (cpu.SavedZLow >= 0x80) { cpu.Slot(x).ZLow = cpu.SavedZLow; cpu.Slot(x).ZHigh = cpu.SavedZHigh; }
                else cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0;
            }
            cpu.Scratch[0x2C] = cpu.Scratch[0x2D] = 0;
            int owner = cpu.LastOwner;
            ClassicActionTransition.Validate(ram, owner);
            int ownerMovement = cpu.Slot(owner).Movement & 0x7F;
            if (cpu.Slot(owner).StateFlags < 0x80 && ownerMovement > 0x20 && ownerMovement != 0x2F && cpu.Slot(x).ZHigh < 0x80)
            {
                // Running dribble: a 0..3 pixel lead cycling with the frame counter, with a sound on 0.
                cpu.Scratch[0x2C] = (byte)((cpu.Frame & 7) >> 1);
                if (cpu.Scratch[0x2C] == 0) ClassicSoundEffects.Request(ram, 0x24, rom);
            }
            if (cpu.Slot(x).Facing >= 0x80 && cpu.Scratch[0x2C] != 0)
            {
                cpu.Scratch[0x2C] = (byte)((cpu.Scratch[0x2C] ^ 0xFF) + 1);
                cpu.Scratch[0x2D] = 0xFF;
            }
            int position = new ClassicFieldState(ram).Object(x).X + (cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8);
            new ClassicFieldEditor(ram).SetX(x, position);
            if (cpu.Slot(x).Surface != 2 && cpu.Slot(x).ZHigh >= 0x80)
                cpu.Slot(x).ZFraction = cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0;
            ClassicBallMotion.AnimateRoll(ram, x, rom);
        }

        /// <summary>
        /// 04:AF94: copy the owner's velocity, position and facing, then add the per-animation offset
        /// (mirrored for a left-facing owner through the original EOR/carry negation).
        /// </summary>
        public static void AttachToOwner(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, owner = cpu.LastOwner;
            ClassicActionTransition.Validate(ram, owner);
            int a = Bank04(ram, rom, 0xB07C + (cpu.Slot(owner).Movement & 0x7F));
            if (a >= 0x80)
            {
                int y = (a << 1) & 0xFF;
                cpu.Scratch[0x2C] = Bank04(ram, rom, 0xB0D8 + y);
                cpu.Scratch[0x2D] = Bank04(ram, rom, 0xB0D9 + y);
                a = Indirect(ram, rom, cpu.Slot(owner).AnimationDirection);
            }
            cpu.Scratch[0x1D] = (byte)a;
            AttachWithOffset(ram, x, owner, rom);
        }

        /// <summary>far $0D = 04:AF8D: <see cref="AttachToOwner"/> entered at AFB9 with the offset row $1D = 1.</summary>
        public static void AttachFixed(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int owner = cpu.LastOwner;
            ClassicActionTransition.Validate(ram, owner);
            cpu.Scratch[0x1D] = 1;
            AttachWithOffset(ram, objectIndex, owner, rom);
        }

        // AFB9
        private static void AttachWithOffset(Span<byte> ram, int x, int owner, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = cpu.Scratch[0x2F] = cpu.Scratch[0x31] = cpu.Scratch[0x33] = 0;
            // Source and destination can alias. Copy each column in AFB9 order.
            var source = cpu.Slot(owner);
            var ball = cpu.Slot(x);
            ball.VelocityXLow = source.VelocityXLow;
            ball.VelocityXHigh = source.VelocityXHigh;
            ball.VelocityYLow = source.VelocityYLow;
            ball.VelocityYHigh = source.VelocityYHigh;
            ball.VelocityZLow = source.VelocityZLow;
            ball.VelocityZHigh = source.VelocityZHigh;
            ball.XLow = source.XLow;
            ball.XHigh = source.XHigh;
            ball.YLow = source.YLow;
            ball.YHigh = source.YHigh;
            ball.ZLow = source.ZLow;
            ball.ZHigh = source.ZHigh;
            ball.Facing = source.Facing;
            if (cpu.Slot(x).Facing >= 0x80) cpu.Scratch[0x1C] = 0xFF;
            int table = (cpu.Scratch[0x1D] << 1) & 0xFF;
            cpu.Scratch[0x2C] = Bank04(ram, rom, 0xB0EF + table);
            cpu.Scratch[0x2D] = Bank04(ram, rom, 0xB0F0 + table);
            // B029: ASL then ADC without CLC, so bit 7 of the frame number enters as carry.
            int frame = cpu.Slot(owner).AnimationFrame;
            bool carry = (frame & 0x80) != 0;
            int index = ClassicCpuSpace.Adc((frame << 1) & 0xFF, frame, ref carry);

            carry = cpu.Scratch[0x1C] >= 0x80;
            int offset = Indirect(ram, rom, index);
            if (offset >= 0x80) cpu.Scratch[0x2F] = 0xFF;
            int lo = ClassicCpuSpace.Adc(offset ^ cpu.Scratch[0x1C], cpu.Slot(x).XLow, ref carry);
            cpu.Slot(x).XLow = (byte)lo;
            cpu.Slot(x).XHigh = (byte)ClassicCpuSpace.Adc(cpu.Scratch[0x2F] ^ cpu.Scratch[0x1C], cpu.Slot(x).XHigh, ref carry);

            AddSigned(ram, rom, (index + 1) & 0xFF, 0x31, ball.YWord);
            AddSigned(ram, rom, (index + 2) & 0xFF, 0x33, ball.ZWord);
        }

        /// <summary>06:9FE0: the owner lost the ball; choose the next ball request by height.</summary>
        public static void Release(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Ball.VelocityYHigh = cpu.Ball.VelocityYLow = 0;
            if (cpu.Ball.ZHigh >= 0x80) { cpu.Ball.QueuedAction = 1; return; }
            if ((cpu.Ball.ZHigh | cpu.Ball.ZLow) == 0) { cpu.Ball.QueuedAction = 7; return; }
            cpu.Ball.GravityHigh = 0; cpu.Ball.GravityLow = 0x80;
            cpu.Ball.QueuedAction = 6;
        }

        private static void AddSigned(Span<byte> ram, ClassicPrgRom rom, int y, int sign, ClassicWord coordinate)
        {
            var cpu = ClassicImage.From(ram);
            bool carry = false;
            int offset = Indirect(ram, rom, y);
            if (offset >= 0x80) cpu.Scratch[sign] = 0xFF;
            coordinate.Low = (byte)ClassicCpuSpace.Adc(offset, coordinate.Low, ref carry);
            coordinate.High = (byte)ClassicCpuSpace.Adc(cpu.Scratch[sign], coordinate.High, ref carry);
        }

        private static byte Indirect(Span<byte> ram, ClassicPrgRom rom, int y) =>
            ClassicCpuSpace.Read(ram, rom, ClassicImage.From(ram).ScratchWord(0x2C).Value + y, 4);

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
            var cpu = ClassicImage.From(ram);
            var field = new ClassicFieldState(ram);
            var edit = new ClassicFieldEditor(ram);
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                edit.SetVelocityZ(x, field.LastOwnerSlot.VelocityZ + 0x80);
                cpu.Slot(x).GravityLow = Bank06(rom, 0x94D7);                          // 94B2
                cpu.Slot(x).GravityHigh = Bank06(rom, 0x94D8);
                ClassicBallMotion.ResetPower(ram);                              // 9856
            }
            FollowCarrier(ram, x, 0, rom);                                      // 97C6
            ClassicMotionIntegrator.Integrate(ram, x);                          // 9B95
            var owner = field.LastOwnerSlot;
            edit.SetY(x, owner.Y + 1);
            int dz = (field.Object(x).Z - owner.Z) & 0xFFFF;
            if (dz >= 0x8000) edit.SetZ(x, owner.Z);
            else if (field.Object(x).Z < 0x8000) return;
            ClassicBallMotion.AnimateRoll(ram, x, rom);                         // 9642
            cpu.Slot(x).Movement = 3;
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
            var cpu = ClassicImage.From(ram);
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                cpu.Scratch[0x1E] = cpu.Slot(x).XLow; cpu.Scratch[0x1F] = cpu.Slot(x).XHigh;
                cpu.Scratch[0x20] = cpu.Slot(x).YLow; cpu.Scratch[0x21] = cpu.Slot(x).YHigh;
                cpu.Scratch[0x22] = cpu.Slot(x).ZLow; cpu.Scratch[0x23] = cpu.Slot(x).ZHigh;
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x0C);                 // C28F
                AttachToOwner(ram, x, rom);
                int v = Scaled(ram, cpu.Scratch[0x1E] - cpu.Slot(x).XLow);
                cpu.Slot(x).VelocityXWord.Add(-v);
                v = Scaled(ram, cpu.Scratch[0x20] - cpu.Slot(x).YLow);
                cpu.Slot(x).VelocityYWord.Add(-v);
                v = Scaled(ram, cpu.Scratch[0x22] - cpu.Slot(x).ZLow + 8);
                int z = (0x0400 - v) & 0xFFFF;
                cpu.Slot(x).VelocityZLow = (byte)z;
                cpu.Slot(x).VelocityZHigh = (byte)(z >> 8);
                cpu.Slot(x).GravityHigh = 0;
                cpu.Slot(x).GravityLow = 0x80;
                cpu.Slot(x).XLow = cpu.Scratch[0x1E]; cpu.Slot(x).XHigh = cpu.Scratch[0x1F];
                cpu.Slot(x).YLow = cpu.Scratch[0x20]; cpu.Slot(x).YHigh = cpu.Scratch[0x21];
                cpu.Slot(x).ZLow = cpu.Scratch[0x22]; cpu.Slot(x).ZHigh = cpu.Scratch[0x23];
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
            var cpu = ClassicImage.From(ram);
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                int y = cpu.LastOwner;
                cpu.Slot(x).Facing = cpu.Slot(y).Facing;
                cpu.Slot(x).NewAngle = cpu.Slot(y).MovementAngle;
                ClassicBallMotion.Stop(ram, x);
                AngleVelocity(ram, x, 2, rom);
                ClassicBallMotion.SetVerticalProfile(ram, x, 3, rom);
                ClassicBallMotion.PredictFlightTimer(ram, x);
            }
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            cpu.Slot(x).Movement = 6;
        }

        /// <summary>
        /// 06:938D, ball movement $15: on entry 9927, $0526 = 0 (A after 9927), vertical profile 5.
        /// Every step: 97C6 with A = 1, 9642, 9B95, Y = carrier Y + 1, contact search B1D3,
        /// $0526++ and movement 6 from 14 on; then the landing 8F97.
        /// </summary>
        private static void Juggle(Span<byte> ram, int x, byte movement, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                cpu.JuggleTimer = 0;
                ClassicBallMotion.SetVerticalProfile(ram, x, 5, rom);
            }
            FollowCarrier(ram, x, 1, rom);
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            var field = new ClassicFieldState(ram);
            int y = field.LastOwner;
            new ClassicFieldEditor(ram).SetY(x, field.LastOwnerSlot.Y + 1);
            ClassicBallCollision.FindContact(ram, x, rom);
            cpu.JuggleTimer++;
            if (cpu.JuggleTimer >= 0x0E)
            {
                // E32.l: settle at the feet for a pending kick. Preserve a new contact
                // on the expiry step and let normal carrier checks handle movement 3.
                if (ClassicStepState.CurrentSkills == null || !Flow.T358Skills.FinishingJuggle(ram, y))
                    cpu.Slot(x).Movement = 6;
                else if (cpu.Slot(x).Movement == 0x95 && cpu.LastOwner == y)
                    cpu.Slot(x).Movement = 3;
            }
            ClassicBallPass.Land(ram, x, rom);
        }

        /// <summary>
        /// 06:93D1 with A = factor: X/Y velocity = 06:9435[(new angle &amp; $F0) / 4] (X word, Y word)
        /// times (factor + factor / 2 + carry), by shift-and-add over the bits of that multiplier.
        /// </summary>
        internal static void AngleVelocity(Span<byte> ram, int x, int factor, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = (byte)(factor + (factor >> 1) + (factor & 1));
            int y = (cpu.Slot(x).NewAngle & 0xF0) >> 2;
            int vx = Word(rom, 0x9435 + y), vy = Word(rom, 0x9437 + y);
            int sx = 0, sy = 0;
            cpu.Slot(x).VelocityXLow = cpu.Slot(x).VelocityXHigh = cpu.Slot(x).VelocityYLow = cpu.Slot(x).VelocityYHigh = 0;
            do
            {
                bool bit = (cpu.Scratch[0x1C] & 1) != 0;
                cpu.Scratch[0x1C] >>= 1;
                if (bit) { sx = (sx + vx) & 0xFFFF; sy = (sy + vy) & 0xFFFF; }
                vx = (vx << 1) & 0xFFFF;
                vy = (vy << 1) & 0xFFFF;
            } while (cpu.Scratch[0x1C] != 0);
            new ClassicFieldEditor(ram).SetPlanarVelocity(x, (ushort)sx, (ushort)sy);
            cpu.Scratch[0x2C] = (byte)vx; cpu.Scratch[0x2D] = (byte)(vx >> 8);
            cpu.Scratch[0x2E] = (byte)vy; cpu.Scratch[0x2F] = (byte)(vy >> 8);
        }

        // $1D = low byte difference, $1C = 0, then three ASL A / ROR $1D / ROR $1C: the signed byte · 32.
        private static int Scaled(Span<byte> ram, int difference)
        {
            var cpu = ClassicImage.From(ram);
            int v = ((sbyte)(byte)difference) * 32 & 0xFFFF;
            cpu.Scratch[0x1C] = (byte)v;
            cpu.Scratch[0x1D] = (byte)(v >> 8);
            return v;
        }

        /// <summary>
        /// 06:97C6 with A = profile: the ball takes the carrier's planar velocity; its target X is the
        /// carrier's X plus 06:982F[4·A (+2 facing left)]; unless the low bytes of target and ball X are
        /// equal, the X velocity gets 06:9837[4·A (+2 when the ball is right of the target)].
        /// </summary>
        internal static void FollowCarrier(Span<byte> ram, int x, int profile, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = (byte)(profile << 2);
            var field = new ClassicFieldState(ram);
            var edit = new ClassicFieldEditor(ram);
            var owner = field.LastOwnerSlot;
            var ball = field.Object(x);
            edit.SetPlanarVelocity(x, owner.VelocityX, owner.VelocityY);
            int i = cpu.Scratch[0x1C];
            if (cpu.Slot(field.LastOwner).Facing >= 0x80) i += 2;
            int target = (owner.X + Word(rom, 0x982F + i)) & 0xFFFF;
            cpu.Scratch[0x2C] = (byte)target;
            cpu.Scratch[0x2D] = (byte)(target >> 8);
            i = cpu.Scratch[0x1C];
            if (((target & 0xFF) - cpu.Slot(x).XLow) == 0) return;               // BEQ after the low byte
            int diff = (target - ball.X) & 0xFFFF;
            if (diff >= 0x8000) i += 2;
            edit.SetVelocityX(x, ball.VelocityX + Word(rom, 0x9837 + i));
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
