using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// The title and the start menus in the main loop — E3.3.e.1.o: screen 1 (07:C25D → far $18 → 02:AA6B, table
    /// 02:AA70) and the far $12 sub-screens of screen 2 that lead to a match (05:8055, table 05:805A): 0 (8083,
    /// <c>$59</c> := 1), 1 (8338), 2 (871A), 3 (8DBC), 5 (8ABE), 6 (9357), C (A778, shared with D) and E (B2B2).
    /// </summary>
    public static class ClassicStartScreens
    {
        /// <summary>True when <see cref="Title"/> covers the current title sub-screen ($58 = 1).</summary>
        public static bool HandlesTitle(ReadOnlySpan<byte> ram) => ClassicImage.From(ram).Subscreen <= 0x0B;

        /// <summary>True when <see cref="Menu"/> covers the current far $12 sub-screen ($59 &amp; $7F).</summary>
        public static bool HandlesMenu(ReadOnlySpan<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            int sub = cpu.Subscreen & 0x7F;
            return sub <= 0x03 || sub == 0x05 || sub == 0x06 || sub == 0x0C || sub == 0x0E;
        }

        /// <summary>07:C25D (<c>LDA #$18 / JMP C344</c>): the far call's effects, then 02:AA6B.</summary>
        public static void Title(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            if (!HandlesTitle(ram)) throw new NotSupportedException($"Title sub-screen ${cpu.Subscreen:X2} is not ported.");
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x18);
            ClassicTitleSetup.Step(ram, rom);
        }

        /// <summary>05:8055 for the start sub-screens, after its EC8F dispatch (the caller applies the far $12 wrapper
        /// and the dispatch).</summary>
        public static void Menu(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            switch (cpu.Subscreen & 0x7F)
            {
                case 0x00: cpu.Subscreen = 1; break;                           // 8083..8088
                case 0x01: ClassicMenuScreen1.Step(ram, rom); break;            // 808B -> 8338
                case 0x02: ClassicMenuScreen2.Step(ram, rom); break;            // 8091 -> 871A
                case 0x03: ClassicMenuScreen3.Step(ram, rom); break;            // 8097 -> 8DBC
                case 0x05: ClassicMenuScreen5.Step(ram, rom); break;            // 80A3 -> 8ABE
                case 0x06: ClassicMenuScreen6.Step(ram, rom); break;            // 80A9 -> 9357
                case 0x0C: ClassicMenuScreen0D.Step(ram, rom); break;           // 80CD -> A778 (as sub D)
                case 0x0E: ClassicMenuScreen0E.Step(ram, rom); break;           // 80D3 -> B2B2
                default: throw new NotSupportedException($"Menu sub-screen ${cpu.Subscreen:X2} is not a start screen.");
            }
        }
    }
}
