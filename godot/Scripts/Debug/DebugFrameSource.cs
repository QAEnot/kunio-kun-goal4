using System;
using Kunio.Client.Loop;

namespace Kunio.Client.Debug;

/// <summary>
/// Debug picture of the match from Core RAM, until the PPU frames (E4.3.n): dark green field, players as 4×4
/// squares (team 0 = even objects red, team 1 = odd objects blue; goalkeepers $0A/$0B brighter), the ball as a white
/// 3×3 square raised by its height above a grey shadow, and the score and step in a 3×5 pixel font. Positions are
/// world − camera. RAM (verified in Core, ClassicMotionIntegrator/ClassicCamera): X $0314/$0327, Y $034D/$0360,
/// height $0386/$0399 (lo/hi per object 0..12), camera $EC/$ED (X), $EE/$EF (Y), score $052E/$052F.
/// </summary>
public sealed class DebugFrameSource : IFrameSource
{
    private const int Width = 256, Height = 240;                             // the RAM debug view keeps the classic size
    private const int Ball = 12;

    /// <summary>The step counter shown at the top right (set by the runner).</summary>
    public long Step { get; set; }

    public void Render(ReadOnlySpan<byte> ram, byte[] rgb)
    {
        for (int i = 0; i < rgb.Length; i += 3) { rgb[i] = 0x1E; rgb[i + 1] = 0x5A; rgb[i + 2] = 0x28; }
        int camX = ram[0xEC] | ram[0xED] << 8, camY = ram[0xEE] | ram[0xEF] << 8;
        for (int x = 0; x <= Ball; x++)
        {
            int px = (ram[0x314 + x] | ram[0x327 + x] << 8) - camX;
            int py = (ram[0x34D + x] | ram[0x360 + x] << 8) - camY;
            int h = (short)(ram[0x386 + x] | ram[0x399 + x] << 8);
            if (x == Ball)
            {
                Box(rgb, px - 1, py - 1, 3, 2, 0x30, 0x40, 0x30);               // shadow on the ground
                Box(rgb, px - 1, py - 1 - h, 3, 3, 0xFF, 0xFF, 0xFF);
            }
            else
            {
                bool keeper = x >= 0x0A;
                if ((x & 1) == 0) Box(rgb, px - 2, py - 3 - h, 4, 4, keeper ? (byte)0xFF : (byte)0xD0, keeper ? (byte)0x90 : (byte)0x30, 0x30);
                else Box(rgb, px - 2, py - 3 - h, 4, 4, 0x30, keeper ? (byte)0xB0 : (byte)0x60, keeper ? (byte)0xFF : (byte)0xE0);
            }
        }
        Text(rgb, 4, 4, $"{ram[0x52E]}-{ram[0x52F]}");
        Text(rgb, Width - 4 - 4 * Step.ToString().Length, 4, Step.ToString());
    }

    private static void Box(byte[] rgb, int x0, int y0, int w, int h, byte r, byte g, byte b)
    {
        for (int y = Math.Max(y0, 0); y < Math.Min(y0 + h, Height); y++)
            for (int x = Math.Max(x0, 0); x < Math.Min(x0 + w, Width); x++)
            {
                int i = (y * Width + x) * 3;
                rgb[i] = r; rgb[i + 1] = g; rgb[i + 2] = b;
            }
    }

    // 3×5 digits and '-', one row per 3 bits (MSB = left).
    private static readonly int[][] Glyphs =
    {
        new[] { 7, 5, 5, 5, 7 }, new[] { 2, 6, 2, 2, 7 }, new[] { 7, 1, 7, 4, 7 }, new[] { 7, 1, 7, 1, 7 }, new[] { 5, 5, 7, 1, 1 },
        new[] { 7, 4, 7, 1, 7 }, new[] { 7, 4, 7, 5, 7 }, new[] { 7, 1, 1, 1, 1 }, new[] { 7, 5, 7, 5, 7 }, new[] { 7, 5, 7, 1, 7 },
    };

    private static void Text(byte[] rgb, int x, int y, string text)
    {
        foreach (char c in text)
        {
            int[] glyph = c == '-' ? new[] { 0, 0, 7, 0, 0 } : c >= '0' && c <= '9' ? Glyphs[c - '0'] : new[] { 0, 0, 0, 0, 0 };
            for (int row = 0; row < 5; row++)
                for (int col = 0; col < 3; col++)
                    if ((glyph[row] & (4 >> col)) != 0) Box(rgb, x + col, y + row, 1, 1, 0xFF, 0xFF, 0xFF);
            x += 4;
        }
    }
}
