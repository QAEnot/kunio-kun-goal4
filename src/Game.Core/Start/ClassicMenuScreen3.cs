using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen 3 of far $12 (05:8DBC via 8097) — E3.3.e.1.j: the screen after the team choice. A fresh
    /// entry (<c>$59</c> = 3) runs 80DF and the setup 8DD0 (both teams' palettes and figures from <c>$052C</c>/<c>$052D</c>,
    /// two 7×9 name blocks and a 24×2 block for <c>$0529</c> copied from CHR text by 05:BE34, sound 8). States
    /// <c>$05C9</c> (05:8DCC): 0 (8DFD) fade-in; 1 (8E08) wait — Start, or <c>$05D2</c> counted down every 16 frames
    /// (from $38), fades out; once the fade-out is done <c>$59</c> := 4. Objects $0C, 0, 1, 3 run the 8EFF movements
    /// (object 1 walks by 05:8F6D speeds and 05:8FE2 animation scripts, object 3 follows it).
    /// Meaning (the match-up / "versus" screen) is a hypothesis.
    /// </summary>
    public static class ClassicMenuScreen3
    {
        private static readonly int[] Objects = { 0x0C, 0x00, 0x01, 0x03 };      // 05:8EFB

        /// <summary>05:8DBC, entered from far $12 (8055 → 8097) after its dispatch.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)                                          // 8DBC..8DBE
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 8DC0 JSR 80DF
                Setup(ram, rom);                                                // 8DC3 JSR 8DD0
            }
            int state = menu.State;
            if (state > 1)
                throw new NotSupportedException($"Menu 3 state $05C9 = {state:X2} is outside the 05:8DCC table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x8DCC, state);              // 8DC6..8DC9 JSR EC8F
            if (state == 0)                                                     // 8DFD
            {
                if (cpu.FadeFlags >= 0x80) menu.State++;
            }
            else                                                                // 8E08
            {
                int fade = cpu.FadeFlags;
                if (fade >= 0x80)
                {
                    if ((fade & 0x40) != 0) { cpu.Subscreen = 4; return; }     // 8E0D..8E12: 8F73, RTS
                    if ((cpu.PadPress(0) & 0x10) != 0)                         // 8E15..8E20
                    {
                        ClassicSoundEffects.Request(ram, 0x33, rom);
                        ClassicFade.StartOut(ram);                              // C044 -> D047
                    }
                    else if ((cpu.Frame & 0x0F) == 0 && --menu.Delay >= 0x80)   // 8E26..8E30
                        ClassicFade.StartOut(ram);                              // 8E20
                }
            }
            Display(ram, rom);                                                  // 8E32
        }

        // 8E32: objects (8EE5), sprites (8014), fade step (D073).
        private static void Display(Span<byte> ram, ClassicPrgRom rom)
        {
            foreach (int x in Objects)                                          // 8EE5..8EF8
            {
                Move(ram, rom, x);                                              // 8EFF
                ClassicSpriteOrder.Append(ram, x, rom);                         // C065 -> EB8C
            }
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8E35 JSR 8014
            ClassicSpriteVisibility.Update(ram);
            ClassicFade.Step(ram, rom);                                         // 8E38 C05C -> D073
        }

        /// <summary>05:8DD0: sprite banks $28..$2B, EE9A, $055D/$055F := 0, $05D2 := $38, figures (8E3C), the screen
        /// (8F79), sound 8.</summary>
        internal static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            cpu.SpriteBank(0) = 0x28; cpu.SpriteBank(1) = 0x29; cpu.SpriteBank(2) = 0x2A; cpu.SpriteBank(3) = 0x2B;   // 8DD0..8DDE
            ClassicNmi.SpriteBanks(ram);                                        // 8DE1 C00B -> EE9A
            cpu.Slot(1).Face = cpu.Slot(3).Face = 0;                          // 8DE4..8DE9
            menu.Delay = 0x38;                                                  // 8DEC..8DEE
            Figures(ram, rom);                                                  // 8DF1 JSR 8E3C
            Draw(ram, rom);                                                     // 8DF4 JSR 8F79
            ClassicSoundEffects.Request(ram, 0x08, rom);                        // 8DF7..8DF9
        }

        // 8E3C: objects $0C, 0, 1, 3 — the two teams' palettes ($05AE/$05AF) and animations (objects $0C, 0) from
        // 05:8EC3/8EB3 by team; $61,Y := 6; positions 05:8ED5[4i]; object 3 follows object 1 ($045C = 1); object 1's
        // movement and the palettes $05B0/$05B1 from 05:8EA4[3 · $0529].
        private static void Figures(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            for (int i = 0; i < 4; i++)
            {
                scratch[0x43] = (byte)i;
                int y = Objects[i];
                if (i < 2)
                {
                    int team = cpu.Team(i).Identity & 0x0F;
                    cpu.SpritePalette(i) = Bank05(rom, 0x8EC3 + team);
                    cpu.Slot(y).Animation = Bank05(rom, 0x8EB3 + team);
                }
                cpu.Slot(y).SpriteSet = 6;
                int t = i << 2;
                cpu.Slot(y).XLow = Bank05(rom, 0x8ED5 + t);
                cpu.Slot(y).XHigh = Bank05(rom, 0x8ED6 + t);
                cpu.Slot(y).YLow = Bank05(rom, 0x8ED7 + t);
                cpu.Slot(y).YHigh = Bank05(rom, 0x8ED8 + t);
            }
            cpu.Slot(3).Movement = 1;                                          // 8E84..8E86
            int k = (((cpu.Continent << 1) & 0xFF) + cpu.Continent + (cpu.Continent >> 7)) & 0xFF;   // 8E89..8E90: ASL, ADC (carry of the ASL)
            cpu.Slot(1).Movement = ReadIndexed(ram, rom, 0x8EA4, k);
            cpu.SpritePalette(2) = ReadIndexed(ram, rom, 0x8EA5, k);
            cpu.SpritePalette(3) = ReadIndexed(ram, rom, 0x8EA6, k);
        }

        // 8F79: rendering off (ECA9, EE71, ECC1), background palettes $05AC/$05AD and $05BD from 05:8FAF by team,
        // the name blocks (BE9F, BEFA), rendering on (ECCB, EE65).
        private static void Draw(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            ClassicScreenLoad.WaitForNmi(ram);                                  // C011 -> ECA9
            cpu.ControlShadow &= 0x7F;                                         // C017 -> EE71
            cpu.MaskShadow &= 0xE7;                                            // C01D -> ECC1
            scratch[0x1C] = 0;                                                  // 8F82..8F84
            for (int x = 0; x < 2; x++)
            {
                int y = ((cpu.Team(x).Identity & 0x0F) << 1) & 0xFF;
                cpu.BackgroundPalette(x) = Bank05(rom, 0x8FAF + y);
                cpu.BackgroundBank(1) = Bank05(rom, 0x8FB0 + y);
            }
            TeamNames(ram, rom);                                                // 8F9E JSR BE9F
            Opponent(ram, rom);                                                 // 8FA1 JSR BEFA
            cpu.MaskShadow |= 0x18;                                            // C01A -> ECCB
            cpu.ControlShadow |= 0x80;                                         // C014 -> EE65
        }

        // BE9F: team X = 1, 0: 9 rows of 7 bytes from CHR 05:BEDA[team] to 05:BED6[X] ($20E5 / $20F4); then EE9A.
        private static void TeamNames(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            for (int x = 1; x >= 0; x--)
            {
                scratch[0x2B] = (byte)x;
                int y = ((cpu.Team(x).Identity & 0x0F) << 1) & 0xFF;
                scratch[0x2C] = Bank05(rom, 0xBEDA + y);
                scratch[0x2D] = Bank05(rom, 0xBEDB + y);
                scratch[0x2E] = Bank05(rom, 0xBED6 + 2 * x);
                scratch[0x2F] = Bank05(rom, 0xBED7 + 2 * x);
                scratch[0x30] = 7;
                scratch[0x31] = 9;
                ClassicMenuScreen8.Copy(ram, rom);                              // BE34
            }
            scratch[0x2B] = 0xFF;                                               // DEC $2B / BPL
            ClassicNmi.SpriteBanks(ram);                                        // BED2 C00B -> EE9A
        }

        // BEFA: 2 rows of 24 bytes from CHR 05:BF20[$0529] to $2044; then EE9A.
        private static void Opponent(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            int y = (cpu.Continent << 1) & 0xFF;
            scratch[0x2C] = ReadIndexed(ram, rom, 0xBF20, y);
            scratch[0x2D] = ReadIndexed(ram, rom, 0xBF21, y);
            scratch[0x2E] = 0x44; scratch[0x2F] = 0x20; scratch[0x30] = 0x18; scratch[0x31] = 0x02;
            ClassicMenuScreen8.Copy(ram, rom);                                  // BE34
            ClassicNmi.SpriteBanks(ram);                                        // BF1C C00B -> EE9A
        }

        // 8EFF: 05:8F05[movement & $7F]: 0 nothing, 1 follow (8F10), 2..4 walk (8F40).
        private static void Move(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var cpu = ClassicImage.From(ram);
            int m = cpu.Slot(x).Movement & 0x7F;
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x8F05, m);
            switch (m)
            {
                case 0: return;                                                 // 8F0F
                case 1: Follow(ram, x); return;                                 // 8F10
                case 2: case 3: case 4: Walk(ram, rom, x); return;              // 8F40
                default: throw new NotSupportedException($"Menu 3 movement ${m:X2} is outside the 05:8F05 table.");
            }
        }

        // 8F10: object X takes object X − 2's position (X/Y/Z, lo and hi) and its animation + 1.
        private static void Follow(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            int y = (x - 2) & 0xFF;
            var follower = cpu.Slot(x);
            var leader = cpu.Slot(y);
            follower.XLow = leader.XLow;
            follower.XHigh = leader.XHigh;
            follower.YLow = leader.YLow;
            follower.YHigh = leader.YHigh;
            follower.ZLow = leader.ZLow;
            follower.ZHigh = leader.ZHigh;
            follower.Animation = (byte)(leader.Animation + 1);
        }

        // 8F40: first call sets bit 7 and clears the animation timer/frame; script 05:8FE2 (8FCF); speed X from
        // 05:8F6D[2 · (movement − 2)]; far $06 (06:8000 → 9B95, position += speed).
        private static void Walk(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            if (cpu.Slot(x).Movement < 0x80)
            {
                cpu.Slot(x).Movement |= 0x80;
                cpu.Slot(x).AnimationTimer = cpu.Slot(x).AnimationFrame = 0;
            }
            scratch[0x30] = Bank05(rom, 0x8FE0);                                // 8FCF: $30/$31 = word at 05:8FE0
            scratch[0x31] = Bank05(rom, 0x8FE1);
            ClassicAnimationScript.Run(ram, x, cpu.Slot(x).Movement, rom, 5, NoEnd);   // C056 -> CEBD
            int y = (((cpu.Slot(x).Movement - 2) & 0xFF) << 1) & 0xFF;
            cpu.Slot(x).VelocityXLow = ReadIndexed(ram, rom, 0x8F6D, y);
            cpu.Slot(x).VelocityXHigh = ReadIndexed(ram, rom, 0x8F6E, y);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x06);                     // 8F69 JSR 801E
            ClassicMotionIntegrator.Integrate(ram, x);
        }

        // The walk scripts (05:8FED, 8FEF, 8FF4) loop with $FE; $FF would JMP ($32), which 8FCF does not set.
        private static void NoEnd(Span<byte> ram, int x, ClassicPrgRom rom) =>
            throw new NotSupportedException("Menu 3 animation script reached $FF (JMP ($32) with $32/$33 unset).");

        private static byte ReadIndexed(Span<byte> ram, ClassicPrgRom rom, int table, int y) =>
            ClassicHalfTimeMenu.Read(ram, rom, table + y);

        private static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
