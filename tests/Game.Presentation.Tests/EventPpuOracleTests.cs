using System.Globalization;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// Half-time menus, the half-time break and the match end drawn by <see cref="ClassicPresentation"/> against the ROM
/// (<see cref="PpuOracle"/>), from the private Mesen event captures research/traces/events/b5-{half,halfmenu,end}-*
/// (E1.7.j, B5): the capture's entry RAM, then its recorded pads step by step. Step boundaries are the executions of
/// 07:C478 in the capture (instruction ids); a step's pads are the first value read per port in it (.input.csv). Only
/// complete steps run (the last recorded step has no following C478).
/// </summary>
public class EventPpuOracleTests(ITestOutputHelper output)
{
    private static string Folder => Path.Combine(LocalAssets.TracesDirectory, "events");

    public static IEnumerable<object[]> Captures() =>
        Directory.Exists(Folder)
            ? Directory.EnumerateFiles(Folder, "b5-*.csv")
                .Where(p => !p.EndsWith(".input.csv", StringComparison.Ordinal) && !p.EndsWith(".ports.csv", StringComparison.Ordinal))
                .Select(Path.GetFileName).Where(n => n!.StartsWith("b5-half", StringComparison.Ordinal) || n!.StartsWith("b5-end", StringComparison.Ordinal))
                .Where(n => File.Exists(CaptureStart.PathFor(Path.Combine(Folder, n!))))
                .OrderBy(n => n, StringComparer.Ordinal).Select(n => new object[] { n! })
            : new[] { new object[] { "" } };

    [SkippableTheory]
    [MemberData(nameof(Captures))]
    public void EventScreensDrawLikeTheRom(string file)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        Skip.If(file.Length == 0, $"No private event captures in {Folder}.");
        string path = Path.Combine(Folder, file);
        CaptureStart start = CaptureStart.Load(CaptureStart.PathFor(path));
        Assert.True(start.Pc is 0xC478 or 0xC47A && start.A == 0, $"{file}: the capture does not start at a step entry (pc {start.Pc:X4}).");
        List<(byte P1, byte P2)> pads = StepPads(path);
        var oracle = new PpuOracle(start.Ram);
        var screens = new SortedSet<string>();
        for (int step = 0; step < pads.Count; step++)
        {
            byte[] ram = oracle.RomRam;
            screens.Add($"{ram[0x58]:X2}/{ram[0x59] & 0x7F:X2}");
            oracle.Step(pads[step].P1, pads[step].P2, $"{file} step {step} screen {ram[0x58]:X2}/{ram[0x59]:X2}");
        }
        output.WriteLine($"{file}: {oracle.Steps} steps ({oracle.SplitSteps} with the HUD split), screens {string.Join(' ', screens)}");
        Assert.True(oracle.Steps > 0, $"{file}: no complete step.");
    }

    // Instruction ids of the C478 executions split the capture into steps; the pads of a step are the first value read
    // per port at or after the step's start and before the next.
    private static List<(byte, byte)> StepPads(string path)
    {
        var starts = new List<long> { 0 };
        using (var reader = new StreamReader(path))
        {
            string? header = reader.ReadLine();
            string[] columns = header!.Split(',');
            int pc = Array.IndexOf(columns, "pc"), ev = Array.IndexOf(columns, "event"), id = Array.IndexOf(columns, "instruction_id");
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (!line.Contains(",50296,", StringComparison.Ordinal)) continue;
                string[] f = line.Split(',');
                if (f[pc] == "50296" && f[ev] == "exec") starts.Add(long.Parse(f[id], CultureInfo.InvariantCulture));
            }
        }
        var inputs = new List<(long Id, int Port, byte Value)>();
        string inputPath = path + LocalAssets.InputLogSuffix;
        if (File.Exists(inputPath))
            foreach (string line in File.ReadLines(inputPath).Skip(1))
            {
                string[] f = line.Split(',');
                inputs.Add((long.Parse(f[1], CultureInfo.InvariantCulture), int.Parse(f[2], CultureInfo.InvariantCulture),
                    byte.Parse(f[3], CultureInfo.InvariantCulture)));
            }
        var pads = new List<(byte, byte)>();
        for (int k = 0; k + 1 < starts.Count; k++)
        {
            byte? p1 = null, p2 = null;
            foreach ((long id, int port, byte value) in inputs)
            {
                if (id < starts[k] || id >= starts[k + 1]) continue;
                if (port == 0) p1 ??= value; else if (port == 1) p2 ??= value;
            }
            pads.Add((p1 ?? 0, p2 ?? 0));
        }
        return pads;
    }
}
