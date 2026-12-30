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
            var cpu = ClassicImage.From(ram);
            Step(ram, rom);
            cpu.BankSelect = 6;                                                // C368 -> EED3 (bank restore)
        }

        // AE86
        private static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            var text = new ClassicMenuState(ram).Text;
            int mode = text.Mode;
            if (mode < 0x80)
            {
                if (text.Start >= 0x80) Start(ram, rom);                   // AF3A
                return;
            }
            if ((mode & 0x40) != 0) { Wait(ram); return; }                      // AEE3
            if ((mode & 0x20) != 0) { Blink(ram); return; }                     // AEAD
            if ((mode & 0x10) != 0) { NextLine(ram, rom); return; }             // AF06
            if (--text.Delay != 0) return;
            if ((mode & 0x0C) != 0) Alternate(ram, rom);                        // AFE9
            else Next(ram, rom);                                                // AF61
        }

        // AEAD: blink the cursor tile at $2390 until a button ($08 bits 4..7) ends the wait.
        private static void Blink(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var text = menu.Text;
            text.Delay++;
            byte tile;
            if ((cpu.PadPress(0) & 0xF0) == 0) tile = (text.Delay & 0x1C) != 0 ? (byte)0xDD : (byte)0xFF;
            else
            {
                text.Mode &= 0x9F;
                text.Delay = 1;
                tile = 0xFF;
            }
            menu.First.Tile(0) = tile; menu.First.Length = 1; menu.First.AddressLow = 0x90; menu.First.AddressHigh = 0x23;
        }

        // AEE3: wait $060D calls (1 when a button is held on screens 1..6).
        private static void Wait(Span<byte> ram)
        {
            var text = new ClassicMenuState(ram).Text;
            if (Fast(ram)) text.Wait = 1;
            if (--text.Wait == 0) text.Mode &= 0x9F;
        }

        private static bool Fast(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            return cpu.Screen != 0 && cpu.Screen < 7 && ((cpu.PadHold(0) | cpu.PadHold(1)) & 0xF0) != 0;
        }

        // AF06: clear the window line by line ($40 per call) until the address low byte is negative.
        private static void NextLine(Span<byte> ram, ClassicPrgRom rom)
        {
            var text = new ClassicMenuState(ram).Text;
            int next = text.AddressLow + 0x40;
            text.AddressLow = (byte)next;
            text.AddressHigh += (byte)(next >> 8);
            if (text.AddressLow < 0x80) { Clear(ram); return; }            // B0B8
            text.AddressLow = text.LineLow = Bank00(rom, 0xB118);
            text.AddressHigh = text.LineHigh = Bank00(rom, 0xB119);
            text.Mode &= 0xEF;
        }

        // AF3A
        private static void Start(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var text = new ClassicMenuState(ram).Text;
            text.Start = 0;
            text.PositionLow = text.PositionHigh = 0xFF;
            text.Speed = 5;
            if (cpu.Screen != 0 && cpu.Screen < 7) text.Speed = 2;
            text.Mode |= 0x80;
            Next(ram, rom);
        }

        // AF61: the next character of text $0606.
        private static void Next(Span<byte> ram, ClassicPrgRom rom)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            var text = new ClassicMenuState(ram).Text;
            Delay(ram);
            int y = (text.Number << 1) & 0xFF;
            scratch[0x32] = Read(ram, rom, 0xB11A + y);
            scratch[0x33] = Read(ram, rom, 0xB11B + y);
            scratch[0x28] = 0;
            scratch[0x29] = 0xFF;
            if (++text.PositionLow == 0) text.PositionHigh++;
            scratch[0x33] = (byte)(scratch[0x33] + text.PositionHigh);
            Character(ram, rom, text.PositionLow);
        }

        // AFE9: the next character of the alternate text 00:B01F[($0605 >> 2) & 2].
        private static void Alternate(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            Delay(ram);
            int y = (menu.Text.Mode >> 2) & 2;
            scratch[0x32] = Bank00(rom, 0xB01F + y);
            scratch[0x33] = Bank00(rom, 0xB020 + y);
            Character(ram, rom, ++menu.Text.AlternatePosition);
        }

        private static void Delay(Span<byte> ram)
        {
            var text = new ClassicMenuState(ram).Text;
            text.Delay = text.Speed;
            if (Fast(ram)) text.Delay = 1;
        }

        // AFA6
        private static void Character(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            int a = Read(ram, rom, (scratch[0x32] | scratch[0x33] << 8) + y);
            int upper;
            if (a == 0) { menu.Text.Delay = 1; a = 0xFF; upper = 0xFF; }
            else if (a >= 0xF0) { Command(ram, rom, a - 0xF0); return; }
            else if (a < 0x20 || a >= 0x80) upper = 0xFF;
            else if (a < 0x50) { a |= 0x80; upper = 0xDA; }
            else { a = (a + 0x50) & 0xFF; upper = 0xDB; }
            scratch[0x2A] = (byte)a;
            scratch[0x29] = (byte)upper;
            menu.Second.Tile(0) = scratch[0x2A];
            menu.First.Tile(0) = scratch[0x29];
            Put(ram, rom);
        }

        // B023: one tile pair at $0607/$0608 and $+$20, sound $35 for a visible lower tile.
        private static void Put(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var text = menu.Text;
            menu.First.Length = menu.Second.Length = 1;
            menu.First.AddressLow = text.AddressLow;
            int lo = text.AddressLow + 0x20;
            menu.Second.AddressLow = (byte)lo;
            menu.First.AddressHigh = text.AddressHigh;
            menu.Second.AddressHigh = (byte)(text.AddressHigh + (lo >> 8));
            if (++text.AddressLow == 0) text.AddressHigh++;
            if (menu.Second.Tile(0) != 0xFF) ClassicSoundEffects.Request(ram, 0x35, rom);
        }

        // B059: commands $F0+n through 00:B05F.
        private static void Command(Span<byte> ram, ClassicPrgRom rom, int n)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            var text = new ClassicMenuState(ram).Text;
            if (n > 9) throw new NotSupportedException($"Text command ${0xF0 + n:X2} jumps outside the 00:B05F table.");
            int y = n << 1;
            scratch[0x0C] = Bank00(rom, 0xB05F + y);                            // EC8F leaves the handler in $0C/$0D
            scratch[0x0D] = Bank00(rom, 0xB060 + y);
            switch (n)
            {
                case 0: text.Mode = 0x84; text.AlternatePosition = 0xFF; break;
                case 1: text.Mode = 0x88; text.AlternatePosition = 0xFF; break;
                case 2: text.Mode |= 0x20; break;
                case 3: text.Wait = 0x0F; text.Mode |= 0x40; break;
                case 4:
                    text.Mode |= 0x10;
                    text.AddressLow = Bank00(rom, 0xB118);
                    text.AddressHigh = Bank00(rom, 0xB119);
                    Clear(ram);
                    break;
                case 5:
                    text.Mode = 0;
                    if (scratch[0x28] != 0) Put(ram, rom);
                    break;
                case 6: break;
                case 7:
                    int a = text.LineLow + 0x40;
                    text.AddressLow = text.LineLow = (byte)a;
                    text.AddressHigh = text.LineHigh = (byte)(text.LineHigh + (a >> 8));
                    break;
                case 8: text.Mode &= 0xF3; break;
                default: text.Wait = 0x4A; text.Mode |= 0x40; break;   // 9 -> B094
            }
        }

        // B0B8: a blank row of $1C tile pairs at $0607/$0608.
        private static void Clear(Span<byte> ram)
        {
            var menu = new ClassicMenuState(ram);
            var text = menu.Text;
            menu.First.Length = menu.Second.Length = 0x1B;
            for (int x = 0x1B; x >= 0; x--) menu.First.Tile(x) = menu.Second.Tile(x) = 0xFF;
            menu.First.AddressLow = text.AddressLow;
            menu.First.AddressHigh = text.AddressHigh;
            int lo = text.AddressLow + 0x20;
            menu.Second.AddressLow = (byte)lo;
            menu.Second.AddressHigh = (byte)(text.AddressHigh + (lo >> 8));
        }

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicCpuSpace.Read(ram, rom, address & 0xFFFF, 0);

        private static byte Bank00(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(0, (ushort)address));
    }
}
