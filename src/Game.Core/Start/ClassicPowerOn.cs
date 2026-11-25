using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Power-on: the reset handler 07:FD8F..FE0D and the runtime setup 07:C3D4..C477 up to the first pass of the main
    /// loop (C478), literal RAM effects (E3.3.e.1.a). PPU, APU and mapper writes are presentation and are not kept;
    /// the NMI waits go through <see cref="ClassicNmi"/> like every other wait of Core.
    /// <para>
    /// Input: the 2 KiB RAM image at power-on. It is never invented here: the RNG seed ($45/$46, FDED..FE0B) is read
    /// from it (stack page and $0070+), so the caller passes the image the console (or Mesen's power-on setting) has.
    /// </para>
    /// <para>
    /// Stack: the seed scan reads the stack page after the reset's first calls, so <see cref="Reset"/> writes the
    /// bytes those calls leave at $01F7..$01FF (return addresses, the PHA/PHP of 07:ECA9 and 07:EED3, the NMI frame).
    /// The NMI's pushed P assumes V = 0: V is last set by <c>BIT $2002</c> in the vblank waits (FDA4/FDA9), and the
    /// sprite-0 hit flag is clear while rendering is off. Later stack residue (after C3D4) is not modelled; 07:ED39
    /// clears $0100..$017F.
    /// </para>
    /// </summary>
    public static class ClassicPowerOn
    {
        /// <summary>Reset handler and runtime setup: FD8F..FE0D, then C3D4..C477.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom) => Run(ram, rom, null);

        /// <summary>As <see cref="Run(Span{byte}, ClassicPrgRom)"/>, with the NMIs of the power-on (the waits in EF64 and
        /// D036/D187, which take the first palette) reported to <paramref name="sink"/> for the picture. The RAM result is
        /// the same: the sound driver does not run (none of these NMIs reaches it before C478 in Core's model).</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, IClassicFrameSink? sink) => Run(ram, rom, sink, null);

        /// <summary>As <see cref="Run(Span{byte}, ClassicPrgRom, IClassicFrameSink?)"/>; the APU writes of the power-on
        /// (FDC2..FDCB: $4017 := $40, $4015 := $0F, which enables the four tone channels) go to <paramref name="apu"/>.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, IClassicFrameSink? sink, ClassicApu? apu)
        {
            using var nmi = ClassicNmi.Enter(rom, apu, false, sink);
            Reset(ram, rom);
            RuntimeSetup(ram, rom);
        }

        /// <summary>07:FD8F..FE0D (up to the <c>JMP C3D4</c>).</summary>
        public static void Reset(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ram[0x4C] = 0x08;                                                   // FD91..FD96: $2000 shadow
            ram[0x4D] = 0x06;                                                   // FD98..FD9D: $2001 shadow
            // FD9F TXS ($FF); FDA2..FDAF: eight vblank waits, X ends at 0.
            ram[0xEC] = ram[0xED] = ram[0xEE] = ram[0xEF] = 0;                  // FDB1..FDB7 camera
            ram[0x48] = 0;                                                      // FDB9
            ram[0x47] = 0xFF;                                                   // FDBE
            ClassicNmi.Apu?.Store(0x4017, 0x40);                                // FDC2..FDC4
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // FDC7..FDC9
            // FDCC..FDD8: PPU address writes (no RAM).
            byte pad4F = ram[0x4F];
            ScreenOff(ram, rom);                                                // FDDA JSR EF64
            ram[0x4E] = 6;                                                      // FDDF JSR EED3 (bank 6 at $8000)
            ram[0x4F] = 0xC0;                                                   // FDE4

            // Stack after FDDA/FDDF (S back at $FF): EF64's last JSR (EE5A) and its ECA9 frame, then EED3's frame.
            ram[0x1F7] = 0x25;                                                  // NMI in ECA9: P (C from EF14's CPX, I, bit 5)
            ram[0x1F8] = 0xBF; ram[0x1F9] = 0xEC;                               //   and PC $ECBF
            ram[0x1FA] = pad4F;                                                 // ECAA PHA of $4F
            ram[0x1FB] = 0x00;                                                  // EED5..EED6 PHA of X (0)
            ram[0x1FC] = 0x06;                                                  // EED4 PHA of A ($06)
            ram[0x1FD] = 0x35;                                                  // EED3 PHP (C, I, B, bit 5)
            ram[0x1FE] = 0xE1; ram[0x1FF] = 0xFD;                               // JSR EED3 at FDDF: return $FDE1

            // FDEB..FE0B: seed. Y starts at $0102; for each of two bytes Y moves to the next non-zero stack byte
            // (falling back to $0215 when none is found below $FF), then $45+X := $0070,Y | $25.
            int y = ram[0x102];
            for (int x = 0; x < 2; x++)
            {
                while (true)
                {
                    y = (y + 1) & 0xFF;                                         // FDF2
                    if (ram[0x100 + y] != 0) break;                             // FDF3..FDF6
                    if (y >= 0xFF) { y = ram[0x215]; break; }                   // FDF8..FDFC
                }
                ram[0x45 + x] = (byte)(ram[0x70 + y] | 0x25);                   // FDFF..FE04
                y = (y + 1) & 0xFF;                                             // FE07
            }
        }

        /// <summary>07:C3D4..C477: clears, palette/brightness setup, screen 1/0, up to the main loop C478.</summary>
        public static void RuntimeSetup(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ram[0x4C] &= 0x7F;                                                  // C3D4 JSR EE71
            ram[0x4E] = 6;                                                      // C3D9 JSR EED3
            ram[0x4D] |= 0x02;                                                  // C3DC JSR EF54
            ClearZeroPage(ram, 0x57);                                           // C3DF JSR EF0A
            byte keep = ram[0x588];                                             // C3E4 PHA
            FillPages(ram, 0x00, 0x02, 0x07);                                   // C3EE JSR ED39
            ram[0x588] = keep;                                                  // C3F2
            ScreenOff(ram, rom);                                                // C3F5 JSR EF64
            ClassicSoundEffects.Request(ram, 0, rom);                           // C3FA JSR C2E4 (A = 0)
            ram[0x52] = 0;                                                      // C3FF
            ram[0x4F] = 0xC0;                                                   // C404
            ram[0x53] = 0;                                                      // C408
            ram[0x55] = 0;                                                      // C40A
            ram[0x4C] = 0x8C;                                                   // C40E (NMI on)
            ram[0x4D] = 0x18;                                                   // C415
            ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;                        // C41C..C422 upload queues idle
            ram[0x5F5] = 0xFF;                                                  // C425 goal flag
            ram[0x54A] = 0xFF;                                                  // C428
            ram[0x5AC] = ram[0x5AD] = 0x42;                                     // C42D..C430 background palettes
            ram[0x5AE] = ram[0x5AF] = ram[0x5B0] = ram[0x5B1] = 0;              // C435..C43E sprite palettes
            Brighten(ram, rom);                                                 // C441 JSR D036
            ram[0x607] = ram[0x610] = 0x22;                                     // C446, C449
            ram[0x608] = ram[0x60F] = 0xE3;                                     // C44E, C451
            ram[0x615] = ram[0x61C] = 0xF8;                                     // C456, C459
            ram[0x58] = 1;                                                      // C45E screen 1 (title)
            ram[0x59] = 0;                                                      // C463
            // C466 $E000 (IRQ off), C469 CLI.
            ram[0x0A] = 0;                                                      // C46C
            ram[0x56] = 0xF0;                                                   // C470 sprite Y limit
            ram[0x5E6] = 1;                                                     // C475 frames per logic step
        }

        /// <summary>07:EF64: rendering off (ECC1), name tables and attributes cleared (EF27/ECEB, EF3E), sprites
        /// hidden (EF14), one NMI (ECA9), OAM DMA (EE5A). RAM: the $2000/$2001 shadows, ECEB's scratch $0C..$0E,
        /// the OAM Y bytes.</summary>
        internal static void ScreenOff(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x4D] &= 0xE7;                                                  // ECC1
            // EF27: ECEB with A = $20, $24, $28 (X = Y = 0): $0C/$0D/$0E := A/X/Y, $4C bit 2 cleared.
            ram[0x0C] = 0x28; ram[0x0D] = 0; ram[0x0E] = 0;
            ram[0x4C] &= 0xFB;
            for (int x = 0; x < 0x100; x += 4) ram[0x200 + x] = 0xF8;           // EF14
            ram[0x4C] |= 0x80;                                                  // ECB1..ECB7 NMI on
            ClassicScreenLoad.WaitForNmi(ram);                                  // ECBF; FBCB restores $4F, $4C bit 7 off
        }

        /// <summary>07:EF0A: zero page from X to $F8.</summary>
        internal static void ClearZeroPage(Span<byte> ram, int from)
        {
            for (int a = from & 0xFF; a < 0xF9; a++) ram[a] = 0;
        }

        /// <summary>07:ED39 (A = value, X = first page, Y = last page): pages Y down to X filled with A, then
        /// $0100..$017F cleared. Leaves $0C = 0 and $0D = X - 1 (the page pointer after the last page).</summary>
        internal static void FillPages(Span<byte> ram, byte value, int first, int last)
        {
            int count = (first - last - 1) & 0xFF;                              // ED3A..ED40: X := first - last - 1
            int page = last;
            ram[0x0C] = 0;
            do
            {
                int baseAddress = (page & 0xFF) << 8;
                for (int y = 0; y < 0x100; y++) ram[(baseAddress + y) & 0x7FF] = value;
                page--;
                count = (count + 1) & 0xFF;
            } while (count != 0);
            ram[0x0D] = (byte)page;
            for (int a = 0x100; a < 0x180; a++) ram[a] = 0;                      // ED50..ED58
        }

        /// <summary>07:D036: full brightness ($05B4 = $40, speed $05B3 = 1), palette buffer (D0D5), then 07:D187
        /// waits for the NMI to take the palette buffer and for $05B3 frames; $51 := 0. Same as the results screen's
        /// C047 path.</summary>
        internal static void Brighten(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x5B4] = 0x40;
            ram[0x5B3] = 1;
            ClassicSpritePalette.BuildBuffer(ram, rom);                         // D0D5
            ram[0x692] = 0;                                                     // D187
            ram[0x6D9] = 0x3F;                                                  // D18C
            ClassicNmi.FlushFrame(ram);                                         // D191: the NMI takes the palette
            ram[0x5B5] = 0;                                                     // D196
            if (ram[0x5B3] != 0)
            {
                do { ClassicNmi.Frame(ram); ram[0x5B5]++; } while (ram[0x5B5] < ram[0x5B3]);   // D1A0..D1AF
            }
            ram[0x51] = 0;                                                      // D1B1
        }
    }
}
