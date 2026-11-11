using System.Security.Cryptography;
using System.Text.Json;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class MesenMotionReferenceTests
{
    private readonly ITestOutputHelper _output;
    public MesenMotionReferenceTests(ITestOutputHelper output) => _output = output;

    [SkippableFact]
    public void CompleteRecordedCallsMatchAutonomousCpuAndCore()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        Skip.IfNot(Directory.Exists(LocalAssets.TracesDirectory), "Private trace directory is absent.");
        NesRomImage rom = LocalAssets.Rom!;
        var seen = new HashSet<string>();
        var summaries = new List<object>();
        int entries = 0, verified = 0;
        foreach (string path in Directory.EnumerateFiles(LocalAssets.TracesDirectory, "*.csv").OrderBy(p => p))
        {
            if (Path.GetFileName(path).StartsWith("synthetic", StringComparison.Ordinal)) continue;
            string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
            if (!seen.Add(hash)) continue;
            MotionReferenceReport report = MotionReferenceExtractor.Extract(rom, TraceReader.Read(path));
            entries += report.Entries;
            if (report.Entries == 0) continue;
            _output.WriteLine($"{Path.GetFileName(path)}: entries={report.Entries}, complete={report.Calls.Count}, excluded={report.Excluded.Count}");
            foreach (string reason in report.Excluded) _output.WriteLine(reason);
            var calls = new List<object>();
            foreach (MotionReference call in report.Calls)
            {
                // Advance from one initial CPU snapshot to the real return, without adoption.
                MotionReferenceExtractor.Verify(rom, call);
                foreach (byte poison in new byte[] { 0x5A, 0xA5 })
                {
                    byte[] before = Enumerable.Repeat(poison, 0x800).ToArray();
                    for (int a = 0; a < before.Length; a++)
                        if (call.KnownRam[a]) before[a] = call.InitialRam[a];
                    byte[] expected = (byte[])before.Clone();
                    foreach (TraceExec row in call.Body)
                    foreach (BusWrite write in row.Writes)
                        expected[write.Address & 0x7FF] = write.Value;
                    byte[] actual = (byte[])before.Clone();
                    ClassicMotionIntegrator.Integrate(actual, call.Entry.X);
                    Assert.Equal(expected, actual); // Includes scratch, untouched bytes and stack.
                }
                verified++;
                calls.Add(new
                {
                    entryLine = call.Entry.Line, returnLine = call.Return.Line,
                    frame = call.Entry.Frame, slot = call.Entry.X, callerPc = call.Caller.Pc,
                    instructions = call.Body.Count, inputs = call.Inputs,
                    writes = call.Body.SelectMany(r => r.Writes).ToArray(),
                    inputEvidence = "CPU-transition inference and recorded writes; not bus-read events",
                    strictCpuVerified = true, coreVerifiedWithTwoUnknownByteFillPatterns = true,
                });
            }
            summaries.Add(new { file = Path.GetFileName(path), sha256 = hash,
                report.Entries, report.Excluded, calls });
        }
        Skip.If(entries == 0, "No mapped integrator entries in available private CSVs.");
        Assert.True(verified > 0, "No complete calls could be verified; inspect excluded reasons.");
        _output.WriteLine($"Total: {verified}/{entries} entries verified as complete autonomous calls and Core transitions.");
        // Optional private artifact; normal test runs only log summaries.
        if (Environment.GetEnvironmentVariable("KUNIO_MOTION_REPORT") is { Length: > 0 } output)
            File.WriteAllText(output, JsonSerializer.Serialize(new
            {
                romSha256 = rom.Sha256, entries, verified, traces = summaries,
                limits = "No scene/input provenance, bus-read events, cycle timing or match cadence proof.",
            }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
