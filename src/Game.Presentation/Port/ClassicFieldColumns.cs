using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// 07:F0CE..F165 (frame 0 of a match step, <c>$05AB</c> bit 7): uploads the two scrolling field tile columns
    /// (PPUCTRL +32 increment) and, when <c>$05AB</c> bit 6 is set, the attribute bytes of both name tables.
    /// </summary>
    public static class ClassicFieldColumns
    {
        private const int Control = 0x4C;           // для_2000
        private const int TileFlags = 0x5AB;        // флаг_обновл_тайлов_экр
        private const int ColumnLow1 = 0x58D;       // байт_2006_lo_NMT_1
        private const int ColumnLow2 = 0x58E;       // байт_2006_lo_NMT_2
        private const int Column1 = 0x142;          // field_tiles_buffer_1 (26 bytes, stack page used as data)
        private const int Column2 = 0x15C;          // field_tiles_buffer_2 (16 bytes)

        public static void Run(Span<byte> ram, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            bus.Source = NameTableSource.Stream;
            ram[Control] |= 0x04;                                               // F0CE-F0D2: VRAM increment 32 (columns)
            bus.Write(0x2000, ram[Control]);                                    // F0D4
            bus.Read(0x2002);                                                   // F0D7
            bus.Write(0x2006, 0x20);                                            // F0DA-F0DC
            bus.Write(0x2006, ram[ColumnLow1]);                                 // F0DF-F0E2
            for (int x = 0; x < 0x1A; x++) bus.Write(0x2007, ram[Column1 + x]); // F0E5-F0F1
            bus.Read(0x2002);                                                   // F0F3
            bus.Write(0x2006, 0x28);                                            // F0F6-F0F8
            bus.Write(0x2006, ram[ColumnLow2]);                                 // F0FB-F0FE
            for (int x = 0; x < 0x10; x++) bus.Write(0x2007, ram[Column2 + x]); // F101-F10D
            ram[TileFlags] &= 0x7F;                                             // F10F-F114
            if ((ram[TileFlags] & 0x40) != 0)                                   // F117-F11C
            {
                for (int x = 0; x < 7; x++)                                     // F121-F13C
                {
                    bus.Read(0x2002);                                           // F123
                    bus.Write(0x2006, 0x23);                                    // F126-F128
                    bus.Write(0x2006, ram[0x58F + x]);                          // F12B-F12E
                    bus.Write(0x2007, ram[0x59A + x]);                          // F131-F134
                }
                for (int x = 0; x < 4; x++)                                     // F13F-F15A
                {
                    bus.Read(0x2002);                                           // F141
                    bus.Write(0x2006, 0x2B);                                    // F144-F146
                    bus.Write(0x2006, ram[0x596 + x]);                          // F149-F14C
                    bus.Write(0x2007, ram[0x5A1 + x]);                          // F14F-F152
                }
            }
            ram[TileFlags] &= 0xBF;                                             // F15D-F162
            bus.Source = NameTableSource.Other;
        }
    }
}
