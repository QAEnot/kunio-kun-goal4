using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E4.12: Start pressed during the attract demo (title → story → demo match, $57 = 1) returns to the title. The input is
/// the client's autoplay generator (seed 12345: a new pair of pad bytes every sixth step) from zero RAM, with Start on
/// pad 1 in the demo's play (00/02) whenever step % 13 == 0. Found in E4.11: on 01/0A an object's terrain read went to a
/// PPU register and Core stopped.
/// </summary>
public sealed class DemoStartTests(ITestOutputHelper output)
{
    internal static (byte, byte) Pads(byte[] ram, ref uint seed, ref long autoStep, ref int step)
    {
        byte a = 0, b = 0;
        if (autoStep++ % 6 == 0)
        {
            byte[] dirs = { 0x00, 0x08, 0x04, 0x02, 0x01, 0x0A, 0x09, 0x06, 0x05 };
            byte[] buttons = { 0x00, 0x80, 0x40, 0xC0 };
            seed = unchecked(seed * 1103515245 + 12345); int x = (int)(seed >> 16); a = (byte)(dirs[x % 9] | buttons[(x / 9) % 4]);
            seed = unchecked(seed * 1103515245 + 12345); x = (int)(seed >> 16); b = (byte)(dirs[x % 9] | buttons[(x / 9) % 4]);
        }
        if (ram[0x58] == 0 && ram[0x59] == 2 && step % 13 == 0) a = 0x10;
        step++;
        return (a, b);
    }

    [SkippableFact]
    public void StartInTheDemoReturnsToTheTitle()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        uint seed = 12345; long autoStep = 0; int step = 0;
        var screens = new List<string>();
        string last = "";
        var r = MainLoopOracle.Run(prg, new byte[0x800], (ram, _) =>
        {
            string now = $"{ram[0x58]:X2}/{ram[0x59]:X2}";
            if (now != last) { screens.Add($"{now}@{step}"); last = now; }
            return Pads(ram, ref seed, ref autoStep, ref step);
        }, _ => step > 2600, 2601, "demo start");
        output.WriteLine($"{r.Steps} steps: {string.Join(" ", screens)}");
        Assert.Contains("01/0A@1637", screens);                                // the path of the Mesen capture
        Assert.Equal(2601, r.Steps);
    }

    /// <summary>The RAM after the step with the PPU open-bus read (1694) equals Mesen's (research/traces/demo, private;
    /// recorded by research/mesen/demo_start.lua), outside the interrupt domain.</summary>
    [SkippableFact]
    public void OpenBusStepMatchesMesen()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "traces", "demo", "demo-start.demo.txt");
        Skip.IfNot(File.Exists(path), "The private Mesen capture research/traces/demo/demo-start.demo.txt is missing.");
        byte[]? mesen = null;
        foreach (string line in File.ReadLines(path))
            if (line.StartsWith("ram 1695 ", StringComparison.Ordinal)) mesen = Convert.FromHexString(line[9..]);
        Assert.NotNull(mesen);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        uint seed = 12345; long autoStep = 0; int step = 0;
        var r = MainLoopOracle.Run(prg, new byte[0x800], (ram, _) => Pads(ram, ref seed, ref autoStep, ref step), _ => step >= 1695, 1695, "demo start");
        int differ = 0;
        for (int a = 0; a < 0x800; a++)
            if (!MainLoopOracle.IsInterruptDomain(a) && r.Ram[a] != mesen![a]) { differ++; output.WriteLine($"${a:X4} Core/ROM {r.Ram[a]:X2} Mesen {mesen[a]:X2}"); }
        Assert.Equal(0, differ);
    }
}
