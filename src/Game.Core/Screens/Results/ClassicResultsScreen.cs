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
            int sub = ram[0x59];
            if (sub > 10) throw new NotSupportedException($"Results sub-screen ${sub:X2} is outside the 02:BB62 table.");
            ram[0x0C] = Bank02(rom, 0xBB62 + sub * 2);                          // EC8F leaves the handler in $0C/$0D
            ram[0x0D] = Bank02(rom, 0xBB63 + sub * 2);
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
                    ram[0x58C] = 0;
                    ram[0x59]++;
                    break;
                case 6:                                                         // BE59
                    Hide(ram, rom);
                    if (!Pages(ram, rom)) return;
                    ram[0x606] = (byte)(ram[0x61F] + 0x36);
                    ram[0x604] = 0x80;
                    ram[0x5E6] = 2;
                    ram[0x59]++;
                    break;
                case 7:                                                         // BE76
                    ClassicTextWriter.Run(ram, rom);                            // C071 -> C317
                    Hide(ram, rom);
                    if (ram[0x605] >= 0x80) return;
                    FadeOut(ram, rom);
                    ram[0x5E6] = 0;
                    ram[0x392] = 0;
                    ram[0x59]++;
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
            ram[0x4D] |= 0x02;                                                  // C062 -> EF54
            ram[0x56] = 0xF0;
            ram[0x4F] = 0x80;
            ram[0x5E6] = 3;
            ram[0xEC] = ram[0xEE] = ram[0xEF] = ram[0xF0] = ram[0xF2] = ram[0xF3] = 0;
            ram[0xED] = ram[0xF1] = 1;
            Figures(ram, rom);                                                  // BA66
            Objects(ram, rom);                                                  // BB3C
            Far14(ram, rom);                                                    // AA1B
            ClassicFade.StartIn(ram);                                           // C059 -> D04F
            ClassicSoundEffects.Request(ram, 0x0B, rom);
            ram[0x59]++;
        }

        // BBB1
        private static void Victory(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicFade.Step(ram, rom);                                         // C05C -> D073
            Objects(ram, rom);
            Far14(ram, rom);
            if ((ram[0x7E5] & 0x02) != 0) return;                               // music still playing
            ClassicSoundEffects.Request(ram, 0x44, rom);
            SetTimer(ram, 0x10);
            ram[0x59]++;
        }

        // BBCE
        private static void TextScreen(Span<byte> ram, ClassicPrgRom rom)
        {
            Hide(ram, rom);                                                     // BEC8
            if (!Timer(ram)) return;                                            // AE7C / BVC
            FadeOut(ram, rom);                                                  // C044, C04A, AE3D
            ClassicScreenLoad.Load(ram, rom, 0x1C);                             // C068 -> E828
            int team = ram[0x61F];
            int y = (team << 4) & 0xFF;
            for (int x = 0; x < 0x10; x++, y = (y + 1) & 0xFF) ram[0x696 + x] = Bank02(rom, 0xBCD0 + y);
            ram[0x695] = 0x10; ram[0x694] = 0xA9; ram[0x693] = 0x20;
            if (team != 0)
            {
                ram[0x6B9] = 0xDA;
                ram[0x6B8] = 1;
                int a = ((team << 1) & 0xFF) + team + ((team >> 7) & 1);        // ASL / ADC (ASL carry)
                int c = a >> 8;
                ram[0x6B7] = (byte)((a & 0xFF) + 0x88 + c);
                ram[0x6B6] = 0x20;
            }
            ram[0x34D] -= 0x38;
            ram[0x34E] -= 0x38;
            ram[0x359] -= 0x38;
            ram[0x327] = ram[0x328] = ram[0x333] = 0;
            ram[0xF1] = ram[0xED] = 0;
            ram[0x5AE] = 0x1D;
            ram[0x5AF] = ram[0x5B0] = ram[0x5B1] = 0x2B;
            ram[0x7C] = ram[0x74]; ram[0x31C] = ram[0x314]; ram[0x355] = ram[0x34D]; ram[0x38E] = ram[0x386]; ram[0x48E] = ram[0x486];
            ram[0x7D] = ram[0x75]; ram[0x31D] = ram[0x315]; ram[0x356] = ram[0x34E]; ram[0x38F] = ram[0x387];
            ram[0x7E] = ram[0x80]; ram[0x31E] = ram[0x320]; ram[0x357] = ram[0x359]; ram[0x390] = ram[0x392];
            ram[0x58C] = 0xFF;
            SetTimer(ram, 0x2C);
            ram[0x58A]++;
            Shown(ram, rom);                                                    // BED4
            ClassicFade.StartIn(ram);
            ClassicSoundEffects.Request(ram, 0x0E, rom);
            ram[0x58B] = 0x80;
            ram[0x59]++;
        }

        // BD00
        private static void Pictures(Span<byte> ram, ClassicPrgRom rom)
        {
            Shown(ram, rom);
            ClassicFade.Step(ram, rom);
            if (!Timer(ram)) return;
            FadeOut(ram, rom);
            ram[0x58C]++;
            int n = ram[0x58C];
            if (n >= 7) { ram[0x59]++; return; }
            ClassicScreenLoad.Load(ram, rom, (byte)(n + 0x1D));
            ram[0x2C] = Bank02(rom, 0xBEEC + n * 2);
            ram[0x2D] = Bank02(rom, 0xBEED + n * 2);
            int y = 0;
            SetTimer(ram, Record(ram, rom, y));
            if (ram[0x589] < 0x40) ram[0x58A]++;
            ram[0x5B8] = 0x08;
            ram[0x5B9] = Record(ram, rom, ++y);
            ram[0x5BA] = 0x20;
            ram[0x5BB] = Record(ram, rom, ++y);
            ram[0x4E] = 5;                                                      // C00B -> EE9A
            ram[0x5B0] = Record(ram, rom, ++y);
            ram[0x5B1] = Record(ram, rom, ++y);
            for (int x = 0; ; )
            {
                ram[0x399 + x] = 0xFF;
                ram[0x486 + x] = ram[0x61 + x] = ram[0x327 + x] = ram[0x360 + x] = 0;
                byte a = Record(ram, rom, ++y);
                if (a != 0xFF)
                {
                    ram[0x74 + x] = a;
                    ram[0x399 + x] = 0;
                    ram[0x314 + x] = Record(ram, rom, ++y);
                    ram[0x34D + x] = Record(ram, rom, ++y);
                    ram[0x386 + x] = Record(ram, rom, ++y);
                    if (ram[0x386 + x] != 0) ram[0x486 + x] = 0x80;
                    ram[0x55C + x] = Record(ram, rom, ++y);
                }
                x++;
                if (x < 4) continue;
                if (x == 0x0D) break;
                x = 0x0C;
            }
            ram[0x6D]++;
            Shown(ram, rom);
            ClassicFade.StartIn(ram);
        }

        // BDC0
        private static void Screen24(Span<byte> ram, ClassicPrgRom rom)
        {
            Figures(ram, rom);
            ram[0x74] = ram[0x7C]; ram[0x314] = ram[0x31C]; ram[0x34D] = ram[0x355]; ram[0x386] = ram[0x38E]; ram[0x486] = ram[0x48E];
            ram[0x75] = ram[0x7D]; ram[0x315] = ram[0x31D]; ram[0x34E] = ram[0x356]; ram[0x387] = ram[0x38F];
            ram[0x80] = ram[0x7E]; ram[0x320] = ram[0x31E]; ram[0x359] = ram[0x357]; ram[0x392] = ram[0x390];
            ram[0x327] = ram[0x328] = ram[0x333] = ram[0x3A5] = 0;
            ram[0x5AE] = 0x1D;
            ram[0x5AF] = ram[0x5B0] = ram[0x5B1] = 0x2B;
            Hide(ram, rom);
            ClassicScreenLoad.Load(ram, rom, 0x24);
            SetTimer(ram, 0);
            ram[0x58A] += 2;
            ClassicFade.StartIn(ram);
            ram[0x59]++;
        }

        // BE9B: true (carry) after the fourth page; pages advance on the AE7C timer with sound $4C.
        private static bool Pages(Span<byte> ram, ClassicPrgRom rom)
        {
            if (!Timer(ram)) return false;
            ram[0x58C]++;
            if (ram[0x58C] >= 4) return true;
            SetTimer(ram, 0x40);
            ClassicSoundEffects.Request(ram, 0x4C, rom);
            return false;
        }

        // AA95
        private static void Closing(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicScreenLoad.Load(ram, rom, 0x00);
            ram[0x4D] |= 0x02;                                                  // C062 -> EF54
            ram[0x6D] = 8;
            ram[0x93]++;
            ram[0xA0]--;
            Timeline(ram, rom);                                                 // AE01
            ram[0x320] = 0x90;
            ram[0x359] = 0x56;
            ram[0x5AE] = 0x1D; ram[0x5AF] = 0x1F; ram[0x5B0] = 0x21;
            ram[0x5B8] = 0x70; ram[0x5B9] = 0x71;
            ram[0x4E] = 5;                                                      // C00B -> EE9A
            ClassicFade.StartIn(ram);
            ram[0x5B3] = 4;
            ram[0x59]++;
        }

        // AAD9
        private static void ClosingStep(Span<byte> ram, ClassicPrgRom rom)
        {
            Timeline(ram, rom);
            if (ram[0x5B2] < 0x80) ClassicFade.Step(ram, rom);
            if (ram[0xA0] < 2) return;
            if (ram[0x96] < 8)
            {
                int y = ram[0x96]++;
                ram[0x5AC] = Bank02(rom, 0xAB40 + y);
                ClassicSpritePalette.BuildBuffer(ram, rom);                     // C06E -> D0D5
                ram[0x6D9] = 0x3F;
            }
            int a = ram[0x95]++;
            if (a < 0x17)
            {
                int y = ((a & 0xFE) << 1) & 0xFF;
                for (int x = 0; x < 4; x++) ram[0x696 + x] = Bank02(rom, 0xAB48 + y + x);
                ram[0x695] = 4; ram[0x694] = 0xDB; ram[0x693] = 0x23;
            }
            if (ram[0xA0] != 7) return;
            ram[0x5AC] = 0x3C;
            ram[0x5AE]++; ram[0x5AF]++; ram[0x5B0]++;
            Brighten(ram, rom);                                                 // C047 -> D036
        }

        // AE01: object 12 follows the timeline 02:AE29 ($A0 phase, $93 countdown, $80 animation).
        private static void Timeline(Span<byte> ram, ClassicPrgRom rom)
        {
            if (--ram[0x93] == 0)
            {
                ram[0xA0]++;
                if (ram[0xA0] >= 9) End(ram, rom);                              // AE65
                else
                {
                    int y = (ram[0xA0] << 1) & 0xFF;
                    ram[0x80] = Bank02(rom, 0xAE29 + y);
                    ram[0x93] = Bank02(rom, 0xAE2A + y);
                }
            }
            ClassicSpriteOrder.Append(ram, 0x0C, rom);                          // AE22
            Far14(ram, rom);
        }

        // AE65
        private static void End(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0x58] != 3)
            {
                ClassicFade.StartOut(ram);
                ram[0x5B3] = 4;
                FadeLoop(ram, rom);
                Wait(ram, 8);
            }
            ram[0x59]++;
        }

        // BA66: figure set-up for the victory screen.
        private static void Figures(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x5AE] = 7;
            ram[0x5AF] = ram[0x5B0] = ram[0x5B1] = 4;
            ram[0x61] = ram[0x62] = ram[0x6D] = 4;
            ram[0x5B8] = 0x2C; ram[0x5B9] = 0x2D; ram[0x5BA] = 0x2E; ram[0x5BB] = 0x2F;
            ram[0x4E] = 5;                                                      // C00B -> EE9A
            ram[0x568] = 0;
            ram[0x569] = ram[0x56A] = ram[0x56B] = 0xFF;
            ram[0x55C] = Rd(ram, rom, 0xB511 + ram[0x532]);
            ram[0x55D] = Rd(ram, rom, 0xB511 + ram[0x53C]);
            ram[0x4A3] = ram[0x4A4] = 0x80;
            ram[0x4AF] = 0;
            for (int i = 2; i >= 0; i--)
            {
                ram[0x1C] = (byte)i;
                int x = Bank02(rom, 0xBB1E + i);
                ram[0x3F6 + x] = ram[0x3E8 + x] = ram[0x412 + x] = ram[0x404 + x] = 0;
                ram[0x42E + x] = ram[0x420 + x] = ram[0x360 + x] = ram[0x386 + x] = 0;
                ram[0x399 + x] = ram[0x44A + x] = ram[0x43C + x] = ram[0x486 + x] = 0;
                ram[0x479 + x] = 0xFF;
                int t = ram[0x61F];
                int a = ((t << 1) & 0xFF) + t + ((t >> 7) & 1);                  // ASL / ADC $061F
                int y = ((a & 0xFF) + i + (a >> 8)) & 0xFF;                       // ADC $1C (carry of the first ADC)
                ram[0x459 + x] = Rd(ram, rom, 0xBB21 + y);
                y = (y << 1) & 0xFF;
                ram[0x314 + x] = Rd(ram, rom, 0xBB2A + y);
                ram[0x34D + x] = Rd(ram, rom, 0xBB2B + y);
                ram[0x327 + x] = 1;
            }
            ram[0x1C] = 0xFF;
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
            for (int x = 2; x < 0x0C; x++) ram[0x399 + x] = 0xFF;
            Shown(ram, rom);
        }

        // BED4: $050E := $FF, every object with $0399 = 0 into the sprite list, far $14.
        private static void Shown(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x50E] = 0xFF;
            for (int x = 0; x < 0x0D; x++)
                if (ram[0x399 + x] == 0) ClassicSpriteOrder.Append(ram, x, rom);
            Far14(ram, rom);
        }

        // BEBF
        private static void SetTimer(Span<byte> ram, byte value)
        {
            ram[0x589] = value;
            ram[0x58A] = 1;
        }

        /// <summary>AE7C: true (V) when the 16-bit countdown $0589/$058A ran out. While pad 1 holds Start
        /// or Select the countdown pauses ($1C = $80: N set, V clear).</summary>
        private static bool Timer(Span<byte> ram)
        {
            ram[0x1C] = 0;
            if ((ram[0x08] & 0x30) != 0) { ram[0x1C] = 0x80; return false; }
            if (--ram[0x589] != 0) return false;
            if (--ram[0x58A] != 0) return false;
            ram[0x1C] = 0x40;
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
            do { ClassicFade.Step(ram, rom); ClassicNmi.Frame(ram); } while (ram[0x5B2] < 0x80);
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
            ram[0x5B4] = 0x40;
            ram[0x5B3] = 1;
            ClassicSpritePalette.BuildBuffer(ram, rom);
            ram[0x692] = 0;
            ram[0x6D9] = 0x3F;
            ClassicVramFlush.Run(ram);                                          // the NMI's VRAM update
            ClassicNmi.Frame(ram);
            ram[0x5B5] = 0;
            if (ram[0x5B3] != 0)
            {
                do { ClassicNmi.Frame(ram); ram[0x5B5]++; } while (ram[0x5B5] < ram[0x5B3]);
            }
            ram[0x51] = 0;
        }

        private static byte Record(Span<byte> ram, ClassicPrgRom rom, int y) => Rd(ram, rom, (ram[0x2C] | ram[0x2D] << 8) + (y & 0xFF));

        private static byte Rd(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicCpuSpace.Read(ram, rom, address & 0xFFFF, 2);

        private static byte Bank02(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(2, (ushort)address));
    }
}
