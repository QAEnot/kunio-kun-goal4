using System.Text.Json;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// Hybrid replay of complete logic steps. Core's <see cref="ClassicMatchStep"/> decides the
/// schedule; ported leaves run in Core; unported leaves receive the recorded effects only if
/// Core requests the same routine (and object index) at the same position. Before every leaf
/// and at the end of each step, all RAM outside the stack page (surface bytes included) must
/// equal Mesen. Core state carries over from step to step without resynchronization.
/// Bytes written by NMI/IRQ handlers are adopted at the next boundary: their interleaving with
/// the main loop is hardware timing (sound driver, PPU queues, $51).
/// </summary>
public class MesenMatchStepTests(ITestOutputHelper output)
{
    private sealed record LeafRecord(ushort Routine, int X, byte[] Entry, byte[] Exit, HashSet<int> Written, HashSet<int> Before, HashSet<int> During);
    private sealed record StepRecord(int Frame, byte[] Entry, List<LeafRecord> Leaves, byte[] Exit, HashSet<int> TailInterrupted);

    private static readonly Dictionary<ushort, int> Near = new()
    {
        [0xCEA0] = 0x1CEA0, [0xEDCD] = 0x1EDCD, [0xEE35] = 0x1EE35, [0xC2E4] = 0x1C2E4,
        [0xBECC] = 0x1BECC, [0xF3A5] = 0x1F3A5, [0xD073] = 0x1D073, [0xC87B] = 0x1C87B, [0xD01F] = 0x1D01F,
        [0xD0D5] = 0x1D0D5, [0xDE47] = 0x1DE47, [0xCAEE] = 0x1CAEE, [0xCB5F] = 0x1CB5F, [0xDE0B] = 0x1DE0B,
        [0xD6E7] = 0x1D6E7, [0xC89C] = 0x1C89C, [0xC25D] = 0x1C25D, [0xC2DA] = 0x1C2DA, [0xC26C] = 0x1C26C,
        [0xABB3] = 0x1ABB3, [0xAA19] = 0x1AA19, [0x802D] = 0x1802D, [0xB2A4] = 0x1B2A4, [0xEB8C] = 0x1EB8C,
        [0xAAC8] = 0x1AAC8, [0xAB0B] = 0x1AB0B, [0x8C9D] = 0x18C9D, [0x9609] = 0x19609, [0xB8C5] = 0x1B8C5,
        [0xB217] = 0x1B217, [0xAB52] = 0x1AB52, [0xD5EF] = 0x1D5EF, [0xABDE] = 0x1ABDE,
        [0xEF5A] = 0x1EF5A, [0xD047] = 0x1D047, [0xD04F] = 0x1D04F, [0xC91A] = 0x1C91A,
        [0xCA58] = 0x1CA58, [0xECCB] = 0x1ECCB, [0xEE65] = 0x1EE65, [0xBE42] = 0x1BE42,
        [0xE7D9] = 0x1E7D9, [0xC326] = 0x1C326, [0xEE9A] = 0x1EE9A, [0xEE7D] = 0x1EE7D, [0xECA9] = 0x1ECA9,
        [0xEE71] = 0x1EE71, [0xECC1] = 0x1ECC1, [0xE3D9] = 0x1E3D9,
    };
    private static readonly HashSet<ushort> Indexed = new()
        { 0xAA19, 0x802D, 0xB2A4, 0xEB8C, 0xAAC8, 0xAB0B, 0x8C9D, 0x9609, 0xB8C5, 0xB217, 0xAB52, 0xD5EF, 0xABDE, ClassicMatchStep.Far(2) };

    /// <summary>
    /// Autonomous run: Core plays every recorded step from the capture start with only the
    /// recorded pad bytes as input (<see cref="ClassicHeadlessHost"/>; presentation leaves are
    /// skipped, no recorded leaf effects are applied) and no NMI/IRQ handler runs or is adopted.
    /// Every address that the presentation leaves or the interrupt handlers write is excluded
    /// from comparison; all other RAM outside the stack page must equal Mesen before every leaf
    /// and at the end of each step.
    /// </summary>
    [SkippableFact]
    public void CoreRunsRecordedStepsWithPadsOnly()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = LocalAssets.TraceFiles().Where(p => File.Exists(CaptureStart.PathFor(p))).ToArray();
        Skip.If(paths.Length == 0, "No private captures with start snapshots.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var records = paths.Select(Record).Where(r => r.Count > 0).ToList();
        var presentation = new HashSet<int>();
        foreach (var recorded in records)
            foreach (StepRecord step in recorded)
                foreach (LeafRecord leaf in step.Leaves)
                    if (ClassicHeadlessHost.IsPresentation(leaf.Routine)) presentation.UnionWith(leaf.Written.Except(leaf.During));
        var interrupt = new HashSet<int>();
        foreach (var recorded in records)
            foreach (StepRecord step in recorded)
            {
                interrupt.UnionWith(step.TailInterrupted);
                foreach (LeafRecord leaf in step.Leaves) { interrupt.UnionWith(leaf.Before); interrupt.UnionWith(leaf.During); }
            }
        var ignored = new HashSet<int>(presentation.Union(interrupt));
        int steps = 0, boundaries = 0, skipped = 0;
        foreach (var recorded in records)
        {
            byte[] core = (byte[])recorded[0].Entry.Clone();
            var headless = new ClassicHeadlessHost();
            foreach (StepRecord step in recorded)
            {
                var host = new RecordedHost(step, core, $"frame {step.Frame}", new(), new(), headless, ignored);
                ClassicMatchStep.Run(core, prg, host);
                host.Finish();
                steps++; boundaries += host.Boundaries;
            }
            skipped += headless.SkippedPresentation;
        }
        Assert.True(steps > 0);
        var outside = presentation.Where(a => !IsScratch(a) && !IsInterruptDomain(a)).OrderBy(a => a).ToList();
        output.WriteLine($"{steps} steps from {records.Count} captures with pads only (no interrupts): {skipped} presentation leaves skipped, {boundaries} boundaries matched.");
        output.WriteLine($"Excluded presentation addresses outside scratch/interrupt domain ({outside.Count}): " + Ranges(outside));
        output.WriteLine($"Excluded interrupt-written addresses: {interrupt.Count} (not adopted; NMI/IRQ are not run).");
    }

    /// <summary>
    /// Headless replays built from the captures (start RAM + recorded pad bytes): the binary
    /// round trip verifies against its own checkpoints, a state saved mid-way and loaded into a
    /// fresh match ends with the same hash, and a corrupted pad byte is reported as a desync
    /// or as an unported path. Set KUNIO_REPLAY_OUT to a directory to keep the files.
    /// </summary>
    [SkippableFact]
    public void HeadlessReplaysAreDeterministic()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = LocalAssets.TraceFiles().Where(p => File.Exists(CaptureStart.PathFor(p))).ToArray();
        Skip.If(paths.Length == 0, "No private captures with start snapshots.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] sha = Convert.FromHexString(NesRomImage.ExpectedSha256);
        string? outDir = Environment.GetEnvironmentVariable("KUNIO_REPLAY_OUT");
        int replays = 0, steps = 0, detected = 0;
        foreach (string path in paths)
        {
            List<StepRecord> recorded = Record(path);
            if (recorded.Count < 2) continue;
            var pads = recorded.Select(s => s.Leaves.First(l => l.Routine == 0xEDCD).Exit[0x04..0x08]).ToList();
            ClassicReplay replay = ClassicReplay.Record(prg, sha, recorded[0].Entry, pads, checkpointInterval: 4);
            byte[] file = replay.Serialize();
            if (outDir is { Length: > 0 }) File.WriteAllBytes(Path.Combine(outDir, Path.GetFileNameWithoutExtension(path) + ".knrp"), file);
            ClassicReplay loaded = ClassicReplay.Deserialize(file);
            Assert.Equal(-1, loaded.Verify(prg, out ulong final));
            Assert.Equal(replay.Checkpoints[pads.Count], final);

            int half = pads.Count / 2;
            var first = new ClassicMatch(prg, recorded[0].Entry);
            for (int i = 0; i < half; i++) first.Step(pads[i]);
            var second = new ClassicMatch(prg, first.SaveState());
            for (int i = half; i < pads.Count; i++) second.Step(pads[i]);
            Assert.Equal(final, second.Hash());

            // A changed button on pad 1 must not go unnoticed by the checkpoints.
            ClassicReplay changed = ClassicReplay.Deserialize(file);
            changed.Pads[0][0] ^= 0xC0;
            try { if (changed.Verify(prg, out _) >= 0) detected++; }
            catch (NotSupportedException) { detected++; }
            replays++; steps += pads.Count;
        }
        Assert.True(replays > 0);
        output.WriteLine($"{replays} headless replays ({steps} steps): checkpoints and mid-way state restore match; {detected} of {replays} replays detect an A+B change on pad 1 in the first step.");
    }

    /// <summary>The capture script appends the verified ROM hash after the recorder has closed its files.</summary>
    private static bool IsFinishedCapture(string path)
    {
        try { return File.ReadAllText(path + ".meta.txt").Contains("verified_rom_sha256="); }
        catch (IOException) { return false; }
    }

    private static string Ranges(List<int> sorted)
    {
        var parts = new List<string>();
        for (int i = 0; i < sorted.Count;)
        {
            int j = i;
            while (j + 1 < sorted.Count && sorted[j + 1] == sorted[j] + 1) j++;
            parts.Add(i == j ? $"{sorted[i]:X3}" : $"{sorted[i]:X3}-{sorted[j]:X3}");
            i = j + 1;
        }
        return string.Join(" ", parts);
    }

    /// <summary>
    /// Event windows (research/traces/events/b5-*.csv: goals, set pieces, half and match end)
    /// replayed like <see cref="CoreOwnsTheScheduleOfRecordedLogicSteps"/>. A path that Core does
    /// not schedule yet ends that capture (reported as its frontier); any RAM mismatch fails.
    /// </summary>
    [SkippableFact]
    public void EventCapturesFollowTheCoreSchedule()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string dir = Path.Combine(LocalAssets.TracesDirectory, "events");
        string[] paths = Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir, "b5-*.csv").Where(p => !p.EndsWith(".input.csv") && !p.EndsWith(".ports.csv") &&
                File.Exists(CaptureStart.PathFor(p)) && IsFinishedCapture(p)).OrderBy(p => p, StringComparer.Ordinal).ToArray()
            : Array.Empty<string>();
        Skip.If(paths.Length == 0, "No private event captures.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var adopted = new SortedDictionary<int, int>();
        var unported = new SortedDictionary<string, int>();
        int complete = 0, total = 0, ported = 0;
        foreach (string path in paths)
        {
            List<StepRecord> recorded = Record(path);
            byte[] core = (byte[])recorded[0].Entry.Clone();
            int done = 0;
            string frontier = "complete";
            var screens = new SortedSet<string>();
            foreach (StepRecord step in recorded)
            {
                screens.Add($"{step.Entry[0x58]}/{step.Entry[0x59]:X}");
                string where = $"{Path.GetFileName(path)} step at frame {step.Frame}";
                Compare(step.Entry, core, $"{where}, entry");
                var host = new RecordedHost(step, core, where, adopted, unported);
                try { ClassicMatchStep.Run(core, prg, host); }
                catch (NotSupportedException e) { frontier = $"frame {step.Frame}: {e.Message}"; break; }
                host.Finish();
                done++; ported += host.Ported;
            }
            complete += done; total += recorded.Count;
            output.WriteLine($"{Path.GetFileName(path)}: {done}/{recorded.Count} steps, screens {string.Join(" ", screens)}; {frontier}");
        }
        output.WriteLine($"{complete} of {total} event steps matched; {ported} leaves executed by Core.");
        var writes = new SortedDictionary<string, SortedSet<int>>();
        foreach (string path in paths)
            foreach (StepRecord step in Record(path))
                foreach (LeafRecord leaf in step.Leaves)
                {
                    string name = Name(leaf.Routine);
                    if (!unported.Keys.Any(k => k == name || k.StartsWith(name + "/"))) continue;
                    if (!writes.TryGetValue(name, out var set)) writes[name] = set = new SortedSet<int>();
                    foreach (int a in leaf.Written.Except(leaf.During)) if (!IsInterruptDomain(a) && !IsScratch(a)) set.Add(a);
                }
        foreach (var w in writes) output.WriteLine($"  {w.Key} writes: {Ranges(w.Value.ToList())}");
        output.WriteLine("Unported leaves (recorded effects): " + string.Join(", ", unported.Select(p => $"{p.Key}x{p.Value}")));
        var outside = adopted.Keys.Where(a => !IsInterruptDomain(a)).Select(a => $"${a:X4}").ToList();
        Assert.True(outside.Count == 0, "Interrupt adoption of gameplay bytes: " + string.Join(" ", outside));
    }

    [SkippableFact]
    public void CoreOwnsTheScheduleOfRecordedLogicSteps()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = LocalAssets.TraceFiles().Where(p => File.Exists(CaptureStart.PathFor(p))).ToArray();
        Skip.If(paths.Length == 0, "No private captures with start snapshots.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        int steps = 0, leaves = 0, ported = 0, boundaries = 0;
        var adopted = new SortedDictionary<int, int>();
        var unported = new SortedDictionary<string, int>();
        var files = new List<object>();
        foreach (string path in paths)
        {
            List<StepRecord> recorded = Record(path);
            if (recorded.Count == 0) continue;
            byte[] core = (byte[])recorded[0].Entry.Clone();
            int fileSteps = 0;
            foreach (StepRecord step in recorded)
            {
                string where = $"{Path.GetFileName(path)} step at frame {step.Frame}";
                Compare(step.Entry, core, $"{where}, entry");
                var host = new RecordedHost(step, core, where, adopted, unported);
                ClassicMatchStep.Run(core, prg, host);
                host.Finish();
                steps++; fileSteps++; leaves += step.Leaves.Count; ported += host.Ported; boundaries += host.Boundaries;
            }
            files.Add(new { file = Path.GetFileName(path), steps = fileSteps });
        }
        Assert.True(steps > 0);
        output.WriteLine($"{steps} complete logic steps from {files.Count} captures: {leaves} schedule leaves in Core order ({ported} executed by Core), {boundaries} full-RAM boundaries matched.");
        output.WriteLine("Unported leaves (recorded effects): " + string.Join(", ", unported.Select(p => $"{p.Key}x{p.Value}")));
        output.WriteLine("Interrupt-written bytes adopted outside the stack page: " +
            string.Join(" ", adopted.Keys.Where(a => a is < 0x100 or >= 0x200).Select(a => $"${a:X4}")));
        foreach (int address in adopted.Keys)
            Assert.True(IsInterruptDomain(address), $"Interrupt adoption of gameplay byte ${address:X4}.");
        if (Environment.GetEnvironmentVariable("KUNIO_STEP_REPORT") is { Length: > 0 } report)
            File.WriteAllText(report, JsonSerializer.Serialize(new { steps, leaves, ported, boundaries, files,
                unported, adopted = adopted.ToDictionary(p => $"{p.Key:X4}", p => p.Value),
                limits = "Main loop 07:C478 with match sub-screens 1/2 and object step 06:BD6A owned by Core; unported leaves use recorded effects; NMI/IRQ-written bytes adopted at boundaries." },
                new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>
    /// Sound driver/PPU queues/OAM/timing bytes that the interrupt handlers own (incl. the footprint
    /// queue count $05F0, filled by 07:D88B and drained by the NMI at 07:F3A1; the goal-net flag $05F5, set by 06:BCF6/BD4A and
    /// read and reset only by the NMI at 07:F0BB..F33C; the footprint/crowd scratch $05E8..$05EB (07:D86B..D880,
    /// 01:B458..B4CE, 01:B8A9..B8B6), the HUD bytes $05F7/$05FA, read only by 07:F3A5 and reset by 07:C594; the far-call target $F6, written and consumed only inside
    /// 07:C344, which the NMI also uses on screens 2/3),
    /// the weather particle
    /// code, and the stack page except the surface array (interrupt pushes; not compared).
    /// </summary>
    private static bool IsInterruptDomain(int a) =>
        a is <= 0x03 or 0x0C or 0x0D or 0xF6 or 0x4C or 0x4E or 0x51 or 0x52 or 0x55 or 0x466 or 0x5AB or 0x5F0 or 0x5F5 or 0x5F7 or 0x5F8 or 0x5F9 or 0x5FA ||
        a is >= 0x5E8 and <= 0x5EB || a == NmiSharedLightningIndex ||
        a is >= 0x100 and < 0x200 and not (>= 0x130 and <= 0x13C) ||
        a is >= 0x200 and < 0x300 || a is >= 0x690 and < 0x6E0 || a >= 0x700;

    /// <summary>
    /// Follows the recorded schedule and compares RAM at every boundary. Without
    /// <paramref name="headless"/> unported leaves get their recorded effects; with it they go
    /// to the headless host and <paramref name="ignored"/> addresses are not compared.
    /// </summary>
    /// <summary>
    /// $05E4: incremented by the rain-particle drawing 07:D922 (run in the NMI) and read as the
    /// lightning position index by 01:BA8B (Core, <see cref="ClassicStorm"/>). A real NMI →
    /// simulation dependency of the original; adopted here, not modelled by the headless host.
    /// </summary>
    private const int NmiSharedLightningIndex = 0x5E4;

    private sealed class RecordedHost(StepRecord step, byte[] core, string where,
        SortedDictionary<int, int> adopted, SortedDictionary<string, int> unported,
        ClassicHeadlessHost? headless = null, HashSet<int>? ignored = null) : IClassicStepHost
    {
        private int _next;
        private HashSet<int> _pendingInterrupt = new();
        public int Ported { get; private set; }
        public int Boundaries { get; private set; }

        public void Leaf(ushort routine, int x, bool isPorted)
        {
            Assert.True(_next < step.Leaves.Count, $"{where}: Core called {Name(routine)} after the recorded step ended.");
            LeafRecord leaf = step.Leaves[_next];
            Assert.True(leaf.Routine == routine && (!Indexed.Contains(routine) || leaf.X == x),
                $"{where}, leaf {_next}: Core called {Name(routine)} X={x:X}, recording has {Name(leaf.Routine)} X={leaf.X:X}.");
            _pendingInterrupt.UnionWith(leaf.Before);
            Boundary(leaf.Entry, $"{where}, before leaf {_next} {Name(routine)} X={x:X}");
            _pendingInterrupt = new HashSet<int>(leaf.During);
            if (isPorted) Ported++;
            _next++;
        }

        public void Execute(ushort routine, Span<byte> ram, int x, byte a)
        {
            if (headless is not null) { headless.Execute(routine, ram, x, a); return; }
            LeafRecord leaf = step.Leaves[_next - 1];
            string name = Name(routine);
            if (routine == 0x802D) name += $"/mv{ram[0x459 + x] & 0x7F:X2}";   // movement before the handler ran
            if (routine == 0x8C9D) name += $"/ball{ram[0x465] & 0x7F:X2}";
            foreach (int address in leaf.Written) ram[address] = leaf.Exit[address];
            unported[name] = unported.GetValueOrDefault(name) + 1;
        }

        public void ReadPads(Span<byte> pads)
        {
            LeafRecord leaf = step.Leaves[_next - 1];
            Assert.True(leaf.Routine == 0xEDCD, $"{where}: pad poll inside {Name(leaf.Routine)} (the debug freeze is not in the captures).");
            for (int i = 0; i < pads.Length; i++) pads[i] = leaf.Exit[0x04 + i];   // hold = the agreed raw read
        }

        public void Finish()
        {
            Assert.True(_next == step.Leaves.Count, $"{where}: Core made {_next} schedule calls, recording has {step.Leaves.Count}.");
            _pendingInterrupt.UnionWith(step.TailInterrupted);
            Boundary(step.Exit, $"{where}, end of step");
        }

        private void Boundary(byte[] truth, string context)
        {
            foreach (int address in _pendingInterrupt)
            {
                if (headless is not null) break;                                // no interrupt handlers in the headless run
                if (ignored?.Contains(address) == true) continue;
                if (core[address] != truth[address]) adopted[address] = adopted.GetValueOrDefault(address) + 1;
                core[address] = truth[address];
            }
            Compare(truth, core, context, ignored);
            Boundaries++;
        }
    }

    /// <summary>
    /// Headless full match: from the start of the a5-field-a capture (first half in play) Core runs
    /// with seeded pseudo-random pads on ports 1 and 2 (a new direction and A/B choice every six
    /// steps; Start and Select never pressed) until the results screen ($58 = 3). Reports every
    /// screen change and the score; fails on any path Core does not model.
    /// </summary>
    [SkippableFact]
    public void HeadlessRunReachesTheResultsScreen()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string? path = LocalAssets.TraceFiles().FirstOrDefault(p => Path.GetFileName(p).StartsWith("a5-field-a-") && File.Exists(CaptureStart.PathFor(p)));
        Skip.If(path is null, "No private a5-field-a capture.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var match = new ClassicMatch(prg, Record(path!)[0].Entry);
        byte[] directions = { 0x00, 0x08, 0x04, 0x02, 0x01, 0x0A, 0x09, 0x06, 0x05 };
        byte[] buttons = { 0x00, 0x80, 0x40, 0xC0 };
        uint seed = 12345;
        byte[] pads = new byte[4];
        var log = new List<string>();
        int screen = -1, sub = -1;
        const int limit = 40000;
        int step = 0;
        try
        {
            for (; step < limit; step++)
            {
                if (step % 6 == 0)
                    for (int pad = 0; pad < 2; pad++)
                    {
                        seed = seed * 1103515245 + 12345;
                        int r = (int)(seed >> 16);
                        pads[pad] = (byte)(directions[r % 9] | buttons[(r / 9) % 4]);
                    }
                match.Step(pads);
                ReadOnlySpan<byte> ram = match.Ram;
                if (ram[0x58] != screen || ram[0x59] != sub)
                {
                    screen = ram[0x58]; sub = ram[0x59];
                    log.Add($"{step}:{screen}/{sub:X} {ram[0x52E]:X}-{ram[0x52F]:X}");
                }
                if (screen == 3) break;
            }
        }
        catch (NotSupportedException e)
        {
            output.WriteLine(string.Join("  ", log));
            string movements = string.Join(" ", Enumerable.Range(0, 13).Select(x => match.Ram[0x459 + x].ToString("X2")));
            Assert.Fail($"step {step}, screen {screen}/{sub:X2}: {e.Message} Movements $0459..: {movements}");
        }
        output.WriteLine(string.Join("  ", log));
        output.WriteLine($"{step} steps, final score {match.Ram[0x52E]:X}-{match.Ram[0x52F]:X}, hash {match.Hash():X16}.");
        Assert.Equal(3, screen);
    }

    private static bool IsScratch(int address) => address is >= 0x1C and <= 0x3B;

    private static void Compare(byte[] truth, byte[] core, string context, HashSet<int>? ignored = null)
    {
        for (int i = 0; i < 0x800; i++)
        {
            if (ignored?.Contains(i) == true) continue;
            if (i is >= 0x100 and < 0x200 && i is not (>= 0x130 and <= 0x13C)) continue;
            if (truth[i] != core[i]) Assert.Fail($"{context}: RAM ${i:X4} Mesen={truth[i]:X2} Core={core[i]:X2}");
        }
    }

    private static string Name(ushort routine) => routine >= 0xFF00 ? $"far${routine & 0xFF:X2}" : $"${routine:X4}";

    /// <summary>Segments a capture into complete steps (07:C478 to the next 07:C478) and top-level schedule leaves.</summary>
    private static List<StepRecord> Record(string path)
    {
        byte[] prg = LocalAssets.Rom!.Prg;
        byte[] truth = CaptureStart.Load(CaptureStart.PathFor(path)).Ram;
        var steps = new List<StepRecord>();
        StepRecord? step = null;
        int interruptDepth = 0; bool ending = false;
        (ushort Routine, int X, byte[] Entry, ushort Return, byte Sp, HashSet<int> Written, HashSet<int> Before, HashSet<int> During)? leaf = null;
        var gapInterrupted = new HashSet<int>();
        foreach (TraceExec row in TraceReader.Read(path))
        {
            if (ending) { interruptDepth--; ending = false; }
            if (row.Pc is 0xFFF1 or 0xFFF7) interruptDepth++;
            bool interrupt = interruptDepth > 0;
            if (interrupt && row.PrgOffset is int o && (prg[o] == 0x40 || (row.Pc == 0xFBDE && prg[o] == 0x60))) ending = true;
            if (!interrupt)
            {
                if (leaf is { } open && row.Pc == open.Return && row.S == open.Sp)
                {
                    step!.Leaves.Add(new LeafRecord(open.Routine, open.X, open.Entry, (byte[])truth.Clone(), open.Written, open.Before, open.During));
                    leaf = null;
                }
                if (leaf is null && row.Pc == 0xC478 && row.PrgOffset == 0x1C478)
                {
                    if (step is not null) steps.Add(step with { Exit = (byte[])truth.Clone(), TailInterrupted = gapInterrupted });
                    step = new StepRecord(row.Frame, (byte[])truth.Clone(), new List<LeafRecord>(), Array.Empty<byte>(), new HashSet<int>());
                    gapInterrupted = new HashSet<int>();
                }
                else if (leaf is null && step is not null && LeafAt(row) is ushort routine)
                {
                    ushort ret = (ushort)((truth[0x100 | ((row.S + 1) & 0xFF)] | truth[0x100 | ((row.S + 2) & 0xFF)] << 8) + 1);
                    leaf = (routine, row.X, (byte[])truth.Clone(), ret, unchecked((byte)(row.S + 2)), new HashSet<int>(), gapInterrupted, new HashSet<int>());
                    gapInterrupted = new HashSet<int>();
                }
            }
            foreach (BusWrite write in row.Writes)
            {
                if (write.Address >= 0x2000) continue;
                int address = write.Address & 0x7FF;
                truth[address] = write.Value;
                if (leaf is { } active) { active.Written.Add(address); if (interrupt) active.During.Add(address); }
                else if (interrupt) gapInterrupted.Add(address);
            }
        }
        return steps;
    }

    private static ushort? LeafAt(TraceExec row)
    {
        if (row.Pc == 0xC344 && row.PrgOffset == 0x1C344) return ClassicMatchStep.Far(row.A);
        return Near.TryGetValue(row.Pc, out int offset) && row.PrgOffset == offset ? row.Pc : null;
    }
}
