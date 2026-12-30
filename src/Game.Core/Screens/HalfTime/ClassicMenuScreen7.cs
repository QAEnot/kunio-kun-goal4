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
        /// <summary>05:97F5, entered from far $12 (8055 → 80AF) after its dispatch.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                Setup(ram, rom);                                                // 982C
            }
            ClassicHalfTimeMenu.Tables(ram, rom, 0x9B20);                       // 9B1D -> 8205
            cpu.Camera.ScrollXLow = cpu.Camera.ProjectionXLow; cpu.Camera.ScrollXHigh = cpu.Camera.ProjectionXHigh; cpu.Camera.ScrollYLow = cpu.Camera.ProjectionYLow; cpu.Camera.ScrollYHigh = cpu.Camera.ProjectionYHigh;
            if (menu.State > 5)
                throw new NotSupportedException($"Menu 7 state $05C9 = {menu.State:X2} is outside the 05:9820 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x9820, menu.State);
            switch (menu.State)
            {
                case 0:                                                         // 98B8
                    if (cpu.FadeFlags >= 0x80) menu.State++;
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
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80)
            {
                int a = menu.Slot;                                              // 9C6C
                if (a >= 0x80) { menu.Slot = 3; a = 3; }
                menu.Cursor = (byte)(a & 1);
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
                    menu.Slot = (byte)((menu.Slot & 0xFE) | menu.Cursor);       // 9D1F
                    menu.State++;
                    if (menu.Cursor != 0) menu.State++;
                    menu.Cursor = 0xFF;
                    break;
                case 4: ClassicSoundEffects.Request(ram, 0x34, rom); break;     // 9918
                case 5: Toggle(ram, rom); break;                                // 9920
            }
            return false;
        }

        // 9934
        private static bool State2(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80)
            {
                menu.Cursor = (byte)(cpu.Team(menu.Team).Formation & 3);       // 9C83
                Mark(ram, rom, 2, 0x0C);
            }
            int code = Choice(ram, rom, 0x994A);
            switch (code)
            {
                case 1: Leave(ram, rom); return true;                           // 98ED
                case 3:                                                         // 9956
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    Mark(ram, rom, 0, 0x0C);
                    menu.State++;
                    menu.Cursor = 0xFF;
                    break;
                case 4:                                                         // 996B
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    Mark(ram, rom, 0, 0x0C);
                    menu.Cursor = 0xFF;
                    menu.State = 1;
                    break;
                case 5:                                                         // 9982
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    FormationHighlightOff(ram, rom);                            // A07B
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0x0C);             // 81DD
                    FormationHighlight(ram, rom);                               // A054
                    cpu.Team(menu.Team).Formation = menu.Cursor;               // 9D39
                    break;
            }
            return false;
        }

        // 9996
        private static bool State3(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80)
            {
                menu.Cursor = (byte)((menu.Slot >> 1) & 1);                     // 9C7C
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
                    menu.State++;
                    if (menu.Cursor != 0) menu.State++;
                    menu.Cursor = menu.Slot = 0xFF;
                    break;
                case 4:                                                         // 99DB
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    Mark(ram, rom, 0, 0x0C);
                    // 9D2B: AND #$FD / ROR / ORA $05CA / ROL with carry 0 (82B0 ends with ADC #$20 + $31 < $100).
                    int v = menu.Slot & 0xFD;
                    menu.Slot = (byte)((((v >> 1) | menu.Cursor) << 1) | (v & 1));
                    menu.Cursor = 0xFF;
                    menu.State = 1;
                    break;
                case 5: Toggle(ram, rom); break;
            }
            return false;
        }

        // 99F5
        private static void State4(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (menu.Slot >= 0x80)
            {
                menu.Slot = 0;                                                  // 9C8F
                FindPlayer(ram, rom);                                                // 9C95
            }
            ClassicHalfTimeMenu.Button(ram);                                    // 817E (no 81D3 clamp)
            int code = menu.Code;
            if (code > 8) throw new NotSupportedException($"Menu 7 button code {code} is outside the 05:9A08 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x9A08, code);
            switch (code)
            {
                case 1: case 3:                                                 // 9A1A
                    if (menu.Slot == 6)
                    {
                        ClassicSoundEffects.Request(ram, 0x33, rom);
                        menu.State = 5;
                        menu.Cursor = 0xFF;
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
                    menu.Slot++;
                    if (menu.Slot == 6) menu.Cursor = 0xFF;
                    else FindPlayer(ram, rom);
                    break;
                case 4:                                                         // 9A63
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    int s = (menu.Slot - 1) & 0xFF;
                    menu.Slot = (byte)(s >= 0x80 ? 0 : s);
                    FindPlayer(ram, rom);
                    PlayerNumber(ram, rom);                                     // 9E9C
                    break;
                case 5: case 6:                                                 // 9A7E
                    if (menu.Slot == 6) break;
                    if (cpu.Mode >= 0x80) ClassicHalfTimeMenu.MoveCursor(ram, rom, 0x0C);
                    else menu.Cursor ^= 1;
                    StorePlayer(ram, rom);
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    break;
                case 7: case 8:                                                 // 9AA4
                    if (menu.Slot == 6) break;
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0x0C);
                    StorePlayer(ram, rom);
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    break;
            }
        }

        // 9AAD
        private static bool State5(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80)
            {
                menu.Cursor = 0;
                Field(ram, rom);                                                     // 9CB3
            }
            ClassicHalfTimeMenu.Button(ram);
            int code = menu.Code;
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
                    if (menu.Cursor >= 9) { ExitToMenu(ram, rom); return true; }
                    menu.Code = 6;
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0x0C);
                    Field(ram, rom);
                    break;
                case 4:                                                         // 9AF9
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    menu.Code = 5;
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
            var menu = new ClassicMenuState(ram);
            ClassicHalfTimeMenu.Button(ram);
            int code = menu.Code < 5 ? menu.Code : 5;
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
            var cpu = ClassicImage.From(ram);
            ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);
            cpu.Subscreen = 4;
        }

        // 9920
        private static void Toggle(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            menu.Cursor ^= 1;
            ClassicSoundEffects.Request(ram, 0x32, rom);
        }

        // 982C
        private static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Mode < 0x80)
            {
                int screen = ClassicHalfTimeMenu.Bank05(rom, 0x98A8 + (cpu.Team(menu.Team).Identity & 0x0F));
                if (screen < 0x80) ClassicScreenLoad.Load(ram, rom, (byte)screen);  // C068 -> E828
            }
            Draw(ram, rom);                                                     // 9FEB
            menu.Cursor = menu.Slot = 0xFF;
            for (int x = 0; x < 0x0D; x++) cpu.Slot(x).SpriteSet = 5;
            cpu.Team(menu.Team).Formation &= 3;
            for (int x = 0; x < 0x0C; x++)
            {
                x |= menu.Team;
                x = Order(ram, x);                                              // 9D59 leaves X | 1
            }
            int t = (cpu.Team(menu.Team).Identity & 0x0F) << 1;
            cpu.SpriteBank(2) = ClassicHalfTimeMenu.Bank05(rom, 0xBDF6 + t);
            cpu.SpritePalette(0) = cpu.SpritePalette(1) = cpu.SpritePalette(2) = cpu.SpritePalette(3) =
                TeamRecord.Current(menu.Team)?.Palette0 ?? ClassicHalfTimeMenu.Bank05(rom, 0xBDD6 + t);   // E7.n
            cpu.SpriteBank(0) = 0x26;
            cpu.SpriteBank(1) = 0x27;
            cpu.SpriteBank(3) = 0x09;
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            ClassicSoundEffects.Request(ram, 0x02, rom);
        }

        // 9FEB: draws the screen with NMI and rendering off, flushing each VRAM buffer at once (EFAD).
        private static void Draw(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            byte saved = menu.State;
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // C011 -> ECA9: ECBA..ECBC (E4.11)
            cpu.ControlShadow &= 0x7F;                                         // C011 -> ECA9
            cpu.ControlShadow &= 0x7F;                                         // C017 -> EE71
            cpu.MaskShadow &= 0xE7;                                            // C01D -> ECC1
            TeamMark(ram, rom);                                                 // A0A0
            menu.State = 3;
            do
            {
                ClassicHalfTimeMenu.Tables(ram, rom, 0x9B20);
                menu.Cursor = 1;
                if (menu.State == 2)
                {
                    menu.Cursor = (byte)(cpu.Team(menu.Team).Formation & 3);   // 9C83
                    FormationHighlight(ram, rom);
                }
                Mark(ram, rom, 0, 0x00);
                ClassicVramFlush.Run(ram);                                      // C06B -> EFAD
                menu.State--;
            } while (menu.State != 0);
            for (menu.State = 0; menu.State < 4; menu.State++)
            {
                menu.Cursor = ClassicHalfTimeMenu.Bank05(rom, 0xA050 + menu.State);
                Field(ram, rom);
                FieldText(ram, rom);
                ClassicVramFlush.Run(ram);
            }
            cpu.MaskShadow |= 0x18;                                            // C01A -> ECCB
            cpu.ControlShadow |= 0x80;                                         // C014 -> EE65
            menu.State = saved;
        }

        // 9C05: horizontal scroll $F2/$F3 towards 256 in states 5+, back to 0 otherwise (4 px per step).
        internal static void Scroll(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (menu.State >= 5)
            {
                if (cpu.Camera.ProjectionYLow == 0 && cpu.Camera.ProjectionYHigh == 1) return;
                cpu.Camera.ProjectionYLow = (byte)(cpu.Camera.ProjectionYLow + 4);
                if (cpu.Camera.ProjectionYLow >= 0xF0) { cpu.Camera.ProjectionYLow = 0; cpu.Camera.ProjectionYHigh = 1; }
                return;
            }
            if (cpu.Camera.ProjectionYLow == 0 && cpu.Camera.ProjectionYHigh == 0) return;
            int a = (cpu.Camera.ProjectionYLow - 4) & 0xFF;
            cpu.Camera.ProjectionYLow = (byte)a;
            if (a >= 0xF0)
            {
                cpu.Camera.ProjectionYLow = (byte)(a - 0x10);
                cpu.Camera.ProjectionYHigh--;
            }
            if (cpu.Camera.ProjectionYHigh >= 0x80) cpu.Camera.ProjectionYLow = cpu.Camera.ProjectionYHigh = 0;
        }

        // 9BE2
        private static void Display(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor < 0x80)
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
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            int f = cpu.Team(menu.Team).Formation;
            int a = (f << 1) & 0xFF;
            a = a + f + (f >> 7);                                               // ASL / ADC (carry from the ASL)
            a = (a << 1) & 0xFF;
            int index = (a + (x >> 1)) & 0xFF;
            scratch[0x1C] = (byte)index;
            int y = (ClassicHalfTimeMenu.Bank05(rom, 0x9F08 + index) << 1) & 0xFF;
            cpu.Slot(x).XLow = ClassicHalfTimeMenu.Bank05(rom, 0x9F1A + y);
            cpu.Slot(x).YLow = ClassicHalfTimeMenu.Bank05(rom, 0x9F1B + y);
            if ((x & 1) == 0)
            {
                byte animation = ClassicHalfTimeMenu.Bank05(rom, 0x9EF6 + index);
                cpu.Slot(x).Animation = animation;
                if (animation == 0x88 && menu.State < 3) cpu.Slot(x).Animation = 0x7F;
                if (menu.State == 4 && (x >> 1) == menu.Slot && (cpu.Frame & 3) == 0) cpu.Slot(x).Animation = 0x7F;
                return;
            }
            int kind = 0;
            if (cpu.Mode >= 0x80)
            {
                int t = (cpu.Slot(x).Face << 1) & 0xFF;
                if (ClassicHalfTimeMenu.Bank05(rom, 0x9EDB + t) < 0x80)
                {
                    kind++;
                    if (ClassicHalfTimeMenu.Bank05(rom, 0x9EDC + t) != ClassicHalfTimeMenu.Bank05(rom, 0x9EF6 + index)) kind++;
                }
            }
            scratch[0x1D] = (byte)kind;
            cpu.Slot(x).Animation = ClassicHalfTimeMenu.Bank05(rom, 0x9EF3 + kind);
            if (menu.State == 4 && (x >> 1) > menu.Slot) cpu.Slot(x).Animation = 0x7F;
        }

        // 9C95: $05CA := index of player $0532 + 2·slot + team in 05:9F2E (0 when absent). Leaves X.
        private static void FindPlayer(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            int x = ((menu.Slot << 1) | menu.Team) & 0xFF;
            byte player = cpu.Roster(x);
            int y = 0;
            while (y < 0x0C && ClassicHalfTimeMenu.Bank05(rom, 0x9F2E + y) != player) y++;
            menu.Cursor = (byte)(y < 0x0C ? y : 0);
        }

        // 9D43 + 9D59
        private static void StorePlayer(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            int x = ((menu.Slot << 1) | menu.Team) & 0xFF;
            cpu.Roster(x) = ClassicHalfTimeMenu.Bank05(rom, 0x9F2E + menu.Cursor);
            Order(ram, x);
        }

        // 9D59 with X: $055C + (X | 1) := $0532,X (+ $0C for team types != 0). Returns X | 1.
        private static int Order(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            int a = (cpu.Team(menu.Team).Identity & 0x0F) == 0 ? 0 : 0x0C;
            a = (a + cpu.Roster(x)) & 0xFF;
            x |= 1;
            cpu.Slot(x).Face = (byte)a;
            return x;
        }

        // 9D73: true (carry set) when no earlier slot of the team holds the same player.
        private static bool Unique(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            int y = ((menu.Slot << 1) | menu.Team) & 0xFF;
            scratch[0x1C] = cpu.Roster(y);
            while (true)
            {
                y = (y - 2) & 0xFF;
                if (y >= 0x80) return true;
                if (cpu.Roster(y) == scratch[0x1C]) return false;
            }
        }

        // 9CB3
        private static void Field(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            scratch[0x1C] = cpu.Team(menu.Team).Tactics;
            for (int n = ClassicHalfTimeMenu.Bank05(rom, 0x9CDE + menu.Cursor); n != 0; n = (n - 1) & 0xFF) scratch[0x1C] >>= 2;
            int a = scratch[0x1C] & 3;
            if (a == 3) a = 0;
            menu.Cursor = (byte)(a + menu.Cursor);
        }

        // 9CEA
        private static void SetField(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            int y = (menu.Cursor << 1) & 0xFF;
            scratch[0x1C] = ClassicHalfTimeMenu.Bank05(rom, 0x9D07 + y);
            scratch[0x1D] = ClassicHalfTimeMenu.Bank05(rom, 0x9D08 + y);
            ref byte tactics = ref cpu.Team(menu.Team).Tactics;
            tactics = (byte)((tactics & scratch[0x1C]) | scratch[0x1D]);
        }

        // 82B0 (A = flag) / 82EF (A = 2 at 82B4): one tile at the cursor position into a VRAM buffer.
        internal static void Mark(Span<byte> ram, ClassicPrgRom rom, int flag, int x)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x1C] = flag == 2 ? (byte)2 : (byte)((flag & 1) | 0xDC);
            Position(ram, rom, x);
            if ((x & 1) != 0)
            {
                menu.Second.Tile(0) = scratch[0x1C]; menu.Second.Length = 1; menu.Second.AddressLow = scratch[0x30]; menu.Second.AddressHigh = scratch[0x31];
            }
            else
            {
                menu.First.Tile(0) = scratch[0x1C]; menu.First.Length = 1; menu.First.AddressLow = scratch[0x30]; menu.First.AddressHigh = scratch[0x31];
            }
        }

        // 82F4: $30/$31 = nametable address $2000 + row · 32 + column of the cursor entry ($2C table),
        // bit 5 of each byte selecting the second nametable column/row half; $1D = column.
        private static void Position(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            int y = (menu.CursorAt((x & 1)) << 1) & 0xFF;
            int table = scratch[0x2C] | scratch[0x2D] << 8;
            int b1 = ClassicHalfTimeMenu.Read(ram, rom, table + y);
            int b2 = ClassicHalfTimeMenu.Read(ram, rom, table + ((y + 1) & 0xFF));
            scratch[0x1D] = (byte)(b1 & 0x1F);
            int row = (b2 & 0x1F) | ((b2 & 0x20) << 1) | (b1 & 0x20);
            int v = row << 5;                                                   // 5 x ASL $30 / ROL $31
            int lo = (v & 0xFF) + scratch[0x1D];                                // CLC / ADC $1D
            scratch[0x30] = (byte)lo;
            scratch[0x31] = (byte)(0x20 + (v >> 8) + (lo >> 8));                // ADC #$20 with the carry
        }

        // 9D9B (Y = 0) / 9DA0 (Y = 2)
        private static void Label(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            var menu = new ClassicMenuState(ram);
            menu.Second.Tile(1) = ClassicHalfTimeMenu.Bank05(rom, 0x9DBF + y);
            menu.Second.Tile(0) = ClassicHalfTimeMenu.Bank05(rom, 0x9DBE + y);
            menu.Second.Length = 2; menu.Second.AddressLow = 0x44; menu.Second.AddressHigh = 0x21;
        }

        // 9E60
        private static void PlayerName(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            Position(ram, rom, 0x0C);
            int y = (cpu.Team(menu.Team).Formation << 1) & 0xFF;
            scratch[0x32] = ClassicHalfTimeMenu.Bank05(rom, 0x9F3A + y);
            scratch[0x33] = ClassicHalfTimeMenu.Bank05(rom, 0x9F3B + y);
            int p = scratch[0x32] | scratch[0x33] << 8;
            y = (menu.Slot << 1) & 0xFF;
            menu.Second.Tile(2) = ClassicHalfTimeMenu.Read(ram, rom, p + y);
            menu.Second.Tile(1) = ClassicHalfTimeMenu.Read(ram, rom, p + ((y + 1) & 0xFF));
            Two(ram);
        }

        // 9E9C
        private static void PlayerNumber(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            Position(ram, rom, 0x0C);
            menu.Second.Tile(2) = 2;
            int y = menu.Cursor;
            if ((cpu.Team(menu.Team).Identity & 0x0F) != 0)
            {
                y = (menu.Cursor + 0x0C) & 0xFF;
                if (y == 0) y = menu.Cursor;
            }
            menu.Second.Tile(1) = ClassicHalfTimeMenu.Bank05(rom, 0x9EC5 + y);
            Two(ram);
        }

        // 9E87
        private static void Two(Span<byte> ram)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            menu.Second.Tile(0) = 2; menu.Second.Length = 3; menu.Second.AddressLow = scratch[0x30]; menu.Second.AddressHigh = scratch[0x31];
        }

        // 9F64: seven tiles of 05:9F8C + $05CA · 8 at 05:9F8B + $05CA · 8 (low address), high $2B.
        private static void FieldText(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            int y = (menu.Cursor << 3) & 0xFF;
            menu.First.AddressLow = ClassicHalfTimeMenu.Bank05(rom, 0x9F8B + y);
            menu.First.Length = 7;
            for (int x = 0; x < menu.First.Length; x++, y = (y + 1) & 0xFF) menu.First.Tile(x) = ClassicHalfTimeMenu.Bank05(rom, 0x9F8C + y);
            menu.First.AddressHigh = 0x2B;
        }

        // A0A0
        private static void TeamMark(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            if (cpu.PadCount < 2) return;
            int c = (cpu.PadCount - 2) & 0xFF;
            scratch[0x1C] = (byte)c;
            int y = (((c << 1) & 0xFF) + c + (c >> 7)) & 0xFF;
            if (cpu.Mode < 0x80)
            {
                y = (y + 1) & 0xFF;
                if (menu.Team != 0) y = (y + 1) & 0xFF;
            }
            byte tile = ClassicHalfTimeMenu.Bank05(rom, 0xA0D7 + y);
            if (tile >= 0x80) return;
            menu.Third.Tile(0) = tile; menu.Third.Tile(1) = 0x1F; menu.Third.Length = 2; menu.Third.AddressLow = 0x24; menu.Third.AddressHigh = 0x21;
        }

        // A054
        private static void FormationHighlight(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            int y = (menu.Cursor & 0x0F) << 1;
            menu.Second.Tile(0) = (byte)(0x1B + menu.Team);
            menu.Second.Tile(1) = 0x1F;
            menu.Second.Length = 2;
            menu.Second.AddressLow = ClassicHalfTimeMenu.Bank05(rom, 0xA09A + y);
            menu.Second.AddressHigh = ClassicHalfTimeMenu.Bank05(rom, 0xA09B + y);
        }

        // A07B
        private static void FormationHighlightOff(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            int y = (menu.Cursor & 0x0F) << 1;
            menu.First.Tile(0) = menu.First.Tile(1) = menu.First.Length = 2;
            menu.First.AddressLow = ClassicHalfTimeMenu.Bank05(rom, 0xA09A + y);
            menu.First.AddressHigh = ClassicHalfTimeMenu.Bank05(rom, 0xA09B + y);
        }
    }
}
