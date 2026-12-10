using System.IO.Compression;
using Kunio.Nes.Oracle.T358;
using Xunit;

namespace Kunio.Nes.Oracle.Tests;

/// <summary>
/// E22.c probe: T358's stadium screens (00/08 after a clock poke, 00/03 and 00/05 if a goal falls). KUNIO_T358_STADIUM = an output
/// folder (private, artifacts/): RGB frames, VRAM, palette RAM, colour definitions, CHR offsets of every background tile, sub-screen log.
/// </summary>
public sealed class T358StadiumProbe
{
    [SkippableFact]
    public void DumpStadium()
    {
        string? folder = Environment.GetEnvironmentVariable("KUNIO_T358_STADIUM");
        Skip.If(folder == null, "E22.c research probe: set KUNIO_T358_STADIUM.");
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        Directory.CreateDirectory(folder!);
        var m = new T358Machine(File.ReadAllBytes(path)) { LatchedOuter = true, PlanarSprites = true };
        long start = T358Menus.ToMatch(m);
        int limit = int.TryParse(Environment.GetEnvironmentVariable("KUNIO_T358_FRAMES"), out int f) ? f : 3000;
        bool poke = Environment.GetEnvironmentVariable("KUNIO_T358_NOPOKE") == null;
        var log = new List<string> { $"match at {start}" };
        int last = -1, seen = 0;
        bool poked = false;
        int attack = Convert.ToInt32(Environment.GetEnvironmentVariable("KUNIO_T358_ATTACK") ?? "0", 16);
        var dumped = new HashSet<int>();
        for (long i = 0; i < limit; i++)
        {
            int now = m.Ram[0x58] << 8 | m.Ram[0x59];
            m.Pads[0] = m.Pads[1] = (byte)(now == 0x0001 && i % 60 < 6 ? T358Menus.A : 0);
            if (attack != 0 && now == 0x0002) m.Pads[0] = (byte)(attack | (i % 24 < 4 ? 0x02 : 0));   // run and shoot (B)
            if (poke && !poked && now != 0x0001 && i > 60) { m.Poke(0x5C1, 0); m.Poke(0x5C0, 0); m.Poke(0x5BF, 3); poked = true; log.Add($"{m.Frames} clock poked on {now:X4}"); }
            m.RunFrame();
            int screen = m.Ram[0x58] << 8 | m.Ram[0x59];
            if (screen != last) { log.Add($"{m.Frames} screen {screen:X4}"); last = screen; seen = 0; }
            seen++;
            if (screen == 0x0003)
                log.Add($"  3+{seen}: attr {string.Join(" ", Enumerable.Range(0x2BF0, 8).Select(a => m.Vram[m.NameTableIndex(a)].ToString("X2")))} pal2 {string.Join(" ", Enumerable.Range(0x20, 8).Select(a => m.Palette[a].ToString("X2")))} pal3 {string.Join(" ", Enumerable.Range(0x30, 4).Select(a => m.Palette[a].ToString("X2")))} rgb {string.Join(" ", Enumerable.Range(23 * 3, 8 * 3).Select(a => m.Colours[a].ToString("X2")))} t24 {string.Join(" ", Enumerable.Range(0x2B00, 32).Select(a => m.Vram[m.NameTableIndex(a)].ToString("X2")))}");
            bool stadium = screen is 0x0003 or 0x0005 or 0x0008 or 0x000A or 0x000C;
            if (stadium && seen % 10 == 0 && seen <= 400) Save(m, Path.Combine(folder!, $"s{screen:X4}-{seen:D3}.png"));
            if (stadium && seen == 60 && dumped.Add(screen)) Dump(m, folder!, $"{screen:X4}");
            if (screen == 0x0284 && log.Count > 3) break;
        }
        File.WriteAllLines(Path.Combine(folder!, "log.txt"), log);
    }

    /// <summary>E22.d probe: a goal (run right and shoot), then the clock poked to 0:03 whenever play runs, until the victory screen
    /// 00/0A; per 00/0A frame the hack's object records ($7A00 type, $7A20 frame, $7A40 on screen, $7B50/$7B60/$7B70) and the original's
    /// RAM of objects 1 and 3. KUNIO_T358_VICTORY = an output folder (private, artifacts/).</summary>
    [SkippableFact]
    public void DumpVictory()
    {
        string? folder = Environment.GetEnvironmentVariable("KUNIO_T358_VICTORY");
        Skip.If(folder == null, "E22.d research probe: set KUNIO_T358_VICTORY.");
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        Directory.CreateDirectory(folder!);
        var m = new T358Machine(File.ReadAllBytes(path)) { LatchedOuter = true, PlanarSprites = true };
        long start = T358Menus.ToMatch(m);
        var log = new List<string> { $"match at {start}" };
        int last = -1, seen = 0, goals = 0, winner = Environment.GetEnvironmentVariable("KUNIO_T358_WINNER") == "0" ? 0 : 1;
        bool pokedThisPlay = false;
        var seq = new System.Text.StringBuilder();
        for (long i = 0; i < 40000; i++)
        {
            int now = m.Ram[0x58] << 8 | m.Ram[0x59];
            m.Pads[0] = m.Pads[1] = (byte)((now == 0x0001 || now >> 8 == 0x02) && i % 60 < 6 ? T358Menus.A : 0);
            if (now == 0x0002 && goals == 0) m.Pads[winner] = (byte)((winner == 0 ? 0x80 : 0x40) | (i % 24 < 4 ? 0x02 : 0));
            if (now == 0x0002 && goals > 0 && !pokedThisPlay) { m.Poke(0x5C1, 0); m.Poke(0x5C0, 0); m.Poke(0x5BF, 3); pokedThisPlay = true; log.Add($"{m.Frames} clock poked, score {m.Ram[0x52E]:X2}-{m.Ram[0x52F]:X2}"); }
            if (now != 0x0002) pokedThisPlay = false;
            m.RunFrame();
            int screen = m.Ram[0x58] << 8 | m.Ram[0x59];
            if (screen != last && seq.Length > 0) { log.Add($"  seq {last:X4}: {seq}"); seq.Clear(); }
            if (screen != last) { log.Add($"{m.Frames} screen {screen:X4}"); if (screen == 0x0003 && (m.Ram[0x5C] & 2) != 0) goals++; last = screen; seen = 0; }
            seen++;
            if (screen is 0x000A or 0x0008 or 0x0005)
            {
                string Obj(int o) => $"{o:X}:t{m.Wram[0x1A00 + o]:X2} f{m.Wram[0x1A20 + o]:X2} on{m.Wram[0x1A40 + o]:X2} T{m.Wram[0x1B50 + o]:X2} F{m.Wram[0x1B60 + o]:X2} M{m.Wram[0x1B70 + o]:X2}";
                string Orig(int x) => $"x{x}: i{m.Ram[0x459 + x]:X2} d{m.Ram[0x46C + x]:X2} s{m.Ram[0x94 + x]:X2} f{m.Ram[0x4A3 + x]:X2} X{m.Ram[0x34D + x]:X2}{m.Ram[0x314 + x]:X2} Y{m.Ram[0x74 + x]:X2} h{m.Ram[0x3F6 + x]:X2} face{m.Ram[0x55C + x]:X2}";
                if (seen % 25 == 0 || m.Oam[0] != 0xF8) log.Add($"  A+{seen}: scroll {m.Scroll.T:X4}/{m.Scroll.FineX} ram58 {m.Ram[0x5A]:X2}{m.Ram[0x5B]:X2}{m.Ram[0x5C]:X2}{m.Ram[0x5D]:X2}");
                seq.Append($"{m.Wram[0x1B60 + 5]:X2}{(m.Wram[0x1A40 + 5] != 0 ? "" : "-")} ");
                if (seen % 5 == 1) log.Add($"  W{screen:X2}+{seen}: o5 {m.Wram[0x1B60 + 5]:X2} M{m.Wram[0x1B70 + 5]:X2} on{m.Wram[0x1A40 + 5]:X2} | o0-5 {string.Join(", ", Enumerable.Range(0, 6).Select(x => $"X{m.Ram[0x327 + x]:X2}{m.Ram[0x314 + x]:X2} Y{m.Ram[0x360 + x]:X2}{m.Ram[0x34D + x]:X2} h{m.Ram[0x386 + x]:X2}{m.Ram[0x373 + x]:X2} i{m.Ram[0x459 + x]:X2} a{m.Ram[0x61 + x]:X2} s{m.Ram[0x94 + x]:X2} d{m.Ram[0x46C + x]:X2} f{m.Ram[0x4A3 + x]:X2} c{m.Ram[0x55C + x]:X2}"))}");
                if (seen % 5 == 1) log.Add($"  {screen:X2}+{seen}: {string.Join(" ", Enumerable.Range(0, 16).Where(o => m.Wram[0x1A40 + o] != 0 || m.Wram[0x1A00 + o] != 0).Select(Obj))} | {Orig(1)} | {Orig(3)} | oam {string.Join(" ", Enumerable.Range(0, 16).Select(k => $"{m.Oam[4 * k]:X2}{m.Oam[4 * k + 1]:X2}{m.Oam[4 * k + 2]:X2}{m.Oam[4 * k + 3]:X2}"))}");
                if (seen % 50 == 0) Save(m, Path.Combine(folder!, $"v{screen:X2}-{seen:D3}.png"));
                if (seen == 60) Dump(m, folder!, "000A");
                if (seen > 4000) break;
            }
        }
        File.WriteAllLines(Path.Combine(folder!, "log.txt"), log);
    }

    private static void Dump(T358Machine m, string folder, string name)
    {
        File.WriteAllBytes(Path.Combine(folder, $"vram-{name}.bin"), m.Vram.ToArray());
        File.WriteAllBytes(Path.Combine(folder, $"pal-{name}.bin"), m.Palette.ToArray());
        File.WriteAllBytes(Path.Combine(folder, $"rgb-{name}.bin"), m.Colours);
        File.WriteAllBytes(Path.Combine(folder, $"ram-{name}.bin"), m.Ram.ToArray().Concat(m.Wram.ToArray()).ToArray());
        var lines = new List<string> { $"ctrl={m.Scroll.Ctrl:X2} t={m.Scroll.T:X4} fineX={m.Scroll.FineX}" };
        for (int table = 0; table < 2; table++)
            lines.Add($"table{table}: " + string.Join(" ", Enumerable.Range(0, 256).Select(t => m.BackgroundChrOffset(table, t << 5).ToString("X6"))));
        lines.Add("screen:");
        for (int r = 0; r < 30; r++) lines.Add(string.Join(" ", m.BackgroundChr.Skip(r * 32).Take(32).Select(o => o.ToString("X6"))));
        lines.Add("nametables (mirrored index):");
        for (int nt = 0; nt < 4; nt++)
            for (int r = 0; r < 30; r++)
                lines.Add($"nt{nt} r{r:D2}: " + string.Join(" ", Enumerable.Range(0, 32).Select(c => m.Vram[m.NameTableIndex(0x2000 | nt << 10 | r << 5 | c)].ToString("X2"))));
        for (int nt = 0; nt < 4; nt++)
            lines.Add($"attr{nt}: " + string.Join(" ", Enumerable.Range(0, 64).Select(c => m.Vram[m.NameTableIndex(0x23C0 | nt << 10 | c)].ToString("X2"))));
        File.WriteAllLines(Path.Combine(folder, $"info-{name}.txt"), lines);
    }

    private static void Save(T358Machine m, string path)
    {
        var raw = new byte[240 * (1 + 256 * 3)];
        for (int y = 0; y < 240; y++)
            for (int x = 0; x < 256; x++)
            {
                int c = m.FrameRaw[y * 256 + x], o = y * (1 + 768) + 1 + x * 3;
                raw[o] = m.Colours[3 * c]; raw[o + 1] = m.Colours[3 * c + 1]; raw[o + 2] = m.Colours[3 * c + 2];
            }
        using FileStream file = File.Create(path);
        file.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Fastest, true)) z.Write(raw);
        Chunk(file, "IHDR", new byte[] { 0, 0, 1, 0, 0, 0, 0, 240, 8, 2, 0, 0, 0 });
        Chunk(file, "IDAT", packed.ToArray());
        Chunk(file, "IEND", Array.Empty<byte>());
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var head = new byte[] { (byte)(data.Length >> 24), (byte)(data.Length >> 16), (byte)(data.Length >> 8), (byte)data.Length };
        s.Write(head);
        byte[] t = System.Text.Encoding.ASCII.GetBytes(type);
        s.Write(t);
        s.Write(data);
        uint crc = Crc(t.Concat(data).ToArray());
        s.Write(new[] { (byte)(crc >> 24), (byte)(crc >> 16), (byte)(crc >> 8), (byte)crc });
    }

    private static uint Crc(byte[] data)
    {
        uint c = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            c ^= b;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        }
        return ~c;
    }
}
