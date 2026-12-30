using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen 1 of far $12 (screen 2, 05:8338 via 808B) — E3.3.e.1.g: the first menu after the title.
    /// A fresh entry (<c>$59</c> = 1) runs 80DF and the setup 8355; every call then takes the state tables 8593 and
    /// the state <c>$05C9</c> from 05:834B:
    /// <list type="bullet">
    /// <item>0 (83CA): fade-in;</item>
    /// <item>1 (83DE): four entries, the mode bits 7..4 of <c>$57</c> (8673);</item>
    /// <item>2 (8475): the entry's second choice (<c>$5D</c>, 868F);</item>
    /// <item>3 (84B8): the low bits 0..2 of <c>$57</c> (86A0);</item>
    /// <item>4 (84FD): the ten password characters <c>$046E..$0477</c> (reached from state 2 when <c>$57</c> bit 7 is set).</item>
    /// </list>
    /// A accepts (state + 1), B goes back; Start (any state) or A in state 3 runs 86AA: fade out, decode the
    /// password (B913), team defaults, and the next screen <c>$58</c>/<c>$59</c> from 05:8712 by the mode.
    /// The menu's cursor is object 2; players 0, 1 and the ball move every fourth call (far $1D).
    /// Meaning of the entries (game modes / difficulty) is a hypothesis: the code shows only the bits they set.
    /// </summary>
    public static class ClassicMenuScreen1
    {
        private const int CursorObject = 2;

        /// <summary>05:8338, entered from far $12 (8055 → 808B) after its dispatch.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)                                          // 8338..833A
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 833C JSR 80DF
                ClassicMenu1Helpers.Setup(ram, rom);                            // 833F JSR 8355
            }
            ClassicMenu1Helpers.Tables(ram, rom);                               // 8342 JSR 8593
            int state = menu.State;
            if (state > 4)
                throw new NotSupportedException($"Menu 1 state $05C9 = {state:X2} is outside the 05:834B table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x834B, state);              // 8345..8348 JSR EC8F
            switch (state)
            {
                case 0: FadeIn(ram, rom); return;
                case 1: ModeState(ram, rom); break;
                case 2: SideState(ram, rom); break;
                case 3: LowBitsState(ram, rom); break;
                default: PasswordState(ram, rom); break;
            }
            Display(ram, rom);                                                  // 8455
        }

        // 83CA
        private static void FadeIn(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.FadeFlags >= 0x80) menu.State++;                           // 83CA..83CF
            ClassicFade.Step(ram, rom);                                         // 83D2 C05C -> D073
            Objects(ram, rom);                                                  // 83D5, 83D8
        }

        // 83DE
        private static void ModeState(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80)                                            // 83E0..83E3
            {
                ClassicMenu1Helpers.CursorFromMode(ram);                        // 860C
                ClassicMenu1Helpers.ModeFromCursor(ram, rom);                   // 8673
                ClassicMenuScreen7.Mark(ram, rom, 2, CursorObject);             // 82EF
            }
            switch (Choice(ram, rom, 0x83F7))
            {
                case 1: Start(ram, rom); break;                                 // 8403
                case 3: Accept(ram, rom); break;                                // 840E
                case 4: Back(ram, rom); break;                                  // 843D
                case 5:                                                         // 844A
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, CursorObject);     // 81DD
                    ClassicMenu1Helpers.ModeFromCursor(ram, rom);               // 8673
                    break;
            }
        }

        // 8475
        private static void SideState(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80)                                            // 8477..847A
            {
                ClassicMenu1Helpers.CursorFromModeAndSide(ram, rom);            // 863A
                ClassicMenu1Helpers.SideFromCursor(ram, rom);                   // 868F
                ClassicMenuScreen7.Mark(ram, rom, 2, CursorObject);             // 82EF
            }
            switch (Choice(ram, rom, 0x848E))
            {
                case 1: Start(ram, rom); break;                                 // 8403
                case 3: Accept(ram, rom); break;                                // 840E
                case 4:                                                         // 849A
                    ClassicMenuScreen7.Mark(ram, rom, 2, CursorObject);         // 82EF
                    menu.Cursor = 0xFF;
                    menu.State--;
                    Back(ram, rom);                                             // 843D
                    break;
                case 5:                                                         // 84AA
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, CursorObject);     // 81DD
                    ClassicMenu1Helpers.SideFromCursor(ram, rom);               // 868F
                    break;
            }
        }

        // 84B8
        private static void LowBitsState(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80)                                            // 84BA..84BD
            {
                menu.Cursor = (byte)(cpu.Mode & 0x03);                         // 866B
                LowBitsFromCursor(ram);                                         // 86A0
                ClassicMenuScreen7.Mark(ram, rom, 2, CursorObject);             // 82EF
            }
            switch (Choice(ram, rom, 0x84D1))
            {
                case 1:                                                         // 8403
                case 3: Start(ram, rom); break;
                case 4:                                                         // 84DD
                    ClassicMenuScreen7.Mark(ram, rom, 0, CursorObject);         // 82B0 (A = 0)
                    menu.State--;
                    menu.Cursor = 0xFF;
                    Back(ram, rom);                                             // 843D
                    break;
                case 5:                                                         // 84EF
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, CursorObject);     // 81DD
                    LowBitsFromCursor(ram);                                     // 86A0
                    break;
            }
        }

        // 84FD: no 81D3 clamp, the table 05:850F has nine entries (codes 0..8 of 817E).
        private static void PasswordState(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80) menu.Cursor = 0;                           // 84FF..8506
            ClassicHalfTimeMenu.Button(ram);                                    // 8509 JSR 817E
            int code = menu.Code;
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x850F, code);               // 850C JSR EC8F
            switch (code)
            {
                case 1: Start(ram, rom); break;                                 // 8403
                case 3:                                                         // 8521
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    menu.Cursor = 0xFF;
                    menu.State = 3;
                    break;
                case 4:                                                         // 8533
                    menu.Cursor = 0xFF;
                    menu.State = 2;
                    Back(ram, rom);                                             // 843D
                    break;
                case 5: Character(ram, rom, +1); break;                         // 8540
                case 6: Character(ram, rom, -1); break;                         // 8568
                case 7:                                                         // 8574
                    menu.Cursor = menu.Cursor == 0 ? (byte)9 : (byte)(menu.Cursor - 1);
                    ClassicSoundEffects.Request(ram, 0x32, rom);                // 8560
                    break;
                case 8:                                                         // 8584
                    menu.Cursor = menu.Cursor + 1 >= 0x0A ? (byte)0 : (byte)(menu.Cursor + 1);
                    ClassicSoundEffects.Request(ram, 0x32, rom);                // 8560
                    break;
            }
        }

        // 8540 / 8568: password character $046E,cursor ± 1 (low nibble), redrawn (8A79) at $210F, sound $32.
        private static void Character(Span<byte> ram, ClassicPrgRom rom, int delta)
        {
            var menu = new ClassicMenuState(ram);
            ref byte digit = ref menu.Password(menu.Cursor);
            digit = (byte)((digit + delta) & 0x0F);                           // 8549..854B
            PasswordText(ram);                                                  // 854E JSR 8A79
            menu.First.Length = 0x0C;                                           // 8551..855D
            menu.First.AddressLow = 0x0F;
            menu.First.AddressHigh = 0x21;
            ClassicSoundEffects.Request(ram, 0x32, rom);                        // 8560
        }

        /// <summary>05:8A79: the ten password characters (| $80) into the buffer $0696 as 3 + gap + 3 + gap + 4
        /// tiles ($FF gaps), 12 bytes for $236B.</summary>
        internal static void PasswordText(Span<byte> ram)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            int x = 0, y = 0;
            scratch[0x1C] = 3; Copy(ram, ref x, ref y); menu.First.Tile(x++) = 0xFF;   // 8A79..8A84
            scratch[0x1C] = 6; Copy(ram, ref x, ref y); menu.First.Tile(x++) = 0xFF;   // 8A87..8A8E
            scratch[0x1C] = 0x0A; Copy(ram, ref x, ref y);                      // 8A91..8A95
            menu.First.Length = 0x0C;                                           // 8A98..8AA4
            menu.First.AddressLow = 0x6B;
            menu.First.AddressHigh = 0x23;
        }

        // 8AA8
        private static void Copy(Span<byte> ram, ref int x, ref int y)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            do { menu.First.Tile(x++) = (byte)(menu.Password(y++) | 0x80); } while (y < scratch[0x1C]);
        }

        // 86A0
        private static void LowBitsFromCursor(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            cpu.Mode = (byte)((cpu.Mode & 0xF8) | menu.Cursor);
        }

        // 817E, 81D3 (A = min($05CD, 5)), JSR C053 with the table that follows.
        private static int Choice(Span<byte> ram, ClassicPrgRom rom, int table)
        {
            var menu = new ClassicMenuState(ram);
            ClassicHalfTimeMenu.Button(ram);
            int code = menu.Code < 5 ? menu.Code : 5;
            ClassicHalfTimeMenu.Dispatch(ram, rom, table, code);
            return code;
        }

        // 840E: sound $33, player 0 action $11, marker at the cursor (82B0, A = 0), cursor off; state 2 with $57
        // bit 7 goes to the password (4), else state + 1.
        private static void Accept(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            ClassicSoundEffects.Request(ram, 0x33, rom);
            cpu.Slot(0).QueuedAction = 0x11;
            ClassicMenuScreen7.Mark(ram, rom, 0, CursorObject);
            menu.Cursor = 0xFF;
            if (menu.State == 2 && cpu.Mode >= 0x80) menu.State = 4;
            else menu.State++;
        }

        // 843D: sound $34, player 0 action $11.
        private static void Back(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicSoundEffects.Request(ram, 0x34, rom);
            cpu.Slot(0).QueuedAction = 0x11;
        }

        // 8403: sound $33, then 86AA.
        private static void Start(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicSoundEffects.Request(ram, 0x33, rom);
            Leave(ram, rom);
        }

        /// <summary>05:86AA: fade out (D047, D062 with the FBDF NMI), password decode (B913, the result is not
        /// checked), team defaults, and the next screen <c>$58</c>/<c>$59</c> = 05:8712[2 · Y], Y = position of
        /// <c>$57</c>'s highest bit of 7..5 (none: 3).</summary>
        internal static void Leave(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicFade.StartOut(ram);                                          // 86AA C044 -> D047
            ClassicTitleSetup.FadeOutToEnd(ram, rom);                           // 86AD C04A -> D062
            ClassicMenu1Helpers.DecodePassword(ram, rom);                       // 86B0 JSR B913
            cpu.Team(0).SideFlags = cpu.Team(1).SideFlags = 0;                // 86B3..86BA
            for (int y = 0; y < 0x0C; y += 2)                                   // 86BD..86CA: 0, 0, 1, 1, ..., 5, 5
                cpu.Roster(y) = cpu.Roster(y + 1) = (byte)(y >> 1);
            if (cpu.Mode >= 0x80)                                              // 86CC..86D6
            {
                cpu.Roster(8) = 3;
                cpu.Roster(6) = 4;
            }
            cpu.CupRound = 0xFF;                                               // 86D9..86DB
            for (int y = 0; y < 0x0C; y++) cpu.Condition(y) = cpu.Slot(y).Control = 8;   // 86DE..86EB
            cpu.Team(0).Tactics = cpu.Team(1).Tactics = 0x55;                 // 86ED..86F2
            int a = cpu.Mode, index = 0;                                       // 86F5..8703
            if (a < 0x80)
            {
                index = 1;
                if ((a & 0x40) == 0) index = (a & 0x20) != 0 ? 2 : 3;
            }
            cpu.Screen = Bank05(rom, 0x8712 + 2 * index);                      // 8704..870F
            cpu.Subscreen = Bank05(rom, 0x8713 + 2 * index);
        }

        // 8455 from 846E: cursor object 2 (822A, 828D with A = 1 in state 4, EB8C) while the cursor is on;
        // then the objects (8041, 8014).
        private static void Display(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor < 0x80)
            {
                ClassicHalfTimeMenu.Cursor(ram, rom, CursorObject);             // 845C JSR 822A
                ClassicHalfTimeMenu.Blink(ram, CursorObject, (menu.State & 4) != 0 ? (byte)1 : (byte)0);
                ClassicSpriteOrder.Append(ram, CursorObject, rom);              // 846B C065 -> EB8C
            }
            Objects(ram, rom);
        }

        // 8041 (far $1D), 8014 (far $14)
        private static void Objects(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicMenu1Helpers.Objects(ram, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);
            ClassicSpriteVisibility.Update(ram);
        }

        private static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
