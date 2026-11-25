using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Title sub-screen A (02:ACBD after Start): the "push start" text, the scripted kick ($95 states 02:AD17, AD28,
    /// AD3B), input routing, the kick animation and sprites; Start/Select opens the menus (screen 2, sub-screen 0,
    /// sound $33), the demo timer goes to the attract demo (sub-screen 4) — E3.3.e.1.d.
    /// <para>Sub-screen 7 (the same handler after the attract demo) runs the demo's kick script 02:AEF7 instead of
    /// AD17..AD3B; it is a separate leaf (E3.3.e.1.p) and throws here.</para>
    /// </summary>
    public static class ClassicTitleMenuEntry
    {
        /// <summary>02:ACBD for sub-screen A.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ram[0x59] < 0x08)
                throw new NotSupportedException("Title sub-screen 7 (02:ACF8 → AEF7, the attract demo's kick script) is not ported (E3.3.e.1.p).");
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

        private static byte Bank02(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(2, (ushort)address));
    }
}
