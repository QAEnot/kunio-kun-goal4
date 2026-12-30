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
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            cpu.ControlShadow = 0x08;                                          // FD91..FD96: $2000 shadow
            cpu.MaskShadow = 0x06;                                             // FD98..FD9D: $2001 shadow
            // FD9F TXS ($FF); FDA2..FDAF: eight vblank waits, X ends at 0.
            cpu.Camera.ScrollXLow = cpu.Camera.ScrollXHigh = cpu.Camera.ScrollYLow = cpu.Camera.ScrollYHigh = 0;   // FDB1..FDB7 camera
            scratch[0x48] = 0;                                                  // FDB9
            scratch[0x47] = 0xFF;                                               // FDBE
            ClassicNmi.Apu?.Store(0x4017, 0x40);                                // FDC2..FDC4
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // FDC7..FDC9
            // FDCC..FDD8: PPU address writes (no RAM).
            byte pad4F = cpu.InterruptFlags;
            ScreenOff(ram, rom);                                                // FDDA JSR EF64
            cpu.BankSelect = 6;                                                // FDDF JSR EED3 (bank 6 at $8000)
            cpu.InterruptFlags = 0xC0;                                         // FDE4

            // Stack after FDDA/FDDF (S back at $FF): EF64's last JSR (EE5A) and its ECA9 frame, then EED3's frame.
            menu.Stack[0xF7] = 0x25;                                            // NMI in ECA9: P (C from EF14's CPX, I, bit 5)
            menu.Stack[0xF8] = 0xBF; menu.Stack[0xF9] = 0xEC;                   //   and PC $ECBF
            menu.Stack[0xFA] = pad4F;                                           // ECAA PHA of $4F
            menu.Stack[0xFB] = 0x00;                                            // EED5..EED6 PHA of X (0)
            menu.Stack[0xFC] = 0x06;                                            // EED4 PHA of A ($06)
            menu.Stack[0xFD] = 0x35;                                            // EED3 PHP (C, I, B, bit 5)
            menu.Stack[0xFE] = 0xE1; menu.Stack[0xFF] = 0xFD;                   // JSR EED3 at FDDF: return $FDE1

            // FDEB..FE0B: seed. Y starts at $0102; for each of two bytes Y moves to the next non-zero stack byte
            // (falling back to $0215 when none is found below $FF), then $45+X := $0070,Y | $25.
            int y = menu.Stack[0x02];
            for (int x = 0; x < 2; x++)
            {
                while (true)
                {
                    y = (y + 1) & 0xFF;                                         // FDF2
                    if (menu.Stack[y] != 0) break;                              // FDF3..FDF6
                    if (y >= 0xFF) { y = menu.Oam[0x15]; break; }               // FDF8..FDFC
                }
                menu.Seed(x) = (byte)(menu.SeedSource(y) | 0x25);               // FDFF..FE04
                y = (y + 1) & 0xFF;                                             // FE07
            }
        }

        /// <summary>07:C3D4..C477: clears, palette/brightness setup, screen 1/0, up to the main loop C478.</summary>
        public static void RuntimeSetup(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            var text = menu.Text;
            cpu.ControlShadow &= 0x7F;                                         // C3D4 JSR EE71
            cpu.BankSelect = 6;                                                // C3D9 JSR EED3
            cpu.MaskShadow |= 0x02;                                            // C3DC JSR EF54
            ClearZeroPage(ram, 0x57);                                           // C3DF JSR EF0A
            byte keep = menu.PreservedOnReset;                                  // C3E4 PHA
            FillPages(ram, 0x00, 0x02, 0x07);                                   // C3EE JSR ED39
            menu.PreservedOnReset = keep;                                       // C3F2
            ScreenOff(ram, rom);                                                // C3F5 JSR EF64
            ClassicSoundEffects.Request(ram, 0, rom);                           // C3FA JSR C2E4 (A = 0)
            scratch[0x52] = 0;                                                  // C3FF
            cpu.InterruptFlags = 0xC0;                                         // C404
            scratch[0x53] = 0;                                                  // C408
            scratch[0x55] = 0;                                                  // C40A
            cpu.ControlShadow = 0x8C;                                          // C40E (NMI on)
            cpu.MaskShadow = 0x18;                                             // C415
            menu.First.AddressHigh = menu.Second.AddressHigh = menu.Third.AddressHigh = 0xFF;   // C41C..C422 upload queues idle
            cpu.GoalFlag = 0xFF;                                               // C425 goal flag
            cpu.CupRound = 0xFF;                                               // C428
            cpu.BackgroundPalette(0) = cpu.BackgroundPalette(1) = 0x42;       // C42D..C430 background palettes
            cpu.SpritePalette(0) = cpu.SpritePalette(1) = cpu.SpritePalette(2) = cpu.SpritePalette(3) = 0;   // C435..C43E sprite palettes
            Brighten(ram, rom);                                                 // C441 JSR D036
            text.AddressHigh = text.LineHigh = 0x22;                  // C446, C449
            text.AddressLow = text.LineLow = 0xE3;                    // C44E, C451
            text.PlayerName[4] = text.ItemName[6] = 0xF8;             // C456, C459
            cpu.Screen = 1;                                                    // C45E screen 1 (title)
            cpu.Subscreen = 0;                                                 // C463
            // C466 $E000 (IRQ off), C469 CLI.
            cpu.PadPress(2) = 0;                                               // C46C
            cpu.FixedHudLine = 0xF0;                                           // C470 sprite Y limit
            cpu.FramesPerStep = 1;                                             // C475 frames per logic step
        }

        /// <summary>07:EF64: rendering off (ECC1), name tables and attributes cleared (EF27/ECEB, EF3E), sprites
        /// hidden (EF14), one NMI (ECA9), OAM DMA (EE5A). RAM: the $2000/$2001 shadows, ECEB's scratch $0C..$0E,
        /// the OAM Y bytes.</summary>
        internal static void ScreenOff(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            cpu.MaskShadow &= 0xE7;                                            // ECC1
            // EF27: ECEB with A = $20, $24, $28 (X = Y = 0): $0C/$0D/$0E := A/X/Y, $4C bit 2 cleared.
            scratch[0x0C] = 0x28; scratch[0x0D] = 0; scratch[0x0E] = 0;
            cpu.ControlShadow &= 0xFB;
            for (int x = 0; x < 0x100; x += 4) menu.Oam[x] = 0xF8;              // EF14
            cpu.ControlShadow |= 0x80;                                         // ECB1..ECB7 NMI on
            ClassicScreenLoad.WaitForNmi(ram);                                  // ECBF; FBCB restores $4F, $4C bit 7 off
        }

        /// <summary>07:EF0A: zero page from X to $F8.</summary>
        internal static void ClearZeroPage(Span<byte> ram, int from)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            for (int a = from & 0xFF; a < 0xF9; a++) scratch[a] = 0;
        }

        /// <summary>07:ED39 (A = value, X = first page, Y = last page): pages Y down to X filled with A, then
        /// $0100..$017F cleared. Leaves $0C = 0 and $0D = X - 1 (the page pointer after the last page).</summary>
        internal static void FillPages(Span<byte> ram, byte value, int first, int last)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            int count = (first - last - 1) & 0xFF;                              // ED3A..ED40: X := first - last - 1
            int page = last;
            scratch[0x0C] = 0;
            do
            {
                menu.FillPage(page, value);
                page--;
                count = (count + 1) & 0xFF;
            } while (count != 0);
            scratch[0x0D] = (byte)page;
            menu.Stack.Slice(0, 0x80).Clear();                      // ED50..ED58
        }

        /// <summary>07:D036: full brightness ($05B4 = $40, speed $05B3 = 1), palette buffer (D0D5), then 07:D187
        /// waits for the NMI to take the palette buffer and for $05B3 frames; $51 := 0. Same as the results screen's
        /// C047 path.</summary>
        internal static void Brighten(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            cpu.Brightness = 0x40;
            cpu.FadeSpeed = 1;
            ClassicSpritePalette.BuildBuffer(ram, rom);                         // D0D5
            menu.Third.Increment = 0;                                           // D187
            menu.Third.AddressHigh = 0x3F;                                      // D18C
            ClassicNmi.FlushFrame(ram);                                         // D191: the NMI takes the palette
            cpu.FadeTimer = 0;                                                 // D196
            if (cpu.FadeSpeed != 0)
            {
                do { ClassicNmi.Frame(ram); cpu.FadeTimer++; } while (cpu.FadeTimer < cpu.FadeSpeed);   // D1A0..D1AF
            }
            cpu.FrameDelay = 0;                                                // D1B1
        }
    }
}
