using Kunio.Nes.Oracle.T358;

namespace Kunio.Research.T358Sprites;

/// <summary>
/// E16.c: random play; at upload time (bank $20 $904E) the hack's frame id of each player object is tallied against the original's
/// animation state of the same object (set $61, animation $74). Prints every (type, set, animation) with the frame ids seen.
/// </summary>
public static class Map
{
    public static void Run(byte[] rom, int team0, int team1, int frames)
    {
        var m = new T358Machine(rom) { LatchedOuter = true };
        long start = T358Menus.ToMatch(m, team0, team1);
        m.WatchAddress = 0x31;
        uint seed = 4242;
        var tally = new SortedDictionary<string, SortedDictionary<int, int>>();
        var entry = new SortedDictionary<string, int>();
        m.OnStep = mm =>
        {
            if (mm.Cpu.PC == 0x8000 && mm.PrgBank(0) == 0x1C)
            {
                int ox = mm.Ram[0x79B];
                string k = $"entry obj<12 {ox < 12} table {mm.Ram[0x31]:X2}{mm.Ram[0x30]:X2} index {mm.Ram[0x79E]:X2} bankA000 {mm.PrgBank(1):X2}"
                    + (mm.Ram[0x31] != 0x82 && mm.WatchLog.Count > 0 ? $" set by {mm.WatchLog[^1]} obj {ox} 486 {mm.Ram[0x486 + ox]:X2} 459 {mm.Ram[0x459 + ox]:X2}" : "");
                mm.WatchLog.Clear();
                entry[k] = entry.TryGetValue(k, out int c0) ? c0 + 1 : 1;
            }
            if (mm.Cpu.PC != 0x904E || mm.PrgBank(0) != 0x20 || mm.Cpu.Y >= 13) return;
            int o = mm.Cpu.Y, type = mm.Wram[0x1B50 + o], frame = mm.Wram[0x1B60 + o];
            string key = o == 12 ? $"ball set {mm.Ram[0x61 + o]:X2} anim {mm.Ram[0x74 + o]:X2}"
                : $"t{type} {(o >= 10 ? "K" : "P")} set {mm.Ram[0x61 + o]:X2} anim {mm.Ram[0x74 + o] & 0x7F:X2}";
            if (!tally.TryGetValue(key, out var seen)) tally[key] = seen = new SortedDictionary<int, int>();
            seen[frame] = seen.TryGetValue(frame, out int c) ? c + 1 : 1;
        };
        for (int f = 0; f < frames; f++)
        {
            seed = seed * 1103515245 + 12345;
            int phase = f % 40;
            m.Pads[0] = (byte)(phase < 20 ? (seed >> 16 & 0xF0) | (phase % 10 < 3 ? (seed >> 24 & 3) : 0) : 0);
            seed = seed * 1103515245 + 12345;
            m.Pads[1] = (byte)(phase >= 20 ? (seed >> 16 & 0xF0) | (phase % 10 < 3 ? (seed >> 24 & 3) : 0) : 0);
            m.RunFrame();
        }
        foreach (var (k, c) in entry) Console.WriteLine($"{k}: {c}");
        m.WatchAddress = -1; m.WatchLog.Clear();
        m.WatchFrom = 0x7B70; m.WatchTo = 0x7B7C;
        for (int f = 0; f < 600; f++) m.RunFrame();
        foreach (var g in m.WatchLog.Select(l => System.Text.RegularExpressions.Regex.Replace(l, @"^frame \d+ pc=\w+ |\$7B7\w=\w\w ", ""))
                     .GroupBy(l => l).OrderByDescending(g => g.Count()))
            Console.WriteLine($"writer {g.Key}: {g.Count()}");
        foreach (var (key, seen) in tally)
            Console.WriteLine($"{key}: {string.Join(" ", seen.Select(p => $"{p.Key:X2}x{p.Value}"))}");
    }
}
