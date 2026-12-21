using System;

namespace Kunio.Game.Content.Packs;

/// <summary>Original, editable indexed art. Examples are ordinary clips after placement.</summary>
public static class StadiumAnimationExamples
{
    private const byte Ink = 0x10, White = 0x31, Steel = 0x11, Sky = 0x32, Navy = 0x03,
        Gold = 0x29, Orange = 0x27, Red = 0x17, Face = 0x38, Blue = 0x22, Green = 0x2B;

    private sealed class Canvas(int width, int height)
    {
        public readonly byte[] Pixels = new byte[width * height];

        public void Box(int x, int y, int w, int h, byte c)
        {
            for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                if ((uint)i < width && (uint)j < height) Pixels[j * width + i] = c;
        }

        public void Line(int x, int y, int u, int v, byte c, int size = 1)
        {
            int steps = Math.Max(1, Math.Max(Math.Abs(u - x), Math.Abs(v - y)));
            for (int i = 0; i <= steps; i++)
                Box(x + (u - x) * i / steps, y + (v - y) * i / steps, size, size, c);
        }

        public void Disc(int x, int y, int r, byte c)
        {
            for (int i = -r; i <= r; i++)
            for (int j = -r; j <= r; j++)
                if (i * i + j * j <= r * r + r / 2) Box(x + i, y + j, 1, 1, c);
        }

        public void Spark(int x, int y, int r)
        {
            Line(x - r, y, x + r, y, White);
            Line(x, y - r, x, y + r, White);
            Disc(x, y, r / 2, Gold);
            Disc(x, y, r / 3, White);
        }

        public void Head(int x, int y, byte cap)
        {
            Disc(x, y, 6, Ink);
            Disc(x + 1, y + 1, 4, Face);
            Box(x + 3, y, 1, 2, Ink);
            Box(x - 4, y - 4, 8, 3, cap);
            Box(x - 2, y - 5, 5, 1, cap);
            Box(x - 4, y - 2, 12, 1, White);
            Box(x - 4, y, 2, 2, Orange);
        }
    }

    private static StadiumAnimation Build(int w, int h, int[] ticks, Action<Canvas, int> draw)
    {
        var frames = new StadiumCel[ticks.Length];
        for (int i = 0; i < ticks.Length; i++)
        {
            var c = new Canvas(w, h);
            draw(c, i);
            frames[i] = new StadiumCel(ticks[i], c.Pixels);
        }
        return new StadiumAnimation(w, h, frames);
    }

    public static StadiumAnimation Photographer() => Build(32, 32, [26, 6, 8, 3, 5, 6], (c, i) =>
    {
        int lift = i switch { 0 => 0, 1 or 5 => 3, _ => 6 };
        c.Box(2, 29, 21, 2, Ink);
        c.Line(10, 21, 5, 26, Ink, 5);
        c.Line(10, 21, 5, 26, Navy, 3);
        c.Box(12, 21, 8, 9, Ink);
        c.Box(14, 23, 4, 5, Blue);
        c.Box(15, 28, 7, 2, White);
        c.Box(5, 13, 12, 11, Ink);
        c.Box(6, 14, 9, 8, Orange);
        c.Box(6, 18, 9, 2, Gold);
        c.Head(10, 9 + lift / 3, Red);
        int y = 16 - lift;
        c.Line(7, 16, 11, 19, Ink, 4);
        c.Line(11, 19, 16, y + 2, Ink, 4);
        c.Line(8, 17, 11, 20, White, 2);
        c.Line(11, 20, 17, y + 3, Face, 2);
        c.Box(14, y, 9, 6, Ink);
        c.Box(15, y + 1, 5, 1, Steel);
        c.Box(16, y - 2, 4, 2, White);
        c.Box(21, y + 1, 4, 4, Steel);
        c.Box(24, y, 2, 6, Ink);
        c.Box(24, y + 1, 1, 4, Sky);
        c.Box(17, y + 4, 4, 2, Face);
        if (i == 3) { c.Spark(19, y - 3, 7); c.Spark(26, y + 2, 4); }
        if (i == 4) c.Spark(20, y - 4, 2);
    });

    public static StadiumAnimation Operator() => Build(40, 32, [14, 10, 9, 18, 9, 10], (c, i) =>
    {
        int pan = i <= 3 ? i : 6 - i;
        c.Box(3, 29, 16, 2, Ink);
        c.Line(9, 19, 4, 27, Ink, 4);
        c.Line(10, 19, 14, 27, Ink, 4);
        c.Line(10, 19, 5, 27, Blue, 2);
        c.Box(6, 10, 11, 11, Ink);
        c.Box(7, 11, 9, 8, Green);
        c.Head(10 + pan, 7, Blue);
        c.Box(5 + pan, 5, 3, 6, Steel);
        c.Line(9, 13, 14, 17, Ink, 4);
        c.Line(10, 14, 14, 18, Sky, 2);
        c.Line(15, 18, 20, 14, Face, 2);
        for (int k = -1; k <= 1; k++)
        {
            c.Line(24, 14, 24 + k * 9, 29, Ink, 2);
            c.Line(24, 14, 24 + k * 9, 29, Steel);
        }
        c.Box(21, 13, 8, 4, Ink);
        int x = 16 + pan;
        c.Box(x - 2, 6, 9, 4, Ink);
        c.Box(x, 3, 14, 11, Ink);
        c.Box(x + 1, 4, 11, 8, Steel);
        c.Box(x + 3, 6, 6, 4, Navy);
        c.Box(x + 4, 7, 4, 2, Sky);
        c.Box(x + 12, 5, 6, 7, Ink);
        c.Box(x + 13, 6, 3, 5, Steel);
        c.Box(x + 17, 6, 1, 5, Sky);
        c.Box(x + 8, 1, 3, 2, i % 2 == 0 ? Red : Gold);
    });

    public static StadiumAnimation Mascot() => Build(36, 40, [9, 5, 6, 7, 6, 5], (c, i) =>
    {
        int jump = i switch { 0 => 1, 1 or 5 => 0, 2 or 4 => 4, _ => 7 };
        int y = 19 - jump;
        c.Box(9, 38, 18, 1, Ink);
        for (int d = -1; d <= 1; d += 2)
        {
            int foot = 18 + d * (4 + jump / 2);
            c.Line(18 + d * 3, y + 13, foot, y + 16, Ink, 3);
            c.Box(foot - 3, y + 16, 8, 3, Ink);
            c.Box(foot - 2, y + 16, 6, 2, Orange);
            int wing = 17 + d * 13, tip = y + 10 - 2 * jump;
            c.Line(17 + d * 5, y + 7, wing, tip, Ink, 5);
            c.Line(18 + d * 5, y + 8, wing + 1, tip + 1, Green, 3);
            c.Box(wing + 1, tip + 1, 2, 2, White);
        }
        c.Disc(18, y + 9, 7, Ink);
        c.Disc(18, y + 9, 6, Green);
        c.Disc(18, y + 10, 4, White);
        c.Line(16, y - 6, 12, y - 10, Gold, 2);
        c.Line(17, y - 6, 20, y - 11, Orange, 2);
        c.Disc(18, y, 9, Ink);
        c.Disc(18, y, 8, Green);
        for (int x = 15; x <= 21; x += 6)
        {
            c.Disc(x, y, 3, White);
            c.Box(x, y - 1, 2, i == 1 ? 1 : 3, Ink);
        }
        c.Box(15, y + 3, 7, jump >= 4 ? 4 : 2, Ink);
        c.Box(14, y + 3, 9, 2, Gold);
        c.Box(16, y + 5, 5, 1, Orange);
        c.Box(11, y + 7, 15, 3, Red);
        c.Box(14, y + 7, 3, 3, White);
        c.Line(23, y + 8, 30, y + 11 - jump, Red, 2);
        if (jump >= 4) { c.Spark(5, 7, 2); c.Spark(30, 4, 3); }
    });

    public static StadiumAnimation Sign() => Build(96, 16, [4, 4, 4, 4, 4, 4, 4, 4], (c, i) =>
    {
        c.Box(0, 0, 96, 16, Ink);
        c.Box(1, 1, 94, 14, White);
        c.Box(2, 2, 92, 12, Navy);
        for (int x = -12 + 2 * i; x < 94; x += 16)
        for (int y = 3; y < 13; y++)
        {
            int at = x + Math.Min(y - 3, 12 - y);
            if (at >= 2 && at <= 90) c.Box(at, y, 4, 1, Sky);
        }
        c.Disc(48, 7, 7, Ink);
        c.Disc(48, 7, 6, Gold);
        c.Disc(48, 7, 5, White);
        c.Disc(48, 7, 2, Ink);
        for (int p = 0; p < 4; p++)
        {
            int a = (p * 2 + i) % 8;
            int[] d = [0, 4, 5, 4, 0, -4, -5, -4];
            c.Disc(48 + d[a], 7 + d[(a + 2) % 8], 1, Ink);
        }
    });
}
