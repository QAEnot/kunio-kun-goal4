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
    };
    private static readonly HashSet<ushort> Indexed = new()
        { 0xAA19, 0x802D, 0xB2A4, 0xEB8C, 0xAAC8, 0xAB0B, 0x8C9D, 0x9609, 0xB8C5, 0xB217, 0xAB52, 0xD5EF, 0xABDE, ClassicMatchStep.Far(2) };

    /// <summary>
    /// Scratch-dependency check for the presentation leaves far $01/$11/$14: their recorded
    /// writes to scratch $1C..$3B are withheld, and scratch is neither compared nor resynced.
    /// Any routine run by Core that consumed that scratch would diverge in another RAM byte.
    /// Unported leaves still receive recorded effects, so only Core-run routines are tested.
    /// </summary>
    [SkippableFact]
    public void CoreStepDoesNotDependOnPresentationScratch()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = LocalAssets.TraceFiles().Where(p => File.Exists(CaptureStart.PathFor(p))).ToArray();
        Skip.If(paths.Length == 0, "No private captures with start snapshots.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var withheld = new HashSet<ushort> { ClassicMatchStep.Far(0x01), ClassicMatchStep.Far(0x11), ClassicMatchStep.Far(0x14) };
        int steps = 0, dropped = 0;
        foreach (string path in paths)
        {
            List<StepRecord> recorded = Record(path);
            if (recorded.Count == 0) continue;
            byte[] core = (byte[])recorded[0].Entry.Clone();
            foreach (StepRecord step in recorded)
            {
                string where = $"{Path.GetFileName(path)} step at frame {step.Frame}";
                Compare(step.Entry, core, $"{where}, entry", ignoreScratch: true);
                var host = new RecordedHost(step, core, where, new(), new(), withheld);
                ClassicMatchStep.Run(core, prg, host);
                host.Finish();
                steps++; dropped += host.Withheld;
            }
        }
        Assert.True(steps > 0);
        output.WriteLine($"{steps} steps: {dropped} scratch writes of far $01/$11/$14 withheld; all non-scratch RAM still matches.");
    }

    /// <summary>
    /// Dependency survey for the remaining host leaves: each one in turn gets none of its
    /// recorded effects, and every address it ever writes is excluded from comparison. A leaf
    /// is "independent within the captures" when all other RAM still matches; otherwise the
    /// first diverging byte shows which Core-run routine consumed its output. Report only.
    /// </summary>
    [SkippableFact]
    public void SurveyDependenciesOnRemainingHostLeaves()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = LocalAssets.TraceFiles().Where(p => File.Exists(CaptureStart.PathFor(p))).ToArray();
        Skip.If(paths.Length == 0, "No private captures with start snapshots.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var records = paths.Select(Record).Where(r => r.Count > 0).ToList();
        ushort[] candidates = { ClassicMatchStep.Far(0x1B), ClassicMatchStep.Far(0x14), 0xC89C, 0xBECC, 0xF3A5, 0xD073,
                                0xDE0B, 0xD6E7, 0xDE47, 0xCAEE, 0xCEA0, 0xD01F };
        foreach (ushort leafRoutine in candidates)
        {
            var written = new HashSet<int>();
            foreach (var recorded in records)
                foreach (StepRecord step in recorded)
                    foreach (LeafRecord leaf in step.Leaves)
                        if (leaf.Routine == leafRoutine) written.UnionWith(leaf.Written);
            string verdict = "independent within the captures";
            try
            {
                foreach (var recorded in records)
                {
                    byte[] core = (byte[])recorded[0].Entry.Clone();
                    foreach (StepRecord step in recorded)
                    {
                        Compare(step.Entry, core, "entry", ignored: written);
                        var host = new RecordedHost(step, core, $"frame {step.Frame}", new(), new(), dropped: new() { leafRoutine }, ignored: written);
                        ClassicMatchStep.Run(core, prg, host);
                        host.Finish();
                    }
                }
            }
            catch (Exception e) { verdict = "DEPENDS: " + e.Message.Split((char)10)[0]; }
            string range = written.Count == 0 ? "-" : string.Join(" ", written.OrderBy(a => a).Take(12).Select(a => $"{a:X3}")) + (written.Count > 12 ? $" (+{written.Count - 12})" : "");
            output.WriteLine($"{Name(leafRoutine)}: writes {written.Count} [{range}] -> {verdict}");
        }
    }

    [SkippableFact]
    public void CoreOwnsTheScheduleOfRecordedLogicSteps()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = LocalAssets.TraceFiles().Where(p => File.Exists(CaptureStart.PathFor(p))).ToArray();
        Skip.If(paths.Length == 0, "No private captures with start snapshots.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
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
    /// Sound driver/PPU queues/OAM/timing bytes that the interrupt handlers own, the weather particle
    /// code, and the stack page except the surface array (interrupt pushes; not compared).
    /// </summary>
    private static bool IsInterruptDomain(int a) =>
        a is <= 0x03 or 0x0C or 0x0D or 0x4C or 0x4E or 0x51 or 0x52 or 0x55 or 0x466 or 0x5AB or 0x5F8 or 0x5F9 ||
        a is >= 0x100 and < 0x200 and not (>= 0x130 and <= 0x13C) ||
        a is >= 0x200 and < 0x300 || a is >= 0x690 and < 0x6E0 || a >= 0x700;

    private sealed class RecordedHost(StepRecord step, byte[] core, string where,
        SortedDictionary<int, int> adopted, SortedDictionary<string, int> unported,
        HashSet<ushort>? withheld = null, HashSet<ushort>? dropped = null, HashSet<int>? ignored = null) : IClassicStepHost
    {
        public int Withheld { get; private set; }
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
            LeafRecord leaf = step.Leaves[_next - 1];
            string name = Name(routine);
            if (routine == 0x802D) name += $"/mv{ram[0x459 + x] & 0x7F:X2}";   // movement before the handler ran
            if (dropped?.Contains(routine) == true) { Withheld += leaf.Written.Count; unported[name] = unported.GetValueOrDefault(name) + 1; return; }
            bool withhold = withheld?.Contains(routine) == true;
            foreach (int address in leaf.Written)
            {
                if (withhold && IsScratch(address)) { Withheld++; continue; }
                ram[address] = leaf.Exit[address];
            }
            unported[name] = unported.GetValueOrDefault(name) + 1;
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
                if (withheld is not null && IsScratch(address)) continue;
                if (ignored?.Contains(address) == true) continue;
                if (core[address] != truth[address]) adopted[address] = adopted.GetValueOrDefault(address) + 1;
                core[address] = truth[address];
            }
            Compare(truth, core, context, ignoreScratch: withheld is not null, ignored);
            Boundaries++;
        }
    }

    private static bool IsScratch(int address) => address is >= 0x1C and <= 0x3B;

    private static void Compare(byte[] truth, byte[] core, string context, bool ignoreScratch = false, HashSet<int>? ignored = null)
    {
        for (int i = 0; i < 0x800; i++)
        {
            if (ignoreScratch && IsScratch(i)) continue;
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
