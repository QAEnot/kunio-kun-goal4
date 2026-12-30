using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Screen 2 ($58 = 2) through 07:C2DA = far $12 = 05:8055 (menu script, label from the source
    /// listing), literal port of the half-time menu: sub-screen 4 / $84 (handler 05:8FF9).
    /// <list type="number">
    /// <item>Entry ($59 = 4, 05:80DF + 901C): $4F = $80, camera 0, $05E6/$05C9/$05CE = 0,
    /// sprite limit $F0; screen 05:816E[$59] (07:E828), $4D |= 2 (EF54), fade-in (D04F); objects
    /// 0..$0C reset; $59 |= $80. Then cursor $05CA = $FF, $61/$62/$64 = 5, camera 0, the two
    /// figures (9102: face, banks, palettes, objects 1/3 from 05:9184 by the score), sprite banks
    /// $26/$27/$11 (EE9A), sound 2.</item>
    /// <item>Every step: menu tables $2C..$2F from 05:90CA[$05C9] (8205), then by $05C9: 0 waits
    /// for the fade-in (D073; $05C9 = 1 once $05B2 is negative); 1 reads the pad of the team
    /// $05CC (817E) and moves the cursor through 05:90D2 (81DD, sound $32), resets it to 2 on B
    /// (sound $34) or selects on A/Start (924D).</item>
    /// <item>Selection: 05:92BF[2·cursor + ($57 bit 7 clear)]: disabled ($C0 bits) → sound $34;
    /// otherwise sound $33, fade-out (D047) run to the end (D062); 0 returns to the match
    /// (07:C335 conditions, $05CC/$58/$59 = 0, 05:BB84 second-half setup, far $1F base
    /// parameters); $80 passes the menu to the other team once ($05CC = 1, $59 &amp;= $7F), else
    /// returns; other values open another menu screen ($59, $5B = 4; not ported).</item>
    /// <item>Display: cursor object 0 at 05:90EE[cursor]·8 (+$05CE, +7), blinking (828D), sprite
    /// list (EB8C), figures 1/3 animated by 05:91F4 scripts (end handler 91CC restarts), far $14.</item>
    /// </list>
    /// Every 07:EC8F dispatch leaves its handler address in $0C/$0D. The menu option meanings
    /// (continue, substitutions, formation…) are working hypotheses.
    /// </summary>
    public static class ClassicHalfTimeMenu
    {
        private static readonly ClassicAnimationScript.EndHandler AnimationEnd = EndFigureAnimation;

        private static void EndFigureAnimation(Span<byte> ram, int objectIndex, ClassicPrgRom rom) =>
            ClassicImage.From(ram).Slot(objectIndex).Movement &= 0x7F;

        /// <summary>True when <see cref="Step"/> covers the current menu sub-screen.</summary>
        public static bool Handles(ReadOnlySpan<byte> ram)
        {
            if (ClassicStartScreens.HandlesMenu(ram)) return true;
            int screen = new ClassicImageReader(ram).Subscreen & 0x7F;
            return screen == 4 || (screen >= 7 && screen <= 11) || screen == 13 || screen == 15;
        }

        /// <summary>far $12 = 05:8055. The far-call wrapper's RAM effects are applied by the caller first.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            Dispatch(ram, rom, 0x805A, cpu.Subscreen);                              // 8055 JSR EC8F
            if (ClassicStartScreens.HandlesMenu(ram)) { ClassicStartScreens.Menu(ram, rom); return; }   // E3.3.e.1.o
            if ((cpu.Subscreen & 0x7F) == 0x07) { ClassicMenuScreen7.Step(ram, rom); return; }   // 80AF -> 97F5
            if ((cpu.Subscreen & 0x7F) == 0x08) { ClassicMenuScreen8.Step(ram, rom); return; }   // 80B5 -> A0E0
            if ((cpu.Subscreen & 0x7F) == 0x09) { ClassicMenuScreen9.Step(ram, rom); return; }   // 80BB -> 8893
            if ((cpu.Subscreen & 0x7F) == 0x0A) { ClassicMenuScreen0A.Step(ram, rom); return; }  // 80C1 -> A281
            if ((cpu.Subscreen & 0x7F) == 0x0B) { ClassicMenuScreen0B.Step(ram, rom); return; }  // 80C7 -> A576
            if ((cpu.Subscreen & 0x7F) == 0x0F) { ClassicMenuScreen0F.Step(ram, rom); return; }  // 80D9 -> B47C
            if ((cpu.Subscreen & 0x7F) == 0x0D) { ClassicMenuScreen0D.Step(ram, rom); return; }  // 80CD -> A778
            if ((cpu.Subscreen & 0x7F) != 0x04)
                throw new NotSupportedException($"Menu sub-screen ${cpu.Subscreen:X2} of far $12 is not ported (only the half-time menu 4).");
            if (cpu.Subscreen < 0x80)
            {
                Enter(ram, rom);                                                // 80DF
                if ((cpu.Mode & 0x40) != 0)
                {
                    TeamTitle(ram, rom);                                        // 9004..9009: E828 screen $13, 92CD up to its wait
                    ClassicNmi.FlushWait(ram);                                  // 930D: waits for the NMI to take $0693 (modelled as the flush)
                }
                Figures(ram, rom);                                              // 901C
            }
            Tables(ram, rom);                                                   // 90C7 -> 8205
            Dispatch(ram, rom, 0x9018, menu.State);
            switch (menu.State)
            {
                case 0:
                    if (cpu.FadeFlags >= 0x80) menu.State++;
                    ClassicFade.Step(ram, rom);                                 // D073
                    break;
                case 1:
                    Input(ram, rom);
                    break;
                default:
                    throw new NotSupportedException($"Half-time menu state $05C9 = {menu.State:X2} is outside the 05:9018 table.");
            }
            Display(ram, rom);                                                  // 90A9
        }

        // 906E
        private static void Input(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor >= 0x80) menu.Cursor = 2;                             // 90FC
            Button(ram);                                                        // 817E
            Dispatch(ram, rom, 0x907E, menu.Code);
            switch (menu.Code)
            {
                case 0: case 2: break;
                case 1: case 3: Select(ram, rom); break;
                case 4:
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    menu.Cursor = 2;
                    break;
                default:
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    MoveCursor(ram, rom, 0);                                    // 81DD
                    break;
            }
        }

        // 817E: $05CD = 1 Start, 2 Select (pad 1), else for the pad of team $05CC: 3 A, 4 B, 8/7/6/5 right/left/down/up, 0.
        internal static void Button(Span<byte> ram)
        {
            var menu = new ClassicMenuState(ram);
            var cpu = ClassicImage.From(ram);
            int code;
            int system = cpu.PadPress(0) & 0x30;
            if (system != 0) code = (system & 0x10) != 0 ? 1 : 2;
            else
            {
                int press = cpu.PadPress(menu.Team);
                if (press >= 0x80) code = 3;
                else if ((press & 0x40) != 0) code = 4;
                else if ((press & 0x01) != 0) code = 8;
                else if ((press & 0x02) != 0) code = 7;
                else if ((press & 0x04) != 0) code = 6;
                else if ((press & 0x08) != 0) code = 5;
                else code = 0;
            }
            menu.Code = (byte)code;
        }

        // 81DD with X = object
        internal static void MoveCursor(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var menu = new ClassicMenuState(ram);
            var cpu = ClassicImage.From(ram);
            if (menu.Code < 0x05) return;
            cpu.Scratch[0x1C] = (byte)(menu.Code - 5);
            int c = menu.CursorAt((x & 1));
            int y = (((c << 2) & 0xFF) + cpu.Scratch[0x1C] + ((c >> 6) & 1)) & 0xFF;   // ASL / ASL / ADC: no CLC, carry = bit 6
            cpu.Scratch[0x1C] = Read(ram, rom, (cpu.Scratch[0x2E] | cpu.Scratch[0x2F] << 8) + y);
            if (cpu.Scratch[0x1C] >= 0x80)
                throw new NotSupportedException("05:81FF loops forever on a negative cursor target (the original hangs).");
            menu.CursorAt((x & 1)) = cpu.Scratch[0x1C];
        }

        // 924D
        private static void Select(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var cpu = ClassicImage.From(ram);
            menu.Player = cpu.Roster(menu.Team);
            int y = (menu.Cursor << 1) & 0xFF;
            if (cpu.Mode < 0x80) y++;
            int target = Bank05(rom, 0x92BF + y);
            if (target >= 0x80 && (target & 0x40) != 0)
            {
                ClassicSoundEffects.Request(ram, 0x34, rom);
                return;
            }
            cpu.Scratch[0x44] = (byte)y;
            ClassicSoundEffects.Request(ram, 0x33, rom);
            FadeOutToEnd(ram, rom);                                             // D047, D062 (one fade step per frame)
            target = Bank05(rom, 0x92BF + cpu.Scratch[0x44]);
            if (target == 0) { ReturnToMatch(ram, rom); return; }
            if (target >= 0x80)
            {
                if (menu.Team != 0) { ReturnToMatch(ram, rom); return; }
                menu.Team++;
                cpu.Subscreen &= 0x7F;
                return;
            }
            if (target == 0x09 && cpu.CupRound < 0x80) target = 0x0F;
            cpu.Subscreen = (byte)target;
            cpu.NextSubscreen = 0x04;
        }

        // 929B
        private static void ReturnToMatch(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var cpu = ClassicImage.From(ram);
            ClassicHalfTimeCondition.Run(ram, rom);                             // C08D -> C335
            menu.Team = 0;
            cpu.Screen = 0;
            cpu.Subscreen = 0;
            ClassicSecondHalfSetup.Run(ram, rom);                               // BB84
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1F);                     // 800F
            ClassicTeamStats.Run(ram, rom);
        }

        // 80DF
        internal static void Enter(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var cpu = ClassicImage.From(ram);
            cpu.InterruptFlags = 0x80;
            cpu.Camera.ScrollXLow = cpu.Camera.ScrollXHigh = cpu.Camera.ScrollYLow = cpu.Camera.ScrollYHigh = cpu.Camera.ProjectionXLow = cpu.Camera.ProjectionXHigh = cpu.Camera.ProjectionYLow = cpu.Camera.ProjectionYHigh = 0;
            cpu.FramesPerStep = menu.State = menu.CursorShift = 0;
            cpu.FixedHudLine = 0xF0;
            int screen = Bank05(rom, 0x816E + cpu.Subscreen);
            if (screen >= 0x80) return;
            ClassicScreenLoad.Load(ram, rom, (byte)screen);                     // C078 -> E828
            cpu.MaskShadow |= 0x02;                                                  // C072 -> EF54
            ClassicFade.StartIn(ram);                                           // C069 -> D04F
            for (int x = 0x0C; x >= 0; x--)
            {
                cpu.Slot(x).Movement = cpu.Slot(x).StateFlags = cpu.Slot(x).Facing = cpu.Slot(x).NewAngle = 0;
                cpu.Slot(x).VelocityXLow = cpu.Slot(x).VelocityXHigh = cpu.Slot(x).VelocityYLow = cpu.Slot(x).VelocityYHigh = cpu.Slot(x).VelocityZLow = cpu.Slot(x).VelocityZHigh = 0;
                cpu.Slot(x).XFraction = cpu.Slot(x).XLow = cpu.Slot(x).XHigh = 0;
                cpu.Slot(x).YFraction = cpu.Slot(x).YLow = cpu.Slot(x).YHigh = 0;
                cpu.Slot(x).ZFraction = cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0;
                cpu.Slot(x).GravityHigh = cpu.Slot(x).GravityLow = 0;
                cpu.Slot(x).QueuedAction = 0xFF;
            }
            cpu.Subscreen |= 0x80;
        }

        /// <summary>05:9004..9009 and 05:92CD up to the wait at 930D: screen $13 (07:E828), then the team
        /// name 05:9313[team type] as six tile pairs (AD91) for $204B/$206B.</summary>
        internal static void TeamTitle(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var cpu = ClassicImage.From(ram);
            ClassicScreenLoad.Load(ram, rom, 0x13);
            int y = (cpu.Team(menu.Team).Identity & 0x0F) << 1;
            cpu.Scratch[0x30] = Bank05(rom, 0x9313 + y);
            cpu.Scratch[0x31] = Bank05(rom, 0x9314 + y);
            cpu.Scratch[0x1C] = 0xFF; cpu.Scratch[0x1D] = 0xDA; cpu.Scratch[0x1E] = 0xDB;
            cpu.Scratch[0x1F] = cpu.AttributeCount = cpu.TileCount = 6;
            int source = cpu.Scratch[0x30] | cpu.Scratch[0x31] << 8, i = 0;                     // AD91
            do
            {
                int a = Read(ram, rom, source + i);
                byte upper;
                if (a >= 0x80 || a < 0x10) { cpu.Tile(i) = (byte)a; upper = cpu.Scratch[0x1C]; }
                else if (a < 0x50) { cpu.Tile(i) = (byte)(a | 0x80); upper = cpu.Scratch[0x1D]; }
                else { cpu.Tile(i) = (byte)(a + 0x50); upper = cpu.Scratch[0x1E]; }
                cpu.Attribute(i) = upper;
                i = (i + 1) & 0xFF;
            } while (i < cpu.Scratch[0x1F]);
            cpu.AttributeAddressLow = 0x4B; cpu.TileAddressLow = 0x6B;
            cpu.AttributeAddressHigh = cpu.TileAddressHigh = 0x20;
        }

        // 901C + 9102
        private static void Figures(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var cpu = ClassicImage.From(ram);
            menu.Cursor = 0xFF;
            cpu.Slot(0).SpriteSet = cpu.Slot(1).SpriteSet = cpu.Slot(3).SpriteSet = 5;
            cpu.Camera.ScrollXLow = cpu.Camera.ScrollXHigh = cpu.Camera.ScrollYLow = cpu.Camera.ScrollYHigh = cpu.Camera.ProjectionXLow = cpu.Camera.ProjectionXHigh = cpu.Camera.ProjectionYLow = cpu.Camera.ProjectionYHigh = 0;
            int team = menu.Team;
            int type = cpu.Team(team).Identity & 0x0F;
            cpu.Slot(1).Face = (byte)((type == 0 ? 0 : 0x0C) + cpu.Roster(team));
            int t = type << 1;
            cpu.SpriteBank(2) = Bank05(rom, 0xBDF6 + t);
            TeamRecord? record = TeamRecord.Current(team);                      // E7.n
            cpu.SpritePalette(2) = record?.Palette0 ?? Bank05(rom, 0xBDD6 + t);
            cpu.SpritePalette(3) = menu.Team == 0 ? cpu.SpritePalette(2) : record?.Palette1 ?? Bank05(rom, 0xBDD7 + t);
            cpu.SpritePalette(0) = cpu.SpritePalette(1) = 1;
            int y = 0;
            if (cpu.Team(0).Score != cpu.Team(1).Score) y = cpu.Team(0).Score < cpu.Team(1).Score ? 1 : 2;
            y <<= 2;
            if (menu.Team != 0) y += 2;
            for (int x = 0; x < 4; x += 2, y++)
            {
                cpu.Slot(1 + x).Movement = Bank05(rom, 0x9184 + y);
                cpu.Slot(1 + x).XLow = Bank05(rom, 0x9190 + x);
                cpu.Slot(1 + x).YLow = Bank05(rom, 0x9191 + x);
                cpu.Slot(1 + x).XHigh = cpu.Slot(1 + x).YHigh = cpu.Slot(1 + x).ZLow = cpu.Slot(1 + x).ZHigh = 0;
            }
            cpu.SpriteBank(0) = 0x26;
            cpu.SpriteBank(1) = 0x27;
            cpu.SpriteBank(3) = 0x11;
            ClassicNmi.SpriteBanks(ram);                                        // C01B -> EE9A
            ClassicSoundEffects.Request(ram, 0x02, rom);
        }

        // 8205 called from 90C7: $30/$31 = 05:90CA, $2C..$2F = 4 bytes at [$05C9 · 4].
        private static void Tables(Span<byte> ram, ClassicPrgRom rom) => Tables(ram, rom, 0x90CA);

        /// <summary>05:8205 called by a JSR whose return address + 1 is <paramref name="table"/> (it pops
        /// that address, so the RTS returns to the caller's caller): $30/$31 = table, $2C..$2F = the
        /// four bytes at table + $05C9 · 4.</summary>
        internal static void Tables(Span<byte> ram, ClassicPrgRom rom, int table)
        {
            var menu = new ClassicMenuState(ram);
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x30] = (byte)table;
            cpu.Scratch[0x31] = (byte)(table >> 8);
            int y = (menu.State << 2) & 0xFF;
            for (int i = 0; i < 4; i++) cpu.Scratch[0x2C + i] = Read(ram, rom, table + ((y + i) & 0xFF));
        }

        /// <summary>07:D047 then 07:D062: fade out, one fade step per frame until $05B2 bit 7.</summary>
        internal static void FadeOutToEnd(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicFade.StartOut(ram);
            do { ClassicFade.Step(ram, rom); ClassicNmi.Frame(ram); } while (cpu.FadeFlags < 0x80);
        }

        // 90A9
        private static void Display(Span<byte> ram, ClassicPrgRom rom)
        {
            Cursor(ram, rom, 0);                                                // 822A
            Blink(ram, 0, 0);                                                   // 828D
            ClassicSpriteOrder.Append(ram, 0, rom);                             // EB8C
            for (int x = 1; x < 4; x += 2)
            {
                Figure(ram, rom, x);                                            // 9194
                ClassicSpriteOrder.Append(ram, x, rom);
            }
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8014
            ClassicSpriteVisibility.Update(ram);
        }

        // 822A
        internal static void Cursor(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var menu = new ClassicMenuState(ram);
            var cpu = ClassicImage.From(ram);
            int y = (menu.CursorAt((x & 1)) << 1) & 0xFF;
            int table = cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8;
            int px = Read(ram, rom, table + y);
            cpu.Slot(x).XLow = (byte)px;                                          // STA $0314,X before the second read:
            int py = Read(ram, rom, table + ((y + 1) & 0xFF));                  // a RAM table (menu $0D state 8) may point at it
            if (py >= 0x20) py -= 2;
            px <<= 3;
            py <<= 3;
            px += menu.CursorShift & 0x0F;
            py += 7;
            cpu.Slot(x).XLow = (byte)px;
            cpu.Slot(x).XHigh = (byte)(px >> 8);
            cpu.Slot(x).YLow = (byte)py;
            cpu.Slot(x).YHigh = (byte)(py >> 8);
            cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0;
        }

        // 828D
        internal static void Blink(Span<byte> ram, int x, byte animation)
        {
            var menu = new ClassicMenuState(ram);
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = animation;
            bool hidden = (menu.CursorAt((x & 1)) & 0x40) != 0 || (cpu.Frame & 0x03) == 0;
            cpu.Slot(x).Animation = hidden ? (byte)0x7F : (byte)(animation | 0x80);
        }

        // 9194
        internal static void Figure(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var cpu = ClassicImage.From(ram);
            Dispatch(ram, rom, 0x919A, cpu.Slot(x).Movement);
            if ((cpu.Slot(x).Movement & 0x7F) == 0) return;
            if (cpu.Slot(x).Movement < 0x80)
            {
                cpu.Slot(x).Movement |= 0x80;                                      // 91BB
                cpu.Slot(x).AnimationTimer = cpu.Slot(x).AnimationFrame = cpu.Slot(x).AnimationDirection = 0;
            }
            cpu.Scratch[0x30] = Bank05(rom, 0x91F0);                                    // 91D5
            cpu.Scratch[0x31] = Bank05(rom, 0x91F1);
            cpu.Scratch[0x32] = Bank05(rom, 0x91F2);
            cpu.Scratch[0x33] = Bank05(rom, 0x91F3);
            ClassicAnimationScript.Run(ram, x, cpu.Slot(x).Movement, rom, 5, AnimationEnd);
        }

        /// <summary>07:EC8F with the table at <paramref name="table"/>: the handler address stays in $0C/$0D.</summary>
        internal static void Dispatch(Span<byte> ram, ClassicPrgRom rom, int table, int index)
        {
            var cpu = ClassicImage.From(ram);
            int y = (index << 1) & 0xFF;
            cpu.Scratch[0x0C] = Read(ram, rom, table + y);
            cpu.Scratch[0x0D] = Read(ram, rom, table + y + 1);
        }

        internal static byte Read(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicCpuSpace.Read(ram, rom, address & 0xFFFF, 5);

        internal static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
