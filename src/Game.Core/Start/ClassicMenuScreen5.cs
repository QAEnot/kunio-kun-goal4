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
        /// <summary>05:8ABE, entered from far $12 (8055 → 80A3) after its dispatch.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)                                          // 8ABE..8AC0
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 8AC2 JSR 80DF
                Setup(ram, rom);                                                // 8AC5 JSR 8AD5
            }
            ClassicHalfTimeMenu.Tables(ram, rom, 0x8C76);                       // 8AC8 JSR 8C73 -> 8205
            int state = menu.State;
            if (state > 1)
                throw new NotSupportedException($"Menu 5 state $05C9 = {state:X2} is outside the 05:8AD1 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x8AD1, state);              // 8ACB..8ACE JSR EC8F
            if (state == 0)                                                     // 8B6E
            {
                if (cpu.FadeFlags >= 0x80) menu.State++;
                ClassicFade.Step(ram, rom);                                     // 8B76 C05C -> D073
            }
            else Choose(ram, rom);
            Figures(ram, rom);                                                  // 8C2D
        }

        // 8B80
        private static void Choose(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if ((cpu.Mode & 0x20) != 0 && cpu.PadCount == 1)                  // 8B80..8B8A
            {
                cpu.PadPress(1) = 0;                                           // 8B8C..8B8E
                if (menu.Cursor >= 0x80) cpu.PadPress(1) = cpu.PadPress(0);   // 8B90..8B97
            }
            for (int y = 0, x = 2; y < 2; y++, x++)                             // 8B99..8B9B, 8C21..8C2A
            {
                menu.Team = (byte)y;                                            // 8B9D
                if ((menu.Cursor & menu.CursorAt(1)) >= 0x80) { Finish(ram, rom); return; }   // 8BA0..8BA6 -> 8BC5
                ClassicHalfTimeMenu.Button(ram);                                // 8BA8 JSR 817E
                int code = menu.Code;
                ClassicHalfTimeMenu.Dispatch(ram, rom, 0x8BAE, code);           // 8BAB JSR EC8F
                switch (code)
                {
                    case 1:                                                     // 8BC0
                        ClassicSoundEffects.Request(ram, 0x33, rom);
                        Finish(ram, rom);
                        return;
                    case 3:                                                     // 8BCE
                        if (menu.CursorAt(y) < 0x80)
                        {
                            ClassicSoundEffects.Request(ram, 0x33, rom);
                            menu.CursorAt(y) |= 0x80;
                            ClassicMenuScreen7.Mark(ram, rom, 0, x);            // 82B0 (A = 0)
                        }
                        break;
                    case 4:                                                     // 8BEB
                        ClassicSoundEffects.Request(ram, 0x34, rom);
                        if (menu.CursorAt(y) >= 0x80)
                        {
                            menu.CursorAt(y) &= 0x7F;
                            ClassicMenuScreen7.Mark(ram, rom, 2, x);            // 82EF
                        }
                        break;
                    case 5: case 6: case 7: case 8:                             // 8C06
                        if (menu.CursorAt(y) < 0x80)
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
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            TeamsFromCursors(ram, rom);                                         // 8BC5 JSR 8CC6
            ClassicFade.StartOut(ram);                                          // 8CEE C044 -> D047
            ClassicTitleSetup.FadeOutToEnd(ram, rom);                           // 8CF1 C04A -> D062
            menu.Team = 0;                                                      // 8CF4..8CF6
            cpu.Subscreen = 6;                                                 // 8CF9..8CFB
        }

        /// <summary>05:8CC6: <c>$052C</c>/<c>$052D</c> = 05:8CFE[cursor &amp; $0F]; with <c>$57</c> bit 5 and <c>$5D</c> = 1
        /// the second team gets bit 7 (computer-controlled).</summary>
        internal static void TeamsFromCursors(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            for (int x = 0; x < 2; x++)
                cpu.Team(x).Identity = ClassicHalfTimeMenu.Read(ram, rom, 0x8CFE + (menu.CursorAt(x) & 0x0F));
            if ((cpu.Mode & 0x20) != 0 && cpu.PadCount == 1) cpu.Team(1).Identity |= 0x80;   // 8CD9..8CEA
        }

        // 8C2D: objects (8041 far $1D), sprites (8014), EE9A; faces of the current choice into $66/$67 (BD38 with
        // $05B9/$05BA kept), teams (8CC6), palettes (BDB0), sprite palette buffer (D0D5), $06D9 := $3F.
        private static void Figures(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            ClassicMenu1Helpers.Objects(ram, rom);                              // 8C30 JSR 8041
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8C33 JSR 8014
            ClassicSpriteVisibility.Update(ram);
            ClassicNmi.SpriteBanks(ram);                                        // 8C36 C00B -> EE9A
            cpu.SpriteBank(1) = cpu.Slot(5).SpriteSet;                        // 8C39..8C42
            cpu.SpriteBank(2) = cpu.Slot(6).SpriteSet;
            ClassicKickoffSetup.Faces(ram, rom);                                // 8C45 JSR BD38
            byte b9 = cpu.Slot(5).SpriteSet, ba = cpu.Slot(6).SpriteSet;      // 8C48..8C61: swap through the stack
            cpu.Slot(5).SpriteSet = cpu.SpriteBank(1);
            cpu.Slot(6).SpriteSet = cpu.SpriteBank(2);
            cpu.SpriteBank(2) = ba;
            cpu.SpriteBank(1) = b9;
            TeamsFromCursors(ram, rom);                                         // 8C64 JSR 8CC6
            ClassicKickoffSetup.Palettes(ram, rom);                             // 8C67 JSR BDB0
            ClassicSpritePalette.BuildBuffer(ram, rom, 5);                      // 8C6A C06E -> D0D5
            menu.Third.AddressHigh = 0x3F;                                      // 8C6D..8C6F
        }

        /// <summary>05:8AD5: cursors 0 and 6, ball animation 0, $63/$64 := 5, $6D/$05AE := 1, sprite banks $08/·/·/$09,
        /// faces (BD38), palettes (BDB0), EE9A; players 0 and 1 reset (movement 1, action $FF) at 05:8B7C; the ball at
        /// ($80, $D0); the frame (8D0A).</summary>
        internal static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            menu.Cursor = 0; cpu.Ball.Animation = 0;                           // 8AD5..8ADA
            menu.CursorAt(1) = 6;                                               // 8ADD..8ADF
            cpu.Slot(2).SpriteSet = cpu.Slot(3).SpriteSet = 5;                // 8AE2..8AE7
            cpu.Ball.SpriteSet = cpu.SpritePalette(0) = 1;                    // 8AEA..8AEF
            cpu.SpriteBank(0) = 0x08;                                          // 8AF2..8AF8
            cpu.SpriteBank(3) = 0x09;
            ClassicKickoffSetup.Faces(ram, rom);                                // 8AFB JSR BD38
            ClassicKickoffSetup.Palettes(ram, rom);                             // 8AFE JSR BDB0
            ClassicNmi.SpriteBanks(ram);                                        // 8B01 C00B -> EE9A
            for (int x = 0; x < 2; x++)                                         // 8B04..8B45
            {
                cpu.Slot(x).SpriteSet = cpu.Slot(x).XHigh = cpu.Slot(x).YHigh = cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0;
                cpu.Slot(x).VelocityXLow = cpu.Slot(x).VelocityXHigh = cpu.Slot(x).VelocityYLow = cpu.Slot(x).VelocityYHigh = cpu.Slot(x).VelocityZLow = cpu.Slot(x).VelocityZHigh = 0;
                cpu.Slot(x).QueuedAction = 0xFF;
                cpu.Slot(x).Movement = 0x01;
                cpu.Slot(x).XLow = Bank05(rom, 0x8B7C + 2 * x);
                cpu.Slot(x).YLow = Bank05(rom, 0x8B7D + 2 * x);
            }
            cpu.LastOwner = cpu.Slot(0).Facing = 0;                           // 8B47..8B4C
            cpu.Slot(1).Facing = cpu.Ball.XLow = 0x80;                        // 8B4F..8B54
            cpu.Ball.YLow = 0xD0;                                              // 8B57..8B59
            cpu.Ball.XHigh = cpu.Ball.YHigh = cpu.Ball.ZLow = cpu.Ball.ZHigh = 0;   // 8B5C..8B67
            Frame(ram, rom);                                                    // 8B6A JSR 8D0A
        }

        // 8D0A: rendering off; unless $57 bit 6 the buffer $0693 from 05:8D61 (5 bytes); $06B9 = $5D | $80 at 05:8D66's
        // address; the text 05:8D69[$5D] into $06D9 (its length + 3 bytes); EFAD; rendering on; sound 2.
        private static void Frame(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            ClassicScreenLoad.WaitForNmi(ram);                                  // C011 -> ECA9
            cpu.ControlShadow &= 0x7F;                                         // C017 -> EE71
            cpu.MaskShadow &= 0xE7;                                            // C01D -> ECC1
            if ((cpu.Mode & 0x40) == 0)                                        // 8D13..8D15 BIT / BVS
                for (int y = 4; y >= 0; y--) menu.First.ByteAt(y) = Bank05(rom, 0x8D61 + y);
            menu.Second.Tile(0) = (byte)(cpu.PadCount | 0x80);                 // 8D22..8D26
            for (int y = 2; y >= 0; y--) menu.Second.ByteAt(y) = Bank05(rom, 0x8D66 + y);
            int t = (cpu.PadCount << 1) & 0xFF;                                // 8D34..8D40
            scratch[0x2C] = ClassicHalfTimeMenu.Read(ram, rom, 0x8D69 + t);
            scratch[0x2D] = ClassicHalfTimeMenu.Read(ram, rom, 0x8D6A + t);
            int text = scratch[0x2C] | scratch[0x2D] << 8;
            int n = (ClassicHalfTimeMenu.Read(ram, rom, text + 2) + 3) & 0xFF;  // 8D42..8D49 (CLC / ADC #3)
            int i = n;                                                          // 8D4A..8D50: DEY / BPL
            do { menu.Third.ByteAt(i) = ClassicHalfTimeMenu.Read(ram, rom, text + i); i = (i - 1) & 0xFF; } while (i < 0x80);
            ClassicVramFlush.Run(ram);                                          // 8D52 C06B -> EFAD
            cpu.MaskShadow |= 0x18;                                            // C01A -> ECCB
            cpu.ControlShadow |= 0x80;                                         // C014 -> EE65
            ClassicSoundEffects.Request(ram, 0x02, rom);                        // 8D5B..8D5D
        }

        private static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
