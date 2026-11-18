using System.Globalization;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Opt-in autonomous full-match coverage; no recorded leaf effects or interrupt adoption.</summary>
public class HeadlessMatchRunTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void SeededRunsReachTheResultsScreen()
    {
        Skip.If(Environment.GetEnvironmentVariable("KUNIO_RUN_FULL") != "1", "Set KUNIO_RUN_FULL=1 for full-match frontier diagnostics.");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = StartCaptures();
        Skip.If(paths.Length == 0, "No private A5 captures with start snapshots.");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        uint[] seeds = Seeds();
        int limit = StepLimit();
        int[] ports = Ports();
        var missing = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int reached = 0, runs = 0;
        foreach (string path in paths)
        {
            byte[] start = FirstLogicStepState(path);
            foreach (uint seed in seeds)
            {
                runs++;
                var match = new ClassicMatch(rom, start);
                var input = new SeededPads(seed, ports);
                var screens = new List<string>();
                int screen = -1, sub = -1;
                string frontier = "step limit";
                LogScreen();
                while (match.Steps < limit && match.Ram[0x58] != 3)
                {
                    try { match.Step(input.AtStep((int)match.Steps)); }
                    catch (NotSupportedException e) { frontier = e.Message; break; }
                    LogScreen();
                }
                if (match.Ram[0x58] == 3) { reached++; frontier = "results"; }
                else missing[frontier] = missing.GetValueOrDefault(frontier) + 1;
                output.WriteLine($"{Path.GetFileName(path)}, seed {seed}, ports {string.Join(",", ports.Select(p => p + 1))}: {match.Steps} completed steps; {frontier}");
                output.WriteLine("  screens (completed step:screen/sub score): " + string.Join("  ", screens));
                output.WriteLine($"  final hash {match.Hash():X16}");

                void LogScreen()
                {
                    if (match.Ram[0x58] == screen && match.Ram[0x59] == sub) return;
                    screen = match.Ram[0x58]; sub = match.Ram[0x59];
                    screens.Add($"{match.Steps}:{screen}/{sub:X} {match.Ram[0x52E]:X2}-{match.Ram[0x52F]:X2}");
                }
            }
        }
        output.WriteLine("Missing routine / limit -> number of runs:");
        foreach (var item in missing) output.WriteLine($"  {item.Key} -> {item.Value}");
        output.WriteLine($"Results screen: {reached}/{runs} runs; step limit {limit}.");
        Assert.True(reached == runs, $"{runs - reached}/{runs} full-match runs stopped before results; see frontier summary.");
    }

    /// <summary>
    /// Regular acceptance (E1.5.b, E1.6.c): seeds 12345, 1, 42 with pads 1 and 2 from the first three start
    /// captures play the whole match and the whole results screen ($58 = 3 up to its idle sub-screen $0A)
    /// without the emulator. The opt-in test above runs
    /// every capture and any seed set (25 seeds × 26 captures were checked when this was added).
    /// </summary>
    [SkippableFact]
    public void DefaultSeedsReachTheResultsScreen()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = StartCaptures().OrderBy(p => p, StringComparer.Ordinal).Take(3).ToArray();
        Skip.If(paths.Length == 0, "No private A5 captures with start snapshots.");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        foreach (string path in paths)
        foreach (uint seed in new uint[] { 12345, 1, 42 })
        {
            var match = new ClassicMatch(rom, FirstLogicStepState(path));
            var input = new SeededPads(seed, new[] { 0, 1 });
            long results = -1;
            while (match.Steps < 24000 && !(match.Ram[0x58] == 3 && match.Ram[0x59] == 0x0A))
            {
                match.Step(input.AtStep((int)match.Steps));
                if (results < 0 && match.Ram[0x58] == 3) results = match.Steps;
            }
            Assert.True(match.Ram[0x58] == 3 && match.Ram[0x59] == 0x0A,
                $"{Path.GetFileName(path)} seed {seed}: the results screen did not finish after {match.Steps} steps ($58={match.Ram[0x58]}, $59={match.Ram[0x59]:X2}).");
            output.WriteLine($"{Path.GetFileName(path)} seed {seed}: results at step {results}, finished (sub-screen $0A) at {match.Steps}, score {match.Ram[0x52E]}-{match.Ram[0x52F]}.");
        }
    }

    internal static string[] StartCaptures() => LocalAssets.TraceFiles()
        .Where(p => Path.GetFileName(p).StartsWith("a5-", StringComparison.Ordinal) && File.Exists(CaptureStart.PathFor(p)))
        .ToArray();

    /// <summary>Reconstructs the first 07:C478 entry, rather than treating an arbitrary capture snapshot as a logic boundary.</summary>
    internal static byte[] FirstLogicStepState(string path)
    {
        CaptureStart start = CaptureStart.Load(CaptureStart.PathFor(path));
        byte[] ram = (byte[])start.Ram.Clone();
        bool first = true;
        foreach (TraceExec row in TraceReader.Read(path))
        {
            if (first) { start.CheckMatches(row); first = false; }
            if (row.Pc == 0xC478 && row.PrgOffset == 0x1C478) return ram;
            foreach (BusWrite write in row.Writes)
                if (write.Address < 0x2000) ram[write.Address & 0x7FF] = write.Value;
        }
        throw new InvalidDataException($"{Path.GetFileName(path)} has no 07:C478 logic boundary.");
    }

    internal static uint[] Seeds() => (Environment.GetEnvironmentVariable("KUNIO_RUN_SEEDS") ?? "12345,1,42")
        .Split(',', StringSplitOptions.TrimEntries).Select(s => uint.Parse(s, CultureInfo.InvariantCulture)).Distinct().ToArray();

    internal static int StepLimit()
    {
        int limit = int.Parse(Environment.GetEnvironmentVariable("KUNIO_RUN_STEPS") ?? "40000", CultureInfo.InvariantCulture);
        if (limit < 1) throw new ArgumentOutOfRangeException("KUNIO_RUN_STEPS", "Step limit must be positive.");
        return limit;
    }

    internal static int[] Ports()
    {
        string value = Environment.GetEnvironmentVariable("KUNIO_RUN_PORTS") ?? "1,2";
        if (value == "none") return Array.Empty<int>();
        int[] ports = value.Split(',', StringSplitOptions.TrimEntries).Select(s => int.Parse(s, CultureInfo.InvariantCulture) - 1).Distinct().ToArray();
        if (ports.Any(p => p < 0 || p > 3)) throw new ArgumentOutOfRangeException("KUNIO_RUN_PORTS", "Use ports 1..4 or none.");
        return ports;
    }

    internal sealed class SeededPads(uint seed, int[] ports)
    {
        private static readonly byte[] Directions = { 0x00, 0x08, 0x04, 0x02, 0x01, 0x0A, 0x09, 0x06, 0x05 };
        private static readonly byte[] Buttons = { 0x00, 0x80, 0x40, 0xC0 };
        private readonly byte[] _pads = new byte[4];
        public ReadOnlySpan<byte> AtStep(int step)
        {
            if (step % 6 == 0)
                foreach (int port in ports)
                {
                    seed = unchecked(seed * 1103515245 + 12345);
                    int r = (int)(seed >> 16);
                    _pads[port] = (byte)(Directions[r % 9] | Buttons[(r / 9) % 4]);
                }
            return _pads;
        }
    }
}
