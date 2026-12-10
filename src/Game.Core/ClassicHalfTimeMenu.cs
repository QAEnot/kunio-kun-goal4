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

        private const int Movement = 0x459;

        private static void EndFigureAnimation(Span<byte> ram, int objectIndex, ClassicPrgRom rom) =>
            ram[Movement + objectIndex] &= 0x7F;

        /// <summary>True when <see cref="Step"/> covers the current menu sub-screen.</summary>
        public static bool Handles(ReadOnlySpan<byte> ram) =>
            ClassicStartScreens.HandlesMenu(ram) || (ram[0x59] & 0x7F) == 0x04 ||
            (ram[0x59] & 0x7F) == 0x07 || (ram[0x59] & 0x7F) == 0x08 || (ram[0x59] & 0x7F) == 0x09 || (ram[0x59] & 0x7F) == 0x0A || (ram[0x59] & 0x7F) == 0x0B || (ram[0x59] & 0x7F) == 0x0F || (ram[0x59] & 0x7F) == 0x0D;

        /// <summary>far $12 = 05:8055. The far-call wrapper's RAM effects are applied by the caller first.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            Dispatch(ram, rom, 0x805A, ram[0x59]);                              // 8055 JSR EC8F
            if (ClassicStartScreens.HandlesMenu(ram)) { ClassicStartScreens.Menu(ram, rom); return; }   // E3.3.e.1.o
            if ((ram[0x59] & 0x7F) == 0x07) { ClassicMenuScreen7.Step(ram, rom); return; }   // 80AF -> 97F5
            if ((ram[0x59] & 0x7F) == 0x08) { ClassicMenuScreen8.Step(ram, rom); return; }   // 80B5 -> A0E0
            if ((ram[0x59] & 0x7F) == 0x09) { ClassicMenuScreen9.Step(ram, rom); return; }   // 80BB -> 8893
            if ((ram[0x59] & 0x7F) == 0x0A) { ClassicMenuScreen0A.Step(ram, rom); return; }  // 80C1 -> A281
            if ((ram[0x59] & 0x7F) == 0x0B) { ClassicMenuScreen0B.Step(ram, rom); return; }  // 80C7 -> A576
            if ((ram[0x59] & 0x7F) == 0x0F) { ClassicMenuScreen0F.Step(ram, rom); return; }  // 80D9 -> B47C
            if ((ram[0x59] & 0x7F) == 0x0D) { ClassicMenuScreen0D.Step(ram, rom); return; }  // 80CD -> A778
            if ((ram[0x59] & 0x7F) != 0x04)
                throw new NotSupportedException($"Menu sub-screen ${ram[0x59]:X2} of far $12 is not ported (only the half-time menu 4).");
            if (ram[0x59] < 0x80)
            {
                Enter(ram, rom);                                                // 80DF
                if ((ram[0x57] & 0x40) != 0)
                {
                    TeamTitle(ram, rom);                                        // 9004..9009: E828 screen $13, 92CD up to its wait
                    ClassicNmi.FlushWait(ram);                                  // 930D: waits for the NMI to take $0693 (modelled as the flush)
                }
                Figures(ram, rom);                                              // 901C
            }
            Tables(ram, rom);                                                   // 90C7 -> 8205
            Dispatch(ram, rom, 0x9018, ram[0x5C9]);
            switch (ram[0x5C9])
            {
                case 0:
                    if (ram[0x5B2] >= 0x80) ram[0x5C9]++;
                    ClassicFade.Step(ram, rom);                                 // D073
                    break;
                case 1:
                    Input(ram, rom);
                    break;
                default:
                    throw new NotSupportedException($"Half-time menu state $05C9 = {ram[0x5C9]:X2} is outside the 05:9018 table.");
            }
            Display(ram, rom);                                                  // 90A9
        }

        // 906E
        private static void Input(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0x5CA] >= 0x80) ram[0x5CA] = 2;                             // 90FC
            Button(ram);                                                        // 817E
            Dispatch(ram, rom, 0x907E, ram[0x5CD]);
            switch (ram[0x5CD])
            {
                case 0: case 2: break;
                case 1: case 3: Select(ram, rom); break;
                case 4:
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    ram[0x5CA] = 2;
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
            int code;
            int system = ram[0x08] & 0x30;
            if (system != 0) code = (system & 0x10) != 0 ? 1 : 2;
            else
            {
                int press = ram[0x08 + ram[0x5CC]];
                if (press >= 0x80) code = 3;
                else if ((press & 0x40) != 0) code = 4;
                else if ((press & 0x01) != 0) code = 8;
                else if ((press & 0x02) != 0) code = 7;
                else if ((press & 0x04) != 0) code = 6;
                else if ((press & 0x08) != 0) code = 5;
                else code = 0;
            }
            ram[0x5CD] = (byte)code;
        }

        // 81DD with X = object
        internal static void MoveCursor(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            if (ram[0x5CD] < 0x05) return;
            ram[0x1C] = (byte)(ram[0x5CD] - 5);
            int c = ram[0x5CA + (x & 1)];
            int y = (((c << 2) & 0xFF) + ram[0x1C] + ((c >> 6) & 1)) & 0xFF;   // ASL / ASL / ADC: no CLC, carry = bit 6
            ram[0x1C] = Read(ram, rom, (ram[0x2E] | ram[0x2F] << 8) + y);
            if (ram[0x1C] >= 0x80)
                throw new NotSupportedException("05:81FF loops forever on a negative cursor target (the original hangs).");
            ram[0x5CA + (x & 1)] = ram[0x1C];
        }

        // 924D
        private static void Select(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x5D1] = ram[0x532 + ram[0x5CC]];
            int y = (ram[0x5CA] << 1) & 0xFF;
            if (ram[0x57] < 0x80) y++;
            int target = Bank05(rom, 0x92BF + y);
            if (target >= 0x80 && (target & 0x40) != 0)
            {
                ClassicSoundEffects.Request(ram, 0x34, rom);
                return;
            }
            ram[0x44] = (byte)y;
            ClassicSoundEffects.Request(ram, 0x33, rom);
            FadeOutToEnd(ram, rom);                                             // D047, D062 (one fade step per frame)
            target = Bank05(rom, 0x92BF + ram[0x44]);
            if (target == 0) { ReturnToMatch(ram, rom); return; }
            if (target >= 0x80)
            {
                if (ram[0x5CC] != 0) { ReturnToMatch(ram, rom); return; }
                ram[0x5CC]++;
                ram[0x59] &= 0x7F;
                return;
            }
            if (target == 0x09 && ram[0x54A] < 0x80) target = 0x0F;
            ram[0x59] = (byte)target;
            ram[0x5B] = 0x04;
        }

        // 929B
        private static void ReturnToMatch(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicHalfTimeCondition.Run(ram, rom);                             // C08D -> C335
            ram[0x5CC] = 0;
            ram[0x58] = 0;
            ram[0x59] = 0;
            ClassicSecondHalfSetup.Run(ram, rom);                               // BB84
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1F);                     // 800F
            ClassicTeamStats.Run(ram, rom);
        }

        // 80DF
        internal static void Enter(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x4F] = 0x80;
            ram[0xEC] = ram[0xED] = ram[0xEE] = ram[0xEF] = ram[0xF0] = ram[0xF1] = ram[0xF2] = ram[0xF3] = 0;
            ram[0x5E6] = ram[0x5C9] = ram[0x5CE] = 0;
            ram[0x56] = 0xF0;
            int screen = Bank05(rom, 0x816E + ram[0x59]);
            if (screen >= 0x80) return;
            ClassicScreenLoad.Load(ram, rom, (byte)screen);                     // C078 -> E828
            ram[0x4D] |= 0x02;                                                  // C072 -> EF54
            ClassicFade.StartIn(ram);                                           // C069 -> D04F
            for (int x = 0x0C; x >= 0; x--)
            {
                ram[Movement + x] = ram[0x486 + x] = ram[0x4A3 + x] = ram[0x4B0 + x] = 0;
                ram[0x3E8 + x] = ram[0x3F6 + x] = ram[0x404 + x] = ram[0x412 + x] = ram[0x420 + x] = ram[0x42E + x] = 0;
                ram[0x301 + x] = ram[0x314 + x] = ram[0x327 + x] = 0;
                ram[0x33A + x] = ram[0x34D + x] = ram[0x360 + x] = 0;
                ram[0x373 + x] = ram[0x386 + x] = ram[0x399 + x] = 0;
                ram[0x44A + x] = ram[0x43C + x] = 0;
                ram[0x479 + x] = 0xFF;
            }
            ram[0x59] |= 0x80;
        }

        /// <summary>05:9004..9009 and 05:92CD up to the wait at 930D: screen $13 (07:E828), then the team
        /// name 05:9313[team type] as six tile pairs (AD91) for $204B/$206B.</summary>
        internal static void TeamTitle(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicScreenLoad.Load(ram, rom, 0x13);
            int y = (ram[0x52C + ram[0x5CC]] & 0x0F) << 1;
            ram[0x30] = Bank05(rom, 0x9313 + y);
            ram[0x31] = Bank05(rom, 0x9314 + y);
            ram[0x1C] = 0xFF; ram[0x1D] = 0xDA; ram[0x1E] = 0xDB;
            ram[0x1F] = ram[0x695] = ram[0x6B8] = 6;
            int source = ram[0x30] | ram[0x31] << 8, i = 0;                     // AD91
            do
            {
                int a = Read(ram, rom, source + i);
                byte upper;
                if (a >= 0x80 || a < 0x10) { ram[0x6B9 + i] = (byte)a; upper = ram[0x1C]; }
                else if (a < 0x50) { ram[0x6B9 + i] = (byte)(a | 0x80); upper = ram[0x1D]; }
                else { ram[0x6B9 + i] = (byte)(a + 0x50); upper = ram[0x1E]; }
                ram[0x696 + i] = upper;
                i = (i + 1) & 0xFF;
            } while (i < ram[0x1F]);
            ram[0x694] = 0x4B; ram[0x6B7] = 0x6B;
            ram[0x693] = ram[0x6B6] = 0x20;
        }

        // 901C + 9102
        private static void Figures(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x5CA] = 0xFF;
            ram[0x61] = ram[0x62] = ram[0x64] = 5;
            ram[0xEC] = ram[0xED] = ram[0xEE] = ram[0xEF] = ram[0xF0] = ram[0xF1] = ram[0xF2] = ram[0xF3] = 0;
            int team = ram[0x5CC];
            int type = ram[0x52C + team] & 0x0F;
            ram[0x55D] = (byte)((type == 0 ? 0 : 0x0C) + ram[0x532 + team]);
            int t = type << 1;
            ram[0x5BA] = Bank05(rom, 0xBDF6 + t);
            TeamRecord? record = TeamRecord.Current(team);                      // E7.n
            ram[0x5B0] = record?.Palette0 ?? Bank05(rom, 0xBDD6 + t);
            ram[0x5B1] = ram[0x5CC] == 0 ? ram[0x5B0] : record?.Palette1 ?? Bank05(rom, 0xBDD7 + t);
            ram[0x5AE] = ram[0x5AF] = 1;
            int y = 0;
            if (ram[0x52E] != ram[0x52F]) y = ram[0x52E] < ram[0x52F] ? 1 : 2;
            y <<= 2;
            if (ram[0x5CC] != 0) y += 2;
            for (int x = 0; x < 4; x += 2, y++)
            {
                ram[Movement + 1 + x] = Bank05(rom, 0x9184 + y);
                ram[0x315 + x] = Bank05(rom, 0x9190 + x);
                ram[0x34E + x] = Bank05(rom, 0x9191 + x);
                ram[0x328 + x] = ram[0x361 + x] = ram[0x387 + x] = ram[0x39A + x] = 0;
            }
            ram[0x5B8] = 0x26;
            ram[0x5B9] = 0x27;
            ram[0x5BB] = 0x11;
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
            ram[0x30] = (byte)table;
            ram[0x31] = (byte)(table >> 8);
            int y = (ram[0x5C9] << 2) & 0xFF;
            for (int i = 0; i < 4; i++) ram[0x2C + i] = Read(ram, rom, table + ((y + i) & 0xFF));
        }

        /// <summary>07:D047 then 07:D062: fade out, one fade step per frame until $05B2 bit 7.</summary>
        internal static void FadeOutToEnd(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicFade.StartOut(ram);
            do { ClassicFade.Step(ram, rom); ClassicNmi.Frame(ram); } while (ram[0x5B2] < 0x80);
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
            int y = (ram[0x5CA + (x & 1)] << 1) & 0xFF;
            int table = ram[0x2C] | ram[0x2D] << 8;
            int px = Read(ram, rom, table + y);
            ram[0x314 + x] = (byte)px;                                          // STA $0314,X before the second read:
            int py = Read(ram, rom, table + ((y + 1) & 0xFF));                  // a RAM table (menu $0D state 8) may point at it
            if (py >= 0x20) py -= 2;
            px <<= 3;
            py <<= 3;
            px += ram[0x5CE] & 0x0F;
            py += 7;
            ram[0x314 + x] = (byte)px;
            ram[0x327 + x] = (byte)(px >> 8);
            ram[0x34D + x] = (byte)py;
            ram[0x360 + x] = (byte)(py >> 8);
            ram[0x386 + x] = ram[0x399 + x] = 0;
        }

        // 828D
        internal static void Blink(Span<byte> ram, int x, byte animation)
        {
            ram[0x1C] = animation;
            bool hidden = (ram[0x5CA + (x & 1)] & 0x40) != 0 || (ram[0x300] & 0x03) == 0;
            ram[0x74 + x] = hidden ? (byte)0x7F : (byte)(animation | 0x80);
        }

        // 9194
        internal static void Figure(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            Dispatch(ram, rom, 0x919A, ram[Movement + x]);
            if ((ram[Movement + x] & 0x7F) == 0) return;
            if (ram[Movement + x] < 0x80)
            {
                ram[Movement + x] |= 0x80;                                      // 91BB
                ram[0x87 + x] = ram[0x94 + x] = ram[0x46C + x] = 0;
            }
            ram[0x30] = Bank05(rom, 0x91F0);                                    // 91D5
            ram[0x31] = Bank05(rom, 0x91F1);
            ram[0x32] = Bank05(rom, 0x91F2);
            ram[0x33] = Bank05(rom, 0x91F3);
            ClassicAnimationScript.Run(ram, x, ram[Movement + x], rom, 5, AnimationEnd);
        }

        /// <summary>07:EC8F with the table at <paramref name="table"/>: the handler address stays in $0C/$0D.</summary>
        internal static void Dispatch(Span<byte> ram, ClassicPrgRom rom, int table, int index)
        {
            int y = (index << 1) & 0xFF;
            ram[0x0C] = Read(ram, rom, table + y);
            ram[0x0D] = Read(ram, rom, table + y + 1);
        }

        internal static byte Read(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicCpuSpace.Read(ram, rom, address & 0xFFFF, 5);

        internal static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
