using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Title screen (screen 1, far $18 = 02:8000 → 02:AA6B, sub-screen table 02:AA70 by $59), sub-screens 0..3 and B
    /// (E3.3.e.1.b): literal RAM effects of 02:AA88, AAD9, AB78, ABDE, ABCE and their helpers AE49, AE3D, AE01, AE65,
    /// AE7C, B033. Fixed-bank calls go to the existing ports (E828 <see cref="ClassicScreenLoad"/>, D04F/D073/D047
    /// <see cref="ClassicFade"/>, D0D5 <see cref="ClassicSpritePalette"/>, EB8C <see cref="ClassicSpriteOrder"/>,
    /// C2E4 <see cref="ClassicSoundEffects"/>, far $14 → 04:B204 <see cref="ClassicSpriteVisibility"/>).
    /// <para>
    /// NMIs inside a sub-screen (the waits AE3D, D187 and D062) are the FBDF variant ($4F = $80 from AA8A): VRAM
    /// queue flush (EFAD), scroll bits of $4C from $ED/$EF (FC0F..FC32), sound driver (C308), <c>INC $51</c> (FCC1).
    /// <see cref="ClassicNmi.FlushFrame"/> covers the flush and the sound; the scroll bits and $51 are added here
    /// (<see cref="Nmi"/>), because AE3D waits on $51.
    /// </para>
    /// </summary>
    public static class ClassicTitleSetup
    {
        /// <summary>02:AA6B for the ported sub-screens: <c>$59</c> = 0, 1, 2, 3, 4 (<see cref="ClassicTitleAttract"/>), $0B, 5, 6, 8, 9
        /// (<see cref="ClassicTitleExit"/>) and $0A (<see cref="ClassicTitleMenuEntry"/>; 7 throws there). 07:EC8F leaves the handler address (02:AA70[$59]) in $0C/$0D.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            int sub = cpu.Subscreen;
            if (sub <= 0x0B)
            {
                int entry = (0xAA70 + sub * 2) & 0xFFFF;                        // AA6B LDA $59 / JSR EC8F, table AA70
                scratch[0x0C] = Bank02(rom, entry);
                scratch[0x0D] = Bank02(rom, entry + 1);
            }
            switch (sub)
            {
                case 0x00: Sub0(ram, rom); break;
                case 0x01: Sub1(ram, rom); break;
                case 0x02: Sub2(ram, rom); break;
                case 0x03: Sub3(ram, rom); break;
                case 0x0B: SubB(ram, rom); break;
                case 0x04: ClassicTitleAttract.Setup(ram, rom); break;            // ABFE
                case 0x05: case 0x08: ClassicTitleExit.Setup(ram, rom); break;   // AC43
                case 0x06: case 0x09: ClassicTitleExit.Run(ram, rom); break;     // ACA9
                case 0x07: case 0x0A: ClassicTitleMenuEntry.Run(ram, rom); break; // ACBD
                default: throw new NotSupportedException($"Title sub-screen ${cpu.Subscreen:X2} (02:AA70) is not ported here.");
            }
        }

        /// <summary>02:AA88: title setup (screen 0), ball animation start, fade-in.</summary>
        public static void Sub0(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.InterruptFlags = 0x80;                                         // AA88
            ClearMemory(ram, rom);                                              // AA8C JSR AE49
            WaitFrames(ram);                                                    // AA8F JSR AE3D
            WaitFrames(ram);                                                    // AA92 JSR AE3D
            ClassicScreenLoad.Load(ram, rom, 0x00);                             // AA95 JSR E828 (A = 0)
            cpu.MaskShadow |= 0x02;                                            // AA9A JSR EF54
            cpu.Ball.SpriteSet = 0x08;                                         // AA9D
            cpu.Ball.AnimationTimer++;                                         // AAA2
            cpu.Ball.AnimationFrame--;                                         // AAA4
            BallAnimation(ram, rom);                                            // AAA6 JSR AE01
            cpu.Ball.XLow = 0x90;                                              // AAA9 ball X
            cpu.Ball.YLow = 0x56;                                              // AAAE ball Y
            cpu.SpritePalette(0) = 0x1D;                                       // AAB3..AABF sprite palettes
            cpu.SpritePalette(1) = 0x1F;
            cpu.SpritePalette(2) = 0x21;
            cpu.SpriteBank(0) = 0x70;                                          // AAC2..AAC8 sprite banks
            cpu.SpriteBank(1) = 0x71;
            ClassicNmi.SpriteBanks(ram);                                        // AACB JSR EE9A
            ClassicFade.StartIn(ram);                                           // AACE JSR D04F
            cpu.FadeSpeed = 0x04;                                              // AAD1
            cpu.Subscreen++;                                                   // AAD6
        }

        /// <summary>02:AAD9: ball animation, fade-in, background palette and attribute steps of the logo.</summary>
        public static void Sub1(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            BallAnimation(ram, rom);                                            // AAD9 JSR AE01
            if ((cpu.FadeFlags & 0x80) == 0) ClassicFade.Step(ram, rom);       // AADC..AAE1 JSR D073
            if (cpu.Ball.AnimationFrame < 0x02) return;                        // AAE4..AAE8
            if (cpu.Slot(2).AnimationFrame < 0x08)                             // AAEA..AAEE
            {
                int y = cpu.Slot(2).AnimationFrame++;                          // AAF0..AAF2
                cpu.BackgroundPalette(0) = Bank02(rom, 0xAB40 + y);            // AAF3
                ClassicSpritePalette.BuildBuffer(ram, rom);                     // AAF9 JSR D0D5
                menu.Third.AddressHigh = 0x3F;                                  // AAFC
            }
            int step = cpu.Slot(1).AnimationFrame++;                           // AB01..AB03
            if (step < 0x17)                                                    // AB05..AB07
            {
                int y = ((step & 0xFE) << 1) & 0xFF;                            // AB09..AB0C
                for (int x = 0; x < 4; x++) menu.First.Tile(x) = Bank02(rom, 0xAB48 + y + x);
                menu.First.Length = 4;                                          // AB1B
                menu.First.AddressLow = 0xDB;                                   // AB1E
                menu.First.AddressHigh = 0x23;                                  // AB23
            }
            if (cpu.Ball.AnimationFrame != 0x07) return;                       // AB28..AB2C
            cpu.BackgroundPalette(0) = 0x3C;                                   // AB2E
            cpu.SpritePalette(0)++;                                            // AB33..AB39
            cpu.SpritePalette(1)++;
            cpu.SpritePalette(2)++;
            Brighten(ram, rom);                                                 // AB3C JSR D036
        }

        /// <summary>02:AB78: the title with the menu prompt (screen $0E), demo timer $0690 frames, sound 1.</summary>
        public static void Sub2(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            WaitFrames(ram);                                                    // AB78 JSR AE3D
            ClearMemory(ram, rom);                                              // AB7B JSR AE49
            ClassicScreenLoad.Load(ram, rom, 0x0E);                             // AB7E JSR E828
            cpu.SpriteBank(0) = 0x59;                                          // AB83
            ClassicNmi.SpriteBanks(ram);                                        // AB88 JSR EE9A
            cpu.Ball.SpriteSet = 0x09;                                         // AB8B
            cpu.Ball.AnimationTimer++;                                         // AB90
            cpu.Slot(0).AnimationFrame--;                                      // AB92
            cpu.Ball.XLow = 0xC0;                                              // AB94 ball X
            cpu.Ball.YLow = 0xCE;                                              // AB99 ball Y
            cpu.SpritePalette(0) = 0x27;                                       // AB9E..ABAC sprite palettes
            cpu.SpritePalette(1) = 0x28;
            cpu.SpritePalette(2) = 0x29;
            cpu.SpritePalette(3) = 0x2A;
            Kicker(ram, rom);                                                   // ABAF JSR B033
            ClassicSoundEffects.Request(ram, 0x01, rom);                        // ABB2 JSR C2E4 (A = 1)
            ClassicFade.StartIn(ram);                                           // ABB7 JSR D04F
            cpu.FadeSpeed = 0x04;                                              // ABBA
            menu.TimerLow = 0x90;                                               // ABBF demo timer
            menu.TimerHigh = 0x06;                                              // ABC4
            cpu.Subscreen = 0x0B;                                              // ABC9
        }

        /// <summary>02:ABDE: waits for Start/Select (→ AE65, sub-screen 8) or the demo timer (→ fade out, sub 4).</summary>
        public static void Sub3(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            Kicker(ram, rom);                                                   // ABDE JSR B033
            int result = PromptInput(ram);                                      // ABE1 JSR AE7C
            if ((result & 0x80) != 0)                                           // ABE4 BMI ABF6
            {
                Leave(ram, rom);                                                // ABF6 JSR AE65
                cpu.Subscreen = 0x08;                                          // ABF9
                return;
            }
            if ((result & 0x40) == 0) return;                                   // ABE6 BVC ABFD
            ClassicFade.StartOut(ram);                                          // ABE8 JSR D047
            cpu.FadeSpeed = 0x04;                                              // ABEB
            FadeOutToEnd(ram, rom);                                             // ABF0 JSR D062
            cpu.Subscreen++;                                                   // ABF3
        }

        /// <summary>02:ABCE: kicker animation during the fade-in, then sub-screen 3.</summary>
        public static void SubB(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            Kicker(ram, rom);                                                   // ABCE JSR B033
            ClassicFade.Step(ram, rom);                                         // ABD1 JSR D073
            if ((cpu.FadeFlags & 0x80) != 0) cpu.Subscreen = 0x03;            // ABD4..ABDB
        }

        /// <summary>02:AE49: zero page $61..$F8 (07:EF0A), $5C, $0601..$068E and $0300..$05FF cleared.</summary>
        internal static void ClearMemory(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            ClassicPowerOn.ClearZeroPage(ram, 0x61);                            // AE49..AE4B
            cpu.MatchFlags = 0;                                                // AE4E
            // AE50..AE62: ($2C) = $0600, Y = $8E down to 1, then pages 5, 4, 3 whole (Y = 0, $FF..1).
            menu.ClearTitleWorkspace();
            scratch[0x2C] = 0;
            scratch[0x2D] = 0x02;
        }

        /// <summary>02:AE3D: eight NMIs ($51 changes eight times).</summary>
        internal static void WaitFrames(Span<byte> ram)
        {
            for (int x = 0; x < 8; x++) Nmi(ram);                               // AE3F..AE46
        }

        /// <summary>02:AE01 (X = $0C, the ball): animation step from 02:AE29, then the sprite list (EB8C) and far $14
        /// for object X. After AE65's fade path X is 0 (AE3D counts it down), so those two then run for object 0.</summary>
        internal static void BallAnimation(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int x = 0x0C;                                                       // AE01
            if (--cpu.Ball.AnimationTimer == 0)                                // AE03..AE05
            {
                int frame = ++cpu.Ball.AnimationFrame;                         // AE07..AE09
                if (frame >= 0x09) x = Leave(ram, rom) ? 0 : x;                  // AE0B..AE12 JSR AE65
                else
                {
                    int y = frame << 1;
                    cpu.Ball.Animation = Bank02(rom, 0xAE29 + y);              // AE17..AE1A
                    cpu.Ball.AnimationTimer = Bank02(rom, 0xAE2A + y);         // AE1D..AE20
                }
            }
            Objects(ram, rom, x);                                               // AE22..AE25
        }

        /// <summary>02:B033 (X = $0C): the kicker's animation script 02:B06F. Note the original's unindexed $94
        /// (object 0's frame) at B039..B041 and B057.</summary>
        internal static void Kicker(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            const int x = 0x0C;
            if (--cpu.Slot(x).AnimationTimer == 0)                             // B035..B037
            {
                int y;
                int a;
                bool rewind = false;
                if ((cpu.Slot(0).AnimationFrame & 0x80) == 0)                  // B039..B03B
                {
                    if (--cpu.Slot(0).AnimationFrame != 0) rewind = true;      // B03D..B03F → B059
                    else
                    {
                        cpu.Slot(0).AnimationFrame--;                          // B041
                        y = 2;                                                  // B043
                        a = 0x80;                                               // B045
                        Store(ram, rom, x, y, a);
                        Objects(ram, rom, x);
                        return;
                    }
                }
                else
                {
                    int frame = ++cpu.Slot(x).AnimationFrame;                  // B049..B04B
                    y = (frame << 1) & 0xFF;                                    // B04D..B04E
                    a = Bank02(rom, 0xB06F + y);                                // B04F
                    if (a < 0x80)                                               // B052 BPL B05F
                    {
                        Store(ram, rom, x, y, a);
                        Objects(ram, rom, x);
                        return;
                    }
                    cpu.Slot(0).AnimationFrame = Bank02(rom, 0xB070 + y);      // B054..B057
                    rewind = true;
                }
                if (rewind)
                {
                    y = 0;                                                      // B059
                    a = cpu.Slot(x).Animation ^ 0x01;                          // B05B..B05D
                    Store(ram, rom, x, y, a);
                }
            }
            Objects(ram, rom, x);                                               // B068..B06B
        }

        // B05F..B066
        private static void Store(Span<byte> ram, ClassicPrgRom rom, int x, int y, int a)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).Animation = (byte)(a | 0x80);
            cpu.Slot(x).AnimationTimer = Bank02(rom, 0xB070 + y);
        }

        /// <summary>02:AE65: unless screen 3, fade out to the end (D047, D062) and wait 8 frames; then $59++.
        /// Returns true when the fade path ran (X is 0 afterwards).</summary>
        internal static bool Leave(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            bool faded = false;
            if (cpu.Screen != 0x03)                                            // AE65..AE69
            {
                ClassicFade.StartOut(ram);                                      // AE6B JSR D047
                cpu.FadeSpeed = 0x04;                                          // AE6E
                FadeOutToEnd(ram, rom);                                         // AE73 JSR D062
                WaitFrames(ram);                                                // AE76 JSR AE3D
                faded = true;
            }
            cpu.Subscreen++;                                                   // AE79
            return faded;
        }

        /// <summary>02:AE7C: $1C = $80 when Start or Select is pressed ($08 &amp; $30), else $40 when the demo timer
        /// $0589/$058A runs out, else 0. Returns $1C (the caller tests it with BIT).</summary>
        internal static int PromptInput(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            scratch[0x1C] = 0;                                                  // AE7C..AE7E
            if ((cpu.PadPress(0) & 0x30) != 0) scratch[0x1C] = 0x80;           // AE80..AE84, AE94
            else if (--menu.TimerLow == 0 && --menu.TimerHigh == 0) scratch[0x1C] = 0x40;   // AE86..AE92
            return scratch[0x1C];
        }

        /// <summary>07:D062: fade steps (D073), one NMI each, until $05B2 bit 7.</summary>
        internal static void FadeOutToEnd(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            do { ClassicFade.Step(ram, rom); Nmi(ram); } while ((cpu.FadeFlags & 0x80) == 0);
        }

        /// <summary>07:D036 with the title's NMI (see <see cref="ClassicPowerOn.Brighten"/>).</summary>
        internal static void Brighten(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            cpu.Brightness = 0x40;
            cpu.FadeSpeed = 1;
            ClassicSpritePalette.BuildBuffer(ram, rom);                         // D0D5
            menu.Third.Increment = 0;                                           // D187
            menu.Third.AddressHigh = 0x3F;
            Nmi(ram);                                                           // D191
            cpu.FadeTimer = 0;                                                 // D196
            if (cpu.FadeSpeed != 0)
            {
                do { Nmi(ram); cpu.FadeTimer++; } while (cpu.FadeTimer < cpu.FadeSpeed);   // D1A0..D1AF
            }
            cpu.FrameDelay = 0;                                                // D1B1
        }

        /// <summary>The FBDF NMI's RAM effects: flush (EFAD) and sound through <see cref="ClassicNmi.FlushFrame"/>,
        /// $4C scroll bits from $ED/$EF (FC1B..FC32), <c>INC $51</c> (FCC1). $0C is saved and restored by the NMI.</summary>
        internal static void Nmi(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicNmi.FlushFrame(ram);
            cpu.ControlShadow = (byte)((cpu.ControlShadow & 0xFC) | (cpu.Camera.ScrollXHigh & 1) | ((cpu.Camera.ScrollYHigh & 1) << 1));
            cpu.FrameDelay++;
        }

        // EB8C then far $14 (02:AA1B → 04:B204).
        private static void Objects(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            ClassicSpriteOrder.Append(ram, x, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);
            ClassicSpriteVisibility.Update(ram);
        }

        private static byte Bank02(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(2, (ushort)address));
    }
}
