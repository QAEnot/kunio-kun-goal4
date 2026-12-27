using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// 07:EFAD..EFE2 (VRAM work of the NMI): on a match screen (<c>$58</c> = 0) picks the frame-0/1/2 match work by
    /// <c>$51</c> for sub-screens 1..4 and 6, far call <c>$04</c> (01:B0B9) for sub-screens 5, 8 and $0A while
    /// <c>$05E8</c> ≠ 0, and the VRAM queues (07:EFE5) otherwise.
    /// </summary>
    public static class ClassicVramDispatch
    {
        private const int Screen = 0x58;            // номер_экрана
        private const int SubScreen = 0x59;         // подтип_экрана
        private const int FrameDelay = 0x51;        // fps_delay
        private const int FootprintHi = 0x5E8;      // footprint_ppu_hi
        private const int FootprintsCall = 0x04;    // far call id of 01:B0B9

        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus) => Run(ram, rom, bus, 6);

        /// <summary>As <see cref="Run(Span{byte}, ClassicPrgRom, PpuBus)"/> with source bank
        /// <paramref name="mappedSourceBank"/> (0..6) at $8000: far call $04 saves and restores that bank.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int mappedSourceBank, bool finishMatchUploads = false)
        {
            ClassicRam.Validate(ram);
            if ((uint)mappedSourceBank > 6) throw new ArgumentOutOfRangeException(nameof(mappedSourceBank));
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            int sub = ram[SubScreen];
            if (ram[Screen] != 0 || sub == 0) { ClassicVramUpload.Queues(ram, bus); return; }   // EFAD-EFB3
            if (sub < 0x05 || sub == 0x06) { MatchFrame(ram, rom, bus, finishMatchUploads); return; } // EFB5-EFB7, EFBD-EFBF
            if (sub == 0x05 || sub == 0x08 || sub == 0x0A)                                      // EFB9-EFC7
            {
                if (ram[FootprintHi] == 0) ClassicVramUpload.Queues(ram, bus);                  // EFCC-EFCF
                else Footprints(ram, rom, bus, mappedSourceBank);                                                 // EFD1
                return;
            }
            ClassicVramUpload.Queues(ram, bus);                                                 // EFC9
        }

        // EFD4-EFE2
        private static void MatchFrame(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, bool finishMatchUploads)
        {
            // At 30/60 Hz the last NMI also runs the remaining phases in order. Phase 2
            // drains the palette queue, including each step of the kickoff fade.
            int delay = ram[FrameDelay];
            int last = finishMatchUploads ? 2 : delay;
            if (delay == 0) ClassicStatusBar.Frame0(ram, rom, bus);             // EFD4-EFD8
            if (delay <= 1 && last >= 1) ClassicVramUpload.Frame1Hud(ram, bus); // EFDB-EFDF
            if (last >= 2) ClassicVramUpload.Frame2(ram, bus);                  // EFE2
        }

        // C244 -> C344..C36C: the bank at $8000 (its id byte $BFFF) is saved, bank 01
        // is mapped, 01:8000 (JMP B0B9) runs, then the saved bank is mapped back. $F6/$F7 and $4E as FarCallEffects.
        private static void Footprints(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int mapped)
        {
            int saved = rom.ReadByte(ClassicRomAddress.Source(mapped, 0xBFFF));  // C346
            int target = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xC370 + FootprintsCall * 2)));
            ClassicBanks.SwitchPrg(ram, bus, target);                           // C350-C353
            ClassicFootprints.Run(ram, rom, bus);                               // C35F -> 01:8000 -> B0B9
            ClassicBanks.SwitchPrg(ram, bus, saved);                            // C368-C369
            ClassicCpuSpace.FarCallEffects(ram, rom, FootprintsCall);           // C359, C362-C363
        }
    }
}
