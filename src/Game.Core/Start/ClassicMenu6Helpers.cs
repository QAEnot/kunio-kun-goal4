using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Helpers of menu sub-screen 6 (05:9357, the option rows) — E3.3.e.1.l: the setup 05:9396, the tables 05:94C2,
    /// and the row routines the setup and the handler share: 955D (cursor from the row's option bits), 95E6 (cursor
    /// into them) and 96AA (the row's eight tiles into the $06B6 buffer). Rows are the states $05C9 = 2..9:
    /// 2 $0529 bits 0..1, 3 $05FB bits 0..3, 4 $05FB bits 4..7 (05:959F / 962E), 5 $0494 bits 0..3, 6 $0494 bits 4..7,
    /// 7..9 $0495 bits 0..1, 2..3, 4..5.
    /// </summary>
    public static class ClassicMenu6Helpers
    {
        /// <summary>05:9396: cursor off, objects 0..3 hidden, $61/$62 := 5, sprite palettes := 1, banks $26/$27, EE9A;
        /// rendering off, rows 2..9 drawn (955D, 96AA, EFAD each), rendering on; the state restored and 955D for it;
        /// sound 2.</summary>
        public static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            menu.Cursor = 0xFF;                                                 // 9396..9398
            cpu.Slot(0).Animation = cpu.Slot(1).Animation = cpu.Slot(2).Animation = cpu.Slot(3).Animation = 0x7F;   // 939B..93A6
            cpu.Slot(0).SpriteSet = cpu.Slot(1).SpriteSet = 5;                // 93A9..93AE
            cpu.SpritePalette(0) = cpu.SpritePalette(1) = cpu.SpritePalette(2) = cpu.SpritePalette(3) = 1;   // 93B1..93BC
            cpu.SpriteBank(0) = 0x26;                                          // 93BF..93C5
            cpu.SpriteBank(1) = 0x27;
            ClassicNmi.SpriteBanks(ram);                                        // 93C8 C00B -> EE9A
            byte saved = menu.State;                                            // 93CB..93CE PHA
            ClassicScreenLoad.WaitForNmi(ram);                                  // 93CF C011 -> ECA9
            cpu.ControlShadow &= 0x7F;                                         // C017 -> EE71
            cpu.MaskShadow &= 0xE7;                                            // C01D -> ECC1
            menu.State = 2;                                                     // 93D8..93DA
            do
            {
                CursorFromRow(ram, rom);                                        // 93DD JSR 955D
                RowText(ram, rom);                                              // 93E0 JSR 96AA
                ClassicVramFlush.Run(ram);                                      // 93E3 C06B -> EFAD
                menu.State++;                                                   // 93E6
            } while (menu.State < 0x0A);                                        // 93E9..93EE
            cpu.MaskShadow |= 0x18;                                            // C01A -> ECCB
            cpu.ControlShadow |= 0x80;                                         // C014 -> EE65
            menu.State = saved;                                                 // 93F6..93F7
            CursorFromRow(ram, rom);                                            // 93FA JSR 955D
            ClassicSoundEffects.Request(ram, 0x02, rom);                        // 93FD..93FF
        }

        /// <summary>05:94C2: <c>JSR 8205</c> with the table 05:94C5.</summary>
        public static void Tables(Span<byte> ram, ClassicPrgRom rom) => ClassicHalfTimeMenu.Tables(ram, rom, 0x94C5);

        /// <summary>05:955D: EC8F over 05:9563 by the state; rows 2..9 load the cursor from their option bits,
        /// states 0/1 nothing.</summary>
        public static void CursorFromRow(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            int state = menu.State;
            if (state > 9) throw new NotSupportedException($"05:955D state ${state:X2} is outside the 05:9563 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x9563, state);
            switch (state)
            {
                case 2: menu.Cursor = (byte)(cpu.Continent & 0x03); break;     // 9578
                case 3: menu.Cursor = (byte)(cpu.Surface & 0x0F); break;       // 9583
                case 4: menu.Cursor = ClassicHalfTimeMenu.Read(ram, rom, 0x959F + (cpu.Surface >> 4)); break;   // 958E
                case 5: menu.Cursor = (byte)(cpu.WeatherOptions & 0x0F); break;   // 95A5
                case 6: menu.Cursor = (byte)(cpu.WeatherOptions >> 4); break;   // 95B0
                case 7: menu.Cursor = (byte)(cpu.WeatherDirection & 0x03); break;   // 95BF
                case 8: menu.Cursor = (byte)((cpu.WeatherDirection & 0x0C) >> 2); break;   // 95CA
                case 9: menu.Cursor = (byte)((cpu.WeatherDirection & 0x30) >> 4); break;   // 95D7
            }
        }

        /// <summary>05:95E6: EC8F over 05:95EC by the state; rows 2..9 store the cursor into their option bits.</summary>
        public static void RowFromCursor(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            int state = menu.State;
            if (state > 9) throw new NotSupportedException($"05:95E6 state ${state:X2} is outside the 05:95EC table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x95EC, state);
            int c = menu.Cursor;
            switch (state)
            {
                case 2: cpu.Continent = (byte)(c & 0x03); break;               // 9601
                case 3: cpu.Surface = (byte)((cpu.Surface & 0xF0) | c); break;   // 960C
                case 4: cpu.Surface = (byte)((cpu.Surface & 0x0F) | ClassicHalfTimeMenu.Read(ram, rom, 0x962E + (c & 0x03))); break;   // 961A
                case 5: cpu.WeatherOptions = (byte)((cpu.WeatherOptions & 0xF0) | (c & 0x0F)); break;   // 9632
                case 6: cpu.WeatherOptions = (byte)((cpu.WeatherOptions & 0x0F) | ((c & 0x0F) << 4)); break;   // 9648
                case 7: cpu.WeatherDirection = (byte)((cpu.WeatherDirection & 0xFC) | (c & 0x03)); break;   // 9662
                case 8: cpu.WeatherDirection = (byte)((cpu.WeatherDirection & 0xF3) | ((c & 0x03) << 2)); break;   // 9678
                case 9: cpu.WeatherDirection = (byte)((cpu.WeatherDirection & 0xCF) | ((c & 0x03) << 4)); break;   // 9690
            }
        }

        /// <summary>05:96AA: eight tiles of 05:96F7[state] at cursor · 8 into $06B9, length 8, the row's PPU address from
        /// 05:96E7[2 · (state − 2)] into $06B7/$06B6.</summary>
        public static void RowText(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            int s = (menu.State << 1) & 0xFF;
            scratch[0x32] = ClassicHalfTimeMenu.Read(ram, rom, 0x96F7 + s);     // 96AA..96B7
            scratch[0x33] = ClassicHalfTimeMenu.Read(ram, rom, 0x96F8 + s);
            int text = scratch[0x32] | scratch[0x33] << 8;
            int y = (menu.Cursor << 3) & 0xFF;                                  // 96B9..96BF
            for (int x = 0; x < 8; x++, y = (y + 1) & 0xFF)                     // 96C0..96CB
                menu.Second.Tile(x) = ClassicHalfTimeMenu.Read(ram, rom, text + y);
            int r = (((menu.State - 2) & 0xFF) << 1) & 0xFF;                    // 96CD..96D4
            menu.Second.Length = 8;                                             // 96D5..96D7
            menu.Second.AddressLow = ClassicHalfTimeMenu.Read(ram, rom, 0x96E7 + r);
            menu.Second.AddressHigh = ClassicHalfTimeMenu.Read(ram, rom, 0x96E8 + r);
        }
    }
}
