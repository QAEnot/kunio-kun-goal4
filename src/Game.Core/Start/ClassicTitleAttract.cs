using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// The title's attract demo — E3.3.e.1.e (research/notes/DEMO_MODE.md): title sub-screen 4 (02:ABFE) prepares a
    /// computer-vs-computer match and the match screen's gate 07:C4DB ends it on Start/Select (title sub-screen 8) or
    /// when the timer <c>$0589</c>/<c>$058A</c> runs out (sub-screen 5).
    /// </summary>
    public static class ClassicTitleAttract
    {
        /// <summary>02:ABFE: mode $57 := 1, screen 0/0, timer (0, 3), demo flag $058B and team 0 := $80, team 1 =
        /// (RNG &amp; $0F) | $81, players 0,0,1,1,…,5,5; far $2B (BB47), far $2C (BB84), far $1F (team stats);
        /// $4F := $C0.</summary>
        public static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            cpu.Mode = 0x01;                                                   // ABFE..AC00
            cpu.Screen = cpu.Subscreen = 0;                                   // AC03..AC07
            menu.TimerLow = 0;                                                  // AC09
            menu.TimerHigh = 0x03;                                              // AC0C..AC0E
            cpu.Attract = cpu.Team(0).Identity = 0x80;                        // AC11..AC16
            cpu.Team(1).Identity = (byte)((NesRandom.Next(ram) & 0x0F) | 0x81);   // AC19..AC20 C005 -> EE35
            for (int x = 0; x < 0x0C; x += 2)                                   // AC23..AC33
                cpu.Roster(x) = cpu.Roster(x + 1) = (byte)(x >> 1);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x2B);                     // AC35 JSR AA25 (far $2B = 05:8009 -> BB47)
            ClassicStartReset.Initialize(ram, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x2C);                     // AC38 JSR AA2A (far $2C = 05:800C -> BB84)
            ClassicSecondHalfSetup.Run(ram, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1F);                     // AC3B JSR AA11 (far $1F)
            ClassicTeamStats.Run(ram, rom);
            cpu.InterruptFlags = 0xC0;                                         // AC3E..AC40
        }

        /// <summary>07:C4DB, called by the match screen 07:C506 while <c>$058B</c> bit 7 is set. Returns true when it left
        /// the match (PLA / PLA / RTS: the match sub-screen does not run): Start/Select (<c>$08</c> &amp; $30) → title
        /// sub-screen 8; otherwise <c>$0589</c>−1, and when that is 0 <c>$058A</c>−1, both 0 → sub-screen 5. Leaving fades
        /// out (D047, D062), then <c>$59</c> = the chosen sub-screen, <c>$4F</c> := $80, <c>$58</c> := 1.</summary>
        public static bool Gate(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            int y = 8;                                                          // C4DB
            if ((cpu.PadPress(0) & 0x30) == 0)                                 // C4DD..C4E1
            {
                y = 5;                                                          // C4E3
                if (--menu.TimerLow != 0) return false;                         // C4E5..C4E8
                if (--menu.TimerHigh != 0) return false;                        // C4EA..C4ED
            }
            scratch[0x2B] = (byte)y;                                            // C4EF
            // C4F1 JSR D047, C4F4 JSR D062: the NMIs of the match screen (07:FC3D) are modelled as in the match step
            // (ClassicNmi.Frame: weather, sound); their VRAM part (EFAD's HUD paths F0B4/D61A/F340) is presentation.
            ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);
            cpu.Subscreen = scratch[0x2B];                                     // C4F7..C4F9
            cpu.InterruptFlags = 0x80;                                         // C4FB..C4FD
            cpu.Screen = 1;                                                    // C4FF..C501
            return true;                                                        // C503 PLA / PLA / RTS
        }
    }
}
