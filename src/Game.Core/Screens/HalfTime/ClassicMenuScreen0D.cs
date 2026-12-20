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
        private const int Cursor = 0x5CA, State = 0x5C9, Code = 0x5CD, Player = 0x5D1;

        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0x59] < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                int x = Setup(ram, rom);                                        // A7A4 (leaves X from EFAD)
                Reset(ram, rom, x);                                             // AC87
            }
            ClassicHalfTimeMenu.Tables(ram, rom, 0xABF1);                       // ABEE -> 8205
            int state = ram[State];
            if (state > 10)
                throw new NotSupportedException($"Menu $0D state $05C9 = {state:X2} is outside the 05:A78E table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xA78E, state);
            Next next;
            switch (state)
            {
                case 0:                                                         // A84E
                    if (ram[0x5B2] >= 0x80) { ram[State]++; ClassicSoundEffects.Request(ram, 0x02, rom); }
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
            if (ram[Cursor] >= 0x80) Reset(ram, rom, 0);
            int code = Choice(ram, rom, 0xA874);
            switch (code)
            {
                case 1: Leave(ram, rom); break;                                 // A880
                case 3:                                                         // A88B
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    if (ram[Cursor] == 4) { Exit(ram, rom); break; }
                    ClassicMenuScreen7.Mark(ram, rom, 0, 0);                    // 82B0
                    Window(ram, rom, (ram[Cursor] << 3) & 0xFF);                // ACBD
                    ram[State] = (byte)(ram[Cursor] + 2);
                    ram[Cursor] = 0xFF;
                    break;
                case 4: ClassicSoundEffects.Request(ram, 0x34, rom); ram[Cursor] = 4; break;   // A8B0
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
            if (ram[Cursor] >= 0x80)
            {
                ram[Cursor] = ram[Player];                                      // AE29
                ShowPlayer(ram, rom);                                           // AD19
            }
            int code = Choice(ram, rom, table);
            switch (code)
            {
                case 1: Leave(ram, rom); return Next.Main;                      // A880
                case 3:
                    if (state == 2)                                             // A90F
                    {
                        RandomChange(ram, rom, ram[Player]);                    // B077
                        Conditions(ram, rom);                                   // B0A8
                        Name(ram, rom, ram[0x532]);                             // B233
                        ram[0x606] = Question(rom, ram[0x300]);
                        ram[State] = 7;
                        Accept(ram, rom);                                       // A92F
                    }
                    else if (state == 3)                                        // A9BD
                    {
                        ClassicSoundEffects.Request(ram, 0x33, rom);
                        ram[State] = 6;
                        ram[Cursor] = 0xFF;
                    }
                    else                                                        // AA7D
                    {
                        ClassicSoundEffects.Request(ram, 0x33, rom);
                        ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);
                        ram[0x59] = 0x0A;
                        ram[0x5B] = 0x0D;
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
            if (ram[Cursor] >= 0x80) { ram[0x5D2] = 0; ram[Cursor] = 0; }
            if ((ram[Cursor] & 0x40) != 0)                                      // A9F8
            {
                if (ram[0x5D2] == 0)
                {
                    ClassicSoundEffects.Request(ram, ClassicHalfTimeMenu.Bank05(rom, 0xAA33 + (ram[Cursor] & 0x0F)), rom);
                    ram[0x5D2] = 0x18;
                    ram[Cursor]++;
                }
                ram[0x5D2]--;
                if (ram[Cursor] >= 0x45)
                {
                    Name(ram, rom, ram[0x532]);
                    ram[0x606] = 0x27;
                    ram[State] = 9;
                    ram[Cursor] = 0xFF;
                }
                return Next.Main;
            }
            int code = Choice(ram, rom, 0xA9EC);
            switch (code)
            {
                case 1: Leave(ram, rom); break;
                case 3:                                                         // AA38
                    ram[0x5D0] = ram[Cursor];
                    ClassicMenuScreen7.Mark(ram, rom, 0, 0);
                    ram[Cursor] = 0x40;
                    Call(ram, rom, ram[0x5D0]);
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
            if (ram[Cursor] >= 0x80)
            {
                ram[Cursor] = ram[0x5E1];
                ItemName(ram, rom);                                             // AD53
            }
            ClassicHalfTimeMenu.Button(ram);                                    // 817E (no clamp)
            int code = ram[Code];
            if (code > 8) throw new NotSupportedException($"Menu $0D button code {code} is outside the 05:AAA9 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xAAA9, code);
            int a;
            switch (code)
            {
                case 1: Leave(ram, rom); return Next.Main;
                case 3:                                                         // AABB
                    ram[0x20] = 1;
                    if (ram[Cursor] >= 4)
                    {
                        Change(ram, rom, ram[Cursor] - 4, ram[Player]);
                        Conditions(ram, rom);
                    }
                    Apply(ram, rom);                                            // AF5F
                    ram[State] = 8;
                    Accept(ram, rom);
                    return Next.List;
                case 4:                                                         // AADC
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    ram[State] = 3;
                    ram[Cursor] = 0xFF;
                    return Next.List;
                case 5: case 7:                                                 // AB09
                    a = (ram[Cursor] - 1) & 0xFF;
                    if (a >= 0x80 || a < ram[0x5E1]) a = 0x0B;
                    break;
                case 6: case 8:                                                 // AAEE
                    a = (ram[Cursor] + 1) & 0xFF;
                    if (a >= 0x0C) a = ram[0x5E1];
                    break;
                default: return Next.List;
            }
            ram[Cursor] = (byte)a;                                              // AAFB
            ItemName(ram, rom);
            ClassicSoundEffects.Request(ram, 0x32, rom);
            return Next.List;
        }

        // AB42
        private static Next Page7(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[Cursor] >= 0x80) return Start(ram, rom);
            if (ram[Cursor] != 0) return Continue(ram, rom);
            if (ram[0x605] >= 0x80) return Write(ram, rom);
            Name(ram, rom, ram[Player]);
            ram[0x606] = Reply(rom, ram[Player], ram[0x5D5 + ram[Player]], ram[0x300]);
            ram[0x604] = 0x80;
            ram[Cursor]++;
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
        private static Next Page8(Span<byte> ram, ClassicPrgRom rom) =>
            ram[Cursor] >= 0x80 ? Start(ram, rom) : Continue(ram, rom);

        // AB90
        private static Next Page9(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[Cursor] >= 0x80) return Start(ram, rom);
            if (ram[0x605] < 0x80)                                              // ABB5
            {
                ClassicSoundEffects.Request(ram, 0x4D, rom);
                Result(ram, rom);                                               // AFBD
                ram[State] = 0x0A;
                ram[Cursor] = 0xFF;
                return Write(ram, rom);
            }
            if ((ram[0x605] & 0x20) == 0 || (ram[0x300] & 0x7F) != 0) return Write(ram, rom);
            ram[Cursor] ^= 1;
            ClassicSoundEffects.Request(ram, 0x4B, rom);
            return Write(ram, rom);
        }

        // ABCA
        private static Next Page10(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[Cursor] >= 0x80) return Start(ram, rom);
            if (ram[0x605] >= 0x80) return Write(ram, rom);
            if (ram[0x5D0] != 2 || ram[0x606] >= 0x32) return Back(ram, rom, 0x33);
            ram[0x606]++;
            return Start(ram, rom);
        }

        // AB28: $05CA := 0, start the text writer.
        private static Next Start(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[Cursor] = 0;
            ram[0x604] = 0x80;
            return Write(ram, rom);
        }

        // AB20
        private static Next Continue(Span<byte> ram, ClassicPrgRom rom) =>
            ram[0x605] >= 0x80 ? Write(ram, rom) : Back(ram, rom, 0x33);

        // AB32: text writer step, then the list display for states below 9, the main display otherwise.
        private static Next Write(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicTextWriter.Run(ram, rom);                                    // C071 -> C317
            return ram[State] >= 9 ? Next.Main : Next.List;
        }

        // A940 (sound $33) / A964 (sound $34): close the window (AE30) and back to the main menu.
        private static Next Back(Span<byte> ram, ClassicPrgRom rom, byte sound)
        {
            ClassicSoundEffects.Request(ram, sound, rom);
            Window(ram, rom, 0x20);                                             // AE30 -> ACC0 with A = 4
            ram[Cursor] = ClassicHalfTimeMenu.Bank05(rom, 0xA959 + ram[State]);  // A948
            ram[State] = 1;
            return Next.Main;
        }

        // A92F
        private static void Accept(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[Cursor] = 0xFF;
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
            ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);
            ram[0x59] = 4;
        }

        private static int Choice(Span<byte> ram, ClassicPrgRom rom, int table)
        {
            ClassicHalfTimeMenu.Button(ram);                                    // 817E
            int code = ram[Code] < 5 ? ram[Code] : 5;                           // 81D3
            ClassicHalfTimeMenu.Dispatch(ram, rom, table, code);
            return code;
        }

        // A8C5 (animation = 0) and A8D9
        private static void Display(Span<byte> ram, ClassicPrgRom rom, byte animation)
        {
            ram[0x75] = 0x16;
            ram[0x76] = 0x7F;
            Objects(ram, rom, animation);
        }

        // A97C
        private static void ListDisplay(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x55E] = ram[Player];                                           // AE22
            ram[0x75] = 0x16;
            ram[0x76] = 0x96;
            ram[0x5CE] = 4;
            Objects(ram, rom, 1);
        }

        private static void Objects(Span<byte> ram, ClassicPrgRom rom, byte animation)
        {
            ClassicHalfTimeMenu.Cursor(ram, rom, 0);                            // 822A
            ClassicHalfTimeMenu.Blink(ram, 0, animation);                       // 828D
            int x = ram[State] == 6 ? 1 : 0;                                    // A8D9
            for (; x < 3; x++) ClassicSpriteOrder.Append(ram, x, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8014
            ClassicSpriteVisibility.Update(ram);
        }

        // A7A4. Returns X as left by the last EFAD (the length of its second buffer).
        private static int Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x1C] = (byte)(ram[0x558] >> 2);
            ram[0x5E1] = (byte)FirstItem(ram[0x558]);
            ram[0x61] = 5;
            ram[0x5AE] = ram[0x5AF] = ram[0x5B0] = ram[0x5B1] = 1;
            ram[0x55D] = ram[0x532];
            ram[0x5B8] = 0x26; ram[0x5B9] = 0x27; ram[0x5BB] = 0x11;
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            for (int x = 0; x < 2; x++)
            {
                ram[0x315 + x] = ClassicHalfTimeMenu.Bank05(rom, 0xA84A + x * 2);
                ram[0x34E + x] = ClassicHalfTimeMenu.Bank05(rom, 0xA84B + x * 2);
                ram[0x62 + x] = 5;
            }
            byte saved = ram[Player];
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // C011 -> ECA9: ECBA..ECBC (E4.11)
            ram[0x4C] &= 0x7F;                                                  // C011 -> ECA9
            ram[0x4C] &= 0x7F;                                                  // C017 -> EE71
            ram[0x4D] &= 0xE7;                                                  // C01D -> ECC1
            for (int y = 0; y < 0x0C; y++)
            {
                ram[Player] = (byte)y;
                Conditions(ram, rom);                                           // B0A8
                ClassicVramFlush.Run(ram);                                      // C06B -> EFAD
            }
            ram[Cursor] = ram[0x532];
            ShowPlayer(ram, rom);                                               // AD19
            ram[0x694] = (byte)(ram[0x694] - 0x0C);
            ram[0x6B7] = (byte)(ram[0x6B7] - 0x0C);
            // X after EFAD = the length of the last buffer it copied
            int left = ram[0x6D9] < 0x80 ? ram[0x6DB] : ram[0x6B6] < 0x80 ? ram[0x6B8] : ram[0x693] < 0x80 ? ram[0x695] : -1;
            ClassicVramFlush.Run(ram);
            if (left < 0) throw new NotSupportedException("05:A837: X after EFAD with both buffers empty is not modelled.");
            ram[0x4D] |= 0x18;                                                  // C01A -> ECCB
            ram[0x4C] |= 0x80;                                                  // C014 -> EE65
            ram[Player] = saved;
            ram[Cursor] = 0xFF;
            return left;
        }

        // AC87 with X
        private static void Reset(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            ram[0x5CE] = 0;
            if ((ram[Cursor] & 0x20) != 0) { ram[Cursor] = 4; return; }
            ram[Cursor] &= 0x3F;
            ClassicMenuScreen7.Mark(ram, rom, 2, x);                            // 82EF
        }

        // ACBD with A · 8 = first row: seven 16-byte rows of 05:AE35 + 05:AE37[row] to $222E + 32·i,
        // each handed to the NMI ($06B6 buffer; the loop waits until the NMI took it).
        private static void Window(Span<byte> ram, ClassicPrgRom rom, int row)
        {
            ram[0x26] = (byte)row;
            ram[0x32] = 0x22; ram[0x33] = 0x2E;
            for (int x = 0; ; x++)
            {
                int lo = ClassicHalfTimeMenu.Bank05(rom, 0xAE35) + ClassicHalfTimeMenu.Read(ram, rom, 0xAE37 + ram[0x26]);
                ram[0x34] = (byte)lo;
                ram[0x35] = (byte)(ClassicHalfTimeMenu.Bank05(rom, 0xAE36) + (lo >> 8));
                int source = ram[0x34] | ram[0x35] << 8;
                for (int y = 0; y < 0x10; y++) ram[0x6B9 + y] = ClassicHalfTimeMenu.Read(ram, rom, source + y);
                ram[0x6B8] = 0x10;
                ram[0x6B7] = ram[0x33];
                ram[0x6B6] = ram[0x32];
                ClassicNmi.FlushWait(ram);                                      // ACFC: wait for the NMI's buffer flush
                if (x + 1 >= 7) return;
                int v = ram[0x33] + 0x20;
                ram[0x33] = (byte)v;
                ram[0x32] = (byte)(ram[0x32] + (v >> 8));
                ram[0x26]++;
            }
        }

        // AD19: the player name ($05D1 := $05CA) in the $0693/$06B6 buffers at $22AF/$22CF.
        private static void ShowPlayer(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[Player] = ram[Cursor];
            NameWord(ram, rom, ram[Cursor]);                                    // B1FF
            ram[0x1C] = 0x59; ram[0x1D] = 0x5A; ram[0x1E] = 0x5B; ram[0x1F] = 5;
            Tiles(ram, rom);                                                    // AD91
            ram[0x695] = ram[0x6B8] = ram[0x1F];
            ram[0x694] = 0xAF; ram[0x6B7] = 0xCF;
            ram[0x693] = ram[0x6B6] = 0x22;
        }

        // AD53: item $05CA name (05:ADC0) at $2275/$2295, first tile minus $05E1.
        private static void ItemName(Span<byte> ram, ClassicPrgRom rom)
        {
            ItemWord(ram, rom, ram[Cursor]);                                    // B222
            ram[0x1C] = 2; ram[0x1D] = 0xDA; ram[0x1E] = 0xDB; ram[0x1F] = 8;
            Tiles(ram, rom);
            ram[0x6B9] = (byte)(ram[0x6B9] - ram[0x5E1]);
            ram[0x695] = ram[0x6B8] = ram[0x1F];
            ram[0x694] = 0x75; ram[0x6B7] = 0x95;
            ram[0x693] = ram[0x6B6] = 0x22;
        }

        // B1FF: $30/$31 = word($C000) + player · 5 (ASL carry included).
        private static void NameWord(Span<byte> ram, ClassicPrgRom rom, int p)
        {
            ram[0x1C] = (byte)(((p << 2) & 0xFF) + p + ((p >> 6) & 1));
            ram[0x32] = ClassicHalfTimeMenu.Read(ram, rom, 0xC000);
            ram[0x33] = ClassicHalfTimeMenu.Read(ram, rom, 0xC001);
            int table = ram[0x32] | ram[0x33] << 8;
            int lo = ram[0x1C] + ClassicHalfTimeMenu.Read(ram, rom, table);
            ram[0x30] = (byte)lo;
            ram[0x31] = (byte)(ClassicHalfTimeMenu.Read(ram, rom, table + 1) + (lo >> 8));
        }

        // B222: $30/$31 = word(05:ADC0) + A · 8.
        private static void ItemWord(Span<byte> ram, ClassicPrgRom rom, int a)
        {
            int lo = ((a << 3) & 0xFF) + ClassicHalfTimeMenu.Bank05(rom, 0xADC0);
            ram[0x30] = (byte)lo;
            ram[0x31] = (byte)(ClassicHalfTimeMenu.Bank05(rom, 0xADC1) + (lo >> 8));
        }

        // AD91
        private static void Tiles(Span<byte> ram, ClassicPrgRom rom)
        {
            int source = ram[0x30] | ram[0x31] << 8, y = 0;
            do
            {
                int a = ClassicHalfTimeMenu.Read(ram, rom, source + y);
                byte upper;
                if (a >= 0x80 || a < 0x10) { ram[0x6B9 + y] = (byte)a; upper = ram[0x1C]; }
                else if (a < 0x50) { ram[0x6B9 + y] = (byte)(a | 0x80); upper = ram[0x1D]; }
                else { ram[0x6B9 + y] = (byte)(a + 0x50); upper = ram[0x1E]; }
                ram[0x696 + y] = upper;
                y = (y + 1) & 0xFF;
            } while (y < ram[0x1F]);
        }

        // B233: the name of player A into the text buffer $0611.. (≤ 5 bytes, then $F8).
        private static void Name(Span<byte> ram, ClassicPrgRom rom, int a)
        {
            NameWord(ram, rom, a);
            Copy(ram, rom, 0, 5, 0x611);
        }

        // B24C: the name of item A into $0617.. (from index 1, ≤ 8 bytes, then $F8).
        private static void ItemText(Span<byte> ram, ClassicPrgRom rom, int a)
        {
            ItemWord(ram, rom, a);
            Copy(ram, rom, 1, 8, 0x616);
        }

        private static void Copy(Span<byte> ram, ClassicPrgRom rom, int y, int end, int target)
        {
            int source = ram[0x30] | ram[0x31] << 8;
            while (true)
            {
                byte b = ClassicHalfTimeMenu.Read(ram, rom, source + y);
                ram[target + y] = b;
                if (b == 0xFF || ++y >= end) break;
            }
            ram[target + y] = 0xF8;
        }

        // AF5F: texts for the chosen item, text $24 + ($20 &amp; 3), and the item's flag in $05D5,player.
        private static void Apply(Span<byte> ram, ClassicPrgRom rom)
        {
            Name(ram, rom, ram[Player]);
            ItemText(ram, rom, ram[Cursor]);
            ram[0x606] = (byte)((ram[0x20] & 3) + 0x24);
            int item = ram[Cursor];
            if (item >= 5) return;
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xAF7F, item);
            Equip(ram, ram[Player], item);
        }

        internal static void Give(Span<byte> ram, ClassicPrgRom rom, int player, int item)
        {
            if (item >= 4) Change(ram, rom, item - 4, player);
            if (item < 5) Equip(ram, player, item);
        }

        private static void Equip(Span<byte> ram, int y, int item)
        {
            byte c = ram[0x5D5 + y];
            switch (item)
            {
                case 0: c |= 0x80; break;
                case 3: c |= 0x40; break;
                default:
                    ram[0x1C] = (byte)(item == 1 ? 0x10 : item == 2 ? 0x20 : 0x30);
                    c = (byte)((c & 0xCF) | ram[0x1C]);
                    break;
            }
            ram[0x5D5 + y] = c;
        }

        // AFBD: result text by $05D0.
        private static void Result(Span<byte> ram, ClassicPrgRom rom)
        {
            int kind = ram[0x5D0];
            if (kind > 3) throw new NotSupportedException($"05:AFC0 entry {kind} is outside its table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xAFC3, kind);
            switch (kind)
            {
                case 0: ram[0x606] = (byte)((ram[0x300] & 3) + 0x28); break;
                case 1:
                    Number(ram, rom, ram[0x558] <= 0x10 ? 0x10 - ram[0x558] : 0, 0);   // B26A
                    Number(ram, rom, ram[0x555] <= 0x46 ? 0x46 - ram[0x555] : 0, 2);   // B265
                    ram[0x606] = 0x33;
                    break;
                case 2: ram[0x606] = (byte)(0x2C + ram[0x5E1]); break;
                default: ram[0x606] = (byte)((ram[0x300] & 1) + 0x34); break;
            }
        }

        // B26C: three decimal digits of A into the text at 05:B2AE[y] (leading zeros as 0, else | $80), then $F8.
        private static void Number(Span<byte> ram, ClassicPrgRom rom, int value, int y)
        {
            ram[0x1C] = (byte)value;
            ram[0x34] = ClassicHalfTimeMenu.Bank05(rom, 0xB2AE + y);
            ram[0x35] = ClassicHalfTimeMenu.Bank05(rom, 0xB2AF + y);
            ram[0x30] = (byte)value;                                            // 8A11
            ram[0x31] = ram[0x32] = 0;
            while (ram[0x30] >= 10)
            {
                ram[0x30] -= 10;
                if (++ram[0x31] == 10) { ram[0x31] = 0; ram[0x32]++; }
            }
            ram[0x1E] = (byte)(ram[0x30] | 0x80);
            ram[0x1D] = ram[0x31];
            ram[0x1C] = ram[0x32];
            ram[0x21] = 0;
            int target = ram[0x34] | ram[0x35] << 8;
            for (int i = 0; i < 3; i++)
            {
                int a = ram[0x1C + i];
                if (a != 0) { ram[0x21]--; a |= 0x80; }
                else if (ram[0x21] >= 0x80) a |= 0x80;
                Store(ram, target + i, (byte)a);
            }
            Store(ram, target + 3, 0xF8);
        }

        private static void Store(Span<byte> ram, int address, byte value)
        {
            address &= 0xFFFF;
            if (address >= 0x2000) throw new NotSupportedException($"05:B2A2 writes ${address:X4} outside RAM.");
            ram[address & 0x7FF] = value;
        }

        // B009 (A = level slot, Y = player): a random level change of player Y from the 2-bit field
        // of 05:B084[Y·3] selected by A.
        internal static int Reaction(Span<byte> ram, ClassicPrgRom rom, int a, int player)
        {
            ram[0x1C] = (byte)a;
            ram[0x1D] = (byte)player;
            int y = (((player << 1) & 0xFF) + player + ((player >> 7) & 1)) & 0xFF;
            ram[0x1E] = ClassicHalfTimeMenu.Read(ram, rom, 0xB084 + y);
            ram[0x1F] = ClassicHalfTimeMenu.Read(ram, rom, 0xB085 + y);
            ram[0x20] = ClassicHalfTimeMenu.Read(ram, rom, 0xB086 + y);
            int n = (0x0B - a) & 0xFF;
            while (true)
            {
                n = (n - 1) & 0xFF;
                if (n >= 0x80) break;
                for (int i = 0; i < 2; i++)
                {
                    int v = (ram[0x1E] << 16 | ram[0x1F] << 8 | ram[0x20]) >> 1;
                    ram[0x1E] = (byte)(v >> 16); ram[0x1F] = (byte)(v >> 8); ram[0x20] = (byte)v;
                }
            }
            return ram[0x20] & 3;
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
            ram[0x1D] = (byte)player;
            Adjust(ram, rom, NesRandom.Next(ram) & 7);
        }

        // B048: level of player $1D += 05:B07C[y] (signed), clamped to 0..$0F.
        private static void Adjust(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            int delta = ClassicHalfTimeMenu.Bank05(rom, 0xB07C + y);
            if (delta == 0) return;
            ram[0x1E] = (byte)delta;
            int p = ram[0x1D];
            int a = ((ram[0x5D5 + p] & 0x0F) + delta) & 0xFF;
            if (a >= 0x80) a = 0;
            else if (a >= 0x10) a = 0x0F;
            ram[0x1E] = (byte)a;
            ram[0x5D5 + p] = (byte)((ram[0x5D5 + p] & 0xF0) | a);
        }

        // B0A8: the condition marks of player $05D1 (three 3-tile buffers, vertical writes).
        private static void Conditions(Span<byte> ram, ClassicPrgRom rom)
        {
            int p = ram[Player];
            int lo = ((p << 3) & 0xFF) + ClassicHalfTimeMenu.Bank05(rom, 0xB155) + ((p >> 5) & 1);
            ram[0x32] = (byte)lo;
            ram[0x33] = (byte)(ClassicHalfTimeMenu.Bank05(rom, 0xB156) + (lo >> 8));
            int table = ram[0x32] | ram[0x33] << 8;
            int y = (ram[0x5D5 + p] >> 1) & 6;
            ram[0x6B9] = ClassicHalfTimeMenu.Read(ram, rom, table + y);
            ram[0x696] = ClassicHalfTimeMenu.Read(ram, rom, table + y + 1);
            ram[0x1C] = (byte)(ram[0x5D5 + p] & 0x0E);
            y = ram[0x1C] * 3;
            ram[0x6BA] = ClassicHalfTimeMenu.Bank05(rom, 0xB1B7 + y);
            ram[0x697] = ClassicHalfTimeMenu.Bank05(rom, 0xB1B8 + y);
            ram[0x6DC] = ClassicHalfTimeMenu.Bank05(rom, 0xB1B9 + y);
            ram[0x6DD] = ClassicHalfTimeMenu.Bank05(rom, 0xB1BA + y);
            ram[0x6DE] = ClassicHalfTimeMenu.Bank05(rom, 0xB1BB + y);
            ram[0x6BB] = ClassicHalfTimeMenu.Bank05(rom, 0xB1BC + y);
            ram[0x698] = 0x1F;
            ram[0x695] = ram[0x6B8] = ram[0x6DB] = 3;
            ram[0x690] = ram[0x691] = ram[0x692] = 4;
            y = (p << 1) & 0xFF;
            int l = ClassicHalfTimeMenu.Read(ram, rom, 0xB1E7 + y), h = ClassicHalfTimeMenu.Read(ram, rom, 0xB1E8 + y);
            ram[0x6DA] = (byte)l;
            ram[0x6D9] = (byte)h;
            ram[0x6B7] = (byte)(l + 1);
            ram[0x6B6] = (byte)(h + ((l + 1) >> 8));
            ram[0x694] = (byte)(l + 2);
            ram[0x693] = (byte)(h + ((l + 2) >> 8));
            if (ram[0x693] >= 0x80) throw new NotSupportedException("05:B14F waits forever on a negative $0693.");
        }
    }
}
