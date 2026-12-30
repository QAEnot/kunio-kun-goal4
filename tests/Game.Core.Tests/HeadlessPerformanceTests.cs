using System.Diagnostics;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

// The other test collections include allocation-heavy trace readers. Keep their GC
// activity and process-wide ROM observers out of both strict Step measurements.
[CollectionDefinition(nameof(StepAllocationMeasurements), DisableParallelization = true)]
public sealed class StepAllocationMeasurements { }

/// <summary>Deterministic seeded prefixes and opt-in Release measurements, never a claim of full-match acceptance.</summary>
[Collection(nameof(StepAllocationMeasurements))]
public class HeadlessPerformanceTests(ITestOutputHelper output)
{
    private sealed record Prefix(byte[][] Pads, ulong[] Hashes, string? Frontier, bool Results);

    [SkippableFact]
    public void SeededPrefixesMatchAcrossRunsAndSaveLoad()
    {
        var (rom, start) = Inputs();
        foreach (uint seed in HeadlessMatchRunTests.Seeds())
        {
            Prefix first = Record(rom, start, seed);
            Prefix second = Record(rom, start, seed);
            Assert.Equal(first.Frontier, second.Frontier);
            Assert.Equal(first.Results, second.Results);
            Assert.Equal(first.Hashes, second.Hashes);
            Assert.True(first.Pads.Length >= 2, "At least two successful steps are needed for a non-empty save/load split.");
            int half = first.Pads.Length / 2;
            var before = new ClassicMatch(rom, start);
            for (int i = 0; i < half; i++) before.Step(first.Pads[i]);
            byte[] saved = before.SaveState();
            var restored = new ClassicMatch(rom, start);
            restored.LoadState(saved);
            Assert.Equal(before.Hash(), restored.Hash());
            for (int i = half; i < first.Pads.Length; i++)
            {
                restored.Step(first.Pads[i]);
                Assert.Equal(first.Hashes[i], restored.Hash());
            }
            Assert.Equal(first.Hashes[^1], restored.Hash());
            output.WriteLine($"seed {seed}: {first.Pads.Length} successful steps, save/load after {half}, every hash equal; results={first.Results}; frontier={first.Frontier ?? "none"}.");
        }
    }

    [SkippableFact]
    public void SupportedPrefixReleaseThroughputAndAllocations()
    {
        Skip.If(Environment.GetEnvironmentVariable("KUNIO_RUN_PERF") != "1", "Set KUNIO_RUN_PERF=1 for a Release throughput/allocation measurement.");
#if DEBUG
        Skip.If(true, "Performance measurements require -c Release.");
#endif
        var (rom, start) = Inputs();
        uint seed = HeadlessMatchRunTests.Seeds()[0];
        Prefix prefix = Record(rom, start, seed);
        Assert.True(prefix.Pads.Length >= 2);
        var match = new ClassicMatch(rom, start);
        // Input generation, state construction, SaveState, hashing, assertions and output are outside measurement.
        for (int warm = 0; warm < 4; warm++)
        {
            match.LoadState(start);
            foreach (byte[] pads in prefix.Pads) match.Step(pads);
        }
        long elapsed = 0, allocated = 0;
        const int batches = 32;
        for (int batch = 0; batch < batches; batch++)
        {
            match.LoadState(start);
            long allocationStart = GC.GetAllocatedBytesForCurrentThread();
            long timeStart = Stopwatch.GetTimestamp();
            foreach (byte[] pads in prefix.Pads) match.Step(pads);
            elapsed += Stopwatch.GetTimestamp() - timeStart;
            allocated += GC.GetAllocatedBytesForCurrentThread() - allocationStart;
            Assert.Equal(prefix.Hashes[^1], match.Hash());
        }
        long steps = (long)batches * prefix.Pads.Length;
        double seconds = (double)elapsed / Stopwatch.Frequency;
        double speed = steps / seconds;
        output.WriteLine($"Release supported prefix only: seed {seed}, {prefix.Pads.Length} steps x {batches} batches; results={prefix.Results}; frontier={prefix.Frontier ?? "none"}.");
        output.WriteLine($"{speed:F0} logic steps/s; {speed / 60:F1} steps per 1/60 s (budget >=20); {allocated} allocated bytes / {steps} measured steps = {(double)allocated / steps:F4} bytes/step.");
        output.WriteLine($"Runtime {Environment.Version}, OS {Environment.OSVersion}, CPU count {Environment.ProcessorCount}; elapsed {seconds:F3} s. Complete-match acceptance is covered separately by HeadlessFullMatchPerformanceTests.");
        Assert.True(speed >= 20 * 60, $"Supported prefix throughput {speed:F0} steps/s is below 1200.");
        Assert.Equal(0L, allocated);
    }

    private (ClassicPrgRom Rom, byte[] Start) Inputs()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = HeadlessMatchRunTests.StartCaptures();
        Skip.If(paths.Length == 0, "No private A5 capture with start snapshot.");
        // All available A5 recordings currently share this initial state; report the sampled path explicitly.
        string path = paths.FirstOrDefault(p => Path.GetFileName(p).StartsWith("a5-field-a-", StringComparison.Ordinal)) ?? paths[0];
        output.WriteLine($"Sampled start: {Path.GetFileName(path)}; this test does not prove complete matches or other start states.");
        return (new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr), HeadlessMatchRunTests.FirstLogicStepState(path));
    }

    private static Prefix Record(ClassicPrgRom rom, byte[] start, uint seed)
    {
        var match = new ClassicMatch(rom, start);
        var input = new HeadlessMatchRunTests.SeededPads(seed, HeadlessMatchRunTests.Ports());
        var pads = new List<byte[]>();
        var hashes = new List<ulong>();
        string? frontier = null;
        int limit = HeadlessMatchRunTests.StepLimit();
        while (match.Steps < limit && match.Ram[0x58] != 3)
        {
            byte[] buttons = input.AtStep((int)match.Steps).ToArray();
            try { match.Step(buttons); }
            catch (NotSupportedException e) { frontier = e.Message; break; }
            pads.Add(buttons);
            hashes.Add(match.Hash());
        }
        if (frontier is null && match.Ram[0x58] != 3) frontier = $"step limit {limit}";
        return new Prefix(pads.ToArray(), hashes.ToArray(), frontier, match.Ram[0x58] == 3);
    }
}
