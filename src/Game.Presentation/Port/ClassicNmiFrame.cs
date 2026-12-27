using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// 07:FBBB..FCD8 (NMI handler, frame variants): OAM DMA, the VRAM dispatcher, background CHR banks, scroll and
    /// PPUCTRL; the full frame FC3D (<c>$4F</c> bits 7 and 6 set) also sets CHR R5, arms the HUD split IRQ and runs
    /// the weather routines; both run the sound driver, count the frame in <c>$51</c> and restore the interrupted
    /// bank, <c>$4E</c>, <c>$0C</c> and <c>$0D</c>.
    /// </summary>
    public static class ClassicNmiFrame
    {
        private const int NmiFlag = 0x4F;           // nmi_flag
        private const int Control = 0x4C;           // для_2000
        private const int BankSelect = 0x4E;        // для_8000
        private const int FrameDelay = 0x51;        // fps_delay
        private const int SplitCount = 0x55;
        private const int CameraXLo = 0xEC, CameraXHi = 0xED, CameraYLo = 0xEE, CameraYHi = 0xEF;
        private const int BackgroundBanks = 0x5BC;  // банк_фона
        private const int SpriteBank3 = 0x5BB;      // банк_спрайтов + 3

        /// <param name="interruptedSourceBank">Source bank (0..6) mapped at $8000 when the NMI hit.</param>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, ClassicApu? apu, int interruptedSourceBank) =>
            Run(ram, rom, bus, apu, interruptedSourceBank, true);

        /// <param name="coreEffects">False when Core applies the NMI's simulation effects itself (its frame sink, E1.9.a):
        /// the weather routines and the sound driver are then skipped; the bank switches around C308 stay.</param>
        /// <param name="finishMatchUploads">Complete a shortened match step's VRAM work before setting scroll.</param>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, ClassicApu? apu, int interruptedSourceBank,
            bool coreEffects, bool finishMatchUploads = false)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            if ((uint)interruptedSourceBank > 6) throw new ArgumentOutOfRangeException(nameof(interruptedSourceBank));
            int flag = ram[NmiFlag];
            if ((flag & 0xC0) == 0) throw new NotSupportedException("07:FBCB: wait NMI ($4F bits 7 and 6 clear) unwinds the caller's stack.");
            bool full = (flag & 0xC0) == 0xC0;                                  // FBBB-FBC8

            int savedSelect = ram[BankSelect];                                  // FBE4 / FC42
            int savedBank = rom.ReadByte(ClassicRomAddress.Source(interruptedSourceBank, 0xBFFF)); // FBE7 / FC45
            byte saved0C = ram[0x0C], saved0D = ram[0x0D];                      // FBEB-FBF0 / FC49-FC4E

            bus.Write(0x2003, 0);                                               // EE5A-EE5C
            bus.OamDma(ram.Slice(0x200, 0x100), 2);                             // EE5F-EE61
            ClassicVramDispatch.Run(ram, rom, bus, interruptedSourceBank, finishMatchUploads); // FBF4 / FC52
            bus.Write(0x8000, 0);                                               // FBF7-FBF9
            bus.Write(0x8001, ram[BackgroundBanks]);                            // FBFC-FBFF
            bus.Write(0x8000, 1);                                               // FC02-FC03
            bus.Write(0x8001, ram[BackgroundBanks + 1]);                        // FC06-FC09
            if (full)
            {
                bus.Write(0x8000, 5);                                           // FC6A-FC6C
                bus.Write(0x8001, ram[SpriteBank3]);                            // FC6F-FC72
            }
            bus.Read(0x2002);                                                   // FC0C / FC75
            bus.Write(0x2005, ram[CameraXLo]);                                  // FC0F-FC12
            bus.Write(0x2005, ram[CameraYLo]);                                  // FC15-FC18
            ram[0x0C] = (byte)(ram[CameraXHi] & 0x01);                          // FC1B-FC20
            ram[0x0C] = (byte)(((ram[CameraYHi] & 0x01) << 1) | ram[0x0C]);     // FC22-FC2A
            ram[Control] = (byte)((ram[Control] & 0xFC) | ram[0x0C]);           // FC2C-FC32
            bus.Write(0x2000, ram[Control]);                                    // FC34
            if (full)
            {
                ram[SplitCount] = 0;                                            // FCA0-FCA2
                bus.Write(0xC000, 0xB8);                                        // FCA4-FCA6
                bus.Write(0xC001, 0xB8);                                        // FCA9
                bus.Write(0xE001, 0xB8);                                        // FCAC
                if (coreEffects)
                {
                    ClassicWeatherA.D993(ram, rom);                             // FCAF
                    ClassicWeatherA.D891(ram, rom);                             // FCB2
                    ClassicWeatherB.DB78(ram, rom);                             // FCB5
                    ClassicWeatherC.DA81(ram);                                  // FCB8
                    ClassicWeatherD.DCB1(ram, rom);                             // FCBB
                }
            }
            Sound(ram, rom, bus, coreEffects ? apu : null, interruptedSourceBank, coreEffects);   // FC37 / FCBE
            ram[FrameDelay]++;                                                  // FCC1
            ram[0x0D] = saved0D;                                                // FCC3-FCC4
            ram[0x0C] = saved0C;                                                // FCC6-FCC7
            ClassicBanks.SwitchPrg(ram, bus, savedBank);                        // FCC9-FCCA
            ram[BankSelect] = (byte)savedSelect;                                // FCCD-FCCE
            bus.Write(0x8000, (byte)savedSelect);                               // FCD0
        }

        // C308..C314 -> C368: save the id of the mapped bank, map bank 00, run 00:8183, map the saved bank back.
        private static void Sound(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, ClassicApu? apu, int mapped, bool run)
        {
            int saved = rom.ReadByte(ClassicRomAddress.Source(mapped, 0xBFFF)); // C308
            ClassicBanks.SwitchPrg(ram, bus, 0);                                // C30C-C30E
            if (run) ClassicSoundDriver.Update(ram, rom, apu);                  // C311
            ClassicBanks.SwitchPrg(ram, bus, saved);                            // C368-C369
        }
    }
}
