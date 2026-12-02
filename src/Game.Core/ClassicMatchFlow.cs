using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:C91A, literal port: after a fade-out, clears the status bar $05F8, the wind
    /// ($05FD, $05FF..$0602), sets $05F5 = $05FA = $FF and chooses the next screen by
    /// sub-screen $59:
    /// <list type="bullet">
    /// <item>3 (cut-scene): in the $57 bit-5 mode $05CC++ and 4 when $5C bit 1, else 0;
    /// otherwise 0 when $5C bit 5, 4 when ($5C &amp; $0F) ≠ 0 (goal), 7 at the first half end
    /// ($0559 = 0), 9 when the scores differ, $0B on a draw.</item>
    /// <item>5 → 0; 8 → screen 2 / sub-screen 4 with $0559++; $0C → 0 with $57 |= $20.</item>
    /// <item>$0A: without $57 bit 7 → screen 2 / 1; otherwise by $054A and the possession flag
    /// $052A: screen 3 / 0 with result $061F, or screen 2 / $0E with $5B = 3 ($054A++ first
    /// on one path).</item>
    /// <item>Paths through C9FA copy, with $57 bit 7, the control low nibble $0650+2i of the
    /// six slots to $05D5 + player number $0532+2i.</item>
    /// </list>
    /// Gameplay names are working hypotheses (the screens after a draw and the result codes
    /// need recordings).
    /// </summary>
    public static class ClassicMatchFlow
    {
        /// <summary>The half that has just ended is followed by another one: $0559 = 0 in the original, the match's rules otherwise
        /// (<see cref="Flow.MatchRules"/> of the step running on this thread).</summary>
        public static bool HalfContinues(ReadOnlySpan<byte> ram) =>
            ClassicStepState.Current?.Rules is { } rules ? rules.HalfContinues(ram) : ram[0x559] == 0;

        /// <summary>07:C91A with the match's rules, if any.</summary>
        internal static void NextSubScreen(Span<byte> ram, ClassicPrgRom rom)
        {
            byte previous = ram[0x59];
            bool series = (ram[0x57] & 0x20) != 0;
            NextSubScreen(ram);
            ClassicStepState? state = ClassicStepState.Current;
            if (state?.Rules != null)
            {
                if (previous == 0x03 && series) state.Kick = Flow.Penalties.Next(state.Kick); // with $05CC++
                else if (previous == 0x0C) state.Kick = 0;                      // the shootout after a level match
            }
            if (state?.Rules is { } rules && rules.AfterScreen(ram, rom, previous)) state.HalfBreak = true;
        }

        /// <summary>07:C91A.</summary>
        public static void NextSubScreen(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x5F8] = 0;
            ram[0x5FD] = 0;
            ram[0x5FF] = ram[0x600] = ram[0x601] = ram[0x602] = 0;
            ram[0x5F5] = 0xFF;
            ram[0x5FA] = 0xFF;
            switch (ram[0x59])
            {
                case 0x03:
                    if ((ram[0x57] & 0x20) != 0)
                    {
                        ram[0x5CC]++;
                        ram[0x59] = (ram[0x5C] & 0x02) != 0 ? (byte)4 : (byte)0;
                    }
                    else if ((ram[0x5C] & 0x20) != 0) ram[0x59] = 0;
                    else if ((ram[0x5C] & 0x0F) != 0) ram[0x59] = 4;
                    else if (ram[0x559] == 0) ram[0x59] = 7;
                    else ram[0x59] = ram[0x52E] != ram[0x52F] ? (byte)9 : (byte)0x0B;
                    return;
                case 0x05:
                    ram[0x59] = 0;
                    return;
                case 0x08:
                    ram[0x58] = 2;
                    ram[0x59] = 4;
                    ram[0x559]++;
                    CopyControl(ram);
                    return;
                case 0x0A:
                    if (ram[0x57] < 0x80) { ram[0x58] = 2; ram[0x59] = 1; return; }
                    int state = ram[0x54A];
                    if (state < 0x80)
                    {
                        int result;
                        if (state == 0x03) result = (ram[0x52A] & 0x01) != 0 ? 0 : 1;
                        else if ((ram[0x52A] & 0x01) == 0) result = 2;
                        else { ram[0x54A]++; result = -1; }
                        if (result >= 0)
                        {
                            ram[0x61F] = (byte)result;
                            ram[0x58] = 3;
                            ram[0x59] = 0;
                            return;
                        }
                    }
                    ram[0x58] = 2;                                         // C9EE
                    ram[0x59] = 0x0E;
                    ram[0x5B] = 3;
                    CopyControl(ram);
                    return;
                case 0x0C:
                    ram[0x57] |= 0x20;
                    ram[0x59] = 0;
                    return;
            }
        }

        /// <summary>
        /// 07:CA58: score-gap code $0630 for the next screen. $1C/$1D = the BCD scores
        /// $052E/$052F; when their tens digits differ, 4 is added to team 0's score if team 1's tens
        /// are larger, otherwise to team 1's (as the code does, not a decimal correction). With $57
        /// bit 7 and $052A bit 0: gap 0 or negative → 0, 1 → 1, 2 → $81, more → $80; with $57 bit 7
        /// only: draw → 2, behind → $82, ahead → 0; without $57 bit 7 the absolute gap → 0/1/$81/$80.
        /// </summary>
        public static void ScoreGap(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            int s0 = ram[0x52E], s1 = ram[0x52F];
            ram[0x1C] = (byte)(s0 & 0xF0);
            if ((s1 & 0xF0) == ram[0x1C]) { ram[0x1C] = (byte)s0; ram[0x1D] = (byte)s1; }
            else if ((s1 & 0xF0) >= ram[0x1C]) { ram[0x1C] = (byte)(s0 + 4); ram[0x1D] = (byte)s1; }
            else { ram[0x1D] = (byte)(s1 + 4); ram[0x1C] = (byte)s0; }
            int d = (ram[0x1C] - ram[0x1D]) & 0xFF;
            byte code;
            if (ram[0x57] >= 0x80)
            {
                if ((ram[0x52A] & 0x01) != 0) code = Gap(d, negativeIsZero: true);
                else code = d >= 0x80 ? (byte)0x82 : d == 0 ? (byte)0x02 : (byte)0x00;
            }
            else
            {
                if (d >= 0x80) d = (-d) & 0xFF;                                // EOR #$FF / ADC #1
                code = Gap(d, negativeIsZero: false);
            }
            ram[0x630] = code;
        }

        // CAA5..CAEA
        private static byte Gap(int d, bool negativeIsZero)
        {
            if ((negativeIsZero && d >= 0x80) || d == 0) return 0x00;
            if (d == 0x01) return 0x01;
            if (d == 0x02) return 0x81;
            return 0x80;
        }

        /// <summary>07:E7D9: the puddle map pointer $40/$41 from 01:8014[$05E5] (bank 01 switched in and back).</summary>
        public static void FieldMap(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int y = (ram[0x5E5] << 1) & 0xFF;
            ram[0x40] = rom.ReadByte(ClassicRomAddress.Source(1, (ushort)(0x8014 + y)));
            ram[0x41] = rom.ReadByte(ClassicRomAddress.Source(1, (ushort)(0x8015 + y)));
            ram[0x4E] = 6;                                                     // EED3 register shadow
        }

        /// <summary>07:CA1F without its screen calls (ECA9, EE71, ECC1): camera at ($0100, 0), sprite limit, background banks.</summary>
        public static void ResetCamera(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x56] = 0xF0;
            ram[0x5BC] = 0x64;
            ram[0x5BD] = 0x66;
            ram[0xEC] = ram[0xEE] = ram[0xEF] = ram[0xF0] = ram[0xF2] = ram[0xF3] = 0;
            ram[0xED] = ram[0xF1] = 1;                                         // then $A000 = 0 (mirroring)
        }

        // C9FA
        private static void CopyControl(Span<byte> ram)
        {
            if (ram[0x57] < 0x80) return;
            for (int x = 0; x < 0x0C; x += 2)
                ram[0x5D5 + ram[0x532 + x]] = (byte)(ram[0x650 + x] & 0x0F);
        }
    }
}
