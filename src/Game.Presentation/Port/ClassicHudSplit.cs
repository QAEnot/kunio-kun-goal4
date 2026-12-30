using System;
using System.Collections.Generic;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>A register access of the IRQ handler at a scanline and dot. <c>Address</c> $2002 with value 0 is a read.</summary>
    public readonly struct RasterWrite
    {
        public RasterWrite(int line, int dot, int address, byte value) { Line = line; Dot = dot; Address = address; Value = value; }
        public int Line { get; }
        public int Dot { get; }
        public int Address { get; }
        public byte Value { get; }
        public override string ToString() => $"{Line}:{Dot} {Address:X4}={Value:X2}";
    }

    /// <summary>
    /// 07:FCD9, the HUD split IRQ handler (MMC3 counter at line 184): its RAM effects and its register accesses with
    /// the scanline and dot at which the console performs them, for <c>ScanlineRenderer</c>'s dot hook. Whether the
    /// IRQ is taken at all (CPU I flag) is decided by the caller (E4.3.n).
    /// </summary>
    /// <remarks>
    /// Timing: the dots are the IRQ entry dot plus the handler's 6502 cycle counts (3 dots per cycle, each access on
    /// the last cycle of its instruction, taken branches across a page +1). Mesen 2.1.1 dumps
    /// (research/traces/ppu, private) confirm it: within a frame every access lands exactly on the cycle model; frames
    /// differ only by the IRQ entry latency. The entry is anchored at the median of the dumps (first <c>$E000</c> at
    /// 184:7). Medians of the 17 FD4C frames (m-scout-15517/24547/6496 f2,f3,f4,f120,f400,f900 except 24547-f400) and
    /// the one FD0F frame (m-scout-24547-f400), absolute dot = (line − 184)·341 + dot:
    /// <code>
    /// access        FD4C median  model   FD0F frame  model(+its entry −3)
    /// E000 #1         7            7        4           4
    /// E001           19           19       16          16
    /// E000 #2       145          145      184         184   ($59 = 3 route, +14 cycles)
    /// 2002 read     175          175      214         214
    /// 2005 / 2005   193 / 205    193/205  232 / 244   232/244
    /// 2000          241          241      286         286   (FD0F: ORA #2, +2 cycles)
    /// 2002 read     253          253      298         298
    /// 2006 / 2006   271 / 289    271/289  316 / 334   316/334
    /// 8000 / 8001   328 / 340    328/340  346 / 358   346/358
    /// 8000 / 8001   358 / 376    358/376  376 / 394   376/394
    /// EED3 8000/8001 544 / 586   544/586  562 / 604   562/604
    /// EED3 8000/8001 616 / 647   616/646  634 / 664   634/664   (647: median of 17 with one stalled frame)
    /// 8000 restore  (line 186)   757      (line 186)  775       (15517-f2 at 186:74, 24547-f400 at 186:93: both exact)
    /// </code>
    /// Not in the dumps, from the cycle model only (hypothesis): the <c>$59</c> = 1 route to FD0F (−4 cycles against
    /// FD4C), the <c>$59</c> = 3 route that falls through to FD4C (+15), and <c>$052D</c> bit 6 (+1 cycle from the R0 write on).
    /// </remarks>
    public static class ClassicHudSplit
    {
        /// <summary>Absolute dot (from line 184, dot 0) of the first <c>$E000</c> write, median of the dumps.</summary>
        public const int EntryDot = 7;

        /// <summary>The handler with the median IRQ latency.</summary>
        public static IReadOnlyList<RasterWrite> Run(Span<byte> ram, int interruptedSourceBank) => Run(ram, interruptedSourceBank, 0);

        /// <summary>
        /// The handler; <paramref name="latencyDots"/> shifts the whole schedule (the IRQ entry latency of one frame,
        /// 0 = the median). <paramref name="interruptedSourceBank"/> is the source bank (0..6) mapped at $8000-$BFFF when
        /// the IRQ fires: the handler reads its id at $BFFF and maps it back on exit (07:EED3).
        /// </summary>
        public static IReadOnlyList<RasterWrite> Run(Span<byte> ram, int interruptedSourceBank, int latencyDots)
        {
            ClassicRam.Validate(ram);
            if ((uint)interruptedSourceBank > 6) throw new ArgumentOutOfRangeException(nameof(interruptedSourceBank), "07:EED3 maps source banks 0..6 only.");
            var game = new ClassicImage(ram);
            var video = new ClassicVideoState(ram);
            var writes = new List<RasterWrite>();
            int dot = EntryDot + latencyDots;
            void At(int cycles, int address, int value)
            {
                dot += cycles * 3;
                writes.Add(new RasterWrite(184 + dot / 341, dot % 341, address, (byte)value));
            }

            // FCD9-FCDD push A, X, Y; A = Y (TYA) is written to $E000/$E001, the mapper ignores the value. The
            // interrupted Y is CPU state the port does not have: reported as 0.
            At(0, 0xE000, 0);                                                       // FCDE
            At(4, 0xE001, 0);                                                       // FCE1
            int saved4E = game.BankSelect;                                          // FCE4-FCE6 (and $BFFF, $0C, $0D pushed)
            int s = game.Subscreen;                                                 // FCF1
            bool upper;                                                             // FD0F (status bar from $2AE0) vs FD4C ($2A00)
            int route, a;                                                           // cycles from the E001 write to the next STA $E000; A there
            if (s == 1) { upper = true; route = 34; a = s; }                        // FCF5 BEQ taken across the page
            else if (s != 3) { upper = false; route = 38; a = s; }                  // FCF9 BNE taken across the page
            else
            {
                a = (game.MatchFlags & 0x03) | (ClassicMatchFlow.HalfContinues(ram) ? 0 : game.HalfIndex) | game.Restart; // FCFB-FD02
                upper = a != 0;                                                     // FD05
                route = upper ? 52 : 54;                                            // FD05 BNE taken / FD07 JMP
            }
            At(route + 4, 0xE000, a);                                               // FD0F / FD4C STA $E000 (write on its 4th cycle): no more IRQs this frame
            At(10, 0x2002, 0);                                                      // LDX #0, DEX, BPL (falls through), LDA $2002
            At(6, 0x2005, 0);                                                       // LDX #0, STX $2005
            At(4, 0x2005, 0);
            if (upper)
            {
                game.ControlShadow = (byte)((game.ControlShadow & 0xFC) | 0x02);    // FD22-FD28
                At(14, 0x2000, game.ControlShadow);                                 // FD2A
                At(4, 0x2002, 0);                                                   // FD2D
                At(6, 0x2006, 0x2A);                                                // FD30-FD32
                At(6, 0x2006, 0xE0);                                                // FD35-FD37
                At(4, 0x8000, 0x00);                                                // FD3A
                At(4, 0x8001, 0x00);                                                // FD3D: R0 := 0
                At(6, 0x8000, 0x01);                                                // FD40-FD41
                At(6, 0x8001, 0x10);                                                // FD44-FD46: R1 := $10
            }
            else
            {
                game.ControlShadow &= 0xFC;                                         // FD5F-FD63
                At(12, 0x2000, game.ControlShadow);                                 // FD65
                At(4, 0x2002, 0);                                                   // FD68
                At(6, 0x2006, 0x2A);                                                // FD6B-FD6D
                At(6, 0x2006, 0x00);                                                // FD70-FD72
                bool v = (game.Team(1).Identity & 0x40) != 0;                       // FD75-FD7A BIT $052D / BVC
                At(v ? 14 : 13, 0x8000, 0x00);                                      // FD7E
                At(4, 0x8001, v ? 0x06 : 0x04);                                     // FD81: R0 := 4 or 6
                At(6, 0x8000, 0x01);                                                // FD84-FD85
                At(6, 0x8001, 0x02);                                                // FD88-FD89: R1 := 2
            }
            video.SplitCount++;                                                     // FD0A INC $55
            // FD0C JMP FCC3: PLA/STA $0D, PLA/STA $0C (values unchanged), PLA = bank id, JSR EED3.
            int bank = interruptedSourceBank;
            game.BankSelect = 7;                                                    // EED7-EED9
            At(56, 0x8000, 7);                                                      // EEDC
            At(14, 0x8001, (bank << 1) | 1);                                        // EEE6
            game.BankSelect = 6;                                                    // EEE9-EEEB
            At(10, 0x8000, 6);                                                      // EEEE
            At(10, 0x8001, bank << 1);                                              // EEF5
            game.BankSelect = (byte)saved4E;                                        // FCCD-FCCE
            At(37, 0x8000, saved4E);                                                // FCD0, then PLA/TAY/PLA/TAX/PLA/RTI
            return writes;
        }
    }
}
