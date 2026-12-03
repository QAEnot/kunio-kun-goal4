using Kunio.Nes.Oracle.T358;

namespace Kunio.Research.T358Sprites;

/// <summary>E14.q: the T358 presentation screen (02/83) for two teams: frames every <c>every</c> frames as PNG.</summary>
public static class Versus
{
    public static void Run(byte[] rom, string outDir, int team0, int team1, int frames, int every)
    {
        Directory.CreateDirectory(outDir);
        var m = new T358Machine(rom) { PlanarSprites = true, LatchedOuter = true };
        bool poked = false;
        long first = -1;
        while (m.Frames < 6000)
        {
            int screen = m.Ram[0x58] << 8 | m.Ram[0x59];
            long f = m.Frames;
            m.Pads[0] = m.Pads[1] = 0;
            if (screen == 0x0286 && !poked) { m.Poke(0x52C, (byte)team0); m.Poke(0x52D, (byte)team1); poked = true; }
            bool press = f % 60 < 6;
            if (f is >= 350 and < 356 || f is >= 450 and < 456) m.Pads[0] = T358Menus.Start;
            else if (screen == 0x0281 && f >= 560 && press) m.Pads[0] = T358Menus.A;
            else if (screen == 0x0285 && press) m.Pads[0] = m.Pads[1] = T358Menus.A;
            else if (screen == 0x0286 && press) m.Pads[0] = T358Menus.A;
            m.RunFrame();
            if (screen == 0x0283 && first < 0) first = m.Frames;
            if (first >= 0)
            {
                long k = m.Frames - first;
                if (k % every == 0) Png.SaveRaw(m.FrameRaw, 256, 240, m.Colours, Path.Combine(outDir, $"v{team0:X2}-{team1:X2}-{k:D4}.png"));
                if (k == frames)
                {
                    var w = m.Wram;
                    for (int o = 0; o < 32; o++)
                        if (w[0x1A40 + o] != 0 || w[0x1A00 + o] != 0)
                            Console.WriteLine($"obj {o,2}: type {w[0x1A00 + o]:X2} frame {w[0x1A20 + o]:X2} on {w[0x1A40 + o]:X2} 7B50 {(o < 16 ? w[0x1B50 + o] : 0):X2} 7B60 {(o < 16 ? w[0x1B60 + o] : 0):X2}");
                    var pal = m.Palette;
                    for (int row = 0; row < pal.Length / 16; row++)
                    {
                        var line = new System.Text.StringBuilder($"pal {row:X2}:");
                        for (int i = 0; i < 16; i++) { byte v = pal[row * 16 + i]; line.Append($" {v:X2}={m.Colours[v * 3]:X2}{m.Colours[v * 3 + 1]:X2}{m.Colours[v * 3 + 2]:X2}"); }
                        Console.WriteLine(line);
                    }
                    return;
                }
            }
        }
        throw new InvalidOperationException("no 02/83");
    }
}
