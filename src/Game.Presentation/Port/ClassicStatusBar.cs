using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// Frame 0 of a match step: the dispatcher 07:F0B4 (field columns, goal display or status bar) and the status
    /// bar 07:E170 (a three-row message in the bottom name table, drawn once <c>$05F8</c> bit 7 asks for it).
    /// </summary>
    public static class ClassicStatusBar
    {
        private const int Control = 0x4C;           // для_2000
        private const int TileFlags = 0x5AB;        // флаг_обновл_тайлов_экр
        private const int GoalFlag = 0x5F5;         // флаг_гола
        private const int Kind = 0x5F8;             // вид_статусбара
        private const int Ready = 0x5F9;            // флаг_готового_статусбара
        private const int ScrollDelay = 0x5F7;      // задержка_перелив_надп

        /// <summary>07:F0B4..F0CD: <c>$05AB</c> bit 7 → F0CE; else <c>$05F5</c> ≠ $FF → F166; else <c>$05F8</c> negative → E170.</summary>
        public static void Frame0(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            if ((ram[TileFlags] & 0x80) != 0) ClassicFieldColumns.Run(ram, bus);    // F0B4-F0B9
            else if (ram[GoalFlag] != 0xFF) ClassicGoalDisplay.Run(ram, rom, bus);  // F0BB-F0C2
            else if (ram[Kind] >= 0x80) StatusBar(ram, rom, bus);               // F0C5-F0CA
        }

        /// <summary>
        /// 07:E170..E212: for <c>$05F8</c> negative, PPUCTRL +1; the first time (<c>$05F9</c> = 0) the attribute row
        /// $2BF0..$2BF7 := $AA and <c>$05F9</c>++; afterwards the message (07:E219[kind]) as rows of 21, 20 and 21 bytes
        /// at $2B06, $2B26, $2B46, <c>$05F8</c> &amp;= $7F, and for kinds 1 and 2 <c>$05FA</c> = <c>$05F7</c> = 0.
        /// </summary>
        public static void StatusBar(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            if (ram[Kind] < 0x80) return;                                       // E170-E175
            ram[Control] &= 0xFB;                                               // E176-E17A
            bus.Write(0x2000, ram[Control]);                                    // E17C
            if (ram[Ready] == 0)                                                // E17F-E182
            {
                bus.Read(0x2002);                                               // E1F8
                bus.Write(0x2006, 0x2B);                                        // E1FB-E1FD
                bus.Write(0x2006, 0xF0);                                        // E200-E202
                for (int x = 7; x >= 0; x--) bus.Write(0x2007, 0xAA);           // E205-E20D
                ram[Ready]++;                                                   // E20F
                return;                                                         // E212
            }
            int y = ((ram[Kind] & 0x7F) << 1) & 0xFF;                           // E184-E18A
            ram[0x0C] = Fixed(rom, 0xE219 + y);                                 // E18B-E18E
            ram[0x0D] = Fixed(rom, 0xE21A + y);                                 // E190-E193
            int pointer = ram[0x0C] | ram[0x0D] << 8;
            int index = 0;                                                      // E1A2
            index = Row(ram, rom, bus, 0x2B06, pointer, index, 0x15);           // E195-E1AC
            index = Row(ram, rom, bus, 0x2B26, pointer, index, 0x29);           // E1AE-E1C3
            Row(ram, rom, bus, 0x2B46, pointer, index, 0x3E);                   // E1C5-E1DA
            ram[Kind] &= 0x7F;                                                  // E1DC-E1E1
            if (ram[Kind] == 1 || ram[Kind] == 2)                               // E1E4-E1EA
            {
                ram[0x5FA] = 0;                                                 // E1EF-E1F1
                ram[ScrollDelay] = 0;                                           // E1F4
            }
        }

        // $2002, address, then LDA ($0C),Y / STA $2007 / INY until Y = end (CPY / BCC).
        private static int Row(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int address, int pointer, int y, int end)
        {
            bus.Read(0x2002);
            bus.Write(0x2006, (byte)(address >> 8));
            bus.Write(0x2006, (byte)address);
            do
            {
                bus.Write(0x2007, ClassicCpuSpace.Read(ram, rom, pointer + y, 6));
                y = (y + 1) & 0xFF;
            } while (y < end);
            return y;
        }

        private static byte Fixed(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
    }
}
