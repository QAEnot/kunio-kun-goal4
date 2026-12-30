using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E25.j (developer 2026-12-15, not in the ROM; a match with rules): while a corner kick waits (sub-screen 6, `$5C` &amp; $0C = $08 as
    /// 01:BE98/BEDE read it, an outfield taker), the other team's objects are kept out of the corner's pocket: between the goal line and the
    /// penalty area's front line, beside the area. The area is 03:B0AE's (<see cref="ClassicAiTeam.FieldBand"/>): Y $60..$120, front line
    /// X = $F8 − (Y − $60) / 8 on the left, $308 + (Y − $60) / 8 on the right. The corner is the ball's quarter (01:BE9F: X high ≥ 2 right,
    /// Y ≥ $C0 bottom). An object found inside is moved to the nearer edge of the pocket.
    /// </summary>
    public static class CornerGuard
    {
        public const int AreaTop = 0x60, AreaBottom = 0x120, LeftFront = 0xF8, RightFront = 0x308;
        private const int Ball = 0x0C;

        /// <summary>A corner kick is waiting.</summary>
        public static bool IsCorner(ReadOnlySpan<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            return cpu.Subscreen == 6 && (cpu.MatchFlags & 0x0C) == 0x08 && cpu.LastOwner < 0x0A;
        }

        /// <summary>The penalty area's front line at <paramref name="y"/> on the left (side 0) or right (side 1).</summary>
        public static int Front(int side, int y)
        {
            int k = (y - AreaTop) >> 3;
            return side == 0 ? LeftFront - k : RightFront + k;
        }

        /// <summary>Whether (<paramref name="x"/>, <paramref name="y"/>) lies in the pocket of the corner (side 0 left / 1 right, top or not).</summary>
        public static bool InPocket(int side, bool top, int x, int y) =>
            (top ? y < AreaTop : y > AreaBottom) && (side == 0 ? x <= Front(0, y) : x >= Front(1, y));

        /// <summary>The corner of the waiting corner kick: (side, top), from the ball's position.</summary>
        public static (int Side, bool Top) Corner(ReadOnlySpan<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            return (cpu.Ball.XHigh >= 2 ? 1 : 0, cpu.Ball.YHigh == 0 && cpu.Ball.YLow < 0xC0);
        }

        public static void Apply(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (!IsCorner(ram)) return;
            (int side, bool top) = Corner(ram);
            int team = cpu.LastOwner & 1;
            for (int o = 0; o < Ball; o++)
            {
                if ((o & 1) == team) continue;
                int x = cpu.Slot(o).X, y = cpu.Slot(o).Y;
                if (!InPocket(side, top, x, y)) continue;
                int outX = side == 0 ? Front(0, y) + 1 : Front(1, y) - 1, outY = top ? AreaTop : AreaBottom;
                int dx = side == 0 ? outX - x : x - outX, dy = top ? outY - y : y - outY;
                if (dx <= dy) { cpu.Slot(o).XLow = (byte)outX; cpu.Slot(o).XHigh = (byte)(outX >> 8); }
                else { cpu.Slot(o).YLow = (byte)outY; cpu.Slot(o).YHigh = (byte)(outY >> 8); }
            }
        }
    }
}
