using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen 7 of far $12 (05:97F5), opened from the half-time menu (05:92BF options 0/1).
    /// It edits the team's formation $0530,team and the player order $0532 + 2·slot + team, and
    /// the per-team byte $05D3 (2-bit fields). States $05C9 (table 05:9820):
    /// 0 fade-in; 1 choose between two items; 2 formation list; 3 choose again; 4 six player slots;
    /// 5 a nine-entry field list. Start leaves through 9D90 (fade out, $59 := 4).
    /// Gameplay meaning of the items is a working hypothesis (formation / player positions screen).
    /// </summary>
    public static class ClassicMenuScreen7
    {
        private const int Cursor = 0x5CA, Slot = 0x5CB, Team = 0x5CC, Code = 0x5CD, State = 0x5C9;

        /// <summary>05:97F5, entered from far $12 (8055 → 80AF) after its dispatch.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0x59] < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                Setup(ram, rom);                                                // 982C
            }
            ClassicHalfTimeMenu.Tables(ram, rom, 0x9B20);                       // 9B1D -> 8205
            ram[0xEC] = ram[0xF0]; ram[0xED] = ram[0xF1]; ram[0xEE] = ram[0xF2]; ram[0xEF] = ram[0xF3];
            if (ram[State] > 5)
                throw new NotSupportedException($"Menu 7 state $05C9 = {ram[State]:X2} is outside the 05:9820 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x9820, ram[State]);
            switch (ram[State])
            {
                case 0:                                                         // 98B8
                    if (ram[0x5B2] >= 0x80) ram[State]++;
                    ClassicFade.Step(ram, rom);
                    break;
                case 1: if (State1(ram, rom)) return; break;
                case 2: if (State2(ram, rom)) return; break;
                case 3: if (State3(ram, rom)) return; break;
                case 4: State4(ram, rom); break;
                default: if (State5(ram, rom)) return; break;
            }
            Scroll(ram);                                                        // 992D: 9C05
            Display(ram, rom);                                                  //       9BE2
        }

        // 98C6. Returns true when 9D90 left the screen (JMP 9933 skips 992D).
        private static bool State1(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[Cursor] >= 0x80)
            {
                int a = ram[Slot];                                              // 9C6C
                if (a >= 0x80) { ram[Slot] = 3; a = 3; }
                ram[Cursor] = (byte)(a & 1);
                Mark(ram, rom, 2, 0x0C);                                        // 82EF
                Label(ram, rom, 0);                                             // 9D9B
            }
            int code = Choice(ram, rom, 0x98E1);
            switch (code)
            {
                case 1: Leave(ram, rom); return true;                           // 98ED
                case 3:                                                         // 98F8
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    Mark(ram, rom, 0, 0x0C);
                    ram[Slot] = (byte)((ram[Slot] & 0xFE) | ram[Cursor]);       // 9D1F
                    ram[State]++;
                    if (ram[Cursor] != 0) ram[State]++;
                    ram[Cursor] = 0xFF;
                    break;
                case 4: ClassicSoundEffects.Request(ram, 0x34, rom); break;     // 9918
                case 5: Toggle(ram, rom); break;                                // 9920
            }
            return false;
        }

        // 9934
        private static bool State2(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[Cursor] >= 0x80)
            {
                ram[Cursor] = (byte)(ram[0x530 + ram[Team]] & 3);               // 9C83
                Mark(ram, rom, 2, 0x0C);
            }
            int code = Choice(ram, rom, 0x994A);
            switch (code)
            {
                case 1: Leave(ram, rom); return true;                           // 98ED
                case 3:                                                         // 9956
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    Mark(ram, rom, 0, 0x0C);
                    ram[State]++;
                    ram[Cursor] = 0xFF;
                    break;
                case 4:                                                         // 996B
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    Mark(ram, rom, 0, 0x0C);
                    ram[Cursor] = 0xFF;
                    ram[State] = 1;
                    break;
                case 5:                                                         // 9982
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    FormationHighlightOff(ram, rom);                            // A07B
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0x0C);             // 81DD
                    FormationHighlight(ram, rom);                               // A054
                    ram[0x530 + ram[Team]] = ram[Cursor];                       // 9D39
                    break;
            }
            return false;
        }

        // 9996
        private static bool State3(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[Cursor] >= 0x80)
            {
                ram[Cursor] = (byte)((ram[Slot] >> 1) & 1);                     // 9C7C
                Mark(ram, rom, 2, 0x0C);
                Label(ram, rom, 2);                                             // 9DA0
            }
            int code = Choice(ram, rom, 0x99AF);
            switch (code)
            {
                case 1: Leave(ram, rom); return true;
                case 3:                                                         // 99BB
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    Mark(ram, rom, 0, 0x0C);
                    ram[State]++;
                    if (ram[Cursor] != 0) ram[State]++;
                    ram[Cursor] = ram[Slot] = 0xFF;
                    break;
                case 4:                                                         // 99DB
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    Mark(ram, rom, 0, 0x0C);
                    // 9D2B: AND #$FD / ROR / ORA $05CA / ROL with carry 0 (82B0 ends with ADC #$20 + $31 < $100).
                    int v = ram[Slot] & 0xFD;
                    ram[Slot] = (byte)((((v >> 1) | ram[Cursor]) << 1) | (v & 1));
                    ram[Cursor] = 0xFF;
                    ram[State] = 1;
                    break;
                case 5: Toggle(ram, rom); break;
            }
            return false;
        }

        // 99F5
        private static void State4(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[Slot] >= 0x80)
            {
                ram[Slot] = 0;                                                  // 9C8F
                FindPlayer(ram, rom);                                                // 9C95
            }
            ClassicHalfTimeMenu.Button(ram);                                    // 817E (no 81D3 clamp)
            int code = ram[Code];
            if (code > 8) throw new NotSupportedException($"Menu 7 button code {code} is outside the 05:9A08 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x9A08, code);
            switch (code)
            {
                case 1: case 3:                                                 // 9A1A
                    if (ram[Slot] == 6)
                    {
                        ClassicSoundEffects.Request(ram, 0x33, rom);
                        ram[State] = 5;
                        ram[Cursor] = 0xFF;
                        break;
                    }
                    StorePlayer(ram, rom);                                           // 9D43
                    if (!Unique(ram))                                           // 9D73
                    {
                        ClassicSoundEffects.Request(ram, 0x34, rom);
                        break;
                    }
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    PlayerName(ram, rom);                                       // 9E60
                    ram[Slot]++;
                    if (ram[Slot] == 6) ram[Cursor] = 0xFF;
                    else FindPlayer(ram, rom);
                    break;
                case 4:                                                         // 9A63
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    int s = (ram[Slot] - 1) & 0xFF;
                    ram[Slot] = (byte)(s >= 0x80 ? 0 : s);
                    FindPlayer(ram, rom);
                    PlayerNumber(ram, rom);                                     // 9E9C
                    break;
                case 5: case 6:                                                 // 9A7E
                    if (ram[Slot] == 6) break;
                    if (ram[0x57] >= 0x80) ClassicHalfTimeMenu.MoveCursor(ram, rom, 0x0C);
                    else ram[Cursor] ^= 1;
                    StorePlayer(ram, rom);
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    break;
                case 7: case 8:                                                 // 9AA4
                    if (ram[Slot] == 6) break;
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0x0C);
                    StorePlayer(ram, rom);
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    break;
            }
        }

        // 9AAD
        private static bool State5(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[Cursor] >= 0x80)
            {
                ram[Cursor] = 0;
                Field(ram, rom);                                                     // 9CB3
            }
            ClassicHalfTimeMenu.Button(ram);
            int code = ram[Code];
            if (code > 8) throw new NotSupportedException($"Menu 7 button code {code} is outside the 05:9AC2 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x9AC2, code);
            switch (code)
            {
                case 1:                                                         // 9AD4
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    ExitToMenu(ram, rom);
                    return true;
                case 3:                                                         // 9ADF
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    if (ram[Cursor] >= 9) { ExitToMenu(ram, rom); return true; }
                    ram[Code] = 6;
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0x0C);
                    Field(ram, rom);
                    break;
                case 4:                                                         // 9AF9
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    ram[Code] = 5;
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0x0C);
                    Field(ram, rom);
                    break;
                case 5: case 6:                                                 // 9B03
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0x0C);
                    Field(ram, rom);
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    FieldText(ram, rom);                                        // 9F64
                    break;
                case 7: case 8:                                                 // 9B14
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0x0C);
                    SetField(ram, rom);                                         // 9CEA
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    FieldText(ram, rom);
                    break;
            }
            return false;
        }

        // 817E, 81D3 (A = min($05CD, 5)), JSR C053 with the table that follows.
        private static int Choice(Span<byte> ram, ClassicPrgRom rom, int table)
        {
            ClassicHalfTimeMenu.Button(ram);
            int code = ram[Code] < 5 ? ram[Code] : 5;
            ClassicHalfTimeMenu.Dispatch(ram, rom, table, code);
            return code;
        }

        // 98ED: sound $33, then 9D90.
        private static void Leave(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicSoundEffects.Request(ram, 0x33, rom);
            ExitToMenu(ram, rom);
        }

        // 9D90: D047, D062 (fade out to the end), $59 := 4 (back to the half-time menu, fresh).
        private static void ExitToMenu(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);
            ram[0x59] = 4;
        }

        // 9920
        private static void Toggle(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[Cursor] ^= 1;
            ClassicSoundEffects.Request(ram, 0x32, rom);
        }

        // 982C
        private static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0x57] < 0x80)
            {
                int screen = ClassicHalfTimeMenu.Bank05(rom, 0x98A8 + (ram[0x52C + ram[Team]] & 0x0F));
                if (screen < 0x80) ClassicScreenLoad.Load(ram, rom, (byte)screen);  // C068 -> E828
            }
            Draw(ram, rom);                                                     // 9FEB
            ram[Cursor] = ram[Slot] = 0xFF;
            for (int x = 0; x < 0x0D; x++) ram[0x61 + x] = 5;
            ram[0x530 + ram[Team]] &= 3;
            for (int x = 0; x < 0x0C; x++)
            {
                x |= ram[Team];
                x = Order(ram, x);                                              // 9D59 leaves X | 1
            }
            int t = (ram[0x52C + ram[Team]] & 0x0F) << 1;
            ram[0x5BA] = ClassicHalfTimeMenu.Bank05(rom, 0xBDF6 + t);
            ram[0x5AE] = ram[0x5AF] = ram[0x5B0] = ram[0x5B1] =
                TeamRecord.Current(ram[Team])?.Palette0 ?? ClassicHalfTimeMenu.Bank05(rom, 0xBDD6 + t);   // E7.n
            ram[0x5B8] = 0x26;
            ram[0x5B9] = 0x27;
            ram[0x5BB] = 0x09;
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            ClassicSoundEffects.Request(ram, 0x02, rom);
        }

        // 9FEB: draws the screen with NMI and rendering off, flushing each VRAM buffer at once (EFAD).
        private static void Draw(Span<byte> ram, ClassicPrgRom rom)
        {
            byte saved = ram[State];
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // C011 -> ECA9: ECBA..ECBC (E4.11)
            ram[0x4C] &= 0x7F;                                                  // C011 -> ECA9
            ram[0x4C] &= 0x7F;                                                  // C017 -> EE71
            ram[0x4D] &= 0xE7;                                                  // C01D -> ECC1
            TeamMark(ram, rom);                                                 // A0A0
            ram[State] = 3;
            do
            {
                ClassicHalfTimeMenu.Tables(ram, rom, 0x9B20);
                ram[Cursor] = 1;
                if (ram[State] == 2)
                {
                    ram[Cursor] = (byte)(ram[0x530 + ram[Team]] & 3);           // 9C83
                    FormationHighlight(ram, rom);
                }
                Mark(ram, rom, 0, 0x00);
                ClassicVramFlush.Run(ram);                                      // C06B -> EFAD
                ram[State]--;
            } while (ram[State] != 0);
            for (ram[State] = 0; ram[State] < 4; ram[State]++)
            {
                ram[Cursor] = ClassicHalfTimeMenu.Bank05(rom, 0xA050 + ram[State]);
                Field(ram, rom);
                FieldText(ram, rom);
                ClassicVramFlush.Run(ram);
            }
            ram[0x4D] |= 0x18;                                                  // C01A -> ECCB
            ram[0x4C] |= 0x80;                                                  // C014 -> EE65
            ram[State] = saved;
        }

        // 9C05: horizontal scroll $F2/$F3 towards 256 in states 5+, back to 0 otherwise (4 px per step).
        internal static void Scroll(Span<byte> ram)
        {
            if (ram[State] >= 5)
            {
                if (ram[0xF2] == 0 && ram[0xF3] == 1) return;
                ram[0xF2] = (byte)(ram[0xF2] + 4);
                if (ram[0xF2] >= 0xF0) { ram[0xF2] = 0; ram[0xF3] = 1; }
                return;
            }
            if (ram[0xF2] == 0 && ram[0xF3] == 0) return;
            int a = (ram[0xF2] - 4) & 0xFF;
            ram[0xF2] = (byte)a;
            if (a >= 0xF0)
            {
                ram[0xF2] = (byte)(a - 0x10);
                ram[0xF3]--;
            }
            if (ram[0xF3] >= 0x80) ram[0xF2] = ram[0xF3] = 0;
        }

        // 9BE2
        private static void Display(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[Cursor] < 0x80)
            {
                ClassicHalfTimeMenu.Cursor(ram, rom, 0x0C);                     // 822A
                ClassicHalfTimeMenu.Blink(ram, 0x0C, 0);                        // 828D
                ClassicSpriteOrder.Append(ram, 0x0C, rom);                      // EB8C
            }
            for (int x = 0; x < 0x0C; x++)
            {
                Figure(ram, rom, x);                                            // 9DC2
                ClassicSpriteOrder.Append(ram, x, rom);
            }
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8014
            ClassicSpriteVisibility.Update(ram);
        }

        // 9DC2: object X (0..11) shows slot X/2 of the formation: even X the position marker,
        // odd X the player figure.
        private static void Figure(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            int f = ram[0x530 + ram[Team]];
            int a = (f << 1) & 0xFF;
            a = a + f + (f >> 7);                                               // ASL / ADC (carry from the ASL)
            a = (a << 1) & 0xFF;
            int index = (a + (x >> 1)) & 0xFF;
            ram[0x1C] = (byte)index;
            int y = (ClassicHalfTimeMenu.Bank05(rom, 0x9F08 + index) << 1) & 0xFF;
            ram[0x314 + x] = ClassicHalfTimeMenu.Bank05(rom, 0x9F1A + y);
            ram[0x34D + x] = ClassicHalfTimeMenu.Bank05(rom, 0x9F1B + y);
            if ((x & 1) == 0)
            {
                byte animation = ClassicHalfTimeMenu.Bank05(rom, 0x9EF6 + index);
                ram[0x74 + x] = animation;
                if (animation == 0x88 && ram[State] < 3) ram[0x74 + x] = 0x7F;
                if (ram[State] == 4 && (x >> 1) == ram[Slot] && (ram[0x300] & 3) == 0) ram[0x74 + x] = 0x7F;
                return;
            }
            int kind = 0;
            if (ram[0x57] >= 0x80)
            {
                int t = (ram[0x55C + x] << 1) & 0xFF;
                if (ClassicHalfTimeMenu.Bank05(rom, 0x9EDB + t) < 0x80)
                {
                    kind++;
                    if (ClassicHalfTimeMenu.Bank05(rom, 0x9EDC + t) != ClassicHalfTimeMenu.Bank05(rom, 0x9EF6 + index)) kind++;
                }
            }
            ram[0x1D] = (byte)kind;
            ram[0x74 + x] = ClassicHalfTimeMenu.Bank05(rom, 0x9EF3 + kind);
            if (ram[State] == 4 && (x >> 1) > ram[Slot]) ram[0x74 + x] = 0x7F;
        }

        // 9C95: $05CA := index of player $0532 + 2·slot + team in 05:9F2E (0 when absent). Leaves X.
        private static void FindPlayer(Span<byte> ram, ClassicPrgRom rom)
        {
            int x = ((ram[Slot] << 1) | ram[Team]) & 0xFF;
            byte player = ram[0x532 + x];
            int y = 0;
            while (y < 0x0C && ClassicHalfTimeMenu.Bank05(rom, 0x9F2E + y) != player) y++;
            ram[Cursor] = (byte)(y < 0x0C ? y : 0);
        }

        // 9D43 + 9D59
        private static void StorePlayer(Span<byte> ram, ClassicPrgRom rom)
        {
            int x = ((ram[Slot] << 1) | ram[Team]) & 0xFF;
            ram[0x532 + x] = ClassicHalfTimeMenu.Bank05(rom, 0x9F2E + ram[Cursor]);
            Order(ram, x);
        }

        // 9D59 with X: $055C + (X | 1) := $0532,X (+ $0C for team types != 0). Returns X | 1.
        private static int Order(Span<byte> ram, int x)
        {
            int a = (ram[0x52C + ram[Team]] & 0x0F) == 0 ? 0 : 0x0C;
            a = (a + ram[0x532 + x]) & 0xFF;
            x |= 1;
            ram[0x55C + x] = (byte)a;
            return x;
        }

        // 9D73: true (carry set) when no earlier slot of the team holds the same player.
        private static bool Unique(Span<byte> ram)
        {
            int y = ((ram[Slot] << 1) | ram[Team]) & 0xFF;
            ram[0x1C] = ram[0x532 + y];
            while (true)
            {
                y = (y - 2) & 0xFF;
                if (y >= 0x80) return true;
                if (ram[0x532 + y] == ram[0x1C]) return false;
            }
        }

        // 9CB3
        private static void Field(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x1C] = ram[0x5D3 + ram[Team]];
            for (int n = ClassicHalfTimeMenu.Bank05(rom, 0x9CDE + ram[Cursor]); n != 0; n = (n - 1) & 0xFF) ram[0x1C] >>= 2;
            int a = ram[0x1C] & 3;
            if (a == 3) a = 0;
            ram[Cursor] = (byte)(a + ram[Cursor]);
        }

        // 9CEA
        private static void SetField(Span<byte> ram, ClassicPrgRom rom)
        {
            int y = (ram[Cursor] << 1) & 0xFF;
            ram[0x1C] = ClassicHalfTimeMenu.Bank05(rom, 0x9D07 + y);
            ram[0x1D] = ClassicHalfTimeMenu.Bank05(rom, 0x9D08 + y);
            int t = 0x5D3 + ram[Team];
            ram[t] = (byte)((ram[t] & ram[0x1C]) | ram[0x1D]);
        }

        // 82B0 (A = flag) / 82EF (A = 2 at 82B4): one tile at the cursor position into a VRAM buffer.
        internal static void Mark(Span<byte> ram, ClassicPrgRom rom, int flag, int x)
        {
            ram[0x1C] = flag == 2 ? (byte)2 : (byte)((flag & 1) | 0xDC);
            Position(ram, rom, x);
            if ((x & 1) != 0)
            {
                ram[0x6B9] = ram[0x1C]; ram[0x6B8] = 1; ram[0x6B7] = ram[0x30]; ram[0x6B6] = ram[0x31];
            }
            else
            {
                ram[0x696] = ram[0x1C]; ram[0x695] = 1; ram[0x694] = ram[0x30]; ram[0x693] = ram[0x31];
            }
        }

        // 82F4: $30/$31 = nametable address $2000 + row · 32 + column of the cursor entry ($2C table),
        // bit 5 of each byte selecting the second nametable column/row half; $1D = column.
        private static void Position(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            int y = (ram[Cursor + (x & 1)] << 1) & 0xFF;
            int table = ram[0x2C] | ram[0x2D] << 8;
            int b1 = ClassicHalfTimeMenu.Read(ram, rom, table + y);
            int b2 = ClassicHalfTimeMenu.Read(ram, rom, table + ((y + 1) & 0xFF));
            ram[0x1D] = (byte)(b1 & 0x1F);
            int row = (b2 & 0x1F) | ((b2 & 0x20) << 1) | (b1 & 0x20);
            int v = row << 5;                                                   // 5 x ASL $30 / ROL $31
            int lo = (v & 0xFF) + ram[0x1D];                                    // CLC / ADC $1D
            ram[0x30] = (byte)lo;
            ram[0x31] = (byte)(0x20 + (v >> 8) + (lo >> 8));                    // ADC #$20 with the carry
        }

        // 9D9B (Y = 0) / 9DA0 (Y = 2)
        private static void Label(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            ram[0x6BA] = ClassicHalfTimeMenu.Bank05(rom, 0x9DBF + y);
            ram[0x6B9] = ClassicHalfTimeMenu.Bank05(rom, 0x9DBE + y);
            ram[0x6B8] = 2; ram[0x6B7] = 0x44; ram[0x6B6] = 0x21;
        }

        // 9E60
        private static void PlayerName(Span<byte> ram, ClassicPrgRom rom)
        {
            Position(ram, rom, 0x0C);
            int y = (ram[0x530 + ram[Team]] << 1) & 0xFF;
            ram[0x32] = ClassicHalfTimeMenu.Bank05(rom, 0x9F3A + y);
            ram[0x33] = ClassicHalfTimeMenu.Bank05(rom, 0x9F3B + y);
            int p = ram[0x32] | ram[0x33] << 8;
            y = (ram[Slot] << 1) & 0xFF;
            ram[0x6BB] = ClassicHalfTimeMenu.Read(ram, rom, p + y);
            ram[0x6BA] = ClassicHalfTimeMenu.Read(ram, rom, p + ((y + 1) & 0xFF));
            Two(ram);
        }

        // 9E9C
        private static void PlayerNumber(Span<byte> ram, ClassicPrgRom rom)
        {
            Position(ram, rom, 0x0C);
            ram[0x6BB] = 2;
            int y = ram[Cursor];
            if ((ram[0x52C + ram[Team]] & 0x0F) != 0)
            {
                y = (ram[Cursor] + 0x0C) & 0xFF;
                if (y == 0) y = ram[Cursor];
            }
            ram[0x6BA] = ClassicHalfTimeMenu.Bank05(rom, 0x9EC5 + y);
            Two(ram);
        }

        // 9E87
        private static void Two(Span<byte> ram)
        {
            ram[0x6B9] = 2; ram[0x6B8] = 3; ram[0x6B7] = ram[0x30]; ram[0x6B6] = ram[0x31];
        }

        // 9F64: seven tiles of 05:9F8C + $05CA · 8 at 05:9F8B + $05CA · 8 (low address), high $2B.
        private static void FieldText(Span<byte> ram, ClassicPrgRom rom)
        {
            int y = (ram[Cursor] << 3) & 0xFF;
            ram[0x694] = ClassicHalfTimeMenu.Bank05(rom, 0x9F8B + y);
            ram[0x695] = 7;
            for (int x = 0; x < ram[0x695]; x++, y = (y + 1) & 0xFF) ram[0x696 + x] = ClassicHalfTimeMenu.Bank05(rom, 0x9F8C + y);
            ram[0x693] = 0x2B;
        }

        // A0A0
        private static void TeamMark(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0x5D] < 2) return;
            int c = (ram[0x5D] - 2) & 0xFF;
            ram[0x1C] = (byte)c;
            int y = (((c << 1) & 0xFF) + c + (c >> 7)) & 0xFF;
            if (ram[0x57] < 0x80)
            {
                y = (y + 1) & 0xFF;
                if (ram[Team] != 0) y = (y + 1) & 0xFF;
            }
            byte tile = ClassicHalfTimeMenu.Bank05(rom, 0xA0D7 + y);
            if (tile >= 0x80) return;
            ram[0x6DC] = tile; ram[0x6DD] = 0x1F; ram[0x6DB] = 2; ram[0x6DA] = 0x24; ram[0x6D9] = 0x21;
        }

        // A054
        private static void FormationHighlight(Span<byte> ram, ClassicPrgRom rom)
        {
            int y = (ram[Cursor] & 0x0F) << 1;
            ram[0x6B9] = (byte)(0x1B + ram[Team]);
            ram[0x6BA] = 0x1F;
            ram[0x6B8] = 2;
            ram[0x6B7] = ClassicHalfTimeMenu.Bank05(rom, 0xA09A + y);
            ram[0x6B6] = ClassicHalfTimeMenu.Bank05(rom, 0xA09B + y);
        }

        // A07B
        private static void FormationHighlightOff(Span<byte> ram, ClassicPrgRom rom)
        {
            int y = (ram[Cursor] & 0x0F) << 1;
            ram[0x696] = ram[0x697] = ram[0x695] = 2;
            ram[0x694] = ClassicHalfTimeMenu.Bank05(rom, 0xA09A + y);
            ram[0x693] = ClassicHalfTimeMenu.Bank05(rom, 0xA09B + y);
        }
    }
}
