using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Literal movement handlers 06:837D ($11), 06:84F5 ($22) and 06:84E8 ($19), 06:8721 ($30), 06:87C2 ($52)
    /// and 06:8A05 ($3B, $42); 06:84A8 ($28, $29) on the 84F5 tail 8521; 06:8709 ($45) and 06:86EA ($53) on the 8721 tail 8748; 06:8A96 ($3E, $3F) on 8A1F; 06:8ABE ($40) on 8750; 06:853D ($23) on 8521; 06:8A58 ($58) and 06:8A40 ($5B) on 8A1F; 06:899A ($37, $38) and 06:89C3 ($39, $3A) on 8750; the launches 88A7/88C5/890F/8930/8943/8959 on 8750; 06:8AC9 ($54), 06:8ADF ($5C), 06:8AE6 ($41), 06:88E1 ($31) on the
    /// 8A05 tail 8A1F; 06:87FC ($3C) and 06:8835 ($5A) on the flight tail 8750; with helpers:
    /// <list type="bullet">
    /// <item><c>A03F</c> (skill check): bit Y of $04F1+X (or, for Y = 2, the wind level and state
    /// bit 3) selects one of seven checks 06:A083..A109 through 07:EC8F; a match replaces the
    /// movement and aborts the calling handler (PLA PLA).</item>
    /// <item><c>8C8B</c>: state bit 0 replaces the movement with $43 and aborts the handler.</item>
    /// <item><c>A133</c>: adds 06:A167[new angle / 32] to X/Y velocity.</item>
    /// <item>shared ends <c>8750</c>/<c>8768</c>: integrator, landing on a teammate (9EBF) or
    /// contact (9D65), and the landing check that ends the movement through 8B6C.</item>
    /// </list>
    /// Gameplay names (jumps, headers, skills) are not established.
    /// </summary>
    public static class ClassicAirMovement
    {

        public static bool Handles(int movement) =>
            movement == 0x11 || movement == 0x0E || movement == 0x3D || movement == 0x59 || movement == 0x22 || movement == 0x30 || movement == 0x3B || movement == 0x42 || movement == 0x52 ||
            movement == 0x54 || movement == 0x5C || movement == 0x41 || movement == 0x31 ||
            movement == 0x3C || movement == 0x5A || movement == 0x28 || movement == 0x29 || movement == 0x45 || movement == 0x53 || movement == 0x3E || movement == 0x3F || movement == 0x40 || movement == 0x23 || movement == 0x19 || movement == 0x58 || movement == 0x5B ||
            movement == 0x37 || movement == 0x38 || movement == 0x39 || movement == 0x3A ||
            movement == 0x32 || movement == 0x46 || movement == 0x35 || movement == 0x36 || movement == 0x33 || movement == 0x34 || movement == 0x4A || movement == 0x51 || movement == 0x48 || movement == 0x4C || movement == 0x4E || movement == 0x50;

        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, raw = cpu.Slot(x).Movement, movement = raw & 0x7F;
            if (!Handles(movement)) throw new NotSupportedException($"Movement handler ${movement:X2} is not ported.");
            byte dispatchY = unchecked((byte)(raw << 1));
            bool fresh = raw < 0x80;
            switch (movement)
            {
                case 0x11: case 0x0E: Handler11(ram, x, rom, fresh); break;
                case 0x22: case 0x19: Handler22(ram, x, rom, fresh, raw); break;
                case 0x30: Handler30(ram, x, rom, fresh, raw, dispatchY); break;
                case 0x52: Handler52(ram, x, rom, fresh, raw); break;
                case 0x3B: case 0x42: Handler3B(ram, x, rom, fresh, raw); break;
                case 0x54: Handler54(ram, x, rom, fresh, raw); break;
                case 0x5C: case 0x41: Handler5C41(ram, x, rom, fresh, raw, movement); break;
                case 0x31: Handler31(ram, x, rom, fresh, raw); break;
                case 0x3C: case 0x59: case 0x5A: case 0x3D: Handler3C5A(ram, x, rom, fresh, raw, movement); break;
                case 0x28: case 0x29: Handler2829(ram, x, rom, fresh, dispatchY); break;
                case 0x45: case 0x53: Handler4553(ram, x, rom, fresh, movement, dispatchY); break;
                case 0x3E: case 0x3F: Handler3E3F(ram, x, rom, fresh, dispatchY); break;
                case 0x23: Handler23(ram, x, rom, fresh, raw); break;
                case 0x58: Handler58(ram, x, rom, fresh, raw); break;
                case 0x5B:
                    bool hack5B = ClassicStepState.CurrentSkills != null;
                    if (hack5B)
                    {
                        ClassicPlayerContact.LandOnTeammate(ram, x, rom);         // E32.d: T358 8A40 JSR $9EBF every frame,
                        raw = cpu.Slot(x).Movement;                                  // then 8A43 reads the movement again
                        fresh = raw < 0x80;
                    }
                    if (fresh)                                                   // 8A40
                    {
                        ClassicActionTransition.InitializeMovement(ram, x, (byte)raw);
                        if (!hack5B) ClassicPlayerBallAction.SetTeamFacing(ram, x, rom);   // T358: no A00C
                        ClassicSoundEffects.Request(ram, 0x38, rom);
                        ClassicVerticalMotion.Launch(ram, x, 4, rom);
                    }
                    Tail8A1F(ram, x, rom);
                    break;
                case 0x37: case 0x38: case 0x39: case 0x3A: Handler3739(ram, x, rom, fresh, movement); break;
                case 0x32: case 0x46: case 0x35: case 0x36: case 0x33: case 0x34:
                case 0x4A: case 0x51: case 0x48: case 0x4C: case 0x4E: case 0x50:
                    LaunchHandler(ram, x, rom, fresh, raw, movement); break;
                case 0x40:
                    if (fresh) ClassicActionTransition.InitializeMovement(ram, x, (byte)raw);   // 8ABE
                    Flight(ram, x, rom);
                    break;
            }
        }

        // 837D -> 810F (A = 3) and the 80FA tail.
        private static void Handler11(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicVerticalMotion.Stop(ram, x);
            }
            ClassicPlanarMotion.ApplyFriction(ram, x, 3, rom);
            ClassicTerrain.UpdateSurface(ram, x, rom);
            ClassicFieldMotion.PrepareHeight(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicFieldMotion.AttachHeight(ram, x, rom);
            ClassicTerrain.Land(ram, x, rom);
            ClassicFieldMotion.FindBounds(ram, x, rom);
            ClassicFieldMotion.ApplyBounds(ram, x);
            ClassicPlayerAnimation.AdvanceAny(ram, x, rom);
            ClassicFieldMotion.FlipAnimation(ram, x);
        }

        // 84F5 ($22); 84E8 ($19) enters at 84FD's skill check with Y = 1 and without 8C8B.
        private static void Handler22(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int raw)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                bool is19 = (raw & 0x7F) == 0x19;
                if (!is19 && Grounded(ram, x)) return;                   // 8C8B
                if (Skill(ram, x, raw, is19 ? 1 : 4, rom)) return;
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Scratch[0x1C]);
                ClassicSoundEffects.Request(ram, 0x3B, rom);
                if (cpu.Slot(x).NewAngle != 0xFF)
                {
                    ClassicPlanarMotion.UpdateFacing(ram, x);
                    ClassicPlanarMotion.UpdateAngle(ram, x);
                    ClassicPlanarMotion.SetProfileVelocity(ram, x, 4, rom);
                }
            }
            // 851C
            ClassicPlanarMotion.ApplyFriction(ram, x, 1, rom);
            Tail8521(ram, x, rom);
        }

        // Launches on the 8750 flight tail:
        // 88A7 ($32, $46): skill Y = 2, 9927, A1E9, A00C, 9CC9, launch 1; no A133.
        // 88C5 ($35, $36): 9927, 9CE4, 8C47, launch 1, 8C32.
        // 890F ($33, $34): skill Y = 2, 9927, A1E9, A00C, launch 1, 8C32.
        // 8930 ($4A, $51): 9927, launch 0. 8943 ($48, $4C): 9927, A00C, launch 3. 8959 ($4E, $50): 9927, launch 3.
        private static void LaunchHandler(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int raw, int movement)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                byte a = (byte)raw;
                if (movement == 0x32 || movement == 0x46 || movement == 0x33 || movement == 0x34)
                {
                    if (Skill(ram, x, raw, 2, rom)) return;
                    a = cpu.Scratch[0x1C];
                }
                ClassicActionTransition.InitializeMovement(ram, x, a);
                switch (movement)
                {
                    case 0x32: case 0x46:
                        if (cpu.Slot(x).VelocityZHigh == 0) cpu.Slot(x).StateFlags |= 0x02;       // A1E9
                        ClassicPlayerBallAction.SetTeamFacing(ram, x, rom);
                        ClassicBallMotion.Stop(ram, x);                         // 9CC9
                        ClassicVerticalMotion.Launch(ram, x, 1, rom);
                        break;
                    case 0x35: case 0x36:
                        ClassicPlanarMotion.UpdateFacing(ram, x);
                        ClassicPlayerBallAction.SetCommandFacing(ram, x);
                        ClassicVerticalMotion.Launch(ram, x, 1, rom);
                        cpu.Slot(x).VelocityXWord.HalveSigned();
                        cpu.Slot(x).VelocityYWord.HalveSigned();
                        break;
                    case 0x33: case 0x34:
                        if (cpu.Slot(x).VelocityZHigh == 0) cpu.Slot(x).StateFlags |= 0x02;
                        ClassicPlayerBallAction.SetTeamFacing(ram, x, rom);
                        ClassicVerticalMotion.Launch(ram, x, 1, rom);
                        cpu.Slot(x).VelocityXWord.HalveSigned();
                        cpu.Slot(x).VelocityYWord.HalveSigned();
                        break;
                    case 0x4A: case 0x51:
                        ClassicVerticalMotion.Launch(ram, x, 0, rom);
                        break;
                    case 0x48: case 0x4C:
                        ClassicPlayerBallAction.SetTeamFacing(ram, x, rom);
                        ClassicVerticalMotion.Launch(ram, x, 3, rom);
                        break;
                    default:
                        ClassicVerticalMotion.Launch(ram, x, 3, rom);
                        break;
                }
            }
            if (movement != 0x32 && movement != 0x46) AngleBoost(ram, x, rom);
            Flight(ram, x, rom);
        }

        // 899A ($37, $38): 9927, A1E9 (state bit 1 when the Z velocity high byte is 0), A00C team facing,
        // launch 1, 8C32 (halve X and Y velocity), ball Z velocity = the player's; then A133 and 8750.
        // 89C3 ($39, $3A): 9927, 9CE4, the movement becomes 06:8A03[ball Z low − player Z low ≥ 06:8A02
        // (not negative)] through 9927, 8C47 command facing, launch 1, 8C32, ball Z velocity.
        private static void Handler3739(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int movement)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                if (movement <= 0x38)
                {
                    if (cpu.Slot(x).VelocityZHigh == 0) cpu.Slot(x).StateFlags |= 0x02;           // A1E9
                    ClassicPlayerBallAction.SetTeamFacing(ram, x, rom);         // A00C
                }
                else
                {
                    ClassicPlanarMotion.UpdateFacing(ram, x);                   // 9CE4
                    int d = (cpu.Ball.ZLow - cpu.Slot(x).ZLow) & 0xFF, y = 0;
                    if (d < 0x80 && d >= Bank06(rom, 0x8A02)) y = 1;
                    ClassicActionTransition.InitializeMovement(ram, x, Bank06(rom, 0x8A03 + y));
                    ClassicPlayerBallAction.SetCommandFacing(ram, x);           // 8C47
                }
                ClassicVerticalMotion.Launch(ram, x, 1, rom);
                cpu.Slot(x).VelocityXWord.HalveSigned();                               // 8C32
                cpu.Slot(x).VelocityYWord.HalveSigned();
                cpu.Ball.VelocityZLow = cpu.Slot(x).VelocityZLow;
                cpu.Ball.VelocityZHigh = cpu.Slot(x).VelocityZHigh;
            }
            AngleBoost(ram, x, rom);
            Flight(ram, x, rom);
        }

        private static byte Bank06(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));

        // 8A58 ($58): skill Y = 1, 9927, 9CE4, 9D19, sound $38, profile 7, launch 9, action timer 4;
        // while the Z velocity high byte is $FF: 8C32 and gravity high 1; then A133 and 8A1F.
        private static void Handler58(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int raw)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                if (Skill(ram, x, raw, 1, rom)) return;
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Scratch[0x1C]);
                ClassicPlanarMotion.UpdateFacing(ram, x);
                ClassicPlanarMotion.UpdateAngle(ram, x);
                ClassicSoundEffects.Request(ram, 0x38, rom);
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 7, rom);
                ClassicVerticalMotion.Launch(ram, x, 9, rom);
                cpu.Slot(x).ActionTimer = 4;
            }
            if (cpu.Slot(x).VelocityZHigh == 0xFF)
            {
                cpu.Slot(x).VelocityXWord.HalveSigned();                               // 8C32
                cpu.Slot(x).VelocityYWord.HalveSigned();
                cpu.Slot(x).GravityHigh = 1;
            }
            AngleBoost(ram, x, rom);
            Tail8A1F(ram, x, rom);
        }

        // 853D ($23): skill check Y = 4, 9CE4, sound $3B, angle = new angle or facing | $40, profile 5;
        // then friction 1, 9B49 (no planar velocity: 8B6C and abort) and the 8521 tail.
        private static void Handler23(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int raw)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                if (Skill(ram, x, raw, 4, rom)) return;
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Scratch[0x1C]);
                ClassicPlanarMotion.UpdateFacing(ram, x);
                ClassicSoundEffects.Request(ram, 0x3B, rom);
                cpu.Slot(x).MovementAngle = cpu.Slot(x).NewAngle != 0xFF ? cpu.Slot(x).NewAngle : (byte)(cpu.Slot(x).Facing | 0x40);
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 5, rom);
            }
            ClassicPlanarMotion.ApplyFriction(ram, x, 1, rom);
            if ((cpu.Slot(x).VelocityXHigh | cpu.Slot(x).VelocityXLow | cpu.Slot(x).VelocityYHigh | cpu.Slot(x).VelocityYLow) == 0)
            {
                ClassicPlayerAnimation.EndMovement(ram, x, rom);                  // 9B49: JSR 8B6C; PLA; PLA
                return;
            }
            Tail8521(ram, x, rom);
        }

        // 84A8 ($28, $29): A1F7 variant 1 with the dispatch Y, angle 06:8ABC[subtype], profile 7; then 84C3 = 851C.
        private static void Handler2829(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, byte dispatchY)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicPlayerAnimation.SelectSubtype(ram, x, 1, dispatchY, rom);
                cpu.Slot(x).MovementAngle = rom.ReadByte(ClassicRomAddress.Source(6, (ushort)(0x8ABC + cpu.Slot(x).AnimationDirection)));
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 7, rom);
            }
            ClassicPlanarMotion.ApplyFriction(ram, x, 1, rom);
            Tail8521(ram, x, rom);
        }

        // 8521: A021, CDDB, 9B95, CD3F, B7BA, B8AC, 9D65, A5A7, 9D29.
        internal static void Tail8521(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicTerrain.UpdateSurface(ram, x, rom);
            ClassicFieldMotion.PrepareHeight(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicTerrain.Land(ram, x, rom);
            ClassicFieldMotion.FindBounds(ram, x, rom);
            ClassicFieldMotion.ApplyBounds(ram, x);
            ClassicPlayerContact.Collide(ram, x, rom);
            ClassicPlayerAnimation.AdvanceAny(ram, x, rom);
            ClassicFieldMotion.FlipAnimation(ram, x);
        }

        // 8709 ($45): action timer 0, gravity $0080. 86EA ($53): X and Y velocity halved (ASL/ROR/ROR).
        // Both continue at 8748 with the dispatch Y.
        private static void Handler4553(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int movement, byte dispatchY)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                if (movement == 0x45)
                {
                    cpu.Slot(x).ActionTimer = 0;
                    cpu.Slot(x).GravityHigh = 0;
                    cpu.Slot(x).GravityLow = 0x80;
                }
                else
                {
                    cpu.Slot(x).VelocityXWord.HalveSigned();
                    cpu.Slot(x).VelocityYWord.HalveSigned();
                }
            }
            ClassicPlayerAnimation.SelectSubtype(ram, x, 0, dispatchY, rom);       // 8748
            AngleBoost(ram, x, rom);
            Flight(ram, x, rom);
        }

        // 8721
        private static void Handler30(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int raw, byte dispatchY)
        {
            var cpu = ClassicImage.From(ram);
            byte y = dispatchY;
            if (fresh)
            {
                if (Skill(ram, x, raw, 5, rom)) return;
                if (Skill(ram, x, cpu.Scratch[0x1C], 6, rom)) return;
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Scratch[0x1C]);
                ClassicSoundEffects.Request(ram, 0x2B, rom);
                cpu.Slot(x).MovementAngle = (byte)(cpu.Slot(x).Facing | 0x40);
                ClassicVerticalMotion.Launch(ram, x, 0, rom);
                y = 0;                                                    // 9B60: Y = A * 2
                HalveVerticalVelocity(ram, x);                            // 8C3C
            }
            ClassicPlayerAnimation.SelectSubtype(ram, x, 0, y, rom);       // 8748
            AngleBoost(ram, x, rom);
            Flight(ram, x, rom);
        }

        // 87C2 (skips A1F7)
        private static void Handler52(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int raw)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                if (Skill(ram, x, raw, 6, rom)) return;
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Scratch[0x1C]);
                ClassicSoundEffects.Request(ram, 0x2B, rom);
                ClassicVerticalMotion.Launch(ram, x, 6, rom);
            }
            AngleBoost(ram, x, rom);
            Flight(ram, x, rom);
        }

        // 8A05
        private static void Handler3B(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int raw)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                if (Skill(ram, x, raw, 4, rom)) return;
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Scratch[0x1C]);
                ClassicSoundEffects.Request(ram, 0x3B, rom);
                ClassicVerticalMotion.Launch(ram, x, 3, rom);
            }
            AngleBoost(ram, x, rom);
            Tail8A1F(ram, x, rom);
        }

        // 8A1F
        internal static void Tail8A1F(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicShot.ClampSpeed(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicFieldMotion.FindBounds(ram, x, rom);
            if (cpu.Scratch[0x1C] != 0) cpu.Slot(x).ActionTimer = 0;
            ClassicFieldMotion.ApplyBounds(ram, x);
            ClassicPlayerContact.Collide(ram, x, rom);
            ClassicPlayerAnimation.AdvanceAny(ram, x, rom);
            ClassicFieldMotion.FlipAnimation(ram, x);
            LandingCheck(ram, x, rom);
        }

        // 88E1
        private static void Handler31(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int raw)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                if (Skill(ram, x, raw, 4, rom)) return;
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Scratch[0x1C]);
                cpu.Slot(x).MovementAngle = (byte)(cpu.Slot(x).Facing | 0x40);
                ClassicPlanarMotion.UpdateAngle(ram, x);                         // 9D19
                ClassicVerticalMotion.Launch(ram, x, 2, rom);
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 4, rom);          // 99EB
                HalveVerticalVelocity(ram, x);                                   // 8C3C
            }
            AngleBoost(ram, x, rom);
            Tail8A1F(ram, x, rom);
        }

        // 87FC ($3C) and 8835 ($5A, keeps the facing bit of the angle), then 8814 and the flight tail.
        private static void Handler3C5A(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int raw, int movement)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                ClassicActionTransition.InitializeMovement(ram, x, (byte)raw);
                ClassicBallMotion.Stop(ram, x);                                   // 9CC9
                int angle = cpu.Slot(x).MovementAngle & 0x7F;
                if (movement == 0x3C || movement == 0x59) angle |= 0x80;      // 87FC sets bit 7, 8835 does not
                cpu.Slot(x).MovementAngle = (byte)(angle ^ cpu.Slot(x).Facing);
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 2, rom);          // 8814
                cpu.Slot(x).ActionTimer = 0;
                int y = (cpu.Slot(x).Movement & 0x40) != 0 ? 1 : 0;                 // ASL / BPL
                ClassicVerticalMotion.Launch(ram, x, ClassicCpuSpace.Bank06(rom, 0x8833 + y), rom);
                if ((cpu.Slot(x).StateFlags & 0x40) != 0) ClassicBallCarry.Release(ram); // 9FDA
            }
            Flight(ram, x, rom);
        }

        // 8AC9
        // 8A96 ($3E, $3F): A1F7 variant 1 with the dispatch Y, angle 06:8ABC[subtype], profile 6,
        // launch 6; then A133 and the 8A1F tail.
        private static void Handler3E3F(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, byte dispatchY)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicPlayerAnimation.SelectSubtype(ram, x, 1, dispatchY, rom);
                cpu.Slot(x).MovementAngle = rom.ReadByte(ClassicRomAddress.Source(6, (ushort)(0x8ABC + cpu.Slot(x).AnimationDirection)));
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 6, rom);
                ClassicVerticalMotion.Launch(ram, x, 6, rom);
            }
            AngleBoost(ram, x, rom);
            Tail8A1F(ram, x, rom);
        }

        private static void Handler54(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int raw)
        {
            if (fresh)
            {
                ClassicActionTransition.InitializeMovement(ram, x, (byte)raw);
                ClassicBallMotion.Stop(ram, x);                                   // 9CC9
                ClassicVerticalMotion.Launch(ram, x, 4, rom);
            }
            AngleBoost(ram, x, rom);
            Tail8A1F(ram, x, rom);
        }

        // 8ADF ($5C) and 8AE6 ($41): a fresh $5C skips the skill check; a running $5C skips the
        // second launch at 8B0B.
        private static void Handler5C41(Span<byte> ram, int x, ClassicPrgRom rom, bool fresh, int raw, int movement)
        {
            var cpu = ClassicImage.From(ram);
            if (fresh)
            {
                byte a = (byte)raw;
                if (movement == 0x41)
                {
                    if (Skill(ram, x, raw, 3, rom)) return;
                    a = cpu.Scratch[0x1C];
                }
                ClassicActionTransition.InitializeMovement(ram, x, a);           // 8AF0
                ClassicBallMotion.Stop(ram, x);
                ClassicPlanarMotion.UpdateFacing(ram, x);
                cpu.Slot(x).MovementAngle = (byte)(cpu.Slot(x).Facing | 0x40);
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 7, rom);
                ClassicVerticalMotion.Launch(ram, x, 1, rom);
            }
            if (fresh || movement == 0x41)
            {
                if (cpu.Slot(x).AnimationTimer == 1 && cpu.Slot(x).AnimationFrame == 2)                  // 8B0B
                {
                    ClassicBallMotion.Stop(ram, x);
                    ClassicVerticalMotion.Launch(ram, x, 5, rom);
                }
            }
            AngleBoost(ram, x, rom);                                            // 8B21
            Tail8A1F(ram, x, rom);
        }

        // 8750..8767, then 8768
        internal static void Flight(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicShot.ClampSpeed(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            ClassicTerrain.Land(ram, x, rom);
            ClassicFieldMotion.FindBounds(ram, x, rom);
            ClassicFieldMotion.ApplyBounds(ram, x);
            ClassicPlayerContact.LandOnTeammate(ram, x, rom);
            ClassicPlayerAnimation.AdvanceAny(ram, x, rom);
            ClassicFieldMotion.FlipAnimation(ram, x);
            LandingCheck(ram, x, rom);
        }

        // 8768
        private static void LandingCheck(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Slot(x).ZHigh < 0x80 && (cpu.Slot(x).ZHigh | cpu.Slot(x).ZLow) != 0) return;
            ClassicTerrain.UpdateSurface(ram, x, rom);
            if (cpu.Slot(x).Surface < 2)
            {
                cpu.Slot(x).ZFraction = cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0;
            }
            else
            {
                if (cpu.Slot(x).VelocityZHigh < 0x80) return;
                if (cpu.Slot(x).ZLow < 0x80) return;
            }
            ClassicSoundEffects.Request(ram, 0x2C, rom);
            ClassicPlayerAnimation.EndMovement(ram, x, rom);
        }

        // 8C3C
        internal static void HalveVerticalVelocity(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            int hi = cpu.Slot(x).VelocityYHigh;
            cpu.Slot(x).VelocityYHigh = (byte)((hi >> 1) | (hi & 0x80));
            cpu.Slot(x).VelocityYLow = (byte)((cpu.Slot(x).VelocityYLow >> 1) | ((hi & 1) << 7));
        }

        // 8C8B: true when the handler is aborted with movement $43.
        internal static bool Grounded(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.Slot(x).StateFlags & 0x01) == 0) return false;
            cpu.Slot(x).Movement = 0x43;
            return true;
        }

        /// <summary>06:A133.</summary>
        public static void AngleBoost(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int angle = cpu.Slot(x).NewAngle;
            if (angle == 0xFF) return;
            int y = (angle & 0xE0) >> 3;
            cpu.Slot(x).VelocityXWord.Add(Word(rom, 0xA167 + y));
            cpu.Slot(x).VelocityYWord.Add(Word(rom, 0xA169 + y));
        }

        /// <summary>
        /// 06:A03F with A = <paramref name="a"/> and Y = <paramref name="bit"/>. Returns true when a
        /// skill replaced the movement (the caller is aborted). $1C = A, $1D = Y; on dispatch
        /// 07:EC8F leaves the handler address in $0C/$0D.
        /// </summary>
        public static bool Skill(Span<byte> ram, int x, int a, int bit, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = (byte)a;
            cpu.Scratch[0x1D] = (byte)bit;
            int skills = cpu.Slot(x).Skill;
            for (int i = 0; i < bit; i++) skills = (skills << 1) & 0xFF;
            bool dispatch = (skills & 0x80) != 0;
            Flow.T358Skills? hack = ClassicStepState.CurrentSkills;          // E32.c: T358's 0D:A03F
            if (!dispatch && hack != null && bit != 2) return false;          // A056: Y = 2 falls through the NOPs
            else if (!dispatch && hack == null)
            {
                if (bit != 2) return false;
                int level = cpu.WindLevel;
                if (level == 0) return false;
                dispatch = level != 1 || (cpu.Slot(x).StateFlags & 0x08) != 0;
                if (!dispatch) return false;
            }
            if (bit > 6) throw new NotSupportedException($"06:A06A skill table index {bit} is outside the seven entries.");
            cpu.Scratch[0x0C] = ClassicCpuSpace.Bank06(rom, 0xA06D + bit * 2);
            cpu.Scratch[0x0D] = ClassicCpuSpace.Bank06(rom, 0xA06E + bit * 2);

            int c = cpu.Scratch[0x1C], state = cpu.Slot(x).StateFlags, next = -1;
            if (hack != null) next = hack.Check(ram, x, c, bit, rom);
            else switch (bit)
            {
                case 0: if (c == 0x24) next = 0x2F; break;
                case 1: if (c == 0x19) next = 0x58; break;
                case 2:
                    if ((state & 0x08) != 0)
                    {
                        if (c == 0x32) next = 0x4C;
                        else if (c == 0x33 || c == 0x34) next = 0x48;
                    }
                    break;
                case 3: if (c == 0x41) next = 0x5C; break;
                case 4:
                    if ((state & 0x08) != 0)
                    {
                        if (c == 0x31 || c == 0x22) next = 0x4A;
                        else if (c == 0x3B) next = 0x50;
                        else if (c == 0x42) next = 0x4E;
                        else if (c == 0x23) next = 0x51;
                    }
                    break;
                case 5: if (c == 0x30 && (state & 0x40) != 0) next = 0x57; break;
                case 6:
                    if ((c == 0x30 || c == 0x52) && ((x ^ cpu.LastOwner) & 1) != 0 && (cpu.MatchFlags & 0x40) == 0)
                    {
                        int owner = cpu.LastOwner;
                        if (owner < 0x0A || cpu.AttributeByte(owner) >= 0x80) next = 0x5B;
                    }
                    break;
            }
            if (next < 0) return false;
            cpu.Slot(x).Movement = (byte)next;
            return true;
        }

        private static int Word(ClassicPrgRom rom, int address) =>
            ClassicCpuSpace.Bank06(rom, address) | ClassicCpuSpace.Bank06(rom, address + 1) << 8;
    }

    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R837D = Add(0x837D, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R84F5 = Add(0x84F5, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8721 = Add(0x8721, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R87C2 = Add(0x87C2, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8A05 = Add(0x8A05, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8AC9 = Add(0x8AC9, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8ADF = Add(0x8ADF, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8AE6 = Add(0x8AE6, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R88E1 = Add(0x88E1, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R87FC = Add(0x87FC, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8835 = Add(0x8835, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R84A8 = Add(0x84A8, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8709 = Add(0x8709, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R86EA = Add(0x86EA, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8A96 = Add(0x8A96, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8ABE = Add(0x8ABE, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R853D = Add(0x853D, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R84E8 = Add(0x84E8, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8A58 = Add(0x8A58, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8A40 = Add(0x8A40, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R899A = Add(0x899A, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R89C3 = Add(0x89C3, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R88A7 = Add(0x88A7, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R88C5 = Add(0x88C5, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R890F = Add(0x890F, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8930 = Add(0x8930, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8943 = Add(0x8943, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
        private static readonly bool R8959 = Add(0x8959, ClassicAirMovement.RunHandler, ClassicAirMovement.Handles);
    }
}
