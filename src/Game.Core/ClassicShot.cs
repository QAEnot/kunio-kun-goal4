using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Ball movement 05 (06:8EE9): a shot. An ordinary shot is super number 0 and takes the same
    /// path as a special shot. Bank-04 routines are reached through the 07:C344 far-call wrapper:
    /// $21 = 04:BA1B (choose super, add shot power), $22 = 04:BB1E (aim at the goal),
    /// $23 = 04:BBEC (super physics), $20 = 04:BDE3 (shot animation script), $24 = 04:BCE3 (next super).
    /// Bank-06 helpers: 96DA (steer by owner input), A187 (speed clamp).
    /// </summary>
    public static class ClassicShot
    {
        private static readonly ClassicAnimationScript.EndHandler AnimationEnd = NextSuper;

        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            byte movement = cpu.Slot(x).Movement;
            if ((movement & 0x7F) != 5) throw new NotSupportedException("Only ball movement 05 is implemented by this handler.");
            if (movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, movement);
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x21); ChooseSuper(ram, x, rom);
                if ((cpu.MatchFlags & 0x40) == 0)
                    ClassicStepState.Current?.Facts?.Add(new MatchFact(MatchAction.Shot, new ClassicFieldState(ram).LastOwner, cpu.SpecialShot));
            }
            if (cpu.SpecialShot < 0x80)
            {
                cpu.SpecialShot |= 0x80;
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x22); Aim(ram, x, rom);
                ClassicBallMotion.Stop(ram, x);
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x23); SuperPhysics(ram, x, rom);
                ClassicBallMotion.PredictFlightTimer(ram, x);
            }
            if ((cpu.MatchFlags & 0x40) != 0) ClassicBallMotion.ResetPower(ram);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x20); Animate(ram, x, rom);
            ClassicFieldMotion.FlipAnimation(ram, x);
            Steer(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicBallMotion.DecayPower(ram);
            if (cpu.ShotPhase != 3 && !(Shots.SuperTable.Current(cpu.SpecialShot) is { Unclamped: true })) ClampSpeed(ram, x, rom);   // E27.f
            ClassicBallCollision.FindContact(ram, x, rom);
            if (cpu.Ball.ActionTimer == 0 && !(ClassicStepState.CurrentPasses?.KeepsShot(ram) ?? false))   // E17.c: T358's 3D:7000
            {
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x24); NextSuper(ram, x, rom);
                if ((cpu.Ball.Health | cpu.ShotPhase) == 0 && cpu.Slot(x).Movement >= 0x80)
                {
                    cpu.Slot(x).Movement = 6;
                    ClassicBallPass.Land(ram, x, rom);
                    return;
                }
            }
            ClassicBallPass.UpdateSurface(ram, x, rom);
            if (cpu.Slot(x).ZHigh < 0x80) return;
            cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0;
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x24); NextSuper(ram, x, rom);
            ClassicSoundEffects.Request(ram, 0x3E, rom);
            if (cpu.Slot(x).Surface >= 2 && cpu.SpecialShot == 3) { cpu.ShotPhase = 4; cpu.SpecialShot = 0x10; }
        }

        /// <summary>04:BA1B: copy the owner's facing, find the field zone and height class, select the super and add power.</summary>
        public static void ChooseSuper(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, owner = Owner(ram);
            Flow.T358Supers? supers = ClassicStepState.CurrentSupers;
            bool hack = supers != null;
            cpu.Slot(x).Facing = supers?.Facing(ram, owner) ?? cpu.Slot(owner).Facing;   // E23.b: T358's $6750
            cpu.Slot(x).NewAngle = cpu.Slot(owner).NewAngle;
            cpu.ShotPhase = cpu.SpecialShot = cpu.RedShot = 0;
            ClassicStepState.CurrentPasses?.Reset();                                // E17.c: the hack's 3D:6439 also clears $078F here
            cpu.Scratch[0x2C] = cpu.Slot(x).XLow; cpu.Scratch[0x2D] = cpu.Slot(x).XHigh;
            if (cpu.Slot(x).Facing >= 0x80)
            {
                bool c = false;
                cpu.Scratch[0x2C] = (byte)ClassicCpuSpace.Sbc(0, cpu.Scratch[0x2C], ref c);
                cpu.Scratch[0x2D] = (byte)ClassicCpuSpace.Sbc(4, cpu.Scratch[0x2D], ref c);
            }
            int y = 0;
            while (true)
            {
                int bound = hack ? Flow.T358Supers.Zone(y >> 1) : B4(ram, rom, 0xBB0E + y) | B4(ram, rom, 0xBB0F + y) << 8;   // E23.b: T358's $BB0E
                if ((cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8) < bound) break;
                y += 2;
                if (y >= 6) break;
            }
            cpu.Scratch[0x1C] = (byte)y;
            supers?.CloseWindow(ram);                            // E23.b: T358's $7160
            if (cpu.Slot(x).ZHigh == 0)
            {
                int m = cpu.Slot(owner).Movement & 0x7F;
                bool high = m == 0x33 || m == 0x37;
                int difficulty = DifficultyIndex(ram, owner);
                byte threshold = B4(ram, rom, (high ? 0xBDD7 : 0xBDDD) + difficulty);
                if (hack && high) threshold = Flow.T358Supers.HighThreshold(difficulty, threshold);   // E23.b: T358's $BDD7
                bool reached = cpu.Slot(x).ZLow >= threshold;
                if (reached)
                {
                    if (high) cpu.Scratch[0x1C]++;
                    int a = B4(ram, rom, 0xBB16 + cpu.Scratch[0x1C]);
                    if (a >= 0x80)
                    {
                        int shooter = new ClassicFieldState(ram).LastOwner;
                        a = new Flow.ClassicTeamState(ram, shooter & 1).EngineTeam;
                        if (a == 0)
                        {
                            bool c = false;
                            a = ClassicCpuSpace.Adc(0x10, cpu.Roster(shooter), ref c);
                        }
                        a = (a << 1) & 0xFF;
                        cpu.Scratch[0x1C] = (byte)a;
                        if (TeamRecord.Current(shooter & 1) is { } record)        // E7.i: the character's super of the side's team
                        {
                            AddPower(ram, record.SuperPower(cpu.Roster(shooter)));
                            a = record.MatchSuperId(cpu.Roster(shooter));                  // E27.f: a custom super's first id
                        }
                        else
                        {
                            AddPower(ram, B4(ram, rom, 0xBD13 + a));
                            a = B4(ram, rom, 0xBD12 + a);
                        }
                    }
                    cpu.SpecialShot = (byte)a;
                    if (a == 0x1E) cpu.ElectricTimer = 0x7F;
                }
            }
            owner = Owner(ram);
            AddPower(ram, cpu.Slot(owner).Health);
            int ownerMovement = cpu.Slot(owner).Movement & 0x7F;
            if ((cpu.Slot(owner).StateFlags & 1) != 0 || ownerMovement == 0x43 || ownerMovement == 0x47) AddPower(ram, 0x28);
            if (cpu.SpecialShot < 3) AddPower(ram, B4(ram, rom, 0xBD0F + cpu.SpecialShot));
        }

        /// <summary>04:BB1E: goal target from field side, transparency flag, owner Y band and angle; then 07:F691.</summary>
        public static void Aim(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            int y = cpu.Slot(x).Facing >= 0x80 ? 4 : 0;
            if (cpu.Transparent < 0x80) y += 2;
            cpu.Scratch[0x2E] = cpu.ShotXLow = B4(ram, rom, 0xBBC0 + y);
            cpu.Scratch[0x2F] = cpu.ShotXHigh = B4(ram, rom, 0xBBC1 + y);
            y = 0;
            var ball = new ClassicFieldState(ram).Object(x);
            for (int guard = 0; ; guard++)
            {
                if (guard >= 128) throw new NotSupportedException("Shot Y-band search did not terminate.");
                int band = B4(ram, rom, 0xBBBA + y) | B4(ram, rom, 0xBBBB + y) << 8;
                if (band >= ball.Y) break;
                y = (y + 2) & 0xFF;
            }
            cpu.Scratch[0x2C] = B4(ram, rom, 0xBBC8 + y);
            cpu.Scratch[0x2D] = B4(ram, rom, 0xBBC9 + y);
            if ((cpu.SpecialShot & 0x7F) != 0) y = 8;
            else
            {
                int a = cpu.Slot(x).NewAngle;
                if (a == 0xFF) { a = cpu.Slot(x).Facing | 0x40; cpu.Slot(x).NewAngle = (byte)a; }
                y = (a & 0xC0) >> 5;
            }
            cpu.Scratch[0x30] = cpu.ShotYLow = Pointer(ram, rom, 0x2C, y);
            y = (y + 1) & 0xFF;
            cpu.Scratch[0x31] = cpu.ShotYHigh = Pointer(ram, rom, 0x2C, y);
            if (cpu.Scratch[0x31] >= 0x80)
            {
                cpu.Scratch[0x30] = cpu.ShotYLow = cpu.Slot(x).YLow;
                cpu.Scratch[0x31] = cpu.ShotYHigh = cpu.Slot(x).YHigh;
                cpu.Scratch[0x2E] = cpu.ShotXLow = 0;
                if (cpu.Scratch[0x2F] != 0) cpu.Scratch[0x2F] = cpu.ShotXHigh = 4;
            }
            if (Shots.SuperTable.Current(cpu.SpecialShot) is { } custom && (custom.AimX | custom.AimY) != 0)
            {
                // E27.f: a custom phase's aim point is offset from the goal target ($051B-$051E keep the goal's).
                int ax = cpu.Slot(x).Facing >= 0x80 ? -custom.AimX : custom.AimX;
                int tx = ((cpu.Scratch[0x2E] | cpu.Scratch[0x2F] << 8) + ax) & 0xFFFF, ty = ((cpu.Scratch[0x30] | cpu.Scratch[0x31] << 8) + custom.AimY) & 0xFFFF;
                cpu.Scratch[0x2E] = (byte)tx; cpu.Scratch[0x2F] = (byte)(tx >> 8); cpu.Scratch[0x30] = (byte)ty; cpu.Scratch[0x31] = (byte)(ty >> 8);
            }
            cpu.Slot(x).NewAngle = ClassicTargetGeometry.DirectionToPoint(ram, x, (byte)y, rom);
        }

        /// <summary>04:BBEC: super subtype, optional planar scaling (06:9867), vertical speed, timer and gravity.</summary>
        public static void SuperPhysics(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            Shots.SuperTable.Row? custom = Shots.SuperTable.Current(cpu.SpecialShot);                // E27.f: a custom phase's own bytes
            cpu.ShotPhase = custom?.Subtype ?? (ClassicStepState.CurrentSupers != null && Flow.T358Supers.Link(cpu.SpecialShot & 0x7F, out _, out byte subtype)
                ? subtype : B4(ram, rom, 0xBD69 + ((cpu.SpecialShot << 1) & 0xFF)));                 // E23.b: T358's 08:$8401
            int y = (cpu.ShotPhase << 1) & 0xFF;
            int factor = custom?.Speed ?? B4(ram, rom, 0xBD4A + y);
            if (factor != 0)
            {
                cpu.Scratch[0x2D] = (byte)factor; cpu.Scratch[0x2C] = 0;
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x25);
                ClassicBallMotion.ScalePlanarVelocity(ram, x);
            }
            y = (cpu.ShotPhase << 1) & 0xFF;
            cpu.Slot(x).VelocityZHigh = custom?.Lift ?? B4(ram, rom, 0xBD4B + y);
            cpu.Slot(x).VelocityZLow = 0;
            int timer = custom?.Timer ?? B4(ram, rom, 0xBD5E + cpu.ShotPhase);
            if (timer >= 0x80) { DistanceTimer(ram, x, rom); timer = cpu.Scratch[0x2C]; }
            cpu.Ball.ActionTimer = (byte)timer;
            cpu.Slot(x).GravityHigh = 0; cpu.Slot(x).GravityLow = custom?.Gravity ?? (byte)0x80;
            if (cpu.RedShot < 0x80)
            {
                cpu.RedShot--;
                int m = cpu.SpecialShot & 0x7F;
                int sound = m == 0 ? 0 : m < 4 ? 1 : 2;
                ClassicSoundEffects.Request(ram, custom != null && custom.StartSound != 0 ? custom.StartSound : B4(ram, rom, 0xBC5F + sound), rom);
                ClassicCpuSpace.FarCallEffects(ram, rom, 6); ClassicMotionIntegrator.Integrate(ram, x);
                ClassicCpuSpace.FarCallEffects(ram, rom, 6); ClassicMotionIntegrator.Integrate(ram, x);
            }
            if (cpu.Slot(x).ZHigh >= 0x80) { cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0; return; }
            if (cpu.ShotPhase != 0) return;
            if (cpu.Slot(x).ZLow < 8) cpu.Slot(x).ZLow = 8;
        }

        /// <summary>04:BCE3: follow the super chain (tbl_BD68); zero ends the super and clears shot power.</summary>
        public static void NextSuper(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            byte link = 0;
            Shots.SuperTable.Row? custom = Shots.SuperTable.Current(cpu.SpecialShot);
            bool hack = custom == null && ClassicStepState.CurrentSupers != null && Flow.T358Supers.Link(cpu.SpecialShot & 0x7F, out link, out _);
            int a = custom?.Next ?? (hack ? link : B4(ram, rom, 0xBD68 + ((cpu.SpecialShot << 1) & 0xFF)));    // E23.b: T358's 08:$8400; E27.f
            if (a == 0) { cpu.ShotPhase = 0; cpu.Ball.Health = 0; return; }
            if (a >= 0x80)
            {
                if (cpu.Slot(x).ZLow != 0 && cpu.Ball.ActionTimer == 0) return;
                a &= 0x7F;
                // $FF in T358 ($2C, $30) would go on to $7F, whose row is code bytes: the remake holds the super (T358-SUPERS.md).
                if (hack && a == 0x7F) return;
            }
            cpu.SpecialShot = (byte)a;
            cpu.Slot(x).AnimationTimer = cpu.Slot(x).AnimationFrame = 0;
        }

        /// <summary>04:BDE3 -> 07:CEBD with the shot script table and BCE3 as the end handler.</summary>
        public static void Animate(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            int scripts = B4(ram, rom, 0xBE08) | B4(ram, rom, 0xBE09) << 8;
            int end = B4(ram, rom, 0xBE0A) | B4(ram, rom, 0xBE0B) << 8;
            if (end != 0xBCE3) throw new NotSupportedException("Shot script end handler differs from 04:BCE3.");
            cpu.Scratch[0x30] = (byte)scripts; cpu.Scratch[0x31] = (byte)(scripts >> 8);
            cpu.Scratch[0x32] = (byte)end; cpu.Scratch[0x33] = (byte)(end >> 8);
            if ((cpu.MatchFlags & 0x40) == 0 && Shots.SuperTable.Current(cpu.SpecialShot) is { } custom)
            {
                ClassicAnimationScript.Run(ram, x, custom.Script, rom, AnimationEnd);           // E27.f: the phase's frame steps
                return;
            }
            byte index = (cpu.MatchFlags & 0x40) != 0 ? (byte)0 : ClassicStepState.CurrentSupers != null ? Flow.T358Supers.Script(cpu.SpecialShot) : cpu.SpecialShot;
            int id = index & 0x7F;
            int duration = ClassicStepState.CurrentSupers == null ? 0 : Flow.T358Supers.ChangedDuration(id);
            if (duration == 0)
            {
                ClassicAnimationScript.Run(ram, x, index, rom, 4, AnimationEnd);
                return;
            }

            // 1C:8068 counts through one-tick frames, then $808F chains and holds the last
            // picture for one tick. Only the fallback OAM byte comes from the original.
            int entry = scripts + id * 2;
            int pointer = B4(ram, rom, entry) | B4(ram, rom, entry + 1) << 8;
            int tick = cpu.Slot(x).AnimationFrame + (cpu.Slot(x).AnimationTimer == 0 ? 0 : 1);
            if (tick >= duration)
            {
                tick = duration - 1;
                cpu.Scratch[0x44] = (byte)(duration * 2);
                NextSuper(ram, x, rom);
            }
            else
            {
                cpu.Slot(x).AnimationFrame = (byte)tick;
                cpu.Slot(x).AnimationTimer = 1;
            }
            cpu.Slot(x).Animation = B4(ram, rom, pointer + 2 * Flow.T358Supers.FallbackFrame(id, tick) + 1);
        }

        /// <summary>06:96DA: while no super is active, a human owner's held direction bends the shot vertically.</summary>
        public static void Steer(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            if (cpu.ShotPhase != 0) return;
            int x = objectIndex, owner = Owner(ram);
            if (cpu.Slot(owner).Control >= 0x80) return;
            int angle = cpu.Slot(owner).NewAngle;
            if (angle == 0xFF) return;
            if (ClassicStepState.CurrentPasses is { } passes && passes.Curls(ram, x))
            {
                passes.Curl(ram, owner);                                          // E17.c: T358's held-pass shot (3D:6B2F)
                return;
            }

            int y = (angle >> 4) & 0xFE;
            if (((ClassicCpuSpace.Bank06(rom, 0x9720 + y) ^ cpu.Slot(x).VelocityYHigh) & 0x80) == 0)
            {
                int v = cpu.Slot(x).VelocityYHigh;
                if (v >= 0x80) v = ((v ^ 0xFF) + 1) & 0xFF;
                if (v >= 4) return;
            }
            int vy = new ClassicFieldState(ram).Object(x).VelocityY +
                     (ClassicCpuSpace.Bank06(rom, 0x971F + y) | ClassicCpuSpace.Bank06(rom, 0x9720 + y) << 8);
            new ClassicFieldEditor(ram).SetVelocityY(x, vy);
        }

        /// <summary>06:A187: clamp planar speed high bytes to the per-class maxima (ball class for X &gt;= $0C).</summary>
        public static void ClampSpeed(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            int y = x >= 0x0C ? 4 : 0;
            cpu.Scratch[0x1D] = (byte)y;
            Clamp(rom, cpu.Slot(x).VelocityXWord, 0xA1D8 + y);
            Clamp(rom, cpu.Slot(x).VelocityYWord, 0xA1E0 + cpu.Scratch[0x1D]);
        }

        private static void Clamp(ClassicPrgRom rom, ClassicWord velocity, int table)
        {
            int v = velocity.High;
            if (v >= 0x80) v = ((v ^ 0xFF) + 1) & 0xFF;
            if (v < ClassicCpuSpace.Bank06(rom, table + 1)) return;
            if (velocity.High >= 0x80) table += 2;
            velocity.Low = ClassicCpuSpace.Bank06(rom, table);
            velocity.High = ClassicCpuSpace.Bank06(rom, table + 1);
        }

        /// <summary>04:BC7F: timer from the distance to a fixed X ahead of the shooter's side, /8.</summary>
        private static void DistanceTimer(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int offset = B4(ram, rom, 0xBC7D) | B4(ram, rom, 0xBC7E) << 8;
            if (cpu.Slot(x).Facing >= 0x80) offset = (-offset) & 0xFFFF;
            offset = (offset + 0x200) & 0xFFFF;
            int d = (new ClassicFieldState(ram).Object(x).X - offset) & 0xFFFF;
            if ((((d >> 8) ^ cpu.Slot(x).Facing) & 0x80) == 0) d = 0;
            if (d >= 0x8000) d = (-d) & 0xFFFF;
            d >>= 3;
            cpu.Scratch[0x2C] = (byte)d; cpu.Scratch[0x2D] = (byte)(d >> 8);
        }

        /// <summary>04:BDC0: difficulty column, +3 for a computer-controlled owner.</summary>
        private static int DifficultyIndex(Span<byte> ram, int owner)
        {
            var cpu = ClassicImage.From(ram);
            return (cpu.Mode & 3) + (cpu.Slot(owner).Control >= 0x80 ? 3 : 0);
        }

        /// <summary>04:BB02: saturating add to shot power $04F0.</summary>
        private static void AddPower(Span<byte> ram, int amount)
        {
            var cpu = ClassicImage.From(ram);
            int power = cpu.Ball.Health + amount;
            cpu.Ball.Health = (byte)(power > 0xFF ? 0xFF : power);
        }

        private static int Owner(Span<byte> ram)
        {
            int owner = new ClassicFieldState(ram).LastOwner;
            if (owner > 12) throw new NotSupportedException("Ball owner index is outside the object table.");
            return owner;
        }

        private static byte Pointer(Span<byte> ram, ClassicPrgRom rom, int zp, int y) =>
            ClassicCpuSpace.Read(ram, rom, ClassicImage.From(ram).ScratchWord(zp).Value + y, 4);

        private static byte B4(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicCpuSpace.Read(ram, rom, address, 4);
    }

    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R8EE9 = Add(0x8EE9, ClassicShot.RunHandler);
    }
}
