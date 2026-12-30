using System.Diagnostics;
using System.Runtime.InteropServices;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Opt-in E2.3.2 acceptance: complete matches, independent runs, save/load, and Step-only measurements.</summary>
[Collection(nameof(StepAllocationMeasurements))]
public class HeadlessFullMatchPerformanceTests(ITestOutputHelper output)
{
    private sealed record Reference(byte[][] Pads, ulong[] Hashes, byte[] FinalState);

    [SkippableFact]
    public void CompleteMatchesAreDeterministicFastAndAllocateNoStepMemory()
    {
        Skip.If(Environment.GetEnvironmentVariable("KUNIO_RUN_FULL") != "1", "Set KUNIO_RUN_FULL=1 for complete-match determinism and allocation acceptance.");
#if DEBUG
        Skip.If(true, "Complete-match performance acceptance requires -c Release.");
#endif
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = HeadlessMatchRunTests.StartCaptures().OrderBy(p => p, StringComparer.Ordinal).Take(3).ToArray();
        Skip.If(paths.Length < 3, "Three private start captures are required.");
        uint[] seeds = Environment.GetEnvironmentVariable("KUNIO_RUN_SEEDS") is { Length: > 0 }
            ? HeadlessMatchRunTests.Seeds()
            : Enumerable.Range(100, 20).Select(i => (uint)i).ToArray();
        int[] ports = HeadlessMatchRunTests.Ports();
        int limit = HeadlessMatchRunTests.StepLimit();
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        int cases = 0;
        long measuredSteps = 0, measuredTicks = 0, measuredBytes = 0;
        var initialHashes = new HashSet<ulong>();
        foreach (string path in paths)
        {
            byte[] start = HeadlessMatchRunTests.FirstLogicStepState(path);
            initialHashes.Add(ClassicMatch.Hash(start));
            foreach (uint seed in seeds)
            {
                string context = $"{Path.GetFileName(path)}, seed {seed}";
                Reference reference = Record(rom, start, seed, ports, limit, context);
                VerifyIndependentRun(rom, start, seed, ports, reference, context);
                VerifySaveLoad(rom, start, reference, context);

                // Warm the complete path. Input generation, construction, load/save,
                // hashing, assertions and test output are never part of the measurement.
                var match = new ClassicMatch(rom, start);
                foreach (byte[] pads in reference.Pads) match.Step(pads);
                match.LoadState(start);
                long bytesBefore = GC.GetAllocatedBytesForCurrentThread();
                long ticksBefore = Stopwatch.GetTimestamp();
                foreach (byte[] pads in reference.Pads) match.Step(pads);
                long ticks = Stopwatch.GetTimestamp() - ticksBefore;
                long bytes = GC.GetAllocatedBytesForCurrentThread() - bytesBefore;
                Assert.Equal(reference.FinalState, match.SaveState());
                Assert.Equal(3, match.Ram[0x58]);
                Assert.True(bytes == 0, $"{context}: {bytes} bytes allocated in {reference.Pads.Length} Step calls.");
                double speed = reference.Pads.Length * (double)Stopwatch.Frequency / ticks;
                Assert.True(speed >= 1200, $"{context}: {speed:F0} steps/s is below 1200.");
                output.WriteLine($"{context}: results in {reference.Pads.Length} steps; all independent/save-load hashes match; {speed:F0} steps/s, {bytes} Step bytes.");
                cases++;
                measuredSteps += reference.Pads.Length;
                measuredTicks += ticks;
                measuredBytes += bytes;
            }
        }
        output.WriteLine($"Accepted {cases} complete cases ({paths.Length} captures x {seeds.Length} seeds); {initialHashes.Count} distinct initial RAM hashes. Captures are not assumed independent states.");
        output.WriteLine($"Step-only total: {measuredSteps} steps; {measuredTicks / (double)Stopwatch.Frequency:F3} s; {measuredSteps * (double)Stopwatch.Frequency / measuredTicks:F0} steps/s; {measuredBytes} allocated bytes.");
        output.WriteLine($"Runtime {Environment.Version}; OS {Environment.OSVersion}; architecture {RuntimeInformation.ProcessArchitecture}; logical CPUs {Environment.ProcessorCount}; pads {string.Join(",", ports.Select(p => p + 1))}; step limit {limit}.");
    }

    private static Reference Record(ClassicPrgRom rom, byte[] start, uint seed, int[] ports, int limit, string context)
    {
        var match = new ClassicMatch(rom, start);
        var input = new HeadlessMatchRunTests.SeededPads(seed, ports);
        var pads = new List<byte[]>();
        var hashes = new List<ulong>();
        while (match.Steps < limit && match.Ram[0x58] != 3)
        {
            byte[] buttons = input.AtStep((int)match.Steps).ToArray();
            // Unported paths throw and fail acceptance; they are never accepted as a prefix.
            match.Step(buttons);
            pads.Add(buttons);
            hashes.Add(match.Hash());
        }
        Assert.True(match.Ram[0x58] == 3, $"{context}: step limit {limit} reached before results.");
        Assert.True(pads.Count >= 2, $"{context}: no non-empty midpoint split.");
        return new Reference(pads.ToArray(), hashes.ToArray(), match.SaveState());
    }

    private static void VerifyIndependentRun(ClassicPrgRom rom, byte[] start, uint seed, int[] ports, Reference reference, string context)
    {
        var match = new ClassicMatch(rom, start);
        var input = new HeadlessMatchRunTests.SeededPads(seed, ports);
        for (int i = 0; i < reference.Pads.Length; i++)
        {
            Assert.True(match.Ram[0x58] != 3, $"{context}: independent run ended early at {i}.");
            ReadOnlySpan<byte> pads = input.AtStep(i);
            Assert.True(pads.SequenceEqual(reference.Pads[i]), $"{context}: independent inputs differ at {i}.");
            match.Step(pads);
            Assert.True(match.Hash() == reference.Hashes[i], $"{context}: independent RAM hash differs at step {i + 1}.");
        }
        Assert.Equal(reference.FinalState, match.SaveState());
        Assert.Equal(3, match.Ram[0x58]);
    }

    private static void VerifySaveLoad(ClassicPrgRom rom, byte[] start, Reference reference, string context)
    {
        int split = reference.Pads.Length / 2;
        var before = new ClassicMatch(rom, start);
        for (int i = 0; i < split; i++)
        {
            before.Step(reference.Pads[i]);
            Assert.True(before.Hash() == reference.Hashes[i], $"{context}: pre-save RAM hash differs at {i + 1}.");
        }
        byte[] saved = before.SaveState();
        var restored = new ClassicMatch(rom, start);
        restored.LoadState(saved);
        Assert.Equal(before.Hash(), restored.Hash());
        for (int i = split; i < reference.Pads.Length; i++)
        {
            restored.Step(reference.Pads[i]);
            Assert.True(restored.Hash() == reference.Hashes[i], $"{context}: restored RAM hash differs at step {i + 1}.");
        }
        Assert.Equal(reference.FinalState, restored.SaveState());
        Assert.Equal(3, restored.Ram[0x58]);
    }
}
