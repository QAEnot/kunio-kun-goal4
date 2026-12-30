using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Screen 3 (results), far $2F = 02:BB5D: `LDA $59 / JSR C053` with eleven sub-screens.
    /// 0 BB78 set-up (figures BA66, fade-in, sound $0B); 1 BBB1 victory figures until the music stops
    /// ($07E5 bit 1, the sound driver), then sound $44 and a timer; 2 BBCE text screen $1C (team texts
    /// 02:BCD0 by $061F) after the timer (AE7C); 3 BD00 up to seven picture screens $1E.. (02:BEEC records);
    /// 4 BDC0 screen $24; 5 BE42; 6 BE59 four timed pages; 7 BE76 the text writer (text $061F + $36);
    /// 8 AA95 / 9 AAD9 the closing scene on screen 0 (02:AE01 timeline, palette steps); 10 BE95 idle.
    /// Waits for NMIs inside a step (D062, AE3D, D187) run the sound driver through <see cref="ClassicNmi"/>.
    /// Gameplay names are hypotheses (ending/credits after the final).
    /// </summary>
    public static class ClassicResultsScreen
    {
        /// <summary>far $2F body; the caller applies the wrapper's effects first.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            var text = menu.Text;
            int sub = cpu.Subscreen;
            if (sub > 10) throw new NotSupportedException($"Results sub-screen ${sub:X2} is outside the 02:BB62 table.");
            scratch[0x0C] = Bank02(rom, 0xBB62 + sub * 2);                      // EC8F leaves the handler in $0C/$0D
            scratch[0x0D] = Bank02(rom, 0xBB63 + sub * 2);
            switch (sub)
            {
                case 0: Setup(ram, rom); break;
                case 1: Victory(ram, rom); break;
                case 2: TextScreen(ram, rom); break;
                case 3: Pictures(ram, rom); break;
                case 4: Screen24(ram, rom); break;
                case 5:                                                         // BE42
                    Hide(ram, rom);
                    ClassicFade.Step(ram, rom);
                    if (!Timer(ram)) return;
                    SetTimer(ram, 1);
                    menu.ResultsPage = 0;
                    cpu.Subscreen++;
                    break;
                case 6:                                                         // BE59
                    Hide(ram, rom);
                    if (!Pages(ram, rom)) return;
                    text.Number = (byte)(cpu.CareerResult + 0x36);
                    text.Start = 0x80;
                    cpu.FramesPerStep = 2;
                    cpu.Subscreen++;
                    break;
                case 7:                                                         // BE76
                    ClassicTextWriter.Run(ram, rom);                            // C071 -> C317
                    Hide(ram, rom);
                    if (text.Mode >= 0x80) return;
                    FadeOut(ram, rom);
                    cpu.FramesPerStep = 0;
                    cpu.Ball.ZLow = 0;
                    cpu.Subscreen++;
                    break;
                case 8: Closing(ram, rom); break;
                case 9: ClosingStep(ram, rom); break;
                default:                                                        // BE95
                    ClassicSpriteOrder.Append(ram, 0x0C, rom);
                    break;
            }
        }

        // BB78
        private static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.MaskShadow |= 0x02;                                            // C062 -> EF54
            cpu.FixedHudLine = 0xF0;
            cpu.InterruptFlags = 0x80;
            cpu.FramesPerStep = 3;
            cpu.Camera.ScrollXLow = cpu.Camera.ScrollYLow = cpu.Camera.ScrollYHigh = cpu.Camera.ProjectionXLow = cpu.Camera.ProjectionYLow = cpu.Camera.ProjectionYHigh = 0;
            cpu.Camera.ScrollXHigh = cpu.Camera.ProjectionXHigh = 1;
            Figures(ram, rom);                                                  // BA66
            Objects(ram, rom);                                                  // BB3C
            Far14(ram, rom);                                                    // AA1B
            ClassicFade.StartIn(ram);                                           // C059 -> D04F
            ClassicSoundEffects.Request(ram, 0x0B, rom);
            cpu.Subscreen++;
        }

        // BBB1
        private static void Victory(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicFade.Step(ram, rom);                                         // C05C -> D073
            Objects(ram, rom);
            Far14(ram, rom);
            if ((cpu.SoundFlags & 0x02) != 0) return;                          // music still playing
            ClassicSoundEffects.Request(ram, 0x44, rom);
            SetTimer(ram, 0x10);
            cpu.Subscreen++;
        }

        // BBCE
        private static void TextScreen(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            Hide(ram, rom);                                                     // BEC8
            if (!Timer(ram)) return;                                            // AE7C / BVC
            FadeOut(ram, rom);                                                  // C044, C04A, AE3D
            ClassicScreenLoad.Load(ram, rom, 0x1C);                             // C068 -> E828
            int team = cpu.CareerResult;
            int y = (team << 4) & 0xFF;
            for (int x = 0; x < 0x10; x++, y = (y + 1) & 0xFF) menu.First.Tile(x) = Bank02(rom, 0xBCD0 + y);
            menu.First.Length = 0x10; menu.First.AddressLow = 0xA9; menu.First.AddressHigh = 0x20;
            if (team != 0)
            {
                menu.Second.Tile(0) = 0xDA;
                menu.Second.Length = 1;
                int a = ((team << 1) & 0xFF) + team + ((team >> 7) & 1);        // ASL / ADC (ASL carry)
                int c = a >> 8;
                menu.Second.AddressLow = (byte)((a & 0xFF) + 0x88 + c);
                menu.Second.AddressHigh = 0x20;
            }
            cpu.Slot(0).YLow -= 0x38;
            cpu.Slot(1).YLow -= 0x38;
            cpu.Ball.YLow -= 0x38;
            cpu.Slot(0).XHigh = cpu.Slot(1).XHigh = cpu.Ball.XHigh = 0;
            cpu.Camera.ProjectionXHigh = cpu.Camera.ScrollXHigh = 0;
            cpu.SpritePalette(0) = 0x1D;
            cpu.SpritePalette(1) = cpu.SpritePalette(2) = cpu.SpritePalette(3) = 0x2B;
            cpu.Slot(8).Animation = cpu.Slot(0).Animation; cpu.Slot(8).XLow = cpu.Slot(0).XLow; cpu.Slot(8).YLow = cpu.Slot(0).YLow; cpu.Slot(8).ZLow = cpu.Slot(0).ZLow; cpu.Slot(8).StateFlags = cpu.Slot(0).StateFlags;
            cpu.Slot(9).Animation = cpu.Slot(1).Animation; cpu.Slot(9).XLow = cpu.Slot(1).XLow; cpu.Slot(9).YLow = cpu.Slot(1).YLow; cpu.Slot(9).ZLow = cpu.Slot(1).ZLow;
            cpu.Slot(10).Animation = cpu.Ball.Animation; cpu.Slot(10).XLow = cpu.Ball.XLow; cpu.Slot(10).YLow = cpu.Ball.YLow; cpu.Slot(10).ZLow = cpu.Ball.ZLow;
            menu.ResultsPage = 0xFF;
            SetTimer(ram, 0x2C);
            menu.TimerHigh++;
            Shown(ram, rom);                                                    // BED4
            ClassicFade.StartIn(ram);
            ClassicSoundEffects.Request(ram, 0x0E, rom);
            cpu.Attract = 0x80;
            cpu.Subscreen++;
        }

        // BD00
        private static void Pictures(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            Shown(ram, rom);
            ClassicFade.Step(ram, rom);
            if (!Timer(ram)) return;
            FadeOut(ram, rom);
            menu.ResultsPage++;
            int n = menu.ResultsPage;
            if (n >= 7) { cpu.Subscreen++; return; }
            ClassicScreenLoad.Load(ram, rom, (byte)(n + 0x1D));
            scratch[0x2C] = Bank02(rom, 0xBEEC + n * 2);
            scratch[0x2D] = Bank02(rom, 0xBEED + n * 2);
            int y = 0;
            SetTimer(ram, Record(ram, rom, y));
            if (menu.TimerLow < 0x40) menu.TimerHigh++;
            cpu.SpriteBank(0) = 0x08;
            cpu.SpriteBank(1) = Record(ram, rom, ++y);
            cpu.SpriteBank(2) = 0x20;
            cpu.SpriteBank(3) = Record(ram, rom, ++y);
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            cpu.SpritePalette(2) = Record(ram, rom, ++y);
            cpu.SpritePalette(3) = Record(ram, rom, ++y);
            for (int x = 0; ; )
            {
                cpu.Slot(x).ZHigh = 0xFF;
                cpu.Slot(x).StateFlags = cpu.Slot(x).SpriteSet = cpu.Slot(x).XHigh = cpu.Slot(x).YHigh = 0;
                byte a = Record(ram, rom, ++y);
                if (a != 0xFF)
                {
                    cpu.Slot(x).Animation = a;
                    cpu.Slot(x).ZHigh = 0;
                    cpu.Slot(x).XLow = Record(ram, rom, ++y);
                    cpu.Slot(x).YLow = Record(ram, rom, ++y);
                    cpu.Slot(x).ZLow = Record(ram, rom, ++y);
                    if (cpu.Slot(x).ZLow != 0) cpu.Slot(x).StateFlags = 0x80;
                    cpu.Slot(x).Face = Record(ram, rom, ++y);
                }
                x++;
                if (x < 4) continue;
                if (x == 0x0D) break;
                x = 0x0C;
            }
            cpu.Ball.SpriteSet++;
            Shown(ram, rom);
            ClassicFade.StartIn(ram);
        }

        // BDC0
        private static void Screen24(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            Figures(ram, rom);
            cpu.Slot(0).Animation = cpu.Slot(8).Animation; cpu.Slot(0).XLow = cpu.Slot(8).XLow; cpu.Slot(0).YLow = cpu.Slot(8).YLow; cpu.Slot(0).ZLow = cpu.Slot(8).ZLow; cpu.Slot(0).StateFlags = cpu.Slot(8).StateFlags;
            cpu.Slot(1).Animation = cpu.Slot(9).Animation; cpu.Slot(1).XLow = cpu.Slot(9).XLow; cpu.Slot(1).YLow = cpu.Slot(9).YLow; cpu.Slot(1).ZLow = cpu.Slot(9).ZLow;
            cpu.Ball.Animation = cpu.Slot(10).Animation; cpu.Ball.XLow = cpu.Slot(10).XLow; cpu.Ball.YLow = cpu.Slot(10).YLow; cpu.Ball.ZLow = cpu.Slot(10).ZLow;
            cpu.Slot(0).XHigh = cpu.Slot(1).XHigh = cpu.Ball.XHigh = cpu.Ball.ZHigh = 0;
            cpu.SpritePalette(0) = 0x1D;
            cpu.SpritePalette(1) = cpu.SpritePalette(2) = cpu.SpritePalette(3) = 0x2B;
            Hide(ram, rom);
            ClassicScreenLoad.Load(ram, rom, 0x24);
            SetTimer(ram, 0);
            menu.TimerHigh += 2;
            ClassicFade.StartIn(ram);
            cpu.Subscreen++;
        }

        // BE9B: true (carry) after the fourth page; pages advance on the AE7C timer with sound $4C.
        private static bool Pages(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (!Timer(ram)) return false;
            menu.ResultsPage++;
            if (menu.ResultsPage >= 4) return true;
            SetTimer(ram, 0x40);
            ClassicSoundEffects.Request(ram, 0x4C, rom);
            return false;
        }

        // AA95
        private static void Closing(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicScreenLoad.Load(ram, rom, 0x00);
            cpu.MaskShadow |= 0x02;                                            // C062 -> EF54
            cpu.Ball.SpriteSet = 8;
            cpu.Ball.AnimationTimer++;
            cpu.Ball.AnimationFrame--;
            Timeline(ram, rom);                                                 // AE01
            cpu.Ball.XLow = 0x90;
            cpu.Ball.YLow = 0x56;
            cpu.SpritePalette(0) = 0x1D; cpu.SpritePalette(1) = 0x1F; cpu.SpritePalette(2) = 0x21;
            cpu.SpriteBank(0) = 0x70; cpu.SpriteBank(1) = 0x71;
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            ClassicFade.StartIn(ram);
            cpu.FadeSpeed = 4;
            cpu.Subscreen++;
        }

        // AAD9
        private static void ClosingStep(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            Timeline(ram, rom);
            if (cpu.FadeFlags < 0x80) ClassicFade.Step(ram, rom);
            if (cpu.Ball.AnimationFrame < 2) return;
            if (cpu.Slot(2).AnimationFrame < 8)
            {
                int y = cpu.Slot(2).AnimationFrame++;
                cpu.BackgroundPalette(0) = Bank02(rom, 0xAB40 + y);
                ClassicSpritePalette.BuildBuffer(ram, rom);                     // C06E -> D0D5
                menu.Third.AddressHigh = 0x3F;
            }
            int a = cpu.Slot(1).AnimationFrame++;
            if (a < 0x17)
            {
                int y = ((a & 0xFE) << 1) & 0xFF;
                for (int x = 0; x < 4; x++) menu.First.Tile(x) = Bank02(rom, 0xAB48 + y + x);
                menu.First.Length = 4; menu.First.AddressLow = 0xDB; menu.First.AddressHigh = 0x23;
            }
            if (cpu.Ball.AnimationFrame != 7) return;
            cpu.BackgroundPalette(0) = 0x3C;
            cpu.SpritePalette(0)++; cpu.SpritePalette(1)++; cpu.SpritePalette(2)++;
            Brighten(ram, rom);                                                 // C047 -> D036
        }

        // AE01: object 12 follows the timeline 02:AE29 ($A0 phase, $93 countdown, $80 animation).
        private static void Timeline(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (--cpu.Ball.AnimationTimer == 0)
            {
                cpu.Ball.AnimationFrame++;
                if (cpu.Ball.AnimationFrame >= 9) End(ram, rom);               // AE65
                else
                {
                    int y = (cpu.Ball.AnimationFrame << 1) & 0xFF;
                    cpu.Ball.Animation = Bank02(rom, 0xAE29 + y);
                    cpu.Ball.AnimationTimer = Bank02(rom, 0xAE2A + y);
                }
            }
            ClassicSpriteOrder.Append(ram, 0x0C, rom);                          // AE22
            Far14(ram, rom);
        }

        // AE65
        private static void End(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Screen != 3)
            {
                ClassicFade.StartOut(ram);
                cpu.FadeSpeed = 4;
                FadeLoop(ram, rom);
                Wait(ram, 8);
            }
            cpu.Subscreen++;
        }

        // BA66: figure set-up for the victory screen.
        private static void Figures(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            cpu.SpritePalette(0) = 7;
            cpu.SpritePalette(1) = cpu.SpritePalette(2) = cpu.SpritePalette(3) = 4;
            cpu.Slot(0).SpriteSet = cpu.Slot(1).SpriteSet = cpu.Ball.SpriteSet = 4;
            cpu.SpriteBank(0) = 0x2C; cpu.SpriteBank(1) = 0x2D; cpu.SpriteBank(2) = 0x2E; cpu.SpriteBank(3) = 0x2F;
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            cpu.Assignment(0) = 0;
            cpu.Assignment(1) = cpu.Assignment(2) = cpu.Assignment(3) = 0xFF;
            cpu.Slot(0).Face = Rd(ram, rom, 0xB511 + cpu.Roster(0));
            cpu.Slot(1).Face = Rd(ram, rom, 0xB511 + cpu.Roster(10));
            cpu.Slot(0).Facing = cpu.Slot(1).Facing = 0x80;
            cpu.Ball.Facing = 0;
            for (int i = 2; i >= 0; i--)
            {
                scratch[0x1C] = (byte)i;
                int x = Bank02(rom, 0xBB1E + i);
                cpu.Slot(x).VelocityXHigh = cpu.Slot(x).VelocityXLow = cpu.Slot(x).VelocityYHigh = cpu.Slot(x).VelocityYLow = 0;
                cpu.Slot(x).VelocityZHigh = cpu.Slot(x).VelocityZLow = cpu.Slot(x).YHigh = cpu.Slot(x).ZLow = 0;
                cpu.Slot(x).ZHigh = cpu.Slot(x).GravityHigh = cpu.Slot(x).GravityLow = cpu.Slot(x).StateFlags = 0;
                cpu.Slot(x).QueuedAction = 0xFF;
                int t = cpu.CareerResult;
                int a = ((t << 1) & 0xFF) + t + ((t >> 7) & 1);                  // ASL / ADC $061F
                int y = ((a & 0xFF) + i + (a >> 8)) & 0xFF;                       // ADC $1C (carry of the first ADC)
                cpu.Slot(x).Movement = Rd(ram, rom, 0xBB21 + y);
                y = (y << 1) & 0xFF;
                cpu.Slot(x).XLow = Rd(ram, rom, 0xBB2A + y);
                cpu.Slot(x).YLow = Rd(ram, rom, 0xBB2B + y);
                cpu.Slot(x).XHigh = 1;
            }
            scratch[0x1C] = 0xFF;
        }

        // BB3C: object 0 (pad router, action pending/state, score-screen movement), objects 1 and 12.
        private static void Objects(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x0F);                     // AA16 -> far $0F, X = 0
            ClassicScoreScreenInput.Route(ram, 0, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x30);                     // AA61 -> far $30 = 06:AA14
            ClassicActionTransition.ApplyPending(ram, 0, rom, ballRules: true);
            ClassicScoreScreenMotion.Run(ram, 0, rom);                          // B08B
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x31);                     // AA66 -> far $31 = 06:AAC3
            ClassicActionTransition.UpdateState(ram, 0, rom, ballRules: true);
            ClassicSpriteOrder.Append(ram, 0, rom);
            ClassicVictoryMotion.Handle(ram, 1, rom);                           // B6DD
            ClassicSpriteOrder.Append(ram, 1, rom);
            ClassicVictoryMotion.Handle(ram, 0x0C, rom);
            ClassicSpriteOrder.Append(ram, 0x0C, rom);
        }

        // AA1B: far $14 (sprite visibility).
        private static void Far14(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);
            ClassicSpriteVisibility.Update(ram);
        }

        // BEC8: objects 2..11 hidden ($0399 = $FF), then BED4.
        private static void Hide(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            for (int x = 2; x < 0x0C; x++) cpu.Slot(x).ZHigh = 0xFF;
            Shown(ram, rom);
        }

        // BED4: $050E := $FF, every object with $0399 = 0 into the sprite list, far $14.
        private static void Shown(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Transparent = 0xFF;
            for (int x = 0; x < 0x0D; x++)
                if (cpu.Slot(x).ZHigh == 0) ClassicSpriteOrder.Append(ram, x, rom);
            Far14(ram, rom);
        }

        // BEBF
        private static void SetTimer(Span<byte> ram, byte value)
        {
            var menu = new ClassicMenuState(ram);
            menu.TimerLow = value;
            menu.TimerHigh = 1;
        }

        /// <summary>AE7C: true (V) when the 16-bit countdown $0589/$058A ran out. While pad 1 holds Start
        /// or Select the countdown pauses ($1C = $80: N set, V clear).</summary>
        private static bool Timer(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            scratch[0x1C] = 0;
            if ((cpu.PadPress(0) & 0x30) != 0) { scratch[0x1C] = 0x80; return false; }
            if (--menu.TimerLow != 0) return false;
            if (--menu.TimerHigh != 0) return false;
            scratch[0x1C] = 0x40;
            return true;
        }

        // C044 (D047), C04A (D062), AE3D
        private static void FadeOut(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicFade.StartOut(ram);
            FadeLoop(ram, rom);
            Wait(ram, 8);
        }

        // D062: one fade step per frame until $05B2 bit 7.
        private static void FadeLoop(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            do { ClassicFade.Step(ram, rom); ClassicNmi.Frame(ram); } while (cpu.FadeFlags < 0x80);
        }

        // AE3D: eight frames.
        private static void Wait(Span<byte> ram, int frames)
        {
            for (int i = 0; i < frames; i++) ClassicNmi.Frame(ram);
        }

        /// <summary>07:D036: full brightness ($05B4 = $40, speed $05B3 = 1), palette buffer (D0D5), then
        /// 07:D187 waits for the NMI to take the palette buffer ($06D9 = $3F) and one more frame; $51 := 0.</summary>
        private static void Brighten(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            cpu.Brightness = 0x40;
            cpu.FadeSpeed = 1;
            ClassicSpritePalette.BuildBuffer(ram, rom);
            menu.Third.Increment = 0;
            menu.Third.AddressHigh = 0x3F;
            ClassicNmi.FlushFrame(ram);                                         // one NMI: its VRAM update and sound frame
            cpu.FadeTimer = 0;
            if (cpu.FadeSpeed != 0)
            {
                do { ClassicNmi.Frame(ram); cpu.FadeTimer++; } while (cpu.FadeTimer < cpu.FadeSpeed);
            }
            cpu.FrameDelay = 0;
        }

        private static byte Record(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            return Rd(ram, rom, (scratch[0x2C] | scratch[0x2D] << 8) + (y & 0xFF));
        }

        private static byte Rd(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicCpuSpace.Read(ram, rom, address & 0xFFFF, 2);

        private static byte Bank02(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(2, (ushort)address));
    }
}
