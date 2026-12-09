using Kunio.Nes.Oracle;
using Kunio.Nes.Oracle.T358;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Nes.Oracle.Tests;

/// <summary>E23.a probe (research/notes/T358-SUPERS.md): every call of T358's super chooser (08/09 $BA1B) in a CPU-played match, its inputs and result.</summary>
public sealed class T358SuperProbe
{
    private static readonly byte[] Forced = { 0x08, 0x09, 0x0F, 0x11, 0x12, 0x23, 0x2C, 0x2F, 0x31, 0x2E, 0x30, 0x32 };
    private readonly ITestOutputHelper _out;
    public T358SuperProbe(ITestOutputHelper output) => _out = output;

    [Theory(Skip = "E23.a research probe (minutes): remove Skip to run; output via --logger \"console;verbosity=detailed\"")]
    [InlineData(-1, -1, 40000)]
    [InlineData(0, 1, 150000)]
    [InlineData(-1, -1, 30000, true)]
    public void LogChooser(int team0, int team1, int frames, bool force = false)
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        var m = new T358Machine(File.ReadAllBytes(path)) { LatchedOuter = true };
        long start = T358Menus.ToMatch(m, team0, team1);
        string? pending = null;
        int lastSuper = -1; int calls = 0; var hits = new Dictionary<string,int>();
        m.OnStep = mm =>
        {
            if (mm.Cpu.PC == 0xBA1B) hits[$"{mm.PrgBank(0):X2},{mm.PrgBank(1):X2}"] = hits.GetValueOrDefault($"{mm.PrgBank(0):X2},{mm.PrgBank(1):X2}") + 1;
            if (mm.PrgBank(1) != 0x09) return;
            var r = mm.Ram; var w = mm.Wram;
            ushort pc = mm.Cpu.PC;
            if (pc == 0xBA1B)
            {
                int x = mm.Cpu.X, o = r[0x4D6];
                pending = $"f{mm.Frames} ball{x} owner{o} om{r[0x459 + o]:X2} o486={r[0x486 + o]:X2} face{r[0x4A3 + o]:X2} X={w[0x18C0 + x]:X2}{w[0x18A0 + x]:X2} Z={w[0x1980 + x]:X2}{w[0x1960 + x]:X2} " +
                          $"$57={r[0x57]:X2} 650={r[0x650 + o]:X2} team={r[0x52C + (o & 1)]:X2} ch={r[0x532 + o]:X2} 725={r[0x725]:X2}/{r[0x726]:X2} 776={r[0x776]:X2} pw={r[0x4F0]:X2}";
            }
            else if (pc == 0xBAD3 && pending != null)
            {
                _out.WriteLine($"{pending} -> 50F={r[0x50F]:X2} 1C={r[0x1C]:X2} pw={r[0x4F0]:X2}");
                if (force) { byte f = Forced[calls++ % Forced.Length]; mm.Poke(0x50F, f); _out.WriteLine($"  forced 50F={f:X2}"); }
                pending = null;
            }
        };
        var rng = new Random(team0 + 7);
        byte held0 = 0, held1 = 0; byte[]? watch = null;
        while (m.Frames < start + frames)
        {
            if (m.Frames % 12 == 0)
            {
                byte Pick() { int d = rng.Next(8); byte dir = (byte)(d < 3 ? 0x80 : d < 6 ? 0x40 : d == 6 ? 0x10 : 0x20); int b = rng.Next(10); return (byte)(dir | (b < 3 ? 2 : b < 5 ? 1 : b == 5 ? 3 : 0)); }
                held0 = Pick(); held1 = Pick();
            }
            bool pulse = m.Frames % 12 < 4;
            m.Pads[0] = pulse ? held0 : (byte)(held0 & 0xF0);
            m.Pads[1] = pulse ? held1 : (byte)(held1 & 0xF0);
            m.RunFrame();
            int s = m.Ram[0x50F];
            byte[] now = { m.Ram[0x725], m.Ram[0x726], m.Ram[0x776], m.Ram[0x777], m.Ram[0x5C], m.Ram[0x778] };
            if (watch != null && !now.SequenceEqual(watch) && (now[0] != watch[0] && (watch[0] == 0 || now[0] == 0) || now[2] != watch[2] || now[3] != watch[3] || now[4] != watch[4]))
                _out.WriteLine($"  w{m.Frames} 725={now[0]:X2}/{now[1]:X2} 776={now[2]:X2} 777={now[3]:X2} 778={now[5]:X2} 5C={now[4]:X2} owner={m.Ram[0x4D6]:X2} om={m.Ram[0x459 + Math.Min((int)m.Ram[0x4D6], 12)]:X2} ballm={m.Ram[0x465]:X2} 50F={m.Ram[0x50F]:X2}");
            watch = now;
            if (m.Frames % 2000 == 0) _out.WriteLine($" t{m.Frames} ballX={m.Wram[0x18C0+12]:X2}{m.Wram[0x18A0+12]:X2} 58/59={m.Ram[0x58]:X2}/{m.Ram[0x59]:X2} owner={m.Ram[0x4D6]:X2} score={m.Ram[0x52E]:X2}:{m.Ram[0x52F]:X2}");
            if (s != lastSuper) { if (s != 0) _out.WriteLine($"  f{m.Frames} 50F={s:X2} 510={m.Ram[0x510]:X2} 4C9={m.Ram[0x4C9]:X2}"); lastSuper = s; }
        }
        foreach (var kv in hits) _out.WriteLine($"BA1B hits banks {kv.Key}: {kv.Value}");
    }
}
