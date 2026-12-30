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

        public static void Run(Span<byte> ram, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            var video = new ClassicVideoState(ram);
            bus.Source = NameTableSource.Stream;
            game.ControlShadow |= 0x04;                                             // F0CE-F0D2: VRAM increment 32 (columns)
            bus.Write(0x2000, game.ControlShadow);                                  // F0D4
            bus.Read(0x2002);                                                       // F0D7
            bus.Write(0x2006, 0x20);                                                // F0DA-F0DC
            bus.Write(0x2006, video.FirstColumnLow);                                // F0DF-F0E2
            for (int x = 0; x < 0x1A; x++) bus.Write(0x2007, video.FirstColumn[x]); // F0E5-F0F1
            bus.Read(0x2002);                                                       // F0F3
            bus.Write(0x2006, 0x28);                                                // F0F6-F0F8
            bus.Write(0x2006, video.SecondColumnLow);                               // F0FB-F0FE
            for (int x = 0; x < 0x10; x++) bus.Write(0x2007, video.SecondColumn[x]); // F101-F10D
            game.UploadFlags &= 0x7F;                                               // F10F-F114
            if ((game.UploadFlags & 0x40) != 0)                                     // F117-F11C
            {
                for (int x = 0; x < 7; x++)                                         // F121-F13C
                {
                    bus.Read(0x2002);                                               // F123
                    bus.Write(0x2006, 0x23);                                        // F126-F128
                    bus.Write(0x2006, video.FirstAttributeAddresses[x]);            // F12B-F12E
                    bus.Write(0x2007, video.FirstAttributes[x]);                    // F131-F134
                }
                for (int x = 0; x < 4; x++)                                         // F13F-F15A
                {
                    bus.Read(0x2002);                                               // F141
                    bus.Write(0x2006, 0x2B);                                        // F144-F146
                    bus.Write(0x2006, video.SecondAttributeAddresses[x]);           // F149-F14C
                    bus.Write(0x2007, video.SecondAttributes[x]);                   // F14F-F152
                }
            }
            game.UploadFlags &= 0xBF;                                               // F15D-F162
            bus.Source = NameTableSource.Other;
        }
    }
}
