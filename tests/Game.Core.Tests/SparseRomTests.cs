using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E8.b: <see cref="ClassicPrgRom.FromRanges"/> holds only the ranges of <c>data/rom-ranges.json</c> (E8.a) and plays
/// the same matches as the full ROM.
/// </summary>
public class SparseRomTests(ITestOutputHelper output)
{
    /// <summary>The PRG/CHR ranges of <c>data/rom-ranges.json</c> with their bytes taken from the local ROM.</summary>
    internal static List<(int Kind, int Start, byte[] Bytes)> PackRanges(NesRomImage image)
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "data", "rom-ranges.json");
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(path));
        var ranges = new List<(int, int, byte[])>();
        foreach (JsonElement r in json.RootElement.GetProperty("ranges").EnumerateArray())
        {
            bool prg = r.GetProperty("kind").GetString() == "prg";
            int start = int.Parse(r.GetProperty("start").GetString()!.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            int length = r.GetProperty("length").GetInt32();
            byte[] source = prg ? image.Prg : image.Chr;
            ranges.Add((prg ? ClassicPrgRom.RangePrg : ClassicPrgRom.RangeChr, start, source.AsSpan(start, length).ToArray()));
        }
        return ranges;
    }

    /// <summary>
    /// Ten headless matches (first start capture, seeds 1000..1009, pads 1 and 2) run in lockstep on the full and the
    /// sparse ROM up to the results screen's idle sub-screen: hashes equal after every 100 steps and at the end. The
    /// seeds were not used to collect the inventory (<c>RomReadInventoryTests</c> uses 100..299, the regular suite
    /// 12345, 1, 42), and the start captures share their first logic-step state, so one capture with ten seeds gives
    /// ten distinct matches. <c>KUNIO_SPARSE_SEEDS=first,count</c> replaces the seed range (wider sweeps; keep it
    /// clear of 100..299).
    /// A Core frontier (unported routine) must stop both runs at the same step with the same message.
    /// </summary>
    [SkippableFact]
    public void SparseRomPlaysTheSameMatches()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = HeadlessMatchRunTests.StartCaptures().OrderBy(p => p, StringComparer.Ordinal).Take(1).ToArray();
        Skip.If(paths.Length == 0, "No private A5 captures with start snapshots.");
        var full = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        ClassicPrgRom sparse = ClassicPrgRom.FromRanges(PackRanges(LocalAssets.Rom));
        Assert.True(sparse.IsSparse);
        int first = 1000, count = 10;
        if (Environment.GetEnvironmentVariable("KUNIO_SPARSE_SEEDS") is { Length: > 0 } sweep)
        {
            string[] parts = sweep.Split(',');
            first = int.Parse(parts[0], CultureInfo.InvariantCulture);
            count = int.Parse(parts[1], CultureInfo.InvariantCulture);
        }
        var runs = Enumerable.Range(first, count).Select(seed => (Path: paths[0], Seed: (uint)seed)).ToList();
        long checkpoints = 0, steps = 0;
        var finals = new HashSet<ulong>();
        int finished = 0;
        foreach ((string path, uint seed) in runs)
        {
            byte[] start = HeadlessMatchRunTests.FirstLogicStepState(path);
            var a = new ClassicMatch(full, start);
            var b = new ClassicMatch(sparse, start);
            var input = new HeadlessMatchRunTests.SeededPads(seed, new[] { 0, 1 });
            string context = $"{Path.GetFileName(path)} seed {seed}";
            string end = "results";
            while (a.Steps < 24000 && !(a.Ram[0x58] == 3 && a.Ram[0x59] == 0x0A))
            {
                byte[] pads = input.AtStep((int)a.Steps).ToArray();
                string? frontier = null;
                try { a.Step(pads); }
                catch (NotSupportedException e) { frontier = e.Message; }
                if (frontier != null)
                {
                    var e = Assert.Throws<NotSupportedException>(() => b.Step(pads));
                    Assert.Equal(frontier, e.Message);
                    end = frontier;
                    break;
                }
                try { b.Step(pads); }
                catch (ClassicDataMissingException e) { Assert.Fail($"{context} step {a.Steps}: {e.Message}"); }
                if (a.Steps % 100 == 0)
                {
                    Assert.True(a.Hash() == b.Hash(), $"{context}: hash differs at step {a.Steps}");
                    checkpoints++;
                }
            }
            Assert.Equal(a.Hash(), b.Hash());
            finals.Add(a.Hash());
            if (end == "results") finished++;
            steps += a.Steps;
            output.WriteLine($"{context}: {a.Steps} steps, final hash {a.Hash():X16} on both ROMs; {end}.");
        }
        output.WriteLine($"{runs.Count} matches ({finals.Count} distinct final states, {finished} to the end of results), {steps} steps, {checkpoints} checkpoints equal.");
        Assert.Equal(runs.Count, finals.Count);
        Assert.True(finished >= runs.Count / 2, "fewer than half of the matches reached the end of the results screen");
    }

    /// <summary>Building and reading: present bytes come back, absent bytes and whole spans throw, conflicts are rejected.</summary>
    [Fact]
    public void MissingBytesThrowWithTheirOffset()
    {
        var rom = ClassicPrgRom.FromRanges(new[]
        {
            (ClassicPrgRom.RangePrg, 0x1C000, new byte[] { 0x11, 0x22 }),
            (ClassicPrgRom.RangePrg, 0x1C001, new byte[] { 0x22, 0x33 }),        // overlap that agrees
            (ClassicPrgRom.RangeChr, 0x00405, new byte[] { 0x44 }),
        });
        Assert.True(rom.IsSparse);
        var c000 = ClassicRomAddress.Source(7, 0xC000);
        Assert.Equal(0x11, rom.ReadByte(c000));
        Assert.Equal(0x2211, rom.ReadWord(c000));
        Assert.Equal(new byte[] { 0x11, 0x22, 0x33 }, rom.Slice(c000, 3).ToArray());
        Assert.Equal(0x44, rom.ReadChr(0x81, 0x405));

        var missing = Assert.Throws<ClassicDataMissingException>(() => rom.ReadByte(ClassicRomAddress.Source(7, 0xC003)));
        Assert.Equal("prg", missing.Kind);
        Assert.Equal(0x1C003, missing.Offset);
        Assert.Contains("PRG byte 0x1C003", missing.Message);
        Assert.Equal(0x1C003, Assert.Throws<ClassicDataMissingException>(() => rom.Slice(c000, 4).ToArray()).Offset);
        Assert.Equal(0x1C003, Assert.Throws<ClassicDataMissingException>(() => rom.ReadWord(ClassicRomAddress.Source(7, 0xC002))).Offset);
        var chr = Assert.Throws<ClassicDataMissingException>(() => rom.ReadChr(1, 6));
        Assert.Equal(("chr", 0x406), (chr.Kind, chr.Offset));
        Assert.Throws<NotSupportedException>(() => rom.Bytes.Length);
        Assert.Throws<NotSupportedException>(() => rom.Chr);

        Assert.Throws<ArgumentException>(() => ClassicPrgRom.FromRanges(new[]
        {
            (ClassicPrgRom.RangePrg, 0, new byte[] { 1 }), (ClassicPrgRom.RangePrg, 0, new byte[] { 2 }),
        }));
        Assert.Throws<ArgumentException>(() => ClassicPrgRom.FromRanges(new[] { (ClassicPrgRom.RangeChr, ClassicPrgRom.ChrSize - 1, new byte[2]) }));
        Assert.Throws<ArgumentException>(() => ClassicPrgRom.FromRanges(new[] { (2, 0, new byte[1]) }));
        Assert.False(ClassicPrgRom.FromRanges(new[] { (ClassicPrgRom.RangePrg, 0, new byte[1]) }).HasChr);
        Assert.False(new ClassicPrgRom(new byte[ClassicPrgRom.Size]).IsSparse);
    }

    /// <summary>Speed of the same match on the full and the sparse ROM (information; the gate is the full-ROM perf test).</summary>
    [SkippableFact]
    public void SparseRomSpeed()
    {
        Skip.If(Environment.GetEnvironmentVariable("KUNIO_RUN_FULL") != "1", "Set KUNIO_RUN_FULL=1 for the sparse ROM speed comparison.");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = HeadlessMatchRunTests.StartCaptures().OrderBy(p => p, StringComparer.Ordinal).Take(1).ToArray();
        Skip.If(paths.Length == 0, "No private A5 captures with start snapshots.");
        byte[] start = HeadlessMatchRunTests.FirstLogicStepState(paths[0]);
        var input = new HeadlessMatchRunTests.SeededPads(12345, new[] { 0, 1 });
        var pads = new List<byte[]>();
        var probe = new ClassicMatch(new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr), start);
        while (probe.Ram[0x58] != 3) { pads.Add(input.AtStep((int)probe.Steps).ToArray()); probe.Step(pads[^1]); }
        double Speed(ClassicPrgRom rom)
        {
            var match = new ClassicMatch(rom, start);
            foreach (byte[] p in pads) match.Step(p);                           // warm-up
            double best = 0;
            for (int round = 0; round < 3; round++)
            {
                match.LoadState(start);
                long t = Stopwatch.GetTimestamp();
                foreach (byte[] p in pads) match.Step(p);
                best = Math.Max(best, pads.Count * (double)Stopwatch.Frequency / (Stopwatch.GetTimestamp() - t));
            }
            return best;
        }
        // Alternate full / sparse three times and keep the best of each: the first rounds run before tiered JIT has
        // optimised the step code, which would favour whichever ROM is measured last.
        var fullRom = new ClassicPrgRom(LocalAssets.Rom.Prg, LocalAssets.Rom.Chr);
        ClassicPrgRom sparseRom = ClassicPrgRom.FromRanges(PackRanges(LocalAssets.Rom));
        double fullSpeed = 0, sparseSpeed = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            fullSpeed = Math.Max(fullSpeed, Speed(fullRom));
            sparseSpeed = Math.Max(sparseSpeed, Speed(sparseRom));
        }
        output.WriteLine($"{pads.Count} steps: full ROM {fullSpeed:F0} steps/s, sparse ROM {sparseSpeed:F0} steps/s ({100 * (fullSpeed - sparseSpeed) / fullSpeed:F1}% slower).");
    }
}
