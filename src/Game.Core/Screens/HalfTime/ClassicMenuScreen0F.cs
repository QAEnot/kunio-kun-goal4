using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen $0F of far $12 (05:B47C): the half-time option 9 opens it instead of 9 when
    /// $054A bit 7 is clear. A tournament bracket: six entries $054B..$0550 (team | $80 when out),
    /// winners $0551..$0554, round $054A. On entry (unless $5B = 4, i.e. opened from the half-time menu)
    /// 05:B4D6 advances the bracket from round $054A (05:B501): first-round seeds 05:B5D4 by $0555,
    /// matches decided at random by the frame counter (B5A6) or by a missing team (B588 → next match
    /// $052C/$052D). Then 05:B5E6 draws names (05:B744, AD91), marks the player's teams (B6EF) and
    /// the bracket lines (B6B5, vertical writes). States $05C9 (05:B494): 0 fade-in, 1 pad 1
    /// A/B/Select/Start → sound $33, D047/D062, $59 := $5B, $0529 := 4, $055A := 6; 2 RTS.
    /// </summary>
    public static class ClassicMenuScreen0F
    {
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                Setup(ram, rom);                                                // B4D6
                Draw(ram, rom);                                                 // B5E6
                ClassicSoundEffects.Request(ram, 0x02, rom);
            }
            if (menu.State > 2)
                throw new NotSupportedException($"Menu $0F state $05C9 = {menu.State:X2} is outside the 05:B494 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xB494, menu.State);
            switch (menu.State)
            {
                case 0:                                                         // B498
                    if (cpu.FadeFlags >= 0x80) menu.State++;
                    ClassicFade.Step(ram, rom);
                    Show(ram, rom);
                    break;
                case 1:                                                         // B4AE
                    Show(ram, rom);
                    if ((cpu.PadPress(0) & 0xF0) == 0) break;
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);
                    cpu.Subscreen = cpu.NextSubscreen;
                    cpu.Continent = 4;
                    cpu.FieldTune = 6;
                    break;
            }
        }

        private static void Show(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicSpriteOrder.Append(ram, 0x0C, rom);                          // EB8C (X = 12)
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8014
            ClassicSpriteVisibility.Update(ram);
        }

        // B4D6
        private static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.SpriteBank(3) = 0x2F;
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            cpu.Ball.SpriteSet = 4;
            cpu.Ball.Animation = cpu.SpritePalette(0) = 7;
            cpu.Ball.XLow = 0xC8;
            cpu.Ball.YLow = 0xA0;
            if (cpu.NextSubscreen == 4) return;
            AdvanceBracket(ram, rom);
        }

        // Also used by the localised career between matches, without the PPU setup.
        internal static void AdvanceBracket(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int round = cpu.CupRound;
            if (round > 3) throw new NotSupportedException($"Bracket round $054A = {round:X2} jumps outside the 05:B501 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xB501, round);
            if (round == 0)                                                     // B50A
            {
                int y = cpu.LeaguePoints < 0x5A ? 0 : cpu.LeaguePoints < 0x78 ? 6 : 0x0C;
                for (int x = 0; x < 6; x++, y++) cpu.CupTeam(x) = ClassicHalfTimeMenu.Bank05(rom, 0xB5D4 + y);
                if (Bye(ram, 4, 5)) return;
                cpu.CupRound++;
                round = 1;
            }
            if (round == 1)                                                     // B535
            {
                cpu.CupTeam(6) = Winner(ram, 4, 5);
                if (Bye(ram, 1, 2) || Bye(ram, 3, 6)) return;
                cpu.CupRound++;
                round = 2;
            }
            if (round == 2)                                                     // B554
            {
                cpu.CupTeam(8) = Winner(ram, 1, 2);
                cpu.CupTeam(7) = Winner(ram, 3, 6);
                if (Bye(ram, 7, 8)) return;
                cpu.CupRound++;
            }
            cpu.CupTeam(9) = Winner(ram, 8, 7);                                // B574
            Bye(ram, 0, 9);
        }

        // B588: when one side of the match is empty, the other plays next ($052D = it | $80, $052C = 0).
        private static bool Bye(Span<byte> ram, int x, int y)
        {
            var cpu = ClassicImage.From(ram);
            int a = cpu.CupTeam(x), b = cpu.CupTeam(y);
            int next;
            if (a == 0) next = b;
            else if (b == 0) next = a;
            else return false;
            cpu.Team(1).Identity = (byte)(next | 0x80);
            cpu.Team(0).Identity = 0;
            return true;
        }

        // B5A6: an empty side loses (marked $80, result 0); otherwise frame counter bit 0 picks the loser.
        private static byte Winner(Span<byte> ram, int x, int y)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.CupTeam(x) == 0) { cpu.CupTeam(x) = 0x80; return 0; }
            if (cpu.CupTeam(y) == 0) { cpu.CupTeam(y) = 0x80; return 0; }
            if ((cpu.Frame & 1) != 0) x = y;
            cpu.CupTeam(x) |= 0x80;
            return (byte)(cpu.CupTeam(x) & 0x7F);
        }

        // B5E6
        private static void Draw(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // C011 -> ECA9: ECBA..ECBC (E4.11)
            cpu.ControlShadow &= 0x7F;                                         // C011 -> ECA9
            cpu.ControlShadow &= 0x7F;                                         // C017 -> EE71
            cpu.MaskShadow &= 0xE7;                                            // C01D -> ECC1
            scratch[0x32] = 0x25; scratch[0x33] = 0x21;
            scratch[0x1C] = scratch[0x23] = 0xFF;
            scratch[0x1D] = 0xDA; scratch[0x1E] = 0xDB; scratch[0x1F] = 8;
            for (int x = 0; x < 6; x++)
            {
                scratch[0x20] = (byte)x;
                int a = cpu.CupTeam(x);
                int c = (a >> 5) & 1;                                           // carry of the third ASL
                int lo = ((a << 3) & 0xFF) + ClassicHalfTimeMenu.Bank05(rom, 0xB744) + c;
                scratch[0x30] = (byte)lo;
                scratch[0x31] = (byte)(ClassicHalfTimeMenu.Bank05(rom, 0xB745) + (lo >> 8));
                menu.First.Length = menu.Second.Length = scratch[0x1F];
                Name(ram, rom);                                                 // AD91
                menu.First.AddressLow = scratch[0x32];
                int v = scratch[0x32] + 0x20;
                menu.Second.AddressLow = scratch[0x32] = (byte)v;
                menu.First.AddressHigh = scratch[0x33];
                menu.Second.AddressHigh = scratch[0x33] = (byte)(scratch[0x33] + (v >> 8));
                v = scratch[0x32] + 0x40;
                scratch[0x32] = (byte)v;
                scratch[0x33] = (byte)(scratch[0x33] + (v >> 8));
                ClassicVramFlush.Run(ram);                                      // C06B -> EFAD
                scratch[0x22] = (byte)(cpu.CupTeam(x) & 0x0F);
                for (int y = 1; y >= 0; y--)
                    if ((cpu.Team(y).Identity & 0x0F) == scratch[0x22]) { Mark(ram, rom, x); break; }
            }
            for (scratch[0x20] = 0; scratch[0x20] < cpu.CupRound; scratch[0x20]++)
            {
                for (int x = 0; x < 10; x++)
                {
                    scratch[0x21] = (byte)x;
                    if (cpu.CupTeam(x) < 0x80) continue;
                    Lines(ram, rom, x);                                         // B6B5
                    menu.Second.Increment = 4;                                  // vertical (+32) writes
                    ClassicVramFlush.Run(ram);
                }
                Lines(ram, rom, (cpu.CupRound + 8) & 0xFF);
                ClassicVramFlush.Run(ram);
            }
            cpu.MaskShadow |= 0x18;                                            // C01A -> ECCB
            cpu.ControlShadow |= 0x80;                                         // C014 -> EE65
        }

        // AD91 with $1C/$1D/$1E/$1F (as in menu $0A).
        private static void Name(Span<byte> ram, ClassicPrgRom rom)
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

        private static int Index6(Span<byte> ram, int a, int store)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[store] = (byte)a;                                               // STA $1C (B6B5) / STA $22 (B6EF)
            int t = ((a << 1) & 0xFF) + a + ((a >> 7) & 1);                     // ASL / ADC (ASL carry)
            return (t << 1) & 0xFF;
        }

        // B6B5: three 11-byte buffers from the six-byte pointer record 05:B7C6 + A · 6.
        private static void Lines(Span<byte> ram, ClassicPrgRom rom, int a)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            int y = Index6(ram, a, 0x1C);
            for (int i = 0; i < 6; i++) scratch[0x30 + i] = ClassicHalfTimeMenu.Read(ram, rom, 0xB7C6 + y + i);
            int p0 = scratch[0x30] | scratch[0x31] << 8, p1 = scratch[0x32] | scratch[0x33] << 8, p2 = scratch[0x34] | scratch[0x35] << 8;
            for (int i = 0x0A; i >= 0; i--)
            {
                menu.First.ByteAt(i) = ClassicHalfTimeMenu.Read(ram, rom, p0 + i);
                menu.Second.ByteAt(i) = ClassicHalfTimeMenu.Read(ram, rom, p1 + i);
                menu.Third.ByteAt(i) = ClassicHalfTimeMenu.Read(ram, rom, p2 + i);
            }
        }

        // B6EF: marks entry A as one of this match's teams (05:B881 + A · 6); the second consecutive
        // mark uses tile $AA.
        private static void Mark(Span<byte> ram, ClassicPrgRom rom, int a)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            int y = Index6(ram, a, 0x22);
            menu.First.AddressHigh = ClassicHalfTimeMenu.Read(ram, rom, 0xB881 + y);
            menu.First.AddressLow = ClassicHalfTimeMenu.Read(ram, rom, 0xB882 + y);
            menu.First.Tile(0) = menu.First.Tile(1) = ClassicHalfTimeMenu.Read(ram, rom, 0xB883 + y);
            menu.Second.AddressHigh = ClassicHalfTimeMenu.Read(ram, rom, 0xB884 + y);
            menu.Second.AddressLow = ClassicHalfTimeMenu.Read(ram, rom, 0xB885 + y);
            menu.Second.Tile(0) = menu.Second.Tile(1) = ClassicHalfTimeMenu.Read(ram, rom, 0xB886 + y);
            menu.First.Length = menu.Second.Length = 2;
            if (scratch[0x23] < 0x80)
            {
                scratch[0x23]++;
                if (scratch[0x23] == scratch[0x22]) menu.First.Tile(0) = menu.First.Tile(1) = 0xAA;
            }
            scratch[0x23] = scratch[0x22];
            ClassicVramFlush.Run(ram);
        }
    }
}
