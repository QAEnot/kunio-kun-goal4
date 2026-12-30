using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// The three VRAM bodies of the NMI's upload step 07:EFAD (the dispatcher is E4.3.p): the generic upload queues
    /// (07:EFE5), the frame-1 HUD rows (07:D61A with 07:D6CF) and the frame-2 work (07:F340).
    /// </summary>
    public static class ClassicVramUpload
    {
        /// <summary>
        /// 07:EFE5..F0B3: the attribute ($0693), graphics ($06B6) and palette ($06D9) queues, in this order: for each
        /// head &lt; $80, PPUCTRL increment from its bit byte, the address, <c>length</c> bytes to $2007 (length 0 writes
        /// 256 bytes, as DEY wraps), head := $FF. The palette queue at $3Fxx then resets the address to $3F00/$0000.
        /// A length ≥ $21 loops forever in the original.
        /// </summary>
        public static void Queues(Span<byte> ram, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            var video = new ClassicVideoState(ram);
            Queue(game, bus, video.Attributes, "EFE5");                             // EFE5-F01F
            Queue(game, bus, video.Graphics, "F022");                               // F022-F05C
            if (video.Palette.AddressHigh >= 0x80) return;                          // F05F-F062
            Queue(game, bus, video.Palette, "F05F", palette: true);                 // F064-F0B0
        }

        private static void Queue(ClassicImage game, PpuBus bus, ClassicVramBuffer queue, string at, bool palette = false)
        {
            if (queue.AddressHigh >= 0x80) return;                                  // LDA head / BMI
            game.ControlShadow = (byte)((game.ControlShadow & 0xFB) | queue.Increment); // AND #$FB / ORA bit / STA $4C
            bus.Write(0x2000, game.ControlShadow);                                  // STA $2000
            queue.Increment = 0;                                                    // LDA #0 / STA bit
            bus.Read(0x2002);                                                       // LDA $2002
            bus.Write(0x2006, queue.AddressHigh);                                   // address high
            bus.Write(0x2006, queue.AddressLow);                                    // address low
            int length = queue.Length;
            if (length >= 0x21)                                                     // CPY #$21 / BCS back: the loop repeats with the same bytes forever
                throw new NotSupportedException($"07:{at}: VRAM queue ${queue.BaseAddress:X4} with length ${length:X2} loops forever in the original.");
            int x = 0, y = length;
            do
            {
                bus.Write(0x2007, queue.Tile(x));                                   // LDA data,X / STA $2007
                x = (x + 1) & 0xFF;                                                 // INX
                y = (y - 1) & 0xFF;                                                 // DEY
            } while (y != 0);                                                       // BNE
            if (palette && queue.AddressHigh == 0x3F)                               // F097-F09C
            {
                bus.Write(0x2006, 0x3F);                                            // F09E-F0A0
                bus.Write(0x2006, 0x00);                                            // F0A3-F0A5
                bus.Write(0x2006, 0x00);                                            // F0A8
                bus.Write(0x2006, 0x00);                                            // F0AB
            }
            queue.AddressHigh = 0xFF;                                               // LDA #$FF / STA head
        }

        /// <summary>
        /// 07:D61A..D6CE: in play ($59 = 2 or 6, equal to its copy $5A), PPUCTRL +1 and the HUD rows requested by
        /// $05AB bit 5 (attribute row: $2A61 and five 5-byte rows at $2A81.. from $0696+) and bit 4 (graphics row:
        /// $2A74 and five rows at $2A94.. from $0696+$24..); then $05AB &amp;= $CF.
        /// </summary>
        public static void Frame1Hud(Span<byte> ram, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            var video = new ClassicVideoState(ram);
            int s = game.Subscreen;
            if (s != game.PreviousSubscreen || (s != 2 && s != 6)) return;          // D61A-D628
            game.ControlShadow &= 0xFB;                                             // D629-D62D
            bus.Write(0x2000, game.ControlShadow);                                  // D62F
            if ((game.UploadFlags & 0x20) != 0)                                     // D632-D637
            {
                bus.Read(0x2002);                                                   // D63C
                bus.Write(0x2006, 0x2A);                                            // D63F-D641
                bus.Write(0x2006, 0x61);                                            // D644-D646
                bus.Write(0x2007, video.Attributes.Tile(0));                        // D649-D64C
                int x = 1;                                                          // D64F
                bus.Read(0x2002);                                                   // D651
                bus.Write(0x2006, 0x2A);                                            // D654-D656
                foreach (int low in new[] { 0x81, 0x07, 0x27, 0x47, 0x67, 0x87 }) x = Row(ram, bus, low, x);   // D659-D674
                bus.Write(0x2006, 0x00);                                            // D677-D679
            }
            if ((game.UploadFlags & 0x10) != 0)                                     // D67C-D681
            {
                bus.Read(0x2002);                                                   // D686
                bus.Write(0x2006, 0x2A);                                            // D689-D68B
                bus.Write(0x2006, 0x74);                                            // D68E-D690
                bus.Write(0x2007, video.Graphics.Tile(0));                          // D693-D696 (буфер_графики)
                int x = 0x24;                                                       // D699
                bus.Read(0x2002);                                                   // D69B
                bus.Write(0x2006, 0x2A);                                            // D69E-D6A0
                foreach (int low in new[] { 0x94, 0x1A, 0x3A, 0x5A, 0x7A, 0x9A }) x = Row(ram, bus, low, x);   // D6A3-D6BE
                bus.Write(0x2006, 0x00);                                            // D6C1-D6C3
            }
            game.UploadFlags &= 0xCF;                                               // D6C6-D6CB
        }

        // D6CF: A = address low; five bytes from $0696,X; then $2002 and the next address high $2A.
        private static int Row(Span<byte> ram, PpuBus bus, int low, int x)
        {
            var video = new ClassicVideoState(ram);
            bus.Write(0x2006, (byte)low);                                           // D6CF
            for (int y = 4; y >= 0; y--)                                            // D6D2, D6DB-D6DC (BPL)
            {
                bus.Write(0x2007, video.Attributes.Tile(x));                        // D6D4-D6D7
                x = (x + 1) & 0xFF;                                                 // D6DA
            }
            bus.Read(0x2002);                                                       // D6DE
            bus.Write(0x2006, 0x2A);                                                // D6E1-D6E3
            return x;
        }

        /// <summary>
        /// 07:F340..F3A4: pending queues → <see cref="Queues"/>; otherwise in play ($59 = $5A) the six HUD tiles
        /// $05A5..$05AA (X = 5..0) to $2A2D when $59 is 2 or 6, then the footprints: for X = $05F0 − 1 .. 0 the address
        /// $05E8,X/$05EC,X and the byte $FF; $05F0 := 0.
        /// </summary>
        public static void Frame2(Span<byte> ram, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            var video = new ClassicVideoState(ram);
            if ((video.Attributes.AddressHigh & video.Graphics.AddressHigh & video.Palette.AddressHigh) != 0xFF) { Queues(ram, bus); return; }   // F340-F34D
            int s = game.Subscreen;
            if (s != game.PreviousSubscreen) return;                                // F350-F354
            if (s == 2 || s == 6)                                                   // F356-F35C
            {
                game.ControlShadow &= 0xFB;                                         // F361-F365
                bus.Write(0x2000, game.ControlShadow);                              // F367
                bus.Read(0x2002);                                                   // F36A
                bus.Write(0x2006, 0x2A);                                            // F36D-F36F
                bus.Write(0x2006, 0x2D);                                            // F372-F374
                for (int t = 5; t >= 0; t--) bus.Write(0x2007, game.HudTile(t));   // F377-F380
            }
            int count = game.FootprintCount;                                        // F382
            if (count == 0) return;                                                 // F385
            int x = (count - 1) & 0xFF;                                             // F387
            bus.Source = NameTableSource.Footprint;
            while (true)
            {
                bus.SourceIndex = x;
                bus.Read(0x2002);                                                   // F388
                bus.Write(0x2006, game.FootprintHigh(x));                           // F38B-F38E
                bus.Write(0x2006, game.FootprintLow(x));                            // F391-F394
                bus.Write(0x2007, 0xFF);                                            // F397-F399
                x = (x - 1) & 0xFF;                                                 // F39C DEX
                if (x >= 0x80) break;                                               // F39D BPL
            }
            bus.Source = NameTableSource.Other;
            game.FootprintCount = 0;                                                // F39F-F3A1
        }
    }
}
