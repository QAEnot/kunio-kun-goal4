using Kunio.Nes.Oracle.T358;

namespace Kunio.Research.T358Sprites;

/// <summary>E17.b: how T358 passes. Finds a frame where pad 0's player has the ball in play, then holds A for several lengths.</summary>
public static class Passes
{
    public const byte A = 1, B = 2, Up = 0x10, Down = 0x20, Left = 0x40, Right = 0x80;

    // Kickoff pass, then idle until pad 0's object owns the ball in play ($59 = 2).
    public static (T358Machine M, long Start) ToPossession(byte[] rom, int team0, int team1, long after = 0)
    {
        var m = new T358Machine(rom);
        long start = T358Menus.ToMatch(m, team0, team1);
        while (m.Frames < start + 12000)
        {
            long f = m.Frames - start;
            m.Pads[0] = (byte)(f >= 120 && f < 125 ? A : f > 200 ? Chase(m) : 0);
            m.Pads[1] = 0;
            m.RunFrame();
            int obj = m.Ram[0x568];
            if (Environment.GetEnvironmentVariable("E17B_TRACE") != null && f % 20 == 0)
                Console.WriteLine($"{f}: 58/59 {m.Ram[0x58]:X2}/{m.Ram[0x59]:X2} 568 {m.Ram[0x568]:X2} {m.Ram[0x569]:X2} 4D6 {m.Ram[0x4D6]:X2} 465 {m.Ram[0x465]:X2} ball {m.Ram[0x459 + 12]:X2}");
            if (f > 200 && f > after && m.Ram[0x58] == 0 && m.Ram[0x59] == 2 && m.Ram[0x4D6] == 0 && (m.Ram[0x465] & 0x7F) == 3)
                return (m, m.Frames);
        }
        throw new InvalidOperationException("no possession");
    }

    // Pad 0's player (object 0) runs at the ball.
    private static byte Chase(T358Machine m)
    {
        int X(int o) => m.Wram[0x18A0 + o] | m.Wram[0x18C0 + o] << 8;
        int Y(int o) => m.Wram[0x1900 + o] | m.Wram[0x1920 + o] << 8;
        int dx = X(12) - X(0), dy = Y(12) - Y(0);
        byte p = 0;
        if (dx > 2) p |= Right; else if (dx < -2) p |= Left;
        if (dy > 2) p |= Down; else if (dy < -2) p |= Up;
        return p;
    }

    public static void Probe(byte[] rom)
    {
        var (m, at) = ToPossession(rom, 0, 2);
        Console.WriteLine($"possession at {at}, owner {m.Ram[0x4D6]:X2}");
        for (int i = 0; i < 40; i++)
        {
            m.Pads[0] = A;
            m.RunFrame();
            Dump(m, i);
        }
    }

    public static void Diff(byte[] rom)
    {
        var (a, at) = ToPossession(rom, 0, 2);
        var (b, _) = ToPossession(rom, 0, 2);
        for (int i = 0; i < 12; i++)
        {
            a.Pads[0] = A; b.Pads[0] = 0;
            a.RunFrame(); b.RunFrame();
            var diffs = new List<string>();
            for (int x = 0; x < 0x800; x++) if (a.Ram[x] != b.Ram[x]) diffs.Add($"{x:X4}:{b.Ram[x]:X2}>{a.Ram[x]:X2}");
            for (int x = 0; x < 0x2000; x++) if (a.Wram[x] != b.Wram[x]) diffs.Add($"{0x6000 + x:X4}:{b.Wram[x]:X2}>{a.Wram[x]:X2}");
            Console.WriteLine($"{i}: {string.Join(" ", diffs.Take(60))}");
        }
    }

    public static void Holds(byte[] rom, byte direction)
    {
        foreach (int hold in new[] { 3, 30, 70, 130, 200 })
        {
            var (m, at) = ToPossession(rom, 0, 2);
            int o = m.Ram[0x4D6];
            Console.WriteLine($"== hold {hold} direction {direction:X2}, owner {o:X2}");
            string last = "";
            for (int i = 0; i < hold + 120; i++)
            {
                m.Pads[0] = (byte)((i < hold ? A : 0) | (i < hold + 4 ? direction : 0));
                m.RunFrame();
                var r = m.Ram; var w = m.Wram;
                string line = $"p mv {r[0x459 + o]:X2} act {r[0x479 + o]:X2} | ball mv {r[0x459 + 12]:X2} owner {r[0x4D6]:X2} | 7840 {w[0x1840]:X2} 7BB0 {w[0x1BB0]:X2} 7BE0 {w[0x1BE0]:X2} 7830 {w[0x1830]:X2}";
                int bx = w[0x18A0 + 12] | w[0x18C0 + 12] << 8, by = w[0x1900 + 12] | w[0x1920 + 12] << 8;
                if (line != last) Console.WriteLine($"{i,4}: {line}   ball {bx:X4},{by:X4} h {r[0x373 + 12] | r[0x386 + 12] << 8:X4} vz {r[0x420 + 12] | r[0x42E + 12] << 8:X4}");
                last = line;
            }
        }
    }

    public static void Control(byte[] rom)
    {
        var (a, _) = ToPossession(rom, 0, 2);
        var (b, _) = ToPossession(rom, 0, 2);
        for (int i = 0; i < 30; i++) { a.Pads[0] = Down; b.Pads[0] = 0; a.RunFrame(); b.RunFrame(); }
        for (int o = 0; o < 12; o += 2)
            Console.WriteLine($"obj {o}: y {b.Wram[0x1900 + o] | b.Wram[0x1920 + o] << 8:X4} -> with Down {a.Wram[0x1900 + o] | a.Wram[0x1920 + o] << 8:X4}");
        var diffs = new List<string>();
        for (int x = 0x1800; x < 0x1C00; x++) if (a.Wram[x] != b.Wram[x]) diffs.Add($"{0x6000 + x:X4}:{b.Wram[x]:X2}>{a.Wram[x]:X2}");
        Console.WriteLine(string.Join(" ", diffs.Take(80)));
    }

    public static void Matrix(byte[] rom)
    {
        var dirs = new (string, byte)[] { ("none", 0), ("U", Up), ("D", Down), ("L", Left), ("R", Right), ("UL", Up | Left), ("UR", Up | Right), ("DL", Down | Left), ("DR", Down | Right) };
        foreach (bool running in new[] { false, true })
            foreach (var (name, d) in dirs)
            {
                var (m, at) = ToPossession(rom, 0, 2);
                int X(int o) => m.Wram[0x18A0 + o] | m.Wram[0x18C0 + o] << 8;
                int Y(int o) => m.Wram[0x1900 + o] | m.Wram[0x1920 + o] << 8;
                int H() => (m.Wram[0x19E0 + 12] - m.Wram[0x19C0 + 12]) & 0xFF;
                int pre = running ? 20 : 0;
                int kick = -1, maxH = 0, x0 = 0, y0 = 0, receiver = -1;
                var moves = new List<string>();
                string lastMv = "";
                for (int i = 0; i < pre + 140; i++)
                {
                    bool press = i >= pre && i < pre + 3;
                    m.Pads[0] = (byte)((press ? A : 0) | (running ? (i < pre + 8 ? (d != 0 ? d : Right) : 0) : (i < pre + 8 ? d : 0)));
                    m.RunFrame();
                    int bm = m.Ram[0x459 + 12] & 0x7F;
                    if (kick < 0 && bm != 3) { kick = i - pre; x0 = X(12); y0 = Y(12); }
                    string mv = $"{bm:X2}";
                    if (mv != lastMv) { moves.Add($"{mv}@{i - pre}"); lastMv = mv; }
                    if (kick >= 0) maxH = Math.Max(maxH, H());
                    for (int o = 0; o < 12; o++) if (m.Ram[0x668 + o] == 0x22 && receiver < 0) receiver = o;
                    if (kick >= 0 && i - pre == kick + 20)
                        Console.Write($"{(running ? "run " : "stand")} {name,-4}: kick {kick,3} d20 ({X(12) - x0,4},{Y(12) - y0,4}) ");
                }
                Console.WriteLine($"maxH {maxH,3} recv {receiver,2} owner {m.Ram[0x4D6]:X2} moves {string.Join(" ", moves.Take(8))}");
            }
    }

    public static void Curl(byte[] rom)
    {
        foreach (var (name, aim) in new (string, byte)[] { ("lofted", 0), ("flat", Right) })
            foreach (var (after, label) in new (byte, string)[] { (0, "none"), (Up, "Up"), (Down, "Down") })
            {
                var (m, _) = ToPossession(rom, 0, 2);
                var ys = new List<string>();
                for (int i = 0; i < 70; i++)
                {
                    m.Pads[0] = (byte)((i < 3 ? A : 0) | (i < 8 ? aim : i >= 16 ? after : 0));
                    m.RunFrame();
                    if (i % 10 == 9) ys.Add($"{m.Wram[0x1900 + 12] | m.Wram[0x1920 + 12] << 8:X4}");
                }
                Console.WriteLine($"{name,-6} {label,-4}: ball Y {string.Join(" ", ys)} owner {m.Ram[0x4D6]:X2}");
            }
    }

    public static void Trick(byte[] rom)
    {
        var dirs = new (string, byte)[] { ("none", 0), ("U", Up), ("D", Down), ("L", Left), ("R", Right), ("UL", Up | Left), ("UR", Up | Right), ("DL", Down | Left), ("DR", Down | Right) };
        foreach (var (name, d) in dirs)
        {
            var (m, _) = ToPossession(rom, 0, 2);
            var log = new List<string>();
            int H() => (m.Wram[0x19E0 + 12] - m.Wram[0x19C0 + 12]) & 0xFF;
            string last = "";
            for (int i = 0; i < 120; i++)
            {
                m.Pads[0] = (byte)((i < 60 ? A : 0) | (i >= 16 && i < 60 ? d : 0));
                m.RunFrame();
                string st = $"465 {m.Ram[0x465]:X2} 78F {m.Ram[0x78F]:X2} 759 {m.Ram[0x759]:X2}";
                if (st != last) { log.Add($"{i}:{st}"); last = st; }
                if (i % 15 == 14) log.Add($"[{i} x{m.Wram[0x18A0 + 12] | m.Wram[0x18C0 + 12] << 8:X4} y{m.Wram[0x1900 + 12] | m.Wram[0x1920 + 12] << 8:X4} h{H()}]");
            }
            Console.WriteLine($"{name,-4}: {string.Join(" ", log)} owner {m.Ram[0x4D6]:X2}");
        }
    }

    // When the pass hooks run: PC hits in bank $16 (8937 held-pass shot, 8B18 lead, 9D92 profile) with Z, $0465, $7BCD.
    public static void Calls(byte[] rom, byte aim, int hold)
    {
        var (m, _) = ToPossession(rom, 0, 2);
        int i = 0;
        m.OnStep = mm =>
        {
            if (mm.PrgBank(0) != 0x16) return;
            ushort pc = mm.Cpu.PC;
            if (pc == 0x8937 || pc == 0x8B18 || pc == 0x9D92 || pc == 0x8993)
                Console.WriteLine($"{i,3}: pc {pc:X4} Z {mm.Cpu.Z:X2} A {mm.Cpu.A:X2} 465 {mm.Ram[0x465]:X2} 7BCD {mm.Wram[0x1BCD]:X2} 72C {mm.Ram[0x72C]:X2} ballvx {mm.Ram[0x3F6 + 12]:X2}.{mm.Ram[0x3E8 + 12]:X2} vy {mm.Ram[0x412 + 12]:X2}.{mm.Ram[0x404 + 12]:X2}");
        };
        for (; i < 60; i++)
        {
            m.Pads[0] = (byte)((i < hold ? A : 0) | (i < 8 || i >= 16 && i < hold ? aim : 0));
            m.RunFrame();
            if (i >= 17 && i < 40 && i % 3 == 0)
                Console.WriteLine($"{i,3}: 465 {m.Ram[0x465]:X2} 78F {m.Ram[0x78F]:X2} x {m.Wram[0x18A0 + 12] | m.Wram[0x18C0 + 12] << 8:X4} y {m.Wram[0x1900 + 12] | m.Wram[0x1920 + 12] << 8:X4} h {(m.Wram[0x19E0 + 12] - m.Wram[0x19C0 + 12]) & 0xFF} owner {m.Ram[0x4D6]:X2}");
        }
    }

    public static void Threshold(byte[] rom)
    {
        foreach (int hold in new[] { 8, 12, 14, 16, 18, 24 })
        {
            var (m, _) = ToPossession(rom, 0, 2);
            int trick = -1, kick = -1;
            for (int i = 0; i < 60; i++)
            {
                m.Pads[0] = (byte)((i < hold ? A : 0) | Up);
                m.RunFrame();
                if (kick < 0 && (m.Ram[0x465] & 0x7F) == 4) kick = i;
                if (trick < 0 && m.Ram[0x465] == 0x85) trick = i;
            }
            Console.WriteLine($"hold {hold}: kick {kick}, trick {trick}");
        }
    }

    public static void Dump(T358Machine m, int i)
    {
        int o = m.Ram[0x4D6] < 12 ? m.Ram[0x4D6] : 0;
        var r = m.Ram; var w = m.Wram;
        Console.WriteLine($"{i,3}: obj {o:X2} owner {r[0x4D6]:X2} act {r[0x479 + o]:X2} mv {r[0x459 + o]:X2} 486 {r[0x486 + o]:X2} ball mv {r[0x459 + 12]:X2} 465 {r[0x465]:X2} " +
            $"ballX {r[0x314 + 12] | r[0x327 + 12] << 8:X4}/{w[0x18A0 + 12] | w[0x18C0 + 12] << 8:X4} h {r[0x373 + 12] | r[0x386 + 12] << 8:X4} vz {r[0x420 + 12] | r[0x42E + 12] << 8:X4} 04 {r[0x04]:X2} 570 {r[0x570]:X2}");
    }
}
