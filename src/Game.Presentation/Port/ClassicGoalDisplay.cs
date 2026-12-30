using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// 07:F166..F33F (frame 0 of a match step when the goal flag <c>$05F5</c> ≠ $FF): writes the goal graphics
    /// selected by <c>$05F5</c> to the name table (PPUCTRL +32, vertical strips) and clears the flag to $FF.
    /// </summary>
    public static class ClassicGoalDisplay
    {

        public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            int flag = game.GoalFlag;
            // Bit 7 selects the goal: clear = the right goal (page 3, columns 17-20), set = the left goal (page 0,
            // columns 11-14); the addresses are fixed, so the field layer needs the page (E11.f).
            bus.Source = NameTableSource.Goal;
            bus.SourceIndex = flag >= 0x80 ? 0 : 3;
            if ((flag & 0x7F) >= 2)                                                 // F166-F16D
            {
                if (flag < 0x80) Strips(ram, rom, bus, 0xF328, 0x21D1, 0x21D2); // F16F-F174 -> F2AC
                else Strips(ram, rom, bus, 0xF331, 0x21CE, 0x21CD);                 // F177 -> F2EA
            }
            else if (flag >= 0x80)                                                  // F17A-F17D
                Pieces(ram, rom, bus, 0xF248, (flag & 0x01) << 1, 0x228B, 0x220C, 0x21CD);   // F182-F1E3
            else
                Pieces(ram, rom, bus, 0xF24C, (flag << 1) & 0xFF, 0x2294, 0x2213, 0x21D2);  // F1E6-F245
            game.GoalFlag = 0xFF;                                                   // F33A-F33C
            bus.Source = NameTableSource.Other;
        }

        // F182 / F1E6: pointer from table[y] to $0C/$0D, then 6, 11 and 6 bytes through ($0C),Y to three addresses.
        private static void Pieces(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int table, int y, int first, int second, int third)
        {
            var scratch = new ClassicImage(ram).Scratch;
            scratch[0x0C] = Fixed(rom, table + y);                                  // F186-F189 / F1E8-F1EB
            scratch[0x0D] = Fixed(rom, table + y + 1);                              // F18B-F18E / F1ED-F1F0
            PlusThirtyTwo(ram, bus);                                                // F190-F196 / F1F2-F1F8
            int pointer = scratch[0x0C] | scratch[0x0D] << 8;
            int index = 0;                                                          // F1A6 / F208
            index = Run(ram, rom, bus, first, pointer, index, 6);                   // F199-F1B1 / F1FB-F213
            index = Run(ram, rom, bus, second, pointer, index, 11);                 // F1B3-F1C9 / F215-F22B
            Run(ram, rom, bus, third, pointer, index, 6);                           // F1CB-F1E1 / F22D-F243
        }

        // LDX #n-1 / loop LDA ($0C),Y / STA $2007 / INY / DEX / BPL.
        private static int Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int address, int pointer, int y, int count)
        {
            bus.Read(0x2002);
            bus.Write(0x2006, (byte)(address >> 8));
            bus.Write(0x2006, (byte)address);
            for (int i = 0; i < count; i++)
            {
                bus.Write(0x2007, ClassicCpuSpace.Read(ram, rom, pointer + y, 6));
                y = (y + 1) & 0xFF;
            }
            return y;
        }

        // F2AC / F2EA: four bytes of the table to the first address, the next five to the second.
        private static void Strips(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int table, int first, int second)
        {
            PlusThirtyTwo(ram, bus);                                                // F2AC-F2B2 / F2EA-F2F0
            bus.Read(0x2002);                                                       // F2B5 / F2F3
            bus.Write(0x2006, (byte)(first >> 8));
            bus.Write(0x2006, (byte)first);
            int x = 0;
            for (; x < 4; x++) bus.Write(0x2007, Fixed(rom, table + x));            // F2C2-F2CD / F300-F30B
            bus.Read(0x2002);                                                       // F2CF / F30D
            bus.Write(0x2006, (byte)(second >> 8));
            bus.Write(0x2006, (byte)second);
            for (; x < 9; x++) bus.Write(0x2007, Fixed(rom, table + x));            // F2DC-F2E5 / F31A-F323
        }

        private static void PlusThirtyTwo(Span<byte> ram, PpuBus bus)
        {
            var game = new ClassicImage(ram);
            game.ControlShadow |= 0x04;
            bus.Write(0x2000, game.ControlShadow);
        }

        private static byte Fixed(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
    }
}
