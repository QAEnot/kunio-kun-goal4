using System.Text.Json;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Mode capture coverage: Core schedules calls; missing leaves use recorded effects.</summary>
public class MesenModeCaptureTests(ITestOutputHelper output)
{
    private const int NmiSharedLightningIndex = 0x5E4;
    private sealed record Frontier(string Kind, string Routine, int Step, int Frame, int Leaf, int X, int? Movement, string Message);
    private sealed class CaptureReport(string file, SortedDictionary<string, string> configuration)
    {
        public string File { get; } = file;
        public SortedDictionary<string, string> Configuration { get; } = configuration;
        public int TotalSteps { get; set; }
        public int CompletedSteps { get; set; }
        public int PortedLeaves { get; set; }
        public int Boundaries { get; set; }
        public SortedSet<string> Screens { get; } = new(StringComparer.Ordinal);
        public Frontier? FirstUnported { get; set; }
        public Frontier? Stop { get; set; }
    }

    /// <summary>
    /// Replays complete B6 logic steps without resynchronizing gameplay state. Recorded effects
    /// may stand in for explicitly unported leaves; they never repair a ported routine's result.
    /// RAM/schedule mismatches fail after all captures have been reported. A missing schedule
    /// path is a coverage frontier, made an acceptance failure by KUNIO_MODE_REQUIRE_COMPLETE=1.
    /// </summary>
    [SkippableFact]
    public void ModeCapturesFollowTheCoreSchedule()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string dir = Environment.GetEnvironmentVariable("KUNIO_MODE_TRACES") ?? Path.Combine(LocalAssets.TracesDirectory, "modes");
        string[] paths = Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir, "b6-*.csv")
                .Where(p => !p.EndsWith(".input.csv", StringComparison.Ordinal) && !p.EndsWith(".ports.csv", StringComparison.Ordinal))
                .Where(IsFinishedCapture).OrderBy(p => p, StringComparer.Ordinal).ToArray()
            : Array.Empty<string>();
        Skip.If(paths.Length == 0, "No finished private B6 mode captures.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var reports = new List<CaptureReport>();
        var adopted = new SortedDictionary<int, int>();
        var unported = new SortedDictionary<string, int>();
        foreach (string path in paths)
        {
            var report = new CaptureReport(Path.GetFileName(path), ReadConfiguration(path));
            reports.Add(report);
            RecordedHost? host = null;
            StepRecord? active = null;
            int stepIndex = -1;
            try
            {
                ValidateMetadata(path);
                Assert.True(File.Exists(CaptureStart.PathFor(path)), $"{report.File}: missing start snapshot.");
                List<StepRecord> recorded = Record(path);
                report.TotalSteps = recorded.Count;
                Assert.True(recorded.Count > 0, $"{report.File}: no complete logic steps; this is not coverage.");
                byte[] core = (byte[])recorded[0].Entry.Clone();
                for (stepIndex = 0; stepIndex < recorded.Count; stepIndex++)
                {
                    active = recorded[stepIndex];
                    host = null;
                    report.Screens.Add($"{active.Entry[0x58]:X2}/{active.Entry[0x59]:X2}");
                    string where = $"{report.File}, step {stepIndex}, frame {active.Frame}";
                    Compare(active.Entry, core, where + ", entry");
                    host = new RecordedHost(active, core, where, adopted, unported, report, stepIndex);
                    try
                    {
                        ClassicMatchStep.Run(core, prg, host);
                        host.Finish();
                    }
                    catch (NotSupportedException e)
                    {
                        report.Stop = host.Location("unported-schedule", e.Message);
                        break;
                    }
                    finally
                    {
                        report.PortedLeaves += host.Ported;
                        report.Boundaries += host.Boundaries;
                    }
                    report.CompletedSteps++;
                }
            }
            catch (Xunit.Sdk.XunitException e)
            {
                report.Stop = host?.Location("divergence", e.Message) ??
                    new Frontier("invalid-capture-or-entry", "entry", stepIndex, active?.Frame ?? -1, -1, -1, null, e.Message);
            }
            output.WriteLine($"{report.File}: {report.CompletedSteps}/{report.TotalSteps} steps; screens {string.Join(" ", report.Screens)}; " +
                (report.Stop is null ? "complete" : $"{report.Stop.Kind}: {report.Stop.Message}"));
            if (report.FirstUnported is { } first)
                output.WriteLine($"  first recorded-effect leaf: {first.Routine}, step {first.Step}, frame {first.Frame}, X={first.X:X2}, movement={first.Movement:X2}");
        }
        if (Environment.GetEnvironmentVariable("KUNIO_MODE_REPORT") is { Length: > 0 } reportPath)
            File.WriteAllText(reportPath, JsonSerializer.Serialize(new
            {
                schema = "kunio-mode-replay/1", captures = reports,
                unported, adopted = adopted.ToDictionary(p => $"{p.Key:X4}", p => p.Value),
                limits = "Hybrid schedule replay, not autonomous gameplay: recorded effects for unported leaves; only proven interrupt-owned RAM is adopted. Final partial step is excluded."
            }, new JsonSerializerOptions { WriteIndented = true }));
        output.WriteLine($"{reports.Sum(r => r.CompletedSteps)}/{reports.Sum(r => r.TotalSteps)} mode steps matched; {reports.Sum(r => r.PortedLeaves)} ported leaves.");
        output.WriteLine("Unported leaves (recorded effects): " + string.Join(", ", unported.Select(p => $"{p.Key}x{p.Value}")));
        Assert.True(reports.All(r => r.Stop is null || r.Stop.Kind == "unported-schedule"),
            string.Join(Environment.NewLine, reports.Where(r => r.Stop is not null && r.Stop.Kind != "unported-schedule")
                .Select(r => $"{r.File}: {r.Stop!.Message}")));
        Assert.True(adopted.Keys.All(IsInterruptDomain), "Interrupt adoption outside the documented domain: " +
            string.Join(" ", adopted.Keys.Where(a => !IsInterruptDomain(a)).Select(a => $"${a:X4}")));
        Assert.True(reports.Sum(r => r.CompletedSteps) > 0, "No complete mode step was verified.");
        if (Environment.GetEnvironmentVariable("KUNIO_MODE_REQUIRE_COMPLETE") == "1")
            Assert.True(reports.All(r => r.Stop is null), "Mode captures stopped at unported schedule paths; inspect KUNIO_MODE_REPORT.");
    }

    private static bool IsFinishedCapture(string path)
    {
        try { return File.ReadAllLines(path + ".meta.txt").Any(line => line.StartsWith("verified_rom_sha256=", StringComparison.Ordinal)); }
        catch (IOException) { return false; }
    }

    private static void ValidateMetadata(string path)
    {
        var metadata = ReadPairs(path + ".meta.txt");
        Assert.True(metadata.TryGetValue("verified_rom_sha256", out string? hash) &&
            string.Equals(hash, NesRomImage.ExpectedSha256, StringComparison.OrdinalIgnoreCase), $"{path}: wrong verified ROM hash.");
        Assert.True(metadata.TryGetValue("stop_reason", out string? reason) && reason == "frame_window_limit",
            $"{path}: capture was not finished at its frame-window limit.");
    }

    private static SortedDictionary<string, string> ReadConfiguration(string path)
    {
        string sidecar = Path.ChangeExtension(path, ".configuration.txt");
        return File.Exists(sidecar) ? ReadPairs(sidecar) : new(StringComparer.Ordinal);
    }

    private static SortedDictionary<string, string> ReadPairs(string path)
    {
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string line in File.ReadLines(path))
        {
            int equals = line.IndexOf('=');
            if (equals > 0) values[line[..equals].Trim().TrimStart('\uFEFF')] = line[(equals + 1)..].Trim();
        }
        return values;
    }

    private sealed class RecordedHost(StepRecord step, byte[] core, string where,
        SortedDictionary<int, int> adopted, SortedDictionary<string, int> unported, CaptureReport report, int stepIndex) : IClassicStepHost
    {
        private int _next;
        private int _activeLeaf = -1;
        private ushort _routine;
        private int _x;
        private HashSet<int> _pendingInterrupt = new();
        public int Ported { get; private set; }
        public int Boundaries { get; private set; }

        public Frontier Location(string kind, string message) => new(kind, Name(_routine), stepIndex, step.Frame,
            _activeLeaf, _x, _routine is 0x802D or 0x8C9D ? core[0x459 + _x] & 0x7F : null, message);

        public void Leaf(ushort routine, int x, bool isPorted)
        {
            _routine = routine; _x = x; _activeLeaf = _next;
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
            if (routine == 0x802D) name += $"/mv{ram[0x459 + x] & 0x7F:X2}";
            if (routine == 0x8C9D) name += $"/ball{ram[0x465] & 0x7F:X2}";
            report.FirstUnported ??= Location("recorded-effect", name);
            foreach (int address in leaf.Written) ram[address] = leaf.Exit[address];
            unported[name] = unported.GetValueOrDefault(name) + 1;
        }

        // The recording's NMI work (sound driver included) is adopted at the boundaries, so Core must not
        // run the driver again; the driver itself is checked by SoundDriverTraceTests.
        public int Frames(ReadOnlySpan<byte> ram) => 0;

        public void ReadPads(Span<byte> pads)
        {
            LeafRecord leaf = step.Leaves[_next - 1];
            Assert.True(leaf.Routine == 0xEDCD, $"{where}: unexpected pad poll inside {Name(leaf.Routine)}.");
            for (int i = 0; i < pads.Length; i++) pads[i] = leaf.Exit[0x04 + i];
        }

        public void Finish()
        {
            Assert.True(_next == step.Leaves.Count, $"{where}: Core made {_next} schedule calls, recording has {step.Leaves.Count}.");
            _pendingInterrupt.UnionWith(step.TailInterrupted);
            Boundary(step.Exit, where + ", end of step");
        }

        private void Boundary(byte[] truth, string context)
        {
            foreach (int address in _pendingInterrupt)
            {
                // Check the address before applying it; a mismatch is never repaired by
                // extending the adoption domain for a new mode.
                Assert.True(IsInterruptDomain(address), $"{context}: unclassified interrupt write ${address:X4}.");
                if (core[address] != truth[address]) adopted[address] = adopted.GetValueOrDefault(address) + 1;
                core[address] = truth[address];
            }
            Compare(truth, core, context);
            Boundaries++;
        }
    }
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


    private static bool IsInterruptDomain(int a) =>
        a is <= 0x03 or 0x0C or 0x0D or 0xF6 or 0x4C or 0x4E or 0x51 or 0x52 or 0x55 or 0x466 or 0x5AB or 0x5F0 or 0x5F5 or 0x5F7 or 0x5F8 or 0x5F9 or 0x5FA ||
        a is >= 0x5E8 and <= 0x5EB || a == NmiSharedLightningIndex ||
        a is >= 0x100 and < 0x200 and not (>= 0x130 and <= 0x13C) ||
        a is >= 0x200 and < 0x300 || a is >= 0x690 and < 0x6E0 || a >= 0x700;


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
