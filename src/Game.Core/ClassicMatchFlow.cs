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
            ClassicStepState.Current?.Rules is { } rules ? rules.HalfContinues(ram) : ClassicImage.From(ram).HalfIndex == 0;

        /// <summary>07:C91A with the match's rules, if any.</summary>
        internal static void NextSubScreen(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            byte previous = cpu.Subscreen;
            bool series = (cpu.Mode & 0x20) != 0;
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
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.HudMode = 0;
            cpu.WindStrength = 0;
            cpu.WindXHigh = cpu.WindXLow = cpu.WindYHigh = cpu.WindYLow = 0;
            cpu.GoalFlag = 0xFF;
            cpu.HudUpload = 0xFF;
            switch (cpu.Subscreen)
            {
                case 0x03:
                    if ((cpu.Mode & 0x20) != 0)
                    {
                        cpu.ShootoutCounter++;
                        cpu.Subscreen = (cpu.MatchFlags & 0x02) != 0 ? (byte)4 : (byte)0;
                    }
                    else if ((cpu.MatchFlags & 0x20) != 0) cpu.Subscreen = 0;
                    else if ((cpu.MatchFlags & 0x0F) != 0) cpu.Subscreen = 4;
                    else if (cpu.HalfIndex == 0) cpu.Subscreen = 7;
                    else cpu.Subscreen = cpu.Team(0).Score != cpu.Team(1).Score ? (byte)9 : (byte)0x0B;
                    return;
                case 0x05:
                    cpu.Subscreen = 0;
                    return;
                case 0x08:
                    cpu.Screen = 2;
                    cpu.Subscreen = 4;
                    cpu.HalfIndex++;
                    CopyControl(ram);
                    return;
                case 0x0A:
                    if (cpu.Mode < 0x80) { cpu.Screen = 2; cpu.Subscreen = 1; return; }
                    int state = cpu.CupRound;
                    if (state < 0x80)
                    {
                        int result;
                        if (state == 0x03) result = (cpu.Team(0).SideFlags & 0x01) != 0 ? 0 : 1;
                        else if ((cpu.Team(0).SideFlags & 0x01) == 0) result = 2;
                        else { cpu.CupRound++; result = -1; }
                        if (result >= 0)
                        {
                            cpu.CareerResult = (byte)result;
                            cpu.Screen = 3;
                            cpu.Subscreen = 0;
                            return;
                        }
                    }
                    cpu.Screen = 2;                                         // C9EE
                    cpu.Subscreen = 0x0E;
                    cpu.NextSubscreen = 3;
                    CopyControl(ram);
                    return;
                case 0x0C:
                    cpu.Mode |= 0x20;
                    cpu.Subscreen = 0;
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
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            int s0 = cpu.Team(0).Score, s1 = cpu.Team(1).Score;
            cpu.Scratch[0x1C] = (byte)(s0 & 0xF0);
            if ((s1 & 0xF0) == cpu.Scratch[0x1C]) { cpu.Scratch[0x1C] = (byte)s0; cpu.Scratch[0x1D] = (byte)s1; }
            else if ((s1 & 0xF0) >= cpu.Scratch[0x1C]) { cpu.Scratch[0x1C] = (byte)(s0 + 4); cpu.Scratch[0x1D] = (byte)s1; }
            else { cpu.Scratch[0x1D] = (byte)(s1 + 4); cpu.Scratch[0x1C] = (byte)s0; }
            int d = (cpu.Scratch[0x1C] - cpu.Scratch[0x1D]) & 0xFF;
            byte code;
            if (cpu.Mode >= 0x80)
            {
                if ((cpu.Team(0).SideFlags & 0x01) != 0) code = Gap(d, negativeIsZero: true);
                else code = d >= 0x80 ? (byte)0x82 : d == 0 ? (byte)0x02 : (byte)0x00;
            }
            else
            {
                if (d >= 0x80) d = (-d) & 0xFF;                                // EOR #$FF / ADC #1
                code = Gap(d, negativeIsZero: false);
            }
            cpu.Slot(4).TargetXHigh = code;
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
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int y = (cpu.FieldVariant << 1) & 0xFF;
            cpu.Scratch[0x40] = rom.ReadByte(ClassicRomAddress.Source(1, (ushort)(0x8014 + y)));
            cpu.Scratch[0x41] = rom.ReadByte(ClassicRomAddress.Source(1, (ushort)(0x8015 + y)));
            cpu.BankSelect = 6;                                                     // EED3 register shadow
        }

        /// <summary>07:CA1F without its screen calls (ECA9, EE71, ECC1): camera at ($0100, 0), sprite limit, background banks.</summary>
        public static void ResetCamera(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.FixedHudLine = 0xF0;
            cpu.BackgroundBank(0) = 0x64;
            cpu.BackgroundBank(1) = 0x66;
            cpu.Camera.ScrollXLow = cpu.Camera.ScrollYLow = cpu.Camera.ScrollYHigh = cpu.Camera.ProjectionXLow = cpu.Camera.ProjectionYLow = cpu.Camera.ProjectionYHigh = 0;
            cpu.Camera.ScrollXHigh = cpu.Camera.ProjectionXHigh = 1;                                         // then $A000 = 0 (mirroring)
        }

        // C9FA
        private static void CopyControl(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Mode < 0x80) return;
            for (int x = 0; x < 0x0C; x += 2)
                cpu.Condition(cpu.Roster(x)) = (byte)(cpu.Slot(x).Control & 0x0F);
        }
    }
}
