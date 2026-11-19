using System.Collections.Concurrent;
using Kunio.Game.Tests.Inventory;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E8.a: inventory of every ROM byte Core reads. Opt-in (<c>KUNIO_ROM_INVENTORY=1</c>): <see cref="RomReadCollector"/>
/// observes the whole test process, so every test of the run (all ROM differential tests: menus, results, kickoff,
/// sound, ...) contributes, plus the extra scenarios below (30 headless matches, every sound id).
/// </summary>
public class RomReadInventoryTests(ITestOutputHelper output)
{
    internal static bool Enabled => RomReadCollector.Enabled;

    /// <summary>The observer sees every read path once per byte, and observing does not change a match.</summary>
    [SkippableFact]
    public void ObserverSeesEveryReadPathWithoutChangingTheMatch()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        Skip.If(Enabled, "The inventory collector owns the observer in this run.");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var seen = new List<(int Kind, int Offset)>();
        var start = ClassicRomAddress.Source(6, 0x9B7B);
        try
        {
            int thread = Environment.CurrentManagedThreadId;                  // other tests run in parallel
            ClassicPrgRom.ReadObserver = (k, o) => { if (Environment.CurrentManagedThreadId == thread) seen.Add((k, o)); };
            byte b = rom.ReadByte(start);
            ushort w = rom.ReadWord(start);
            ReadOnlySpan<byte> slice = rom.Slice(start, 3);
            byte c = rom.ReadChr(0x81, 0x405);
            Assert.Equal(b, slice[0]);
            Assert.Equal(w, (ushort)(slice[0] | (slice[1] << 8)));
            Assert.Equal(c, LocalAssets.Rom.Chr[(1 << 10) | 5]);
        }
        finally { ClassicPrgRom.ReadObserver = null; }
        int o = start.PrgOffset;
        Assert.Equal(new[] { (0, o), (0, o), (0, o + 1), (0, o), (0, o + 1), (0, o + 2), (1, 0x405) }, seen.ToArray());

        // Zero behaviour change: 600 steps of a match with a counting observer equal 600 steps without one.
        string[] paths = HeadlessMatchRunTests.StartCaptures().OrderBy(p => p, StringComparer.Ordinal).Take(1).ToArray();
        Skip.If(paths.Length == 0, "No private A5 captures with start snapshots.");
        byte[] state = HeadlessMatchRunTests.FirstLogicStepState(paths[0]);
        ulong plain = RunSteps(null), observed;
        long reads = 0;
        int runner = Environment.CurrentManagedThreadId;
        try { observed = RunSteps((_, _) => { if (Environment.CurrentManagedThreadId == runner) reads++; }); }
        finally { ClassicPrgRom.ReadObserver = null; }
        Assert.Equal(plain, observed);
        Assert.True(reads > 1000, $"only {reads} reads observed");
        output.WriteLine($"600 steps: hash {plain:X16} with and without the observer; {reads} reads observed.");

        ulong RunSteps(Action<int, int>? observer)
        {
            ClassicPrgRom.ReadObserver = observer;
            var match = new ClassicMatch(rom, state);
            var input = new HeadlessMatchRunTests.SeededPads(7, new[] { 0, 1 });
            while (match.Steps < 600) match.Step(input.AtStep((int)match.Steps));
            ClassicPrgRom.ReadObserver = null;
            return match.Hash();
        }
    }

    /// <summary>
    /// Inventory scenarios beyond the regular tests (opt-in): (a) 200 headless matches (first start capture, seeds
    /// 100..299, pads 1 and 2; the start captures share their first logic-step state, so seeds make the matches
    /// distinct) up to the results screen's idle sub-screen or the Core frontier (a routine not ported yet; at least
    /// half must finish). Seeds 1000.. are reserved for <c>SparseRomTests</c>, which checks the inventory; (c) every sound id $01..$50 with
    /// 600 driver frames; (b') every record of the screen loader 07:E828.
    /// </summary>
    [SkippableFact]
    public void InventoryScenarios()
    {
        Skip.If(!Enabled, "Set KUNIO_ROM_INVENTORY=1 to collect the ROM read inventory (writes artifacts/rom-ranges.generated.json).");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        string[] paths = HeadlessMatchRunTests.StartCaptures().OrderBy(p => p, StringComparer.Ordinal).Take(1).ToArray();
        Skip.If(paths.Length == 0, "No private A5 captures with start snapshots.");
        var runs = Enumerable.Range(100, 200).Select(seed => (Path: paths[0], Seed: (uint)seed)).ToArray();
        var finished = new ConcurrentBag<string>();
        Parallel.ForEach(runs, run =>
        {
            var match = new ClassicMatch(rom, HeadlessMatchRunTests.FirstLogicStepState(run.Path));
            var input = new HeadlessMatchRunTests.SeededPads(run.Seed, new[] { 0, 1 });
            string end = "results";
            try
            {
                while (match.Steps < 24000 && !(match.Ram[0x58] == 3 && match.Ram[0x59] == 0x0A))
                    match.Step(input.AtStep((int)match.Steps));
            }
            catch (NotSupportedException e) { end = e.Message; }                  // Core frontier (unported routine): the reads so far still count
            finished.Add($"{Path.GetFileName(run.Path)} seed {run.Seed}: {match.Steps} steps, $58={match.Ram[0x58]} $59={match.Ram[0x59]:X2}; {end}");
        });
        foreach (string line in finished.OrderBy(s => s, StringComparer.Ordinal)) output.WriteLine(line);
        Assert.True(finished.Count(l => l.EndsWith("; results", StringComparison.Ordinal)) >= runs.Length / 2, "fewer than half of the inventory matches reached the results screen");

        for (int sound = 1; sound <= 0x50; sound++)
        {
            byte[] ram = new byte[ClassicRam.Size];
            ram[0x7E1] = 0x8D; ram[0x7E3] = 0x40; ram[0x7E4] = 0x60; ram[0x7E5] = 0x80;
            var apu = new ClassicApu();
            ClassicSoundDriver.Request(ram, rom, (byte)sound, apu);
            for (int f = 0; f < 600; f++) ClassicSoundDriver.Update(ram, rom, apu);
        }
        // (b') Every record of the screen loader table 07:EA1A (8 bytes each, up to the CHR pointer table 07:EB42):
        // screens no test reaches still have their stream read.
        var fromPrg = new List<string>();
        int loaded = 0;
        for (int screen = 0; screen < (0xEB42 - 0xEA1A) / 8; screen++)
        {
            byte[] ram = new byte[ClassicRam.Size];
            try { ClassicScreenLoad.Load(ram, rom, (byte)screen); loaded++; }
            catch (Exception e) when (e is NotSupportedException || e is InvalidOperationException) { output.WriteLine($"screen ${screen:X2}: {e.Message}"); }
            if ((ram[0x1F] & 0x40) == 0) fromPrg.Add($"${screen:X2} (bank {ram[0x1F]:X2})");
        }
        output.WriteLine($"{runs.Length} matches, sounds $01..$50 and {loaded} screens loaded (from PRG: {string.Join(", ", fromPrg)}); the inventory is written at process exit.");
    }
}
