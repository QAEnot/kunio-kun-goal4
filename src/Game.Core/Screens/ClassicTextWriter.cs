using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:C317 → 00:AE86, the text writer: one character per call from a text in bank 00 into the
    /// VRAM buffers ($0693: upper half tile, $06B6: lower half), with sound $35 per visible character.
    /// State: $0604 bit 7 = start, $0605 mode bits (7 running, 6 wait $060D, 5 blink and wait for a
    /// button, 4 clear the window, 2..3 alternate text), $0606 text number (00:B11A), $0607/$0608 VRAM
    /// address, $0609/$060A text position, $060B alternate position, $060C step delay ($060E, 1 when a
    /// pad button is held on screens 1..6), $060F/$0610 line start. Text bytes: 0 end, $20..$4F / $50..$7F
    /// characters (upper tiles $DA / $DB), $F0+n commands (00:B05F).
    /// </summary>
    public static class ClassicTextWriter
    {
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            Step(ram, rom);
            ram[0x4E] = 6;                                                      // C368 -> EED3 (bank restore)
        }

        // AE86
        private static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            int mode = ram[0x605];
            if (mode < 0x80)
            {
                if (ram[0x604] >= 0x80) Start(ram, rom);                        // AF3A
                return;
            }
            if ((mode & 0x40) != 0) { Wait(ram); return; }                      // AEE3
            if ((mode & 0x20) != 0) { Blink(ram); return; }                     // AEAD
            if ((mode & 0x10) != 0) { NextLine(ram, rom); return; }             // AF06
            if (--ram[0x60C] != 0) return;
            if ((mode & 0x0C) != 0) Alternate(ram, rom);                        // AFE9
            else Next(ram, rom);                                                // AF61
        }

        // AEAD: blink the cursor tile at $2390 until a button ($08 bits 4..7) ends the wait.
        private static void Blink(Span<byte> ram)
        {
            ram[0x60C]++;
            byte tile;
            if ((ram[0x08] & 0xF0) == 0) tile = (ram[0x60C] & 0x1C) != 0 ? (byte)0xDD : (byte)0xFF;
            else
            {
                ram[0x605] &= 0x9F;
                ram[0x60C] = 1;
                tile = 0xFF;
            }
            ram[0x696] = tile; ram[0x695] = 1; ram[0x694] = 0x90; ram[0x693] = 0x23;
        }

        // AEE3: wait $060D calls (1 when a button is held on screens 1..6).
        private static void Wait(Span<byte> ram)
        {
            if (Fast(ram)) ram[0x60D] = 1;
            if (--ram[0x60D] == 0) ram[0x605] &= 0x9F;
        }

        private static bool Fast(Span<byte> ram) =>
            ram[0x58] != 0 && ram[0x58] < 7 && ((ram[0x04] | ram[0x05]) & 0xF0) != 0;

        // AF06: clear the window line by line ($40 per call) until the address low byte is negative.
        private static void NextLine(Span<byte> ram, ClassicPrgRom rom)
        {
            Add(ram, 0x608, 0x607, 0x40);
            if (ram[0x608] < 0x80) { Clear(ram); return; }                      // B0B8
            ram[0x608] = ram[0x60F] = Bank00(rom, 0xB118);
            ram[0x607] = ram[0x610] = Bank00(rom, 0xB119);
            ram[0x605] &= 0xEF;
        }

        // AF3A
        private static void Start(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x604] = 0;
            ram[0x609] = ram[0x60A] = 0xFF;
            ram[0x60E] = 5;
            if (ram[0x58] != 0 && ram[0x58] < 7) ram[0x60E] = 2;
            ram[0x605] |= 0x80;
            Next(ram, rom);
        }

        // AF61: the next character of text $0606.
        private static void Next(Span<byte> ram, ClassicPrgRom rom)
        {
            Delay(ram);
            int y = (ram[0x606] << 1) & 0xFF;
            ram[0x32] = Read(ram, rom, 0xB11A + y);
            ram[0x33] = Read(ram, rom, 0xB11B + y);
            ram[0x28] = 0;
            ram[0x29] = 0xFF;
            if (++ram[0x609] == 0) ram[0x60A]++;
            ram[0x33] = (byte)(ram[0x33] + ram[0x60A]);
            Character(ram, rom, ram[0x609]);
        }

        // AFE9: the next character of the alternate text 00:B01F[($0605 >> 2) & 2].
        private static void Alternate(Span<byte> ram, ClassicPrgRom rom)
        {
            Delay(ram);
            int y = (ram[0x605] >> 2) & 2;
            ram[0x32] = Bank00(rom, 0xB01F + y);
            ram[0x33] = Bank00(rom, 0xB020 + y);
            Character(ram, rom, ++ram[0x60B]);
        }

        private static void Delay(Span<byte> ram)
        {
            ram[0x60C] = ram[0x60E];
            if (Fast(ram)) ram[0x60C] = 1;
        }

        // AFA6
        private static void Character(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            int a = Read(ram, rom, (ram[0x32] | ram[0x33] << 8) + y);
            int upper;
            if (a == 0) { ram[0x60C] = 1; a = 0xFF; upper = 0xFF; }
            else if (a >= 0xF0) { Command(ram, rom, a - 0xF0); return; }
            else if (a < 0x20 || a >= 0x80) upper = 0xFF;
            else if (a < 0x50) { a |= 0x80; upper = 0xDA; }
            else { a = (a + 0x50) & 0xFF; upper = 0xDB; }
            ram[0x2A] = (byte)a;
            ram[0x29] = (byte)upper;
            ram[0x6B9] = ram[0x2A];
            ram[0x696] = ram[0x29];
            Put(ram, rom);
        }

        // B023: one tile pair at $0607/$0608 and $+$20, sound $35 for a visible lower tile.
        private static void Put(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x695] = ram[0x6B8] = 1;
            ram[0x694] = ram[0x608];
            int lo = ram[0x608] + 0x20;
            ram[0x6B7] = (byte)lo;
            ram[0x693] = ram[0x607];
            ram[0x6B6] = (byte)(ram[0x607] + (lo >> 8));
            if (++ram[0x608] == 0) ram[0x607]++;
            if (ram[0x6B9] != 0xFF) ClassicSoundEffects.Request(ram, 0x35, rom);
        }

        // B059: commands $F0+n through 00:B05F.
        private static void Command(Span<byte> ram, ClassicPrgRom rom, int n)
        {
            if (n > 9) throw new NotSupportedException($"Text command ${0xF0 + n:X2} jumps outside the 00:B05F table.");
            int y = n << 1;
            ram[0x0C] = Bank00(rom, 0xB05F + y);                                // EC8F leaves the handler in $0C/$0D
            ram[0x0D] = Bank00(rom, 0xB060 + y);
            switch (n)
            {
                case 0: ram[0x605] = 0x84; ram[0x60B] = 0xFF; break;
                case 1: ram[0x605] = 0x88; ram[0x60B] = 0xFF; break;
                case 2: ram[0x605] |= 0x20; break;
                case 3: ram[0x60D] = 0x0F; ram[0x605] |= 0x40; break;
                case 4:
                    ram[0x605] |= 0x10;
                    ram[0x608] = Bank00(rom, 0xB118);
                    ram[0x607] = Bank00(rom, 0xB119);
                    Clear(ram);
                    break;
                case 5:
                    ram[0x605] = 0;
                    if (ram[0x28] != 0) Put(ram, rom);
                    break;
                case 6: break;
                case 7:
                    int a = ram[0x60F] + 0x40;
                    ram[0x608] = ram[0x60F] = (byte)a;
                    ram[0x607] = ram[0x610] = (byte)(ram[0x610] + (a >> 8));
                    break;
                case 8: ram[0x605] &= 0xF3; break;
                default: ram[0x60D] = 0x4A; ram[0x605] |= 0x40; break;  // 9 -> B094
            }
        }

        // B0B8: a blank row of $1C tile pairs at $0607/$0608.
        private static void Clear(Span<byte> ram)
        {
            ram[0x695] = ram[0x6B8] = 0x1B;
            for (int x = 0x1B; x >= 0; x--) ram[0x696 + x] = ram[0x6B9 + x] = 0xFF;
            ram[0x694] = ram[0x608];
            ram[0x693] = ram[0x607];
            int lo = ram[0x608] + 0x20;
            ram[0x6B7] = (byte)lo;
            ram[0x6B6] = (byte)(ram[0x607] + (lo >> 8));
        }

        private static void Add(Span<byte> ram, int lo, int hi, int value)
        {
            int a = ram[lo] + value;
            ram[lo] = (byte)a;
            ram[hi] = (byte)(ram[hi] + (a >> 8));
        }

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicCpuSpace.Read(ram, rom, address & 0xFFFF, 0);

        private static byte Bank00(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(0, (ushort)address));
    }
}
