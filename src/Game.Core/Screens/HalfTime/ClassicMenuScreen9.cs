using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen 9 of far $12 (05:8893), opened from the half-time menu (05:92BF option 8; 9 is
    /// replaced by $0F when $054A bit 7 is clear). It draws, with NMI and rendering off, marks for the 12
    /// bytes $053E+ (05:89FA order), three decimal numbers ($0558, $0557, $0555) and a ten-digit code
    /// computed by 05:B8A5 into $2C..$35 and copied to $046E..$0477 (uses the random number 07:EE35).
    /// States $05C9 (05:88A8): 0 fade-in, 1 pad 1 A/B/Select/Start → sound $33 and back to the half-time
    /// menu (D047/D062, $59 := 4), 2 RTS. Hypothesis: the password screen.
    /// </summary>
    public static class ClassicMenuScreen9
    {
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.Subscreen < 0x80)
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 80DF
                Draw(ram, rom);                                                 // 8953
                ClassicSoundEffects.Request(ram, 0x02, rom);
            }
            if (menu.State > 2)
                throw new NotSupportedException($"Menu 9 state $05C9 = {menu.State:X2} is outside the 05:88A8 table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x88A8, menu.State);
            if (menu.State == 0)
            {
                if (cpu.FadeFlags >= 0x80) menu.State++;                       // 88AC
                ClassicFade.Step(ram, rom);
            }
            else if (menu.State == 1 && (cpu.PadPress(0) & 0xF0) != 0)         // 88BA
            {
                ClassicSoundEffects.Request(ram, 0x33, rom);
                ClassicHalfTimeMenu.FadeOutToEnd(ram, rom);
                cpu.Subscreen = 4;
            }
        }

        // 8953
        internal static void Draw(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            ClassicNmi.PpuRoutine(ram, 5, 0x8953);                              // marks and numbers: direct PPU writes
            RenderingOff(ram);
            for (int x = 0; x < 0x0C; x++)
            {
                int y = ClassicHalfTimeMenu.Bank05(rom, 0x89FA + x * 2);
                scratch[0x1C] = cpu.LeagueResult(y);
                int n = scratch[0x1C] & 3;
                if (n == 0) continue;
                scratch[0x1D] = (byte)n;
                for (int i = 0; i < n; i++) scratch[0x1C] <<= 1;                // tiles $16/$17 by bit 7, ASL $1C
            }
            Results(ram, rom);
        }

        /// <summary>05:8947: 8953 without the marks (JMP 899E).</summary>
        internal static void DrawResults(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicNmi.PpuRoutine(ram, 5, 0x8947);                              // numbers: direct PPU writes
            RenderingOff(ram);
            Results(ram, rom);
        }

        private static void RenderingOff(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // C011 -> ECA9: ECBA..ECBC (E4.11)
            cpu.ControlShadow &= 0x7F;                                         // C011 -> ECA9
            cpu.ControlShadow &= 0x7F;                                         // C017 -> EE71
            cpu.MaskShadow &= 0xE7;                                            // C01D -> ECC1
        }

        // 899E..89E0: the three numbers, the password (B8A5, 8A6D, 8A79), EFAD, rendering on.
        private static void Results(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            Number(ram, cpu.LeagueWins);                                       // 8A11, 8A34
            Number(ram, cpu.LeagueLosses);
            Number(ram, cpu.LeaguePoints);
            Code(ram, rom);                                                     // B8A5
            for (int y = 9; y >= 0; y--) menu.Password(y) = scratch[0x2C + y];   // 8A6D
            ClassicMenuScreen1.PasswordText(ram);                               // 8A79 (leaves $1C = $0A)
            menu.First.Length = 0x0C; menu.First.AddressLow = 0x6B; menu.First.AddressHigh = 0x23;   // 89C8..89D4
            ClassicVramFlush.Run(ram);                                          // C06B -> EFAD
            cpu.MaskShadow |= 0x18;                                            // C01A -> ECCB
            cpu.ControlShadow |= 0x80;                                         // C014 -> EE65
        }

        // 8A11 (A = value: $30 units, $31 tens, $32 hundreds by repeated subtraction) and 8A34 (digits to
        // the PPU, leading zeros as tile 2; $30 |= $80, $21 = -(nonzero digits)).
        private static void Number(Span<byte> ram, byte value)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x30] = value;
            scratch[0x31] = scratch[0x32] = 0;
            while (scratch[0x30] >= 10)
            {
                scratch[0x30] -= 10;
                if (++scratch[0x31] == 10) { scratch[0x31] = 0; scratch[0x32]++; }
            }
            scratch[0x21] = 0;
            scratch[0x30] |= 0x80;
            for (int y = 2; y >= 0; y--)
                if (scratch[0x30 + y] != 0) scratch[0x21]--;
        }

        // B8A5: $2C..$35 from the 12 bytes $053E+ (bits 5..7 counted, two per digit), $0555, a 6-bit
        // checksum and the random number EE35.
        private static void Code(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            for (int x = 9; x >= 0; x--) scratch[0x2C + x] = 0;
            for (int x = 0; x < 0x0C; x++)
            {
                int a = cpu.LeagueResult(x) & 0xE0, count = 0;
                do { if (a >= 0x80) count++; a = (a << 1) & 0xFF; } while (a != 0);
                scratch[0x1C] = (byte)count;
                if ((x & 1) != 0) scratch[0x1C] = (byte)(scratch[0x1C] << 2);
                scratch[0x2C + (x >> 1)] |= scratch[0x1C];
            }
            scratch[0x32] = (byte)((cpu.LeaguePoints & 0xF0) >> 4);
            scratch[0x33] = (byte)(cpu.LeaguePoints & 0x0F);
            scratch[0x1C] = 0;                                                  // B98D
            for (int y = 0; y < 8; y++) scratch[0x1C] = (byte)((scratch[0x2C + y] + scratch[0x1C]) & 0x3F);
            scratch[0x35] = (byte)((scratch[0x1C] >> 2) & 0x0F);
            scratch[0x34] = (byte)(scratch[0x1C] & 3);
            scratch[0x1C] = (byte)(NesRandom.Next(ram) & 0x0C);                 // C005 -> EE35
            scratch[0x34] |= scratch[0x1C];
            scratch[0x1C] <<= 1;
            for (int x = 7; x >= 0; x--) Scramble(ram, rom, x);
            Scramble(ram, rom, 9);
        }

        // B9A1: $2C,X = ($2C,X + 05:B9C4[(X & 7) | $1C]) & $0F.
        private static void Scramble(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            int y = (x & 7) | scratch[0x1C];
            scratch[0x2C + x] = (byte)((scratch[0x2C + x] + ClassicHalfTimeMenu.Bank05(rom, 0xB9C4 + y)) & 0x0F);
        }
    }
}
