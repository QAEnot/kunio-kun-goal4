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
            if (ram[0x59] < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                Setup(ram, rom);                                                // A58D
            }
            ClassicHalfTimeMenu.Tables(ram, rom, 0xA673);                       // A670 -> 8205
            if (ram[0x5C9] > 1)
                throw new NotSupportedException($"Menu $0B state $05C9 = {ram[0x5C9]:X2} is outside the 05:A589 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xA589, ram[0x5C9]);
            if (ram[0x5C9] == 0)
            {
                if (ram[0x5B2] >= 0x80) ram[0x5C9]++;                           // A5D0
                ClassicFade.Step(ram, rom);
            }
            else if (ram[0x5CA] == 8) SoundTest(ram, rom);                      // A6E1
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
            if ((ram[0x08] & 0x20) != 0 && ram[0x5CA] == 5 && (ram[0x04] & 0x02) != 0)
            {
                ram[0x5CA] = 8;
                ram[0x5CB] = 0;
            }
            if (ram[0x5CA] >= 0x80)
            {
                ram[0x5CA] = 7;
                Choose(ram, rom);
                ClassicSoundEffects.Request(ram, ram[0x55A], rom);
            }
            ClassicHalfTimeMenu.Button(ram);                                    // 817E (X = 2)
            int code = ram[0x5CD];
            if (code > 8) throw new NotSupportedException($"Menu $0B button code {code} is outside the 05:A623 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xA623, code);
            switch (code)
            {
                case 1: case 3:                                                 // A635
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    Choose(ram, rom);
                    ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);                 // A6D6
                    ram[0x59] = 4;
                    return true;
                case 4: ClassicSoundEffects.Request(ram, 0x34, rom); break;     // A643
                case 5: case 6:                                                 // A64B
                    ClassicHalfTimeMenu.MoveCursor(ram, rom, 2);
                    Choose(ram, rom);
                    ClassicSoundEffects.Request(ram, ram[0x55A], rom);
                    break;
            }
            return false;
        }

        // A6B1
        private static void Choose(Span<byte> ram, ClassicPrgRom rom)
        {
            int a = ClassicHalfTimeMenu.Bank05(rom, 0xA6C9 + (ram[0x5CA] & 7));
            if (a >= 0x80) a = ClassicHalfTimeMenu.Bank05(rom, 0xA6D1 + (ram[0x529] & 3));
            ram[0x55A] = (byte)a;
        }

        // A6E1: pad 1 presses $08.
        private static void SoundTest(Span<byte> ram, ClassicPrgRom rom)
        {
            int press = ram[0x08], n = ram[0x5CB];
            if ((press & 0x01) != 0) n = n >= 0x10 ? n - 0x10 : 0;              // A73B
            else if ((press & 0x02) != 0) n = (n + 0x10) & 0xFF;                // A748
            else if ((press & 0x04) != 0) n = n >= 1 ? n - 1 : 0;               // A751
            else if ((press & 0x08) != 0) n = (n + 1) & 0xFF;                   // A75E
            else if ((press & 0x80) != 0) { ClassicSoundEffects.Request(ram, ram[0x5CB], rom); return; }   // A767
            else if ((press & 0x40) != 0) { ClassicSoundEffects.Request(ram, 0, rom); return; }            // A770
            else if ((press & 0x30) != 0)                                       // A6FC: Select/Start close
            {
                ram[0x6B9] = ram[0x6BA] = 2;
                ram[0x5CA] = 0xFF;
                Buffer(ram);
                return;
            }
            else { Show(ram); return; }                                         // A715
            ram[0x5CB] = (byte)(n >= 0x50 ? 0x50 : n);                          // A70C
            Show(ram);
        }

        // A715: two hex digits of $05CB.
        private static void Show(Span<byte> ram)
        {
            ram[0x6BA] = (byte)((ram[0x5CB] & 0x0F) | 0x80);
            ram[0x6B9] = (byte)((ram[0x5CB] >> 4) | 0x80);
            Buffer(ram);
        }

        // A72B
        private static void Buffer(Span<byte> ram)
        {
            ram[0x6B8] = 2; ram[0x6B7] = 0xE5; ram[0x6B6] = 0x20;
        }

        // A58D
        private static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x5CA] = 0xFF;
            ram[0x61] = ram[0x459] = 7;
            ram[0x63] = 5;
            ram[0x55C] = 0;
            ram[0x5AE] = ram[0x5AF] = 1;
            ram[0x5B8] = 0x34; ram[0x5B9] = 0x35; ram[0x5BA] = 0x36; ram[0x5BB] = 0x37;
            ram[0x4E] = 5;                                                      // C00B -> EE9A
            ram[0x314] = 0x28;
            ram[0x34D] = 0xB8;
            ClassicSoundEffects.Request(ram, 0x00, rom);
        }
    }
}
