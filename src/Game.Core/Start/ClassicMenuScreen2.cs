using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen 2 of far $12 (05:871A via 8091) — E3.3.e.1.i: the team choice after the password screen.
    /// A fresh entry (<c>$59</c> = 2) runs 80DF and the setup 8731; every call then takes the tables 87DC and the
    /// state <c>$05C9</c> from 05:872D: 0 (875D) fade-in, 1 (876B) a cursor over twelve teams (05:89F9 pairs: team
    /// code, index into <c>$053E..</c>). Start or A on a team whose <c>$053E</c> entry is not 3 takes it
    /// (<c>$052D</c>, <c>$055A</c>), fades out, resets the match (BB47) and goes to sub-screen 3; on a team with 3
    /// it plays sound $34 and stays. Up/down move the cursor between rows with the attribute highlight
    /// redrawn (88FF clears, 88D0 draws); left/right move it within a row.
    /// The meaning of entry value 3 (team not available) is a hypothesis.
    /// </summary>
    public static class ClassicMenuScreen2
    {
        /// <summary>05:871A, entered from far $12 (8055 → 8091) after its dispatch.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)                                          // 871A..871C
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 871E JSR 80DF
                ClassicMenu2Helpers.Setup(ram, rom);                            // 8721 JSR 8731
            }
            ClassicMenu2Helpers.Tables(ram, rom);                               // 8724 JSR 87DC
            int state = menu.State;
            if (state > 1)
                throw new NotSupportedException($"Menu 2 state $05C9 = {state:X2} is outside the 05:872D table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x872D, state);              // 8727..872A JSR EC8F
            if (state == 0)                                                     // 875D
            {
                if (cpu.FadeFlags >= 0x80) menu.State++;
                ClassicFade.Step(ram, rom);                                     // 8765 C05C -> D073
                return;                                                         // 8768 JMP 87DB (RTS)
            }
            Choose(ram, rom);
        }

        // 876B
        private static void Choose(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80)                                            // 876D..8770
            {
                CursorFromTeam(ram, rom);                                       // 8772 JSR 882F
                Highlight(ram, rom);                                            // 8775 JSR 88D0
            }
            ClassicHalfTimeMenu.Button(ram);                                    // 877A JSR 817E
            int code = menu.Code;
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x8780, code);               // 877D JSR EC8F (Y = 2 · code + 2)
            switch (code)
            {
                case 1:
                case 3:                                                         // 8792
                    if (!Available(ram, rom)) break;                            // 8868, BCC 87CB
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    TakeTeam(ram, rom);                                         // 879C JSR 884F
                    Leave(ram, rom);                                            // 879F JSR 8885
                    break;
                case 4: ClassicSoundEffects.Request(ram, 0x34, rom); break;     // 87A5
                case 5:
                case 6:                                                         // 87AD
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    ClearHighlight(ram, rom, 2 * code + 2);                     // 87B2 JSR 88FF (Y from EC8F)
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0);                // 87B5..87B7 JSR 81DD
                    Highlight(ram, rom);                                        // 87BA JSR 88D0
                    break;
                case 7:
                case 8:                                                         // 87C0
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0);                // 87C5 JSR 81DD
                    break;
            }
            ClassicHalfTimeMenu.Cursor(ram, rom, 0);                            // 87CB..87CD JSR 822A
            ClassicHalfTimeMenu.Blink(ram, 0, 0);                               // 87D0..87D2 JSR 828D
            ClassicSpriteOrder.Append(ram, 0, rom);                             // 87D5 C065 -> EB8C
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 87D8 JSR 8014
            ClassicSpriteVisibility.Update(ram);
        }

        /// <summary>05:882F: the cursor = index of the team <c>$052D</c> &amp; $0F among the low nibbles of
        /// 05:89F9[2i] (i = 0..11), 0 when absent.</summary>
        internal static void CursorFromTeam(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            scratch[0x1C] = (byte)(cpu.Team(1).Identity & 0x0F);               // 8831..8836
            int y = 0;
            while (y < 0x18 && (Bank05(rom, 0x89F9 + y) & 0x0F) != scratch[0x1C]) y += 2;
            if (y >= 0x18) y = 0;                                               // 8847
            menu.Cursor = (byte)(y >> 1);                                       // 8849..884B
        }

        /// <summary>05:884F: <c>$052D</c> = 05:89F9[2 · cursor] | $80, <c>$055A</c> = 05:A6D1[(team &amp; $0F) / 4].</summary>
        internal static void TakeTeam(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            int team = Bank05(rom, 0x89F9 + ((menu.Cursor << 1) & 0xFF)) | 0x80;
            cpu.Team(1).Identity = (byte)team;                                 // 884F..8859
            cpu.FieldTune = Bank05(rom, 0xA6D1 + ((team & 0x0F) >> 2));        // 885C..8864
        }

        /// <summary>05:8868: false (CLC, after sound $34) when the cursor team's entry
        /// <c>$053E</c>[05:89FA[2 · cursor]] &amp; 3 is 3, else true (SEC).</summary>
        internal static bool Available(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            int y = Bank05(rom, 0x89FA + ((menu.Cursor << 1) & 0xFF));
            if ((cpu.LeagueResult(y) & 0x03) != 0x03) return true;
            ClassicSoundEffects.Request(ram, 0x34, rom);                        // 887A..887C
            return false;
        }

        /// <summary>05:8885: fade out (D047, D062 with the FBDF NMI), match reset (BB47), <c>$59</c> := 3.</summary>
        internal static void Leave(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicFade.StartOut(ram);                                          // 8885 C044 -> D047
            ClassicTitleSetup.FadeOutToEnd(ram, rom);                           // 8888 C04A -> D062
            ClassicStartReset.Initialize(ram, rom);                             // 888B JSR BB47
            cpu.Subscreen = 3;                                                 // 888E..8890
        }

        /// <summary>05:88D0: the row's attribute bytes (16 from 05:893F, the row pair 2 · (cursor &amp; 3) and the next
        /// byte for the second half) into $06B9, the PPU address and count from 05:892B's entry into $06B6..$06B8.</summary>
        internal static void Highlight(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            int y = (menu.Cursor & 0x03) << 1;                                  // 88D0..88D6
            Pointer(ram, rom, y);
            for (int x = 0; x < 0x10; x++)                                      // 88E1..88F2
            {
                menu.Second.Tile(x) = Bank05(rom, 0x893F + y);
                if (((x + 1) & 0x07) == 0) y++;
            }
            for (int i = 2; i >= 0; i--) menu.Second.ByteAt(i) = PointerByte(ram, rom, i);   // 88F4..88FC
        }

        /// <summary>05:88FF with Y = <paramref name="y"/> (saved in $44 and restored): 16 bytes $FF into $0696, the row's
        /// PPU address and count into $0693..$0695.</summary>
        internal static void ClearHighlight(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x44] = (byte)y;                                            // 88FF
            Pointer(ram, rom, (menu.Cursor & 0x03) << 1);                       // 8901..8910
            for (int x = 0; x < 0x10; x++) menu.First.Tile(x) = 0xFF;           // 8912..891C
            for (int i = 2; i >= 0; i--) menu.First.ByteAt(i) = PointerByte(ram, rom, i);   // 891E..8926
        }

        // $30/$31 = 05:892B[y]
        private static void Pointer(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x30] = Bank05(rom, 0x892B + y);
            scratch[0x31] = Bank05(rom, 0x892C + y);
        }

        private static byte PointerByte(Span<byte> ram, ClassicPrgRom rom, int i)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            return ClassicHalfTimeMenu.Read(ram, rom, (scratch[0x30] | scratch[0x31] << 8) + i);
        }

        private static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
