using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen 6 of far $12 (05:9357 via 80A9) — E3.3.e.1.m: the option rows before a match. A fresh entry
    /// runs 80DF and 9396; every call 94C2, the scroll shadows $EC..$EF := $F0..$F3, then the state $05C9 (05:9382):
    /// 0/1 (9403) fade-in, then state + 2; 2..9 (9414) one option row each (<see cref="ClassicMenu6Helpers"/>):
    /// left/right change the value (81DD, 95E6, 96AA), up/B the previous row (05:94AE), down/A the next row
    /// (05:94B8); Start, or A on rows 4 and 9, runs 97C3 (fade out, BB47, BB84, far $1F, $055A, and the match
    /// ($58 = $59 = 0) or, with $57 bit 6, sub-screen 3). Rows from 5 on scroll the screen right (9C05).
    /// The rows' meanings (region, weather, field, …) are hypotheses.
    /// </summary>
    public static class ClassicMenuScreen6
    {
        /// <summary>05:9357, entered from far $12 (8055 → 80A9) after its dispatch.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)                                          // 9357..9359
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 935B JSR 80DF
                ClassicMenu6Helpers.Setup(ram, rom);                            // 935E JSR 9396
            }
            ClassicMenu6Helpers.Tables(ram, rom);                               // 9361 JSR 94C2
            cpu.Camera.ScrollXLow = cpu.Camera.ProjectionXLow; cpu.Camera.ScrollXHigh = cpu.Camera.ProjectionXHigh; cpu.Camera.ScrollYLow = cpu.Camera.ProjectionYLow; cpu.Camera.ScrollYHigh = cpu.Camera.ProjectionYHigh;   // 9364..9379
            int state = menu.State;
            if (state > 9)
                throw new NotSupportedException($"Menu 6 state $05C9 = {state:X2} is outside the 05:9382 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x9382, state);              // 937C..937F JSR EC8F
            if (state < 2)                                                      // 9403
            {
                if (cpu.FadeFlags >= 0x80) menu.State += 2;
                ClassicFade.Step(ram, rom);                                     // 940E C05C -> D073
                Display(ram, rom);
                return;
            }
            Row(ram, rom);
        }

        // 9414
        private static void Row(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80) menu.Cursor = 0;                           // 9416..941D
            ClassicHalfTimeMenu.Button(ram);                                    // 9420 JSR 817E
            int code = menu.Code;
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x9426, code);               // 9423 JSR EC8F
            switch (code)
            {
                case 1:                                                         // 9438
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    Leave(ram, rom);
                    break;
                case 3:                                                         // 9443
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    if (menu.State == 4 || menu.State == 9) { Leave(ram, rom); break; }   // 943D
                    Move(ram, rom, 0x94B8);                                     // 9485
                    return;
                case 4:                                                         // 9456
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    Move(ram, rom, 0x94AE);                                     // 9474
                    return;
                case 5:                                                         // 946F
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    Move(ram, rom, 0x94AE);
                    return;
                case 6:                                                         // 9480
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    Move(ram, rom, 0x94B8);
                    return;
                case 7:
                case 8:                                                         // 945E
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0);                // 9463 JSR 81DD
                    ClassicMenu6Helpers.RowFromCursor(ram, rom);                // 9466 JSR 95E6
                    ClassicMenu6Helpers.RowText(ram, rom);                      // 9469 JSR 96AA
                    break;
            }
            Display(ram, rom);                                                  // 949A
        }

        // 9474 / 9485: store the row (95E6), state = table[state], load the new row (955D), scroll (9C05); no display.
        private static void Move(Span<byte> ram, ClassicPrgRom rom, int table)
        {
            var menu = new ClassicMenuState(ram);
            ClassicMenu6Helpers.RowFromCursor(ram, rom);
            menu.State = ClassicHalfTimeMenu.Read(ram, rom, table + menu.State);
            ClassicMenu6Helpers.CursorFromRow(ram, rom);                        // 9491 JSR 955D
            ClassicMenuScreen7.Scroll(ram);                                     // 9494 JSR 9C05
        }

        // 949A: scroll (9C05), cursor object 0 (822A, 828D A = 0, EB8C), 8014.
        private static void Display(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicMenuScreen7.Scroll(ram);
            ClassicHalfTimeMenu.Cursor(ram, rom, 0);
            ClassicHalfTimeMenu.Blink(ram, 0, 0);
            ClassicSpriteOrder.Append(ram, 0, rom);                             // 94A7 C065 -> EB8C
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 94AA JSR 8014
            ClassicSpriteVisibility.Update(ram);
        }

        /// <summary>05:97C3: fade out (D047, D062), $05F2 &amp;= $0F, BB47, BB84, far $1F (800F with the team stats),
        /// $055A = 05:A6D1[$0529]; $57 bit 6 → $59 := 3, else $58 := 0 and $59 := 0 (the match).</summary>
        internal static void Leave(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicFade.StartOut(ram);                                          // 97C3 C044 -> D047
            ClassicTitleSetup.FadeOutToEnd(ram, rom);                           // 97C6 C04A -> D062
            cpu.FieldChr &= 0x0F;                                              // 97C9..97CE
            ClassicStartReset.Initialize(ram, rom);                             // 97D1 JSR BB47
            ClassicSecondHalfSetup.Run(ram, rom);                               // 97D4 JSR BB84
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1F);                     // 97D7 JSR 800F
            ClassicTeamStats.Run(ram, rom);
            cpu.FieldTune = ClassicHalfTimeMenu.Read(ram, rom, 0xA6D1 + cpu.Continent);   // 97DA..97E0
            if ((cpu.Mode & 0x40) != 0) cpu.Subscreen = 3;                    // 97E5..97F1
            else { cpu.Screen = 0; cpu.Subscreen = 0; }
        }
    }
}
