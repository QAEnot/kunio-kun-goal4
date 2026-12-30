using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// far $0E = <c>02:B08B</c>, literal port: movement handlers of the score screens (and the
    /// results screen, $58 = 3), dispatched by movement $0459+X through 02:B09D. They are built
    /// from bank-06 routines reached through far stubs 02:AA34..AA5C (07:C344):
    /// $06 9B95 integrate, $07 9B34 vertical stop, $0A 9CE4 facing, $0B 9D19 angle,
    /// $09 9D29 flip, $26/$27/$28 = 99EB/9A7A/9B60 with the parameter in $0493.
    /// Own helpers: B282 (= 9927), B2BC (position limits by screen from 02:B333/B337),
    /// B33F (animation with the bank-02 scripts 02:B36B and end handler B24A), B24A (next
    /// movement from 02:B272, negative → $20/$21 by state bit 3), B2A8 (no planar velocity:
    /// B24A and the handler is aborted by PLA PLA).
    /// <see cref="Step"/> is the caller 06:BE42.
    /// Gameplay names (walking, jumping on the score screen) are working hypotheses.
    /// </summary>
    public static class ClassicScoreScreenMotion
    {
        private static readonly ClassicAnimationScript.EndHandler AnimationEnd = Next;

        /// <summary>
        /// far $10 = 02:B429: score-screen setup. Sprite banks $05B8..$05BB = $2C..$2F (the third from
        /// 02:B4FF by the team number), all 19 objects hidden (animation $7F), then objects X and X+2
        /// of the team with the possession flag (X = 0 when $052A bit 0, else 1): no target angle or
        /// action, $61+X and movement from 02:B525/B529 (movement $0C unless screen 3 or sub-screen
        /// 4), state, velocities, gravity and height cleared, face $055C+X from 02:B501, facing by
        /// team side, position from 02:B52D. Ends with 07:EE9A (CHR banks R2..R5; RAM effect: shadow $4E = 5).
        /// </summary>
        public static void Prepare(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            for (int i = 0; i < 4; i++) cpu.SpriteBank(i) = (byte)(0x2C + i);
            for (int i = 0x12; i >= 0; i--) cpu.Slot(i).Animation = 0x7F;
            int x = (cpu.Team(0).SideFlags & 0x01) != 0 ? 0 : 1;
            cpu.SpriteBank(2) = Bank02(rom, 0xB4FF + ((cpu.Team(x).Identity & 0x0F) != 0 ? 1 : 0));
            for (; x < 4; x += 2)
            {
                var actor = cpu.Slot(x);
                actor.NewAngle = actor.QueuedAction = 0xFF;
                actor.SpriteSet = Bank02(rom, 0xB525 + x);
                actor.Movement = Bank02(rom, 0xB529 + x);
                if (cpu.Screen != 0x03 && cpu.Subscreen != 0x04) actor.Movement = 0x0C;
                actor.StateFlags = 0;
                actor.VelocityXHigh = actor.VelocityXLow = actor.VelocityYHigh = actor.VelocityYLow = 0;
                actor.VelocityZHigh = actor.VelocityZLow = actor.GravityHigh = actor.GravityLow = 0;
                actor.XFraction = actor.YFraction = actor.ZFraction = actor.ZLow = actor.ZHigh = 0;
                int y = cpu.Team(x & 1).Identity & 0x0F;
                if (y == 0) y = (0x10 + cpu.Roster(x)) & 0xFF;
                actor.Face = Bank02(rom, 0xB501 + y);
                actor.Facing = (byte)(((x & 1) << 7) ^ 0x80);                    // TXA, ROR, ROR, AND, EOR
                actor.MovementAngle = (byte)(actor.Facing | 0x40);
                y = (x << 2) & 0xFF;
                actor.XLow = Bank02(rom, 0xB52D + y);
                actor.XHigh = Bank02(rom, 0xB52E + y);
                actor.YLow = Bank02(rom, 0xB52F + y);
                actor.YHigh = Bank02(rom, 0xB530 + y);
            }
            ClassicNmi.SpriteBanks(ram);                                       // EE9A: last MMC3 register select (CHR $5B8..$5BB)
        }

        /// <summary>
        /// 06:BE42, the score-screen object step: for objects 1 and 0 of a team with the possession
        /// flag ($052A+team bit 0) the camera object $03AD is set (sub-screen 5: the object, with
        /// $04D6 = other object while $05E2 &lt; $40, then object | $40; otherwise $80), then far $0F
        /// (pad router, X = object as pad), AA14, far $0E, AAC3 and EB8C. An object that walks off
        /// the screen (X high 0 with X low &lt; $80, or X high 2 with X low ≥ $80) starts the fade-out
        /// (D047, $05E8 = 0) once the fade-in has finished. After a finished fade-in: sound $3F every
        /// 64 steps, and every 8 steps one RNG call with sound $40 when its result is negative.
        /// </summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            for (int x = 1; x >= 0; x--)
            {
                if ((cpu.Team(x & 1).SideFlags & 0x01) == 0) continue;
                if (cpu.Subscreen != 0x05) cpu.CameraTarget = 0x80;
                else if (cpu.SceneTimer < 0x40) { cpu.CameraTarget = (byte)x; cpu.LastOwner = (byte)(x ^ 1); }
                else cpu.CameraTarget = (byte)(x | 0x40);
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x0F);
                ClassicScoreScreenInput.Route(ram, x, rom);
                ClassicActionTransition.ApplyPending(ram, x, rom, ballRules: true);   // AA14
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x0E);
                Run(ram, x, rom);
                ClassicActionTransition.UpdateState(ram, x, rom, ballRules: true);    // AAC3
                ClassicSpriteOrder.Append(ram, x, rom);
                int hi = cpu.Slot(x).XHigh, lo = cpu.Slot(x).XLow;
                bool off = (hi == 0 && lo < 0x80) || (hi == 2 && lo >= 0x80);
                if (off && cpu.FadeFlags >= 0x80)
                {
                    ClassicFade.StartOut(ram);                                        // D047
                    cpu.FootprintHigh(0) = 0;
                }
            }
            if (cpu.FadeFlags < 0x80) return;
            byte sound;
            if ((cpu.Frame & 0x3F) == 0) sound = 0x3F;
            else
            {
                if ((cpu.Frame & 0x07) != 0) return;
                if (NesRandom.Next(ram) < 0x80) return;                                // EE35, BPL
                sound = 0x40;
            }
            ClassicSoundEffects.Request(ram, sound, rom);
        }

        /// <summary>Far $0E with X = <paramref name="objectIndex"/>. The far-call wrapper's RAM effects are applied by the caller.</summary>
        public static void Run(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int x = objectIndex, raw = cpu.Slot(x).Movement, movement = raw & 0x7F;
            bool fresh = raw < 0x80;
            int y = (raw << 1) & 0xFF;
            cpu.Scratch[0x2C] = Bank02(rom, 0xB09D + y);
            cpu.Scratch[0x2D] = Bank02(rom, 0xB09E + y);
            switch (movement)
            {
                case 0x00: return;
                case 0x01: case 0x0C: Walk(ram, x, rom, fresh, 4); return;
                case 0x02: Walk(ram, x, rom, fresh, 3); return;
                case 0x03:
                    if (fresh) { Init(ram, x); Far(ram, rom, 0x07, x); }
                    WithParameter(ram, rom, 0x27, 2, x);                         // B29A
                    if (NoPlanarVelocity(ram, x)) { Next(ram, x, rom); return; }   // B2A8 PLA PLA
                    Tail(ram, x, rom);
                    return;
                case 0x04: case 0x05: case 0x0D:
                    if (fresh) { Init(ram, x); Far(ram, rom, 0x07, x); Far(ram, rom, 0x0A, x); }
                    WithParameter(ram, rom, 0x27, 3, x);
                    Tail(ram, x, rom);
                    return;
                case 0x06:
                    if (fresh) Init(ram, x);
                    Far(ram, rom, 0x0A, x);
                    Far(ram, rom, 0x0B, x);
                    WithParameter(ram, rom, 0x26, 3, x);                         // B293
                    Tail(ram, x, rom);
                    return;
                case 0x07: Turn(ram, x, rom, fresh); return;
                case 0x08:
                    if (fresh)
                    {
                        Init(ram, x);
                        cpu.Slot(x).MovementAngle = (byte)(cpu.Slot(x).Facing | 0x40);
                        Jump(ram, x, rom);
                    }
                    Air(ram, x, rom);
                    return;
                case 0x09: case 0x0A:
                    if (fresh)
                    {
                        Init(ram, x);
                        int angle = cpu.Slot(x).Facing | 0x40;
                        if (movement == 0x0A) angle ^= 0x80;
                        cpu.Slot(x).MovementAngle = (byte)angle;
                        WithParameter(ram, rom, 0x26, 3, x);                     // B1DE
                        Jump(ram, x, rom);
                    }
                    Air(ram, x, rom);
                    return;
                case 0x0B: case 0x0E:
                    if (fresh)
                    {
                        Init(ram, x);
                        int target = cpu.Slot(x).NewAngle;
                        bool stop = target != 0xFF && ((target ^ cpu.Slot(x).Facing) & 0x80) != 0;
                        if (!stop)
                        {
                            // B20F: Z velocity = -(Z velocity) - $0400
                            int z = cpu.Slot(x).VelocityZ;
                            z = (-z) & 0xFFFF;
                            int result = z - 0x0400;
                            cpu.Slot(x).VelocityZLow = (byte)result;
                            cpu.Slot(x).VelocityZHigh = (byte)(result >> 8);
                            stop = result < 0;
                        }
                        if (stop)
                        {
                            // B237
                            cpu.Slot(x).VelocityZHigh = cpu.Slot(x).VelocityZLow = 0;
                            cpu.Slot(x).Movement = 0x02;
                            Tail(ram, x, rom);
                            return;
                        }
                    }
                    Air(ram, x, rom);
                    return;
                default:
                    throw new NotSupportedException($"Score-screen movement ${movement:X2} is outside the 02:B09D table.");
            }
        }

        // B0BC/B0D9 -> B0C9
        private static void Walk(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, byte friction)
        {
            if (fresh) { Init(ram, x); Far(ram, rom, 0x07, x); }
            WithParameter(ram, rom, 0x27, friction, x);
            Tail(ram, x, rom);
        }

        // B11C
        private static void Turn(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh) { Init(ram, x); Far(ram, rom, 0x0A, x); }
            int angle;
            int target = cpu.Slot(x).NewAngle;
            if (target == 0xFF) angle = cpu.Slot(x).Facing | 0x40;
            else
            {
                int a = ((cpu.Slot(x).Facing & 0x80) | (target >> 1)) >> 4;           // ASL, ROR, 4 x LSR
                angle = Bank02(rom, 0xB164 + a);
            }
            cpu.Slot(x).MovementAngle = (byte)angle;
            if (((angle ^ cpu.Slot(x).Facing) & 0x80) != 0) { cpu.Slot(x).Movement = 0x03; return; }
            WithParameter(ram, rom, 0x26, 4, x);                                 // B159
            Far(ram, rom, 0x0A, x);
            Tail(ram, x, rom);
        }

        // B19A: jump sound and launch with profile $0A.
        private static void Jump(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicSoundEffects.Request(ram, 0x2B, rom);
            WithParameter(ram, rom, 0x28, 0x0A, x);                              // B2A1
        }

        // B1A4: flight; on landing the height is cleared, sound $2C and B24A.
        private static void Air(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            Tail(ram, x, rom);
            if (cpu.Slot(x).ZHigh < 0x80 && (cpu.Slot(x).ZHigh | cpu.Slot(x).ZLow) != 0) return;
            cpu.Slot(x).ZFraction = cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0;
            ClassicSoundEffects.Request(ram, 0x2C, rom);
            Next(ram, x, rom);
        }

        // B10F: integrate, animate, flip, limits.
        private static void Tail(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            Far(ram, rom, 0x06, x);
            Animate(ram, x, rom);
            Far(ram, rom, 0x09, x);
            Limit(ram, x, rom);
        }

        // B282
        private static void Init(Span<byte> ram, int x) => ClassicActionTransition.InitializeMovement(ram, x, ClassicImage.From(ram).Slot(x).Movement);

        // B2A8
        private static bool NoPlanarVelocity(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            return (cpu.Slot(x).VelocityX | cpu.Slot(x).VelocityY) == 0;
        }

        // B33F
        private static void Animate(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int y = cpu.Screen == 0x03 && cpu.CareerResult == 0x02 ? 2 : 0;
            cpu.Scratch[0x30] = Bank02(rom, 0xB36B + y);
            cpu.Scratch[0x31] = Bank02(rom, 0xB36C + y);
            cpu.Scratch[0x32] = Bank02(rom, 0xB36F);
            cpu.Scratch[0x33] = Bank02(rom, 0xB370);
            ClassicAnimationScript.Run(ram, x, cpu.Slot(x).Movement, rom, 2, AnimationEnd);
        }

        // B24A
        internal static void Next(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int next = Bank02(rom, 0xB272 + (cpu.Slot(x).Movement & 0x7F));
            if (next >= 0x80) next = (cpu.Slot(x).StateFlags & 0x08) != 0 ? 0x21 : 0x20;
            cpu.Slot(x).Movement = (byte)next;
            cpu.Slot(x).AnimationFrame = cpu.Slot(x).AnimationTimer = cpu.Slot(x).AnimationDirection = 0;
        }

        // B2BC: keeps the object inside 02:B333 (Y) and 02:B337 (X; second pair on screen 3).
        private static void Limit(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = cpu.Screen == 0x03 ? (byte)4 : (byte)0;
            int py = cpu.Slot(x).Y;
            int y = 0;
            bool clamp = ((py - Word(rom, 0xB333)) & 0x8000) != 0;
            if (!clamp)
            {
                y = 2;
                clamp = ((py - Word(rom, 0xB335)) & 0x8000) == 0;
            }
            if (clamp) { cpu.Slot(x).YLow = Bank02(rom, 0xB333 + y); cpu.Slot(x).YHigh = Bank02(rom, 0xB334 + y); }

            y = cpu.Scratch[0x1C];
            int px = cpu.Slot(x).X;
            clamp = ((px - Word(rom, 0xB337 + y)) & 0x8000) != 0;
            if (!clamp)
            {
                y += 2;
                if (((px - Word(rom, 0xB337 + y)) & 0x8000) != 0) return;
            }
            cpu.Slot(x).XLow = Bank02(rom, 0xB337 + y);
            cpu.Slot(x).XHigh = Bank02(rom, 0xB338 + y);
            if (cpu.Screen == 0x03) cpu.Slot(x).Facing = (byte)(cpu.Slot(x).XLow & 0x80);
        }

        /// <summary>STA $0493 / JSR far stub.</summary>
        internal static void WithParameter(Span<byte> ram, ClassicPrgRom rom, int id, byte parameter, int x)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Profile = parameter;
            Far(ram, rom, id, x);
        }

        /// <summary>02:AA34..AA5C: far call into bank 06.</summary>
        internal static void Far(Span<byte> ram, ClassicPrgRom rom, int id, int x)
        {
            var cpu = ClassicImage.From(ram);
            ClassicCpuSpace.FarCallEffects(ram, rom, id);
            switch (id)
            {
                case 0x06: ClassicMotionIntegrator.Integrate(ram, x); break;
                case 0x07: ClassicVerticalMotion.Stop(ram, x); break;
                case 0x08: ClassicBallMotion.Stop(ram, x); break;
                case 0x09: ClassicFieldMotion.FlipAnimation(ram, x); break;
                case 0x0A: ClassicPlanarMotion.UpdateFacing(ram, x); break;
                case 0x0B: ClassicPlanarMotion.UpdateAngle(ram, x); break;
                case 0x26: ClassicPlanarMotion.SetProfileVelocity(ram, x, cpu.Profile, rom); break;
                case 0x27: ClassicPlanarMotion.ApplyFriction(ram, x, cpu.Profile, rom); break;
                case 0x28: ClassicVerticalMotion.Launch(ram, x, cpu.Profile, rom); break;
                default: throw new NotSupportedException($"Far stub ${id:X2} is not used by far $0E/$2E.");
            }
        }

        private static int Word(ClassicPrgRom rom, int address) => Bank02(rom, address) | Bank02(rom, address + 1) << 8;

        private static byte Bank02(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(2, (ushort)address));
    }
}
