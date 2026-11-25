using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Title sub-screen A (02:ACBD after Start): the "push start" text, the scripted kick ($95 states 02:AD17, AD28,
    /// AD3B), input routing, the kick animation and sprites; Start/Select opens the menus (screen 2, sub-screen 0,
    /// sound $33), the demo timer goes to the attract demo (sub-screen 4) — E3.3.e.1.d.
    /// <para>Sub-screen 7 (the same handler after the attract demo) runs the demo's kick scripts 02:AEF7 instead of
    /// AD17..AD3B and keeps the demo timer running (E3.3.e.1.p).</para>
    /// </summary>
    public static class ClassicTitleMenuEntry
    {
        /// <summary>02:ACBD for sub-screens A and 7.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            PushStartText(ram, rom);                                            // ACBD JSR AE9B
            KickScript(ram, rom);                                               // ACC0 JSR ACF8
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x17);                     // ACC3 JSR AA20 (far $17 = 04:B4B2)
            ClassicInputDispatcher.Route(ram, rom);
            ClassicTitleExit.Kick(ram, rom);                                    // ACC6 JSR AA2F (far $1C)
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // ACC9 JSR AA1B (far $14)
            ClassicSpriteVisibility.Update(ram);
            int input = ClassicTitleSetup.PromptInput(ram);                     // ACCC JSR AE7C
            if ((input & 0x80) != 0)                                            // ACCF BMI ACD7
            {
                ram[0x58B] = 0;                                                 // ACD7
                ClassicSoundEffects.Request(ram, 0x33, rom);                    // ACDC JSR C2E4
                ram[0x58] = 0x02;                                               // ACE1 menus
                ram[0x59] = 0x00;                                               // ACE5..ACE7
            }
            else if ((input & 0x40) != 0)                                       // ACD1 BVC ACF7
            {
                ram[0x59] = 0x04;                                               // ACD3..ACE7 attract demo
            }
            else return;
            ClassicFade.StartOut(ram);                                          // ACE9 JSR D047
            ram[0x5B3] = 0x04;                                                  // ACEC
            ClassicTitleSetup.FadeOutToEnd(ram, rom);                           // ACF1 JSR D062
            ClassicTitleSetup.WaitFrames(ram);                                  // ACF4 JSR AE3D
        }

        /// <summary>02:AE9B: 18 tiles of 02:AEE5 to $22C6 (or blanks when $0300 bit 2 is set, the blink), and one
        /// tile ($DA or 0) to $22AD, through the VRAM queues.</summary>
        internal static void PushStartText(Span<byte> ram, ClassicPrgRom rom)
        {
            bool blank = (ram[0x300] & 0x04) != 0;                              // AE9F..AEA4
            ram[0x1C] = blank ? (byte)0 : (byte)0xDA;
            for (int x = 0; x < 0x12; x++) ram[0x696 + x] = blank ? (byte)0 : Bank02(rom, 0xAEE5 + x);   // AEAA..AEC3
            ram[0x6B9] = ram[0x1C];                                             // AEC5
            ram[0x695] = 0x12;                                                  // AECA
            ram[0x6B8] = 0x01;                                                  // AECD
            ram[0x694] = 0xC6;                                                  // AED2
            ram[0x6B7] = 0xAD;                                                  // AED7
            ram[0x6B6] = ram[0x693] = 0x22;                                     // AEDC..AEE1
        }

        /// <summary>02:ACF8 for sub-screen A: demo timer held ($0589 = $80), then state $95 through 07:EC8F (table
        /// 02:AD11; EC8F leaves the handler address in $0C/$0D).</summary>
        internal static void KickScript(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0x59] < 0x08)                                               // ACF8..ACFC: sub-screen 7
            {
                ram[0x08] &= 0x30;                                              // ACFE..AD02
                DemoKick(ram, rom);                                             // AD04 JMP AEF7
                return;
            }
            ram[0x589] = 0x80;                                                  // AD07..AD09
            int state = ram[0x95];
            if (state > 2)
                throw new NotSupportedException($"02:ACF8 state ${state:X2} is past the table 02:AD11 (three entries).");
            int entry = 0xAD11 + state * 2;                                     // AD0C JSR EC8F
            ram[0x0C] = Bank02(rom, entry);
            ram[0x0D] = Bank02(rom, entry + 1);
            switch (state)
            {
                case 0:                                                         // AD17: wait for the player to be on screen
                    ram[0x08] &= 0x30;                                          // JSR AD91
                    ram[0x04] = ram[0x08];
                    if (ram[0x327] != 0 || ram[0x314] < 0x20) return;           // AD1A..AD24
                    ram[0x95]++;                                                // AD38
                    return;
                case 1:                                                         // AD28: run until X $70 or a key
                    if (ram[0x08] == 0)
                    {
                        if (ram[0x314] < 0x70) return;                          // AD2C..AD31
                        ram[0x459] = 0x01;                                      // AD33
                    }
                    ram[0x95]++;                                                // AD38
                    return;
                default:                                                        // AD3B
                    Hold(ram);
                    return;
            }
        }

        // AD3B..AD90: keep player 0 between X $20 and $E0 (stopping movement $21 at the edge); when the ball is not
        // carried ($0492 bit 6) and has left the screen to the left, kick it back (movement 6, speed ±2).
        private static void Hold(Span<byte> ram)
        {
            int x = ram[0x314];
            int edge = -1;
            if (x >= 0xE0) edge = 0xE0;                                         // AD3B..AD42
            else if (x < 0x20) edge = 0x20;                                     // AD44..AD48
            if (edge >= 0)
            {
                ram[0x314] = (byte)edge;                                        // AD4A
                if ((ram[0x459] & 0x7F) == 0x21) ram[0x459] = 0x01;             // AD4D..AD58
            }
            if ((ram[0x492] & 0x40) != 0) return;                               // AD5B..AD60
            int speed = 0x02;                                                   // AD62
            int high = ram[0x333];
            if (high == 0)
            {
                if (ram[0x320] >= 0x08) return;                                 // AD69..AD6E
            }
            else if (high < 0x80) speed = 0xFE;                                 // AD72..AD74
            ram[0x456] = 0;                                                     // AD76..AD7B
            ram[0x3F4] = 0;
            ram[0x402] = (byte)speed;                                           // AD7E
            ram[0x43A] = 0x02;                                                  // AD81
            ram[0x448] = 0x80;                                                  // AD86
            ram[0x465] = 0x06;                                                  // AD8B
        }

        /// <summary>02:AEF7: the kick script $9E (02:AEFC: 0/1 AF04, 2 AF96, 3 AFF4), each stepped by $95 through
        /// 07:EC8F (the inner handler's address stays in $0C/$0D).</summary>
        internal static void DemoKick(Span<byte> ram, ClassicPrgRom rom)
        {
            int script = ram[0x9E];
            if (script > 3) throw new NotSupportedException($"02:AEF7 script ${script:X2} is past the table 02:AEFC (four entries).");
            int state = ram[0x95];
            int table = script <= 1 ? 0xAF09 : script == 2 ? 0xAF9B : 0xAFF9;
            int count = script <= 1 ? 7 : script == 2 ? 5 : 3;
            if (state >= count) throw new NotSupportedException($"02:AEF7 script {script} state ${state:X2} is past its table 02:{table:X4}.");
            int entry = table + ((state << 1) & 0xFF);                          // AEF9 / AF06 / AF98 / AFF6 JSR EC8F
            ram[0x0C] = Bank02(rom, entry);
            ram[0x0D] = Bank02(rom, entry + 1);
            if (script <= 1) Script0(ram, rom, state);
            else if (script == 2) Script2(ram, state);
            else Script3(ram, state);
        }

        // AF04 (scripts 0 and 1)
        private static void Script0(Span<byte> ram, ClassicPrgRom rom, int state)
        {
            switch (state)
            {
                case 0:                                                         // AF17: player 0 right of $82
                    if (ram[0x327] != 0 || ram[0x314] < 0x82) return;
                    ram[0x459] = 0x01;
                    ram[0x95]++;                                                // AF28
                    return;
                case 1:                                                         // AF2B
                    ram[0x459] = 0x0E;
                    ram[0x95]++;
                    return;
                case 2:                                                         // AF32: the next target height and ball speed
                    NesRandom.Next(ram);                                        // AF32 JSR C005
                    if (ram[0x392] < 0x40) return;                              // AF35..AF3A
                    if (ram[0x97] >= 0x08) ram[0x95]++;                         // AF3C..AF42
                    int y = (NesRandom.Next(ram) & 0x03) << 1;                  // AF44..AF4A
                    if (ram[0x97] == 0) y += 2;                                 // AF4B..AF50
                    ram[0x96] = Bank02(rom, 0xAF60 + y);                        // AF51..AF59
                    ram[0x4A3] = Bank02(rom, 0xAF61 + y);
                    ram[0x97]++;                                                // AF5C
                    if (ram[0x97] != 0) ram[0x95]++;                            // AF5E BNE AF28
                    return;
                case 3:                                                         // AF6A: A once the ball is below $96
                    if (ram[0x392] >= ram[0x96]) return;
                    Press(ram, 0x80);                                           // AD9A
                    ram[0x95] = 0x02;
                    return;
                case 4:                                                         // AF7B: B once the ball is below $96
                    if (ram[0x392] >= ram[0x96]) return;
                    Press(ram, 0x40);
                    ram[0x95]++;
                    return;
                case 5:                                                         // AF8A: ball on the second screen
                    if (ram[0x333] == 0) return;
                    ram[0x459] = 0x21;
                    ram[0x95]++;
                    return;
                default: return;                                                // AF2A
            }
        }

        // AF96 (script 2)
        private static void Script2(Span<byte> ram, int state)
        {
            switch (state)
            {
                case 0:                                                         // AFA5: A+B at X $50
                    if (ram[0x327] != 0 || ram[0x314] < 0x50) return;
                    Press(ram, 0xC0);
                    ram[0x95]++;                                                // AFB6
                    return;
                case 1:                                                         // AFB9
                    if (ram[0x459] != 0x81) return;
                    ram[0x459] = 0x21;
                    ram[0x95]++;
                    return;
                case 2:                                                         // AFC7: two runs to the right edge
                    if (ram[0x97] >= 0x02) { ram[0x95] = 0x04; return; }        // AFDD
                    if (ram[0x314] < 0xE0) return;
                    ram[0x4A3] = 0x80;
                    ram[0x97]++;
                    if (ram[0x97] != 0) ram[0x95]++;                            // AFDB BNE AFB6
                    return;
                case 3:                                                         // AFE2: back at the left edge
                    if (ram[0x314] >= 0x20) return;
                    ram[0x4A3] = 0x00;
                    ram[0x95] = 0x02;
                    return;
                default: return;                                                // AFB8
            }
        }

        // AFF4 (script 3)
        private static void Script3(Span<byte> ram, int state)
        {
            switch (state)
            {
                case 0:                                                         // AFFF: hold right until the ball is at $F0
                    ram[0x04] = 0x01;
                    if (ram[0x320] < 0xF0) return;
                    ram[0x43A] = 0x02;                                          // B00A..B011
                    ram[0x402] = 0xFE;
                    ram[0x95]++;                                                // B014
                    return;
                case 1:                                                         // B017
                    ram[0x04] = 0x01;
                    if (ram[0x327] == 0 || ram[0x314] < 0x60) return;
                    ram[0x4A3] = 0x80;
                    ram[0x95]++;                                                // B02C BNE B014
                    return;
                default:                                                        // B02E: hold left
                    ram[0x04] = 0x02;
                    return;
            }
        }

        // AD9A: a scripted button press: $08 |= A, $04 = $08.
        private static void Press(Span<byte> ram, byte buttons)
        {
            ram[0x1C] = buttons;
            ram[0x08] |= buttons;
            ram[0x04] = ram[0x08];
        }

        private static byte Bank02(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(2, (ushort)address));
    }
}
