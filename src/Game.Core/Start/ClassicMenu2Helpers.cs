using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Helpers of menu sub-screen 2 (05:871A) — E3.3.e.1.h: the setup 05:8731 and the state tables 05:87DC
    /// (8205 over 05:87DF).
    /// </summary>
    public static class ClassicMenu2Helpers
    {
        /// <summary>05:8731: cursor off, $61 := 5, $052C := 0, sprite palettes $05AE/$05AF := 1, sprite banks
        /// $26/$27, EE9A, the screen drawn with rendering off (8953, shared with menu 9), sound $0A.</summary>
        public static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            menu.Cursor = 0xFF;                                                 // 8731..8733
            cpu.Slot(0).SpriteSet = 0x05;                                      // 8736..8738
            cpu.Team(0).Identity = 0x00;                                       // 873B..873D
            cpu.SpritePalette(0) = cpu.SpritePalette(1) = 0x01;               // 8740..8745
            cpu.SpriteBank(0) = 0x26;                                          // 8748..874E
            cpu.SpriteBank(1) = 0x27;
            ClassicNmi.SpriteBanks(ram);                                        // 8751 C00B -> EE9A
            ClassicMenuScreen9.Draw(ram, rom);                                  // 8754 JSR 8953
            ClassicSoundEffects.Request(ram, 0x0A, rom);                        // 8757..8759 C002 -> C2E4
        }

        /// <summary>05:87DC: <c>JSR 8205</c> with the table 05:87DF ($30/$31, $2C..$2F from [$05C9 · 4]).</summary>
        public static void Tables(Span<byte> ram, ClassicPrgRom rom) => ClassicHalfTimeMenu.Tables(ram, rom, 0x87DF);
    }
}
