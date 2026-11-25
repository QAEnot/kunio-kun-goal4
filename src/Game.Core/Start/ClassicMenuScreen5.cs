using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen 5 of far $12 (05:8ABE via 80A3) — E3.3.e.1.k: two cursors (objects 2 and 3, pads of
    /// <c>$05CC</c> = 0 and 1) pick a team each from twelve (05:8CFE); A confirms (cursor bit 7), B reopens; when both
    /// are confirmed, or on Start, the teams go to <c>$052C</c>/<c>$052D</c> (8CC6) and the screen fades out to
    /// <c>$59</c> := 6. With <c>$57</c> bit 5 and one player (<c>$5D</c> = 1) pad 1 also drives the second cursor once the
    /// first is confirmed. Every frame the team figures, faces and palettes follow the cursors (8C2D).
    /// States <c>$05C9</c> (05:8AD1): 0 (8B6E) fade-in, 1 (8B80) choice.
    /// The meaning (versus-mode team select) is a hypothesis.
    /// </summary>
    public static class ClassicMenuScreen5
    {
        private const int State = 0x5C9, Cursor = 0x5CA, Team = 0x5CC, Code = 0x5CD;

        /// <summary>05:8ABE, entered from far $12 (8055 → 80A3) after its dispatch.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ram[0x59] < 0x80)                                               // 8ABE..8AC0
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 8AC2 JSR 80DF
                Setup(ram, rom);                                                // 8AC5 JSR 8AD5
            }
            ClassicHalfTimeMenu.Tables(ram, rom, 0x8C76);                       // 8AC8 JSR 8C73 -> 8205
            int state = ram[State];
            if (state > 1)
                throw new NotSupportedException($"Menu 5 state $05C9 = {state:X2} is outside the 05:8AD1 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x8AD1, state);              // 8ACB..8ACE JSR EC8F
            if (state == 0)                                                     // 8B6E
            {
                if (ram[0x5B2] >= 0x80) ram[State]++;
                ClassicFade.Step(ram, rom);                                     // 8B76 C05C -> D073
            }
            else Choose(ram, rom);
            Figures(ram, rom);                                                  // 8C2D
        }

        // 8B80
        private static void Choose(Span<byte> ram, ClassicPrgRom rom)
        {
            if ((ram[0x57] & 0x20) != 0 && ram[0x5D] == 1)                      // 8B80..8B8A
            {
                ram[0x09] = 0;                                                  // 8B8C..8B8E
                if (ram[Cursor] >= 0x80) ram[0x09] = ram[0x08];                 // 8B90..8B97
            }
            for (int y = 0, x = 2; y < 2; y++, x++)                             // 8B99..8B9B, 8C21..8C2A
            {
                ram[Team] = (byte)y;                                            // 8B9D
                if ((ram[Cursor] & ram[Cursor + 1]) >= 0x80) { Finish(ram, rom); return; }   // 8BA0..8BA6 -> 8BC5
                ClassicHalfTimeMenu.Button(ram);                                // 8BA8 JSR 817E
                int code = ram[Code];
                ClassicHalfTimeMenu.Dispatch(ram, rom, 0x8BAE, code);           // 8BAB JSR EC8F
                switch (code)
                {
                    case 1:                                                     // 8BC0
                        ClassicSoundEffects.Request(ram, 0x33, rom);
                        Finish(ram, rom);
                        return;
                    case 3:                                                     // 8BCE
                        if (ram[Cursor + y] < 0x80)
                        {
                            ClassicSoundEffects.Request(ram, 0x33, rom);
                            ram[Cursor + y] |= 0x80;
                            ClassicMenuScreen7.Mark(ram, rom, 0, x);            // 82B0 (A = 0)
                        }
                        break;
                    case 4:                                                     // 8BEB
                        ClassicSoundEffects.Request(ram, 0x34, rom);
                        if (ram[Cursor + y] >= 0x80)
                        {
                            ram[Cursor + y] &= 0x7F;
                            ClassicMenuScreen7.Mark(ram, rom, 2, x);            // 82EF
                        }
                        break;
                    case 5: case 6: case 7: case 8:                             // 8C06
                        if (ram[Cursor + y] < 0x80)
                        {
                            ClassicSoundEffects.Request(ram, 0x32, rom);
                            ClassicHalfTimeMenu.MoveCursor(ram, rom, x);        // 81DD
                        }
                        break;
                }
                ClassicHalfTimeMenu.Cursor(ram, rom, x);                        // 8C16 JSR 822A
                ClassicHalfTimeMenu.Blink(ram, x, 0x0D);                        // 8C19..8C1B JSR 828D
                ClassicSpriteOrder.Append(ram, x, rom);                         // 8C1E C065 -> EB8C
            }
        }

        // 8BC5: teams from the cursors (8CC6), fade out to sub 6 (8CEE).
        private static void Finish(Span<byte> ram, ClassicPrgRom rom)
        {
            TeamsFromCursors(ram, rom);                                         // 8BC5 JSR 8CC6
            ClassicFade.StartOut(ram);                                          // 8CEE C044 -> D047
            ClassicTitleSetup.FadeOutToEnd(ram, rom);                           // 8CF1 C04A -> D062
            ram[Team] = 0;                                                      // 8CF4..8CF6
            ram[0x59] = 6;                                                      // 8CF9..8CFB
        }

        /// <summary>05:8CC6: <c>$052C</c>/<c>$052D</c> = 05:8CFE[cursor &amp; $0F]; with <c>$57</c> bit 5 and <c>$5D</c> = 1
        /// the second team gets bit 7 (computer-controlled).</summary>
        internal static void TeamsFromCursors(Span<byte> ram, ClassicPrgRom rom)
        {
            for (int x = 0; x < 2; x++)
                ram[0x52C + x] = ClassicHalfTimeMenu.Read(ram, rom, 0x8CFE + (ram[Cursor + x] & 0x0F));
            if ((ram[0x57] & 0x20) != 0 && ram[0x5D] == 1) ram[0x52D] |= 0x80;  // 8CD9..8CEA
        }

        // 8C2D: objects (8041 far $1D), sprites (8014), EE9A; faces of the current choice into $66/$67 (BD38 with
        // $05B9/$05BA kept), teams (8CC6), palettes (BDB0), sprite palette buffer (D0D5), $06D9 := $3F.
        private static void Figures(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicMenu1Helpers.Objects(ram, rom);                              // 8C30 JSR 8041
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8C33 JSR 8014
            ClassicSpriteVisibility.Update(ram);
            ClassicNmi.SpriteBanks(ram);                                        // 8C36 C00B -> EE9A
            ram[0x5B9] = ram[0x66];                                             // 8C39..8C42
            ram[0x5BA] = ram[0x67];
            ClassicKickoffSetup.Faces(ram, rom);                                // 8C45 JSR BD38
            byte b9 = ram[0x66], ba = ram[0x67];                                // 8C48..8C61: swap through the stack
            ram[0x66] = ram[0x5B9];
            ram[0x67] = ram[0x5BA];
            ram[0x5BA] = ba;
            ram[0x5B9] = b9;
            TeamsFromCursors(ram, rom);                                         // 8C64 JSR 8CC6
            ClassicKickoffSetup.Palettes(ram, rom);                             // 8C67 JSR BDB0
            ClassicSpritePalette.BuildBuffer(ram, rom, 5);                      // 8C6A C06E -> D0D5
            ram[0x6D9] = 0x3F;                                                  // 8C6D..8C6F
        }

        /// <summary>05:8AD5: cursors 0 and 6, ball animation 0, $63/$64 := 5, $6D/$05AE := 1, sprite banks $08/·/·/$09,
        /// faces (BD38), palettes (BDB0), EE9A; players 0 and 1 reset (movement 1, action $FF) at 05:8B7C; the ball at
        /// ($80, $D0); the frame (8D0A).</summary>
        internal static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[Cursor] = 0; ram[0x80] = 0;                                     // 8AD5..8ADA
            ram[Cursor + 1] = 6;                                                // 8ADD..8ADF
            ram[0x63] = ram[0x64] = 5;                                          // 8AE2..8AE7
            ram[0x6D] = ram[0x5AE] = 1;                                         // 8AEA..8AEF
            ram[0x5B8] = 0x08;                                                  // 8AF2..8AF8
            ram[0x5BB] = 0x09;
            ClassicKickoffSetup.Faces(ram, rom);                                // 8AFB JSR BD38
            ClassicKickoffSetup.Palettes(ram, rom);                             // 8AFE JSR BDB0
            ClassicNmi.SpriteBanks(ram);                                        // 8B01 C00B -> EE9A
            for (int x = 0; x < 2; x++)                                         // 8B04..8B45
            {
                ram[0x61 + x] = ram[0x327 + x] = ram[0x360 + x] = ram[0x386 + x] = ram[0x399 + x] = 0;
                ram[0x3E8 + x] = ram[0x3F6 + x] = ram[0x404 + x] = ram[0x412 + x] = ram[0x420 + x] = ram[0x42E + x] = 0;
                ram[0x479 + x] = 0xFF;
                ram[0x459 + x] = 0x01;
                ram[0x314 + x] = Bank05(rom, 0x8B7C + 2 * x);
                ram[0x34D + x] = Bank05(rom, 0x8B7D + 2 * x);
            }
            ram[0x4D6] = ram[0x4A3] = 0;                                        // 8B47..8B4C
            ram[0x4A4] = ram[0x320] = 0x80;                                     // 8B4F..8B54
            ram[0x359] = 0xD0;                                                  // 8B57..8B59
            ram[0x333] = ram[0x36C] = ram[0x392] = ram[0x3A5] = 0;              // 8B5C..8B67
            Frame(ram, rom);                                                    // 8B6A JSR 8D0A
        }

        // 8D0A: rendering off; unless $57 bit 6 the buffer $0693 from 05:8D61 (5 bytes); $06B9 = $5D | $80 at 05:8D66's
        // address; the text 05:8D69[$5D] into $06D9 (its length + 3 bytes); EFAD; rendering on; sound 2.
        private static void Frame(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicScreenLoad.WaitForNmi(ram);                                  // C011 -> ECA9
            ram[0x4C] &= 0x7F;                                                  // C017 -> EE71
            ram[0x4D] &= 0xE7;                                                  // C01D -> ECC1
            if ((ram[0x57] & 0x40) == 0)                                        // 8D13..8D15 BIT / BVS
                for (int y = 4; y >= 0; y--) ram[0x693 + y] = Bank05(rom, 0x8D61 + y);
            ram[0x6B9] = (byte)(ram[0x5D] | 0x80);                              // 8D22..8D26
            for (int y = 2; y >= 0; y--) ram[0x6B6 + y] = Bank05(rom, 0x8D66 + y);
            int t = (ram[0x5D] << 1) & 0xFF;                                    // 8D34..8D40
            ram[0x2C] = ClassicHalfTimeMenu.Read(ram, rom, 0x8D69 + t);
            ram[0x2D] = ClassicHalfTimeMenu.Read(ram, rom, 0x8D6A + t);
            int text = ram[0x2C] | ram[0x2D] << 8;
            int n = (ClassicHalfTimeMenu.Read(ram, rom, text + 2) + 3) & 0xFF;  // 8D42..8D49 (CLC / ADC #3)
            int i = n;                                                          // 8D4A..8D50: DEY / BPL
            do { ram[0x6D9 + i] = ClassicHalfTimeMenu.Read(ram, rom, text + i); i = (i - 1) & 0xFF; } while (i < 0x80);
            ClassicVramFlush.Run(ram);                                          // 8D52 C06B -> EFAD
            ram[0x4D] |= 0x18;                                                  // C01A -> ECCB
            ram[0x4C] |= 0x80;                                                  // C014 -> EE65
            ClassicSoundEffects.Request(ram, 0x02, rom);                        // 8D5B..8D5D
        }

        private static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
