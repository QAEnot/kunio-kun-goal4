using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen $0B of far $12 (05:A576), opened from the half-time menu (05:92BF options 12/13).
    /// A music/sound screen: the cursor ($05CA, 05:A673 tables) picks an entry whose sound 05:A6C9 (or
    /// 05:A6D1[$0529 &amp; 3] for team-dependent entries) is requested; A/Start leaves (sound $33, D047/D062,
    /// $59 := 4). Holding left on pad 1 while pressing Select on entry 5 opens a sound test ($05CA = 8):
    /// the number $05CB (0..$50) changes by ±1 (up/down) or ±$10 (left/right), A plays it, B plays 0,
    /// Select/Start close it. States $05C9 (05:A589): 0 fade-in, 1 input.
    /// </summary>
    public static class ClassicMenuScreen0B
    {
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                Setup(ram, rom);                                                // A58D
            }
            ClassicHalfTimeMenu.Tables(ram, rom, 0xA673);                       // A670 -> 8205
            if (menu.State > 1)
                throw new NotSupportedException($"Menu $0B state $05C9 = {menu.State:X2} is outside the 05:A589 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xA589, menu.State);
            if (menu.State == 0)
            {
                if (cpu.FadeFlags >= 0x80) menu.State++;                       // A5D0
                ClassicFade.Step(ram, rom);
            }
            else if (menu.Cursor == 8) SoundTest(ram, rom);                     // A6E1
            else if (Input(ram, rom)) return;
            ClassicHalfTimeMenu.Cursor(ram, rom, 2);                            // A657: 822A
            ClassicHalfTimeMenu.Blink(ram, 2, 0);                               // 828D
            ClassicSpriteOrder.Append(ram, 2, rom);
            ClassicHalfTimeMenu.Figure(ram, rom, 0);                            // 9194
            ClassicSpriteOrder.Append(ram, 0, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8014
            ClassicSpriteVisibility.Update(ram);
        }

        // A5EB. Returns true when A635 left the screen (JMP A66F skips the display).
        private static bool Input(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if ((cpu.PadPress(0) & 0x20) != 0 && menu.Cursor == 5 && (cpu.PadHold(0) & 0x02) != 0)
            {
                menu.Cursor = 8;
                menu.Slot = 0;
            }
            if (menu.Cursor >= 0x80)
            {
                menu.Cursor = 7;
                Choose(ram, rom);
                ClassicSoundEffects.Request(ram, cpu.FieldTune, rom);
            }
            ClassicHalfTimeMenu.Button(ram);                                    // 817E (X = 2)
            int code = menu.Code;
            if (code > 8) throw new NotSupportedException($"Menu $0B button code {code} is outside the 05:A623 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xA623, code);
            switch (code)
            {
                case 1: case 3:                                                 // A635
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    Choose(ram, rom);
                    ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);                 // A6D6
                    cpu.Subscreen = 4;
                    return true;
                case 4: ClassicSoundEffects.Request(ram, 0x34, rom); break;     // A643
                case 5: case 6:                                                 // A64B
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 2);
                    Choose(ram, rom);
                    ClassicSoundEffects.Request(ram, cpu.FieldTune, rom);
                    break;
            }
            return false;
        }

        // A6B1
        private static void Choose(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            int a = ClassicHalfTimeMenu.Bank05(rom, 0xA6C9 + (menu.Cursor & 7));
            if (a >= 0x80) a = ClassicHalfTimeMenu.Bank05(rom, 0xA6D1 + (cpu.Continent & 3));
            cpu.FieldTune = (byte)a;
        }

        // A6E1: pad 1 presses $08.
        private static void SoundTest(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            int press = cpu.PadPress(0), n = menu.Slot;
            if ((press & 0x01) != 0) n = n >= 0x10 ? n - 0x10 : 0;              // A73B
            else if ((press & 0x02) != 0) n = (n + 0x10) & 0xFF;                // A748
            else if ((press & 0x04) != 0) n = n >= 1 ? n - 1 : 0;               // A751
            else if ((press & 0x08) != 0) n = (n + 1) & 0xFF;                   // A75E
            else if ((press & 0x80) != 0) { ClassicSoundEffects.Request(ram, menu.Slot, rom); return; }   // A767
            else if ((press & 0x40) != 0) { ClassicSoundEffects.Request(ram, 0, rom); return; }            // A770
            else if ((press & 0x30) != 0)                                       // A6FC: Select/Start close
            {
                menu.Second.Tile(0) = menu.Second.Tile(1) = 2;
                menu.Cursor = 0xFF;
                Buffer(ram);
                return;
            }
            else { Show(ram); return; }                                         // A715
            menu.Slot = (byte)(n >= 0x50 ? 0x50 : n);                           // A70C
            Show(ram);
        }

        // A715: two hex digits of $05CB.
        private static void Show(Span<byte> ram)
        {
            var menu = new ClassicMenuState(ram);
            menu.Second.Tile(1) = (byte)((menu.Slot & 0x0F) | 0x80);
            menu.Second.Tile(0) = (byte)((menu.Slot >> 4) | 0x80);
            Buffer(ram);
        }

        // A72B
        private static void Buffer(Span<byte> ram)
        {
            var menu = new ClassicMenuState(ram);
            menu.Second.Length = 2; menu.Second.AddressLow = 0xE5; menu.Second.AddressHigh = 0x20;
        }

        // A58D
        private static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            menu.Cursor = 0xFF;
            cpu.Slot(0).SpriteSet = cpu.Slot(0).Movement = 7;
            cpu.Slot(2).SpriteSet = 5;
            cpu.Slot(0).Face = 0;
            cpu.SpritePalette(0) = cpu.SpritePalette(1) = 1;
            cpu.SpriteBank(0) = 0x34; cpu.SpriteBank(1) = 0x35; cpu.SpriteBank(2) = 0x36; cpu.SpriteBank(3) = 0x37;
            ClassicNmi.SpriteBanks(ram);                                        // C00B -> EE9A
            cpu.Slot(0).XLow = 0x28;
            cpu.Slot(0).YLow = 0xB8;
            ClassicSoundEffects.Request(ram, 0x00, rom);
        }
    }
}
