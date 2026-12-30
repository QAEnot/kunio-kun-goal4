using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// 05:BE34: text and emblems stored in CHR ROM copied to a name table. R0 := $74, R1 := $75 (BE34..BE43, select
    /// left at 1), then <c>$31</c> rows: <c>$30</c> bytes read through $2007 from <c>$2C/$2D</c> (one dummy read, BE57)
    /// into $0696, written through $2007 to <c>$2E/$2F</c>; the source advances by <c>$30</c>, the target by $20.
    /// The RAM effects ($2C..$2F, $0696..) are Core's (ClassicMenuScreen8.Copy); this runs on a copy of the RAM.
    /// </summary>
    public static class ClassicChrTextCopy
    {
        public static void Run(Span<byte> ram, PpuBus bus)
        {
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            bus.Write(0x8000, 0); bus.Write(0x8001, 0x74);
            bus.Write(0x8000, 1); bus.Write(0x8001, 0x75);
            int x = 0;
            do
            {
                bus.Read(0x2002);
                bus.Write(0x2006, scratch[0x2D]);
                bus.Write(0x2006, scratch[0x2C]);
                bus.Read(0x2007);
                int y = 0;
                do { game.Attribute(y) = bus.Read(0x2007); y = (y + 1) & 0xFF; } while (y < scratch[0x30]);
                bus.Read(0x2002);
                bus.Write(0x2006, scratch[0x2F]);
                bus.Write(0x2006, scratch[0x2E]);
                y = 0;
                do { bus.Write(0x2007, game.Attribute(y)); y = (y + 1) & 0xFF; } while (y < scratch[0x30]);
                int source = (scratch[0x2C] | scratch[0x2D] << 8) + scratch[0x30];
                scratch[0x2C] = (byte)source; scratch[0x2D] = (byte)(source >> 8);
                int target = (scratch[0x2E] | scratch[0x2F] << 8) + 0x20;
                scratch[0x2E] = (byte)target; scratch[0x2F] = (byte)(target >> 8);
                x++;
            } while (x < scratch[0x31]);
        }
    }
}
