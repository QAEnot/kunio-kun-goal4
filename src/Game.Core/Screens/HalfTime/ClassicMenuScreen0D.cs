using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen $0D of far $12 (05:A778), opened from the half-time menu (05:92BF option 2).
    /// A player screen: pick one of the 12 players ($05D1, names via 05:B1FF), see its conditions
    /// ($05D5,player: bits 0..3 level, bits 4..7 flags; 05:B0A8 draws them), and run one of several
    /// actions whose outcome is typed by the text writer (07:C317) and may change $05D5 at random
    /// (05:B009 / B077, 05:AF5F). States $05C9 (05:A78E): 0 fade-in, 1 main menu (5 items), 2/3/5 player
    /// lists, 4 a timed sequence with sounds 05:AA33, 6 an item list (05:ADC0 names), 7..10 text
    /// writer pages. Leaving: Start/A on item 4 → D047/D062, $59 := 4; state 5 A → $59 := $0A
    /// (the profile screen), $5B := $0D. Gameplay meaning (training/condition screen) is a hypothesis.
    /// </summary>
    public static class ClassicMenuScreen0D
    {
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                int x = Setup(ram, rom);                                        // A7A4 (leaves X from EFAD)
                Reset(ram, rom, x);                                             // AC87
            }
            ClassicHalfTimeMenu.Tables(ram, rom, 0xABF1);                       // ABEE -> 8205
            int state = menu.State;
            if (state > 10)
                throw new NotSupportedException($"Menu $0D state $05C9 = {state:X2} is outside the 05:A78E table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xA78E, state);
            Next next;
            switch (state)
            {
                case 0:                                                         // A84E
                    if (cpu.FadeFlags >= 0x80) { menu.State++; ClassicSoundEffects.Request(ram, 0x02, rom); }
                    ClassicFade.Step(ram, rom);
                    next = Next.Main;
                    break;
                case 1: next = MainMenu(ram, rom); break;                       // A861
                case 2: next = PlayerList(ram, rom, 0xA903, 2); break;          // A8ED
                case 3: next = PlayerList(ram, rom, 0xA9B1, 3); break;          // A99B
                case 4: next = Sequence(ram, rom); break;                       // A9CF
                case 5: next = PlayerList(ram, rom, 0xAA71, 5); break;          // AA5B
                case 6: next = Items(ram, rom); break;                          // AA93
                case 7: next = Page7(ram, rom); break;                          // AB42
                case 8: next = Page8(ram, rom); break;                          // AB1B
                case 9: next = Page9(ram, rom); break;                          // AB90
                default: next = Page10(ram, rom); break;                        // ABCA
            }
            if (next == Next.List) ListDisplay(ram, rom);                       // A97C
            else if (next == Next.Main) Display(ram, rom, 0);                   // A8C5
        }

        private enum Next { Main, List, None }

        // A861
        private static Next MainMenu(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80) Reset(ram, rom, 0);
            int code = Choice(ram, rom, 0xA874);
            switch (code)
            {
                case 1: Leave(ram, rom); break;                                 // A880
                case 3:                                                         // A88B
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    if (menu.Cursor == 4) { Exit(ram, rom); break; }
                    ClassicMenuScreen7.Mark(ram, rom, 0, 0);                    // 82B0
                    Window(ram, rom, (menu.Cursor << 3) & 0xFF);                // ACBD
                    menu.State = (byte)(menu.Cursor + 2);
                    menu.Cursor = 0xFF;
                    break;
                case 4: ClassicSoundEffects.Request(ram, 0x34, rom); menu.Cursor = 4; break;   // A8B0
                case 5:                                                         // A8BD
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0);
                    break;
            }
            return Next.Main;
        }

        // A8ED / A99B / AA5B: choose a player.
        private static Next PlayerList(Span<byte> ram, ClassicPrgRom rom, int table, int state)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80)
            {
                menu.Cursor = menu.Player;                                      // AE29
                ShowPlayer(ram, rom);                                           // AD19
            }
            int code = Choice(ram, rom, table);
            switch (code)
            {
                case 1: Leave(ram, rom); return Next.Main;                      // A880
                case 3:
                    if (state == 2)                                             // A90F
                    {
                        RandomChange(ram, rom, menu.Player);                    // B077
                        Conditions(ram, rom);                                   // B0A8
                        Name(ram, rom, cpu.Roster(0));                         // B233
                        menu.Text.Number = Question(rom, cpu.Frame);
                        menu.State = 7;
                        Accept(ram, rom);                                       // A92F
                    }
                    else if (state == 3)                                        // A9BD
                    {
                        ClassicSoundEffects.Request(ram, 0x33, rom);
                        menu.State = 6;
                        menu.Cursor = 0xFF;
                    }
                    else                                                        // AA7D
                    {
                        ClassicSoundEffects.Request(ram, 0x33, rom);
                        ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);
                        cpu.Subscreen = 0x0A;
                        cpu.NextSubscreen = 0x0D;
                        return Next.None;
                    }
                    break;
                case 4: Back(ram, rom, 0x34); return Next.Main;                 // A964
                case 5:                                                         // A96F
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0);
                    ShowPlayer(ram, rom);
                    break;
            }
            return Next.List;
        }

        // A9CF
        private static Next Sequence(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80) { menu.Delay = 0; menu.Cursor = 0; }
            if ((menu.Cursor & 0x40) != 0)                                      // A9F8
            {
                if (menu.Delay == 0)
                {
                    ClassicSoundEffects.Request(ram, ClassicHalfTimeMenu.Bank05(rom, 0xAA33 + (menu.Cursor & 0x0F)), rom);
                    menu.Delay = 0x18;
                    menu.Cursor++;
                }
                menu.Delay--;
                if (menu.Cursor >= 0x45)
                {
                    Name(ram, rom, cpu.Roster(0));
                    menu.Text.Number = 0x27;
                    menu.State = 9;
                    menu.Cursor = 0xFF;
                }
                return Next.Main;
            }
            int code = Choice(ram, rom, 0xA9EC);
            switch (code)
            {
                case 1: Leave(ram, rom); break;
                case 3:                                                         // AA38
                    menu.Call = menu.Cursor;
                    ClassicMenuScreen7.Mark(ram, rom, 0, 0);
                    menu.Cursor = 0x40;
                    Call(ram, rom, menu.Call);
                    break;
                case 4: Back(ram, rom, 0x34); break;
                case 5:
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 0);
                    break;
            }
            return Next.Main;
        }

        // AA38: a call selects one of the last four reaction fields for all twelve players.
        internal static void Call(Span<byte> ram, ClassicPrgRom rom, int number)
        {
            for (int y = 0; y < 12; y++) Change(ram, rom, number + 8, y);
        }

        internal static int FirstItem(int wins) => wins >= 16 ? 0 : 4 - (wins >> 2);

        // AA93: an item for the player ($05E1 = first available item).
        private static Next Items(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            if (menu.Cursor >= 0x80)
            {
                menu.Cursor = menu.FirstItem;
                ItemName(ram, rom);                                             // AD53
            }
            ClassicHalfTimeMenu.Button(ram);                                    // 817E (no clamp)
            int code = menu.Code;
            if (code > 8) throw new NotSupportedException($"Menu $0D button code {code} is outside the 05:AAA9 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xAAA9, code);
            int a;
            switch (code)
            {
                case 1: Leave(ram, rom); return Next.Main;
                case 3:                                                         // AABB
                    scratch[0x20] = 1;
                    if (menu.Cursor >= 4)
                    {
                        Change(ram, rom, menu.Cursor - 4, menu.Player);
                        Conditions(ram, rom);
                    }
                    Apply(ram, rom);                                            // AF5F
                    menu.State = 8;
                    Accept(ram, rom);
                    return Next.List;
                case 4:                                                         // AADC
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    menu.State = 3;
                    menu.Cursor = 0xFF;
                    return Next.List;
                case 5: case 7:                                                 // AB09
                    a = (menu.Cursor - 1) & 0xFF;
                    if (a >= 0x80 || a < menu.FirstItem) a = 0x0B;
                    break;
                case 6: case 8:                                                 // AAEE
                    a = (menu.Cursor + 1) & 0xFF;
                    if (a >= 0x0C) a = menu.FirstItem;
                    break;
                default: return Next.List;
            }
            menu.Cursor = (byte)a;                                              // AAFB
            ItemName(ram, rom);
            ClassicSoundEffects.Request(ram, 0x32, rom);
            return Next.List;
        }

        // AB42
        private static Next Page7(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var text = menu.Text;
            if (menu.Cursor >= 0x80) return Start(ram, rom);
            if (menu.Cursor != 0) return Continue(ram, rom);
            if (text.Mode >= 0x80) return Write(ram, rom);
            Name(ram, rom, menu.Player);
            text.Number = Reply(rom, menu.Player, cpu.Condition(menu.Player), cpu.Frame);
            text.Start = 0x80;
            menu.Cursor++;
            return Write(ram, rom);
        }

        internal static byte Question(ClassicPrgRom rom, byte frame) =>
            ClassicHalfTimeMenu.Bank05(rom, 0xA93C + (frame & 3));

        // AB56..AB7A. High condition selects the player's own line. Other entries come in pairs.
        internal static byte Reply(ClassicPrgRom rom, int player, byte condition, byte frame)
        {
            int line = ClassicHalfTimeMenu.Bank05(rom, 0xAB88 + ((condition & 15) >> 1));
            if (line >= 0x80) return (byte)(0x10 + player);
            return (byte)(line + (frame & 1));
        }

        // AB1B
        private static Next Page8(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            return menu.Cursor >= 0x80 ? Start(ram, rom) : Continue(ram, rom);
        }

        // AB90
        private static Next Page9(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80) return Start(ram, rom);
            if (menu.Text.Mode < 0x80)                                          // ABB5
            {
                ClassicSoundEffects.Request(ram, 0x4D, rom);
                Result(ram, rom);                                               // AFBD
                menu.State = 0x0A;
                menu.Cursor = 0xFF;
                return Write(ram, rom);
            }
            if ((menu.Text.Mode & 0x20) == 0 || (cpu.Frame & 0x7F) != 0) return Write(ram, rom);
            menu.Cursor ^= 1;
            ClassicSoundEffects.Request(ram, 0x4B, rom);
            return Write(ram, rom);
        }

        // ABCA
        private static Next Page10(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var text = menu.Text;
            if (menu.Cursor >= 0x80) return Start(ram, rom);
            if (text.Mode >= 0x80) return Write(ram, rom);
            if (menu.Call != 2 || text.Number >= 0x32) return Back(ram, rom, 0x33);
            text.Number++;
            return Start(ram, rom);
        }

        // AB28: $05CA := 0, start the text writer.
        private static Next Start(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            menu.Cursor = 0;
            menu.Text.Start = 0x80;
            return Write(ram, rom);
        }

        // AB20
        private static Next Continue(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            return menu.Text.Mode >= 0x80 ? Write(ram, rom) : Back(ram, rom, 0x33);
        }

        // AB32: text writer step, then the list display for states below 9, the main display otherwise.
        private static Next Write(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            ClassicTextWriter.Run(ram, rom);                                    // C071 -> C317
            return menu.State >= 9 ? Next.Main : Next.List;
        }

        // A940 (sound $33) / A964 (sound $34): close the window (AE30) and back to the main menu.
        private static Next Back(Span<byte> ram, ClassicPrgRom rom, byte sound)
        {
            var menu = new ClassicMenuState(ram);
            ClassicSoundEffects.Request(ram, sound, rom);
            Window(ram, rom, 0x20);                                             // AE30 -> ACC0 with A = 4
            menu.Cursor = ClassicHalfTimeMenu.Bank05(rom, 0xA959 + menu.State);   // A948
            menu.State = 1;
            return Next.Main;
        }

        // A92F
        private static void Accept(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            menu.Cursor = 0xFF;
            ClassicSoundEffects.Request(ram, 0x33, rom);
        }

        // A880: sound $33 and ACA7.
        private static void Leave(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicSoundEffects.Request(ram, 0x33, rom);
            Exit(ram, rom);
        }

        // ACA7
        private static void Exit(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);
            cpu.Subscreen = 4;
        }

        private static int Choice(Span<byte> ram, ClassicPrgRom rom, int table)
        {
            var menu = new ClassicMenuState(ram);
            ClassicHalfTimeMenu.Button(ram);                                    // 817E
            int code = menu.Code < 5 ? menu.Code : 5;                           // 81D3
            ClassicHalfTimeMenu.Dispatch(ram, rom, table, code);
            return code;
        }

        // A8C5 (animation = 0) and A8D9
        private static void Display(Span<byte> ram, ClassicPrgRom rom, byte animation)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(1).Animation = 0x16;
            cpu.Slot(2).Animation = 0x7F;
            Objects(ram, rom, animation);
        }

        // A97C
        private static void ListDisplay(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            cpu.Slot(2).Face = menu.Player;                                    // AE22
            cpu.Slot(1).Animation = 0x16;
            cpu.Slot(2).Animation = 0x96;
            menu.CursorShift = 4;
            Objects(ram, rom, 1);
        }

        private static void Objects(Span<byte> ram, ClassicPrgRom rom, byte animation)
        {
            var menu = new ClassicMenuState(ram);
            ClassicHalfTimeMenu.Cursor(ram, rom, 0);                            // 822A
            ClassicHalfTimeMenu.Blink(ram, 0, animation);                       // 828D
            int x = menu.State == 6 ? 1 : 0;                                    // A8D9
            for (; x < 3; x++) ClassicSpriteOrder.Append(ram, x, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8014
            ClassicSpriteVisibility.Update(ram);
        }

        // A7A4. Returns X as left by the last EFAD (the length of its second buffer).
        private static int Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            scratch[0x1C] = (byte)(cpu.LeagueWins >> 2);
            menu.FirstItem = (byte)FirstItem(cpu.LeagueWins);
            cpu.Slot(0).SpriteSet = 5;
            cpu.SpritePalette(0) = cpu.SpritePalette(1) = cpu.SpritePalette(2) = cpu.SpritePalette(3) = 1;
            cpu.Slot(1).Face = cpu.Roster(0);
            cpu.SpriteBank(0) = 0x26; cpu.SpriteBank(1) = 0x27; cpu.SpriteBank(3) = 0x11;
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            for (int x = 0; x < 2; x++)
            {
                cpu.Slot(x + 1).XLow = ClassicHalfTimeMenu.Bank05(rom, 0xA84A + x * 2);
                cpu.Slot(x + 1).YLow = ClassicHalfTimeMenu.Bank05(rom, 0xA84B + x * 2);
                cpu.Slot(x + 1).SpriteSet = 5;
            }
            byte saved = menu.Player;
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // C011 -> ECA9: ECBA..ECBC (E4.11)
            cpu.ControlShadow &= 0x7F;                                         // C011 -> ECA9
            cpu.ControlShadow &= 0x7F;                                         // C017 -> EE71
            cpu.MaskShadow &= 0xE7;                                            // C01D -> ECC1
            for (int y = 0; y < 0x0C; y++)
            {
                menu.Player = (byte)y;
                Conditions(ram, rom);                                           // B0A8
                ClassicVramFlush.Run(ram);                                      // C06B -> EFAD
            }
            menu.Cursor = cpu.Roster(0);
            ShowPlayer(ram, rom);                                               // AD19
            menu.First.AddressLow = (byte)(menu.First.AddressLow - 0x0C);
            menu.Second.AddressLow = (byte)(menu.Second.AddressLow - 0x0C);
            // X after EFAD = the length of the last buffer it copied
            int left = menu.Third.AddressHigh < 0x80 ? menu.Third.Length : menu.Second.AddressHigh < 0x80 ? menu.Second.Length : menu.First.AddressHigh < 0x80 ? menu.First.Length : -1;
            ClassicVramFlush.Run(ram);
            if (left < 0) throw new NotSupportedException("05:A837: X after EFAD with both buffers empty is not modelled.");
            cpu.MaskShadow |= 0x18;                                            // C01A -> ECCB
            cpu.ControlShadow |= 0x80;                                         // C014 -> EE65
            menu.Player = saved;
            menu.Cursor = 0xFF;
            return left;
        }

        // AC87 with X
        private static void Reset(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var menu = new ClassicMenuState(ram);
            menu.CursorShift = 0;
            if ((menu.Cursor & 0x20) != 0) { menu.Cursor = 4; return; }
            menu.Cursor &= 0x3F;
            ClassicMenuScreen7.Mark(ram, rom, 2, x);                            // 82EF
        }

        // ACBD with A · 8 = first row: seven 16-byte rows of 05:AE35 + 05:AE37[row] to $222E + 32·i,
        // each handed to the NMI ($06B6 buffer; the loop waits until the NMI took it).
        private static void Window(Span<byte> ram, ClassicPrgRom rom, int row)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x26] = (byte)row;
            scratch[0x32] = 0x22; scratch[0x33] = 0x2E;
            for (int x = 0; ; x++)
            {
                int lo = ClassicHalfTimeMenu.Bank05(rom, 0xAE35) + ClassicHalfTimeMenu.Read(ram, rom, 0xAE37 + scratch[0x26]);
                scratch[0x34] = (byte)lo;
                scratch[0x35] = (byte)(ClassicHalfTimeMenu.Bank05(rom, 0xAE36) + (lo >> 8));
                int source = scratch[0x34] | scratch[0x35] << 8;
                for (int y = 0; y < 0x10; y++) menu.Second.Tile(y) = ClassicHalfTimeMenu.Read(ram, rom, source + y);
                menu.Second.Length = 0x10;
                menu.Second.AddressLow = scratch[0x33];
                menu.Second.AddressHigh = scratch[0x32];
                ClassicNmi.FlushWait(ram);                                      // ACFC: wait for the NMI's buffer flush
                if (x + 1 >= 7) return;
                int v = scratch[0x33] + 0x20;
                scratch[0x33] = (byte)v;
                scratch[0x32] = (byte)(scratch[0x32] + (v >> 8));
                scratch[0x26]++;
            }
        }

        // AD19: the player name ($05D1 := $05CA) in the $0693/$06B6 buffers at $22AF/$22CF.
        private static void ShowPlayer(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            menu.Player = menu.Cursor;
            NameWord(ram, rom, menu.Cursor);                                    // B1FF
            scratch[0x1C] = 0x59; scratch[0x1D] = 0x5A; scratch[0x1E] = 0x5B; scratch[0x1F] = 5;
            Tiles(ram, rom);                                                    // AD91
            menu.First.Length = menu.Second.Length = scratch[0x1F];
            menu.First.AddressLow = 0xAF; menu.Second.AddressLow = 0xCF;
            menu.First.AddressHigh = menu.Second.AddressHigh = 0x22;
        }

        // AD53: item $05CA name (05:ADC0) at $2275/$2295, first tile minus $05E1.
        private static void ItemName(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            ItemWord(ram, rom, menu.Cursor);                                    // B222
            scratch[0x1C] = 2; scratch[0x1D] = 0xDA; scratch[0x1E] = 0xDB; scratch[0x1F] = 8;
            Tiles(ram, rom);
            menu.Second.Tile(0) = (byte)(menu.Second.Tile(0) - menu.FirstItem);
            menu.First.Length = menu.Second.Length = scratch[0x1F];
            menu.First.AddressLow = 0x75; menu.Second.AddressLow = 0x95;
            menu.First.AddressHigh = menu.Second.AddressHigh = 0x22;
        }

        // B1FF: $30/$31 = word($C000) + player · 5 (ASL carry included).
        private static void NameWord(Span<byte> ram, ClassicPrgRom rom, int p)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x1C] = (byte)(((p << 2) & 0xFF) + p + ((p >> 6) & 1));
            scratch[0x32] = ClassicHalfTimeMenu.Read(ram, rom, 0xC000);
            scratch[0x33] = ClassicHalfTimeMenu.Read(ram, rom, 0xC001);
            int table = scratch[0x32] | scratch[0x33] << 8;
            int lo = scratch[0x1C] + ClassicHalfTimeMenu.Read(ram, rom, table);
            scratch[0x30] = (byte)lo;
            scratch[0x31] = (byte)(ClassicHalfTimeMenu.Read(ram, rom, table + 1) + (lo >> 8));
        }

        // B222: $30/$31 = word(05:ADC0) + A · 8.
        private static void ItemWord(Span<byte> ram, ClassicPrgRom rom, int a)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            int lo = ((a << 3) & 0xFF) + ClassicHalfTimeMenu.Bank05(rom, 0xADC0);
            scratch[0x30] = (byte)lo;
            scratch[0x31] = (byte)(ClassicHalfTimeMenu.Bank05(rom, 0xADC1) + (lo >> 8));
        }

        // AD91
        private static void Tiles(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            int source = scratch[0x30] | scratch[0x31] << 8, y = 0;
            do
            {
                int a = ClassicHalfTimeMenu.Read(ram, rom, source + y);
                byte upper;
                if (a >= 0x80 || a < 0x10) { menu.Second.Tile(y) = (byte)a; upper = scratch[0x1C]; }
                else if (a < 0x50) { menu.Second.Tile(y) = (byte)(a | 0x80); upper = scratch[0x1D]; }
                else { menu.Second.Tile(y) = (byte)(a + 0x50); upper = scratch[0x1E]; }
                menu.First.Tile(y) = upper;
                y = (y + 1) & 0xFF;
            } while (y < scratch[0x1F]);
        }

        // B233: the name of player A into the text buffer $0611.. (≤ 5 bytes, then $F8).
        private static void Name(Span<byte> ram, ClassicPrgRom rom, int a)
        {
            var menu = new ClassicMenuState(ram);
            NameWord(ram, rom, a);
            Copy(ram, rom, 0, 5, menu.Text.PlayerName);
        }

        // B24C: the name of item A into $0617.. (from index 1, ≤ 8 bytes, then $F8).
        private static void ItemText(Span<byte> ram, ClassicPrgRom rom, int a)
        {
            var menu = new ClassicMenuState(ram);
            ItemWord(ram, rom, a);
            Copy(ram, rom, 1, 8, menu.Text.ItemName);
        }

        private static void Copy(Span<byte> ram, ClassicPrgRom rom, int y, int end, Span<byte> target)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            int source = scratch[0x30] | scratch[0x31] << 8;
            while (true)
            {
                byte b = ClassicHalfTimeMenu.Read(ram, rom, source + y);
                target[y] = b;
                if (b == 0xFF || ++y >= end) break;
            }
            target[y] = 0xF8;
        }

        // AF5F: texts for the chosen item, text $24 + ($20 &amp; 3), and the item's flag in $05D5,player.
        private static void Apply(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            Name(ram, rom, menu.Player);
            ItemText(ram, rom, menu.Cursor);
            menu.Text.Number = (byte)((scratch[0x20] & 3) + 0x24);
            int item = menu.Cursor;
            if (item >= 5) return;
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xAF7F, item);
            Equip(ram, menu.Player, item);
        }

        internal static void Give(Span<byte> ram, ClassicPrgRom rom, int player, int item)
        {
            if (item >= 4) Change(ram, rom, item - 4, player);
            if (item < 5) Equip(ram, player, item);
        }

        private static void Equip(Span<byte> ram, int y, int item)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            byte c = cpu.Condition(y);
            switch (item)
            {
                case 0: c |= 0x80; break;
                case 3: c |= 0x40; break;
                default:
                    scratch[0x1C] = (byte)(item == 1 ? 0x10 : item == 2 ? 0x20 : 0x30);
                    c = (byte)((c & 0xCF) | scratch[0x1C]);
                    break;
            }
            cpu.Condition(y) = c;
        }

        // AFBD: result text by $05D0.
        private static void Result(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var text = menu.Text;
            int kind = menu.Call;
            if (kind > 3) throw new NotSupportedException($"05:AFC0 entry {kind} is outside its table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xAFC3, kind);
            switch (kind)
            {
                case 0: text.Number = (byte)((cpu.Frame & 3) + 0x28); break;
                case 1:
                    Number(ram, rom, cpu.LeagueWins <= 0x10 ? 0x10 - cpu.LeagueWins : 0, 0);   // B26A
                    Number(ram, rom, cpu.LeaguePoints <= 0x46 ? 0x46 - cpu.LeaguePoints : 0, 2);   // B265
                    text.Number = 0x33;
                    break;
                case 2: text.Number = (byte)(0x2C + menu.FirstItem); break;
                default: text.Number = (byte)((cpu.Frame & 1) + 0x34); break;
            }
        }

        // B26C: three decimal digits of A into the text at 05:B2AE[y] (leading zeros as 0, else | $80), then $F8.
        private static void Number(Span<byte> ram, ClassicPrgRom rom, int value, int y)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x1C] = (byte)value;
            scratch[0x34] = ClassicHalfTimeMenu.Bank05(rom, 0xB2AE + y);
            scratch[0x35] = ClassicHalfTimeMenu.Bank05(rom, 0xB2AF + y);
            scratch[0x30] = (byte)value;                                        // 8A11
            scratch[0x31] = scratch[0x32] = 0;
            while (scratch[0x30] >= 10)
            {
                scratch[0x30] -= 10;
                if (++scratch[0x31] == 10) { scratch[0x31] = 0; scratch[0x32]++; }
            }
            scratch[0x1E] = (byte)(scratch[0x30] | 0x80);
            scratch[0x1D] = scratch[0x31];
            scratch[0x1C] = scratch[0x32];
            scratch[0x21] = 0;
            int target = scratch[0x34] | scratch[0x35] << 8;
            for (int i = 0; i < 3; i++)
            {
                int a = scratch[0x1C + i];
                if (a != 0) { scratch[0x21]--; a |= 0x80; }
                else if (scratch[0x21] >= 0x80) a |= 0x80;
                Store(ram, target + i, (byte)a);
            }
            Store(ram, target + 3, 0xF8);
        }

        private static void Store(Span<byte> ram, int address, byte value)
        {
            var cpu = ClassicImage.From(ram);
            address &= 0xFFFF;
            if (address >= 0x2000) throw new NotSupportedException($"05:B2A2 writes ${address:X4} outside RAM.");
            cpu.Mirrored(address) = value;
        }

        // B009 (A = level slot, Y = player): a random level change of player Y from the 2-bit field
        // of 05:B084[Y·3] selected by A.
        internal static int Reaction(Span<byte> ram, ClassicPrgRom rom, int a, int player)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x1C] = (byte)a;
            scratch[0x1D] = (byte)player;
            int y = (((player << 1) & 0xFF) + player + ((player >> 7) & 1)) & 0xFF;
            scratch[0x1E] = ClassicHalfTimeMenu.Read(ram, rom, 0xB084 + y);
            scratch[0x1F] = ClassicHalfTimeMenu.Read(ram, rom, 0xB085 + y);
            scratch[0x20] = ClassicHalfTimeMenu.Read(ram, rom, 0xB086 + y);
            int n = (0x0B - a) & 0xFF;
            while (true)
            {
                n = (n - 1) & 0xFF;
                if (n >= 0x80) break;
                for (int i = 0; i < 2; i++)
                {
                    int v = (scratch[0x1E] << 16 | scratch[0x1F] << 8 | scratch[0x20]) >> 1;
                    scratch[0x1E] = (byte)(v >> 16); scratch[0x1F] = (byte)(v >> 8); scratch[0x20] = (byte)v;
                }
            }
            return scratch[0x20] & 3;
        }

        private static void Change(Span<byte> ram, ClassicPrgRom rom, int a, int player)
        {
            int field = Reaction(ram, rom, a, player);
            if (field == 0) return;
            Adjust(ram, rom, field == 3 ? NesRandom.Next(ram) & 7 : field);   // B043 / B048
        }

        // B077 (Y = player): a random change from 05:B07C[EE35 &amp; 7].
        internal static void RandomChange(Span<byte> ram, ClassicPrgRom rom, int player)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x1D] = (byte)player;
            Adjust(ram, rom, NesRandom.Next(ram) & 7);
        }

        // B048: level of player $1D += 05:B07C[y] (signed), clamped to 0..$0F.
        private static void Adjust(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            int delta = ClassicHalfTimeMenu.Bank05(rom, 0xB07C + y);
            if (delta == 0) return;
            scratch[0x1E] = (byte)delta;
            int p = scratch[0x1D];
            int a = ((cpu.Condition(p) & 0x0F) + delta) & 0xFF;
            if (a >= 0x80) a = 0;
            else if (a >= 0x10) a = 0x0F;
            scratch[0x1E] = (byte)a;
            cpu.Condition(p) = (byte)((cpu.Condition(p) & 0xF0) | a);
        }

        // B0A8: the condition marks of player $05D1 (three 3-tile buffers, vertical writes).
        private static void Conditions(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            int p = menu.Player;
            int lo = ((p << 3) & 0xFF) + ClassicHalfTimeMenu.Bank05(rom, 0xB155) + ((p >> 5) & 1);
            scratch[0x32] = (byte)lo;
            scratch[0x33] = (byte)(ClassicHalfTimeMenu.Bank05(rom, 0xB156) + (lo >> 8));
            int table = scratch[0x32] | scratch[0x33] << 8;
            int y = (cpu.Condition(p) >> 1) & 6;
            menu.Second.Tile(0) = ClassicHalfTimeMenu.Read(ram, rom, table + y);
            menu.First.Tile(0) = ClassicHalfTimeMenu.Read(ram, rom, table + y + 1);
            scratch[0x1C] = (byte)(cpu.Condition(p) & 0x0E);
            y = scratch[0x1C] * 3;
            menu.Second.Tile(1) = ClassicHalfTimeMenu.Bank05(rom, 0xB1B7 + y);
            menu.First.Tile(1) = ClassicHalfTimeMenu.Bank05(rom, 0xB1B8 + y);
            menu.Third.Tile(0) = ClassicHalfTimeMenu.Bank05(rom, 0xB1B9 + y);
            menu.Third.Tile(1) = ClassicHalfTimeMenu.Bank05(rom, 0xB1BA + y);
            menu.Third.Tile(2) = ClassicHalfTimeMenu.Bank05(rom, 0xB1BB + y);
            menu.Second.Tile(2) = ClassicHalfTimeMenu.Bank05(rom, 0xB1BC + y);
            menu.First.Tile(2) = 0x1F;
            menu.First.Length = menu.Second.Length = menu.Third.Length = 3;
            menu.First.Increment = menu.Second.Increment = menu.Third.Increment = 4;
            y = (p << 1) & 0xFF;
            int l = ClassicHalfTimeMenu.Read(ram, rom, 0xB1E7 + y), h = ClassicHalfTimeMenu.Read(ram, rom, 0xB1E8 + y);
            menu.Third.AddressLow = (byte)l;
            menu.Third.AddressHigh = (byte)h;
            menu.Second.AddressLow = (byte)(l + 1);
            menu.Second.AddressHigh = (byte)(h + ((l + 1) >> 8));
            menu.First.AddressLow = (byte)(l + 2);
            menu.First.AddressHigh = (byte)(h + ((l + 2) >> 8));
            if (menu.First.AddressHigh >= 0x80) throw new NotSupportedException("05:B14F waits forever on a negative $0693.");
        }
    }
}
