using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen $0A of far $12 (05:A281), opened from the half-time menu (05:92BF option 10,
    /// $57 bit 7 set). It shows the player $05D1 (the team's selected player): three two-digit numbers
    /// and a letter from 05:A43C + 7·player, the name/face texts through 05:AD91, and the text writer
    /// (07:C317 → 00:AE86) runs text $05D1 + 1 while the screen is up. States $05C9 (05:A291):
    /// 0 fade-in; 1 when the fade is done: text writer step and, once it stops ($0605 bit 7 clear),
    /// the fade-out start (D047); when the fade-out is done ($05B2 bits 7 and 6) $59 := $5B.
    /// Hypothesis: the player profile screen.
    /// </summary>
    public static class ClassicMenuScreen0A
    {
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                Setup(ram, rom);                                                // A295
            }
            if (menu.State > 1)
                throw new NotSupportedException($"Menu $0A state $05C9 = {menu.State:X2} is outside the 05:A291 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xA291, menu.State);
            if (menu.State == 0)
            {
                if (cpu.FadeFlags >= 0x80) menu.State++;                       // A2C5
            }
            else if (cpu.FadeFlags >= 0x80)                                    // A2D0
            {
                if ((cpu.FadeFlags & 0x40) != 0) { cpu.Subscreen = cpu.NextSubscreen; return; }   // A318
                ClassicTextWriter.Run(ram, rom);                                // C071 -> C317
                if (menu.Text.Mode < 0x80) ClassicFade.StartOut(ram);           // C044 -> D047
            }
            ClassicHalfTimeMenu.Figure(ram, rom, 0);                            // A2E8: 9194
            ClassicSpriteOrder.Append(ram, 0, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8014
            ClassicSpriteVisibility.Update(ram);
            ClassicFade.Step(ram, rom);                                         // C05C -> D073
        }

        // A295
        private static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            cpu.Team(0).Identity = 0;
            ClassicKickoffSetup.Faces(ram, rom);                                // BD38
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            cpu.Slot(0).Face = menu.Player;
            menu.Cursor = 0xFF;
            cpu.Slot(0).Animation = cpu.Slot(0).SpriteSet = 0;                // A2F7
            cpu.Slot(0).XLow = ClassicHalfTimeMenu.Bank05(rom, 0xA316);
            cpu.Slot(0).YLow = ClassicHalfTimeMenu.Bank05(rom, 0xA317);
            cpu.Slot(0).Movement = 9;
            Draw(ram, rom);                                                     // A31F
            menu.Text.Number = (byte)(menu.Player + 1);
            menu.Text.Start = 0x80;
            ClassicSoundEffects.Request(ram, 0x02, rom);
        }

        // A31F
        private static void Draw(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // C011 -> ECA9: ECBA..ECBC (E4.11)
            cpu.ControlShadow &= 0x7F;                                         // C011 -> ECA9
            cpu.ControlShadow &= 0x7F;                                         // C017 -> EE71
            cpu.MaskShadow &= 0xE7;                                            // C01D -> ECC1
            int p = menu.Player;
            int y = (((p << 3) & 0xFF) - p) & 0xFF;
            scratch[0x2B] = (byte)y;
            Digits(ram, Rd(ram, rom, 0xA43C + y), menu.First);
            Digits(ram, Rd(ram, rom, 0xA43D + y), menu.Second);
            Digits(ram, Rd(ram, rom, 0xA43E + y), menu.Third);
            menu.First.Length = menu.Second.Length = menu.Third.Length = 2;
            menu.First.AddressLow = 0xF9; menu.First.AddressHigh = 0x20;
            menu.Second.AddressLow = 0x39; menu.Third.AddressLow = 0x79;
            menu.Second.AddressHigh = menu.Third.AddressHigh = 0x21;
            ClassicVramFlush.Run(ram);                                          // C06B -> EFAD
            menu.Third.Tile(0) = Rd(ram, rom, 0xA43F + scratch[0x2B]);
            menu.Third.Length = 1; menu.Third.AddressLow = 0xB9; menu.Third.AddressHigh = 0x21;
            Name(ram, rom, menu.Player);                                        // B1FF
            scratch[0x1F] = 5; scratch[0x34] = 0xC4; scratch[0x35] = 0x21;
            Text(ram, rom);                                                     // A40D
            scratch[0x34] = 0xD2; scratch[0x35] = 0x21;
            scratch[0x2A] = 2;
            do
            {
                int a = Rd(ram, rom, 0xA440 + scratch[0x2B]);
                if (a >= 0x80) break;
                int t = ((a << 1) & 0xFF) + a;                                  // ASL / ADC (carry 0: a < $80)
                t &= 0xFF;
                t = (t << 1) & 0xFF;
                int c = (t >> 7) & 1;                                           // carry of the second ASL
                t = (t << 1) & 0xFF;
                int lo = t + ClassicHalfTimeMenu.Bank05(rom, 0xA490) + c;
                scratch[0x30] = (byte)lo;
                scratch[0x31] = (byte)(ClassicHalfTimeMenu.Bank05(rom, 0xA491) + (lo >> 8));
                scratch[0x1F] = 0x0C;
                Text(ram, rom);
                int v = scratch[0x34] + 0x40;
                scratch[0x34] = (byte)v;
                scratch[0x35] = (byte)(scratch[0x35] + (v >> 8));
                scratch[0x2B]++;
            } while (--scratch[0x2A] < 0x80);
            cpu.MaskShadow |= 0x18;                                            // C01A -> ECCB
            cpu.ControlShadow |= 0x80;                                         // C014 -> EE65
        }

        // 8A11 then the two low digits | $80 into the buffer.
        private static void Digits(Span<byte> ram, byte value, ClassicVramBuffer buffer)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x30] = value;
            scratch[0x31] = scratch[0x32] = 0;
            while (scratch[0x30] >= 10)
            {
                scratch[0x30] -= 10;
                if (++scratch[0x31] == 10) { scratch[0x31] = 0; scratch[0x32]++; }
            }
            buffer.Tile(0) = (byte)(scratch[0x31] | 0x80);
            buffer.Tile(1) = (byte)(scratch[0x30] | 0x80);
        }

        // B1FF: $30/$31 = word at $C000 + player · 5 (the ASL carry included).
        private static void Name(Span<byte> ram, ClassicPrgRom rom, int p)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            int c = (p >> 6) & 1;
            scratch[0x1C] = (byte)(((p << 2) & 0xFF) + p + c);
            scratch[0x32] = Rd(ram, rom, 0xC000);
            scratch[0x33] = Rd(ram, rom, 0xC001);
            int table = scratch[0x32] | scratch[0x33] << 8;
            int lo = scratch[0x1C] + Rd(ram, rom, table);
            scratch[0x30] = (byte)lo;
            scratch[0x31] = (byte)(Rd(ram, rom, table + 1) + (lo >> 8));
        }

        // A40D: AD91 converts $1F text bytes at ($30) into tile pairs ($1C/$1D/$1E for the upper tiles),
        // then both rows go to $34/$35 and $+$20 (EFAD).
        private static void Text(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x1C] = 0xFF; scratch[0x1D] = 0xDA; scratch[0x1E] = 0xDB;
            int source = scratch[0x30] | scratch[0x31] << 8;
            int y = 0;
            do
            {
                int a = Rd(ram, rom, source + y);
                byte upper;
                if (a >= 0x80 || a < 0x10) { menu.Second.Tile(y) = (byte)a; upper = scratch[0x1C]; }
                else if (a < 0x50) { menu.Second.Tile(y) = (byte)(a | 0x80); upper = scratch[0x1D]; }
                else { menu.Second.Tile(y) = (byte)(a + 0x50); upper = scratch[0x1E]; }
                menu.First.Tile(y) = upper;
                y = (y + 1) & 0xFF;
            } while (y < scratch[0x1F]);
            menu.First.Length = menu.Second.Length = scratch[0x1F];
            menu.First.AddressLow = scratch[0x34];
            int lo = scratch[0x34] + 0x20;
            menu.Second.AddressLow = (byte)lo;
            menu.First.AddressHigh = scratch[0x35];
            menu.Second.AddressHigh = (byte)(scratch[0x35] + (lo >> 8));
            ClassicVramFlush.Run(ram);
        }

        private static byte Rd(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicHalfTimeMenu.Read(ram, rom, address);
    }
}
