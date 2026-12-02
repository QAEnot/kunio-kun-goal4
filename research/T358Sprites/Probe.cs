using Kunio.Nes.Oracle.T358;

namespace Kunio.Research.T358Sprites;

/// <summary>Runs into a match and saves every 100th frame (RGB through the $401B colours) with OAM, RAM, palette and colour dumps.</summary>
public static class Probe
{
    public static void Run(T358Machine m, string outDir, int frames, int team0, int team1)
    {
        m.PlanarSprites = true;
        m.LatchedOuter = true;
        long start = T358Menus.ToMatch(m, team0, team1);
        Console.WriteLine($"match at frame {start}: teams {m.Ram[0x52C]:X2}/{m.Ram[0x52D]:X2}");
        while (m.Frames < start + frames)
        {
            m.RunFrame();
            if ((m.Frames - start) % 100 != 0) continue;
            string n = Path.Combine(outDir, $"m{m.Frames:D5}");
            Png.SaveRaw(m.FrameRaw, 256, 240, m.Colours, n + ".png");
            File.WriteAllBytes(n + ".oam", m.Oam.ToArray());
            File.WriteAllBytes(n + ".ram", m.Ram.ToArray().Concat(m.Wram.ToArray()).ToArray());
            File.WriteAllBytes(n + ".pal", m.Palette.ToArray());
            File.WriteAllBytes(n + ".rgb", m.Colours);
        }
    }
}
