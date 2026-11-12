using System.Text.Json;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class MesenKickoffReferenceTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void RecordedKickoffReturnsMatchCoreAndStandaloneRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = LocalAssets.TraceFiles().Where(p => Path.GetFileName(p).StartsWith("b3-field-") &&
            File.Exists(p + ".scenario.txt")).ToArray();
        Skip.If(paths.Length == 0, "No private B3 kickoff captures.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var reports = new List<object>();
        int total = 0, interrupted = 0, truncated = 0;
        foreach (var (entry, r6, r7, offsetBase) in new[] {
            ((ushort)0xB4B2, 8, 9, 0x8000), ((ushort)0xB850, 8, 9, 0x8000),
            ((ushort)0xAB2A, 12, 13, 0x10000) })
        foreach (string path in paths)
        {
            byte[] ram = CaptureStart.Load(CaptureStart.PathFor(path)).Ram;
            byte[]? core = null, oracle = null;
            ushort returnPc = 0;
            byte returnSp = 0;
            int verified = 0;
            var calls = new List<object>();
            foreach (TraceExec row in TraceReader.Read(path))
            {
                if (core is not null && row.Pc == returnPc && row.S == returnSp)
                {
                    ClassicActionMotionTests.AssertRam(ram, core, $"{Path.GetFileName(path)} ${entry:X4} return line {row.Line}");
                    ClassicActionMotionTests.AssertRam(ram, oracle!, $"recorded/standalone ${entry:X4} line {row.Line}");
                    calls.Add(new { row.Frame, owner = ram[0x4D6], action0 = ram[0x479],
                        ownerAngle = ram[0x4B0 + ram[0x4D6]], press0 = ram[8], hold0 = ram[4],
                        ballRequest = ram[0x485], ballMovement = ram[0x465] });
                    verified++;
                    core = oracle = null;
                }
                if (row.Pc is 0xFFF1 or 0xFFF7 && core is not null)
                { interrupted++; core = oracle = null; }
                if (row.Pc == entry && row.PrgOffset == offsetBase + entry)
                {
                    Assert.Null(core);
                    core = (byte[])ram.Clone(); oracle = (byte[])ram.Clone();
                    if (entry == 0xB850) ClassicKickoffInput.Route(core, prg);
                    else if (entry == 0xB4B2) ClassicInputDispatcher.Route(core, prg);
                    else ClassicActionTransition.ApplyBallRequest(core, row.X, prg);
                    var result = runner.Call(entry, oracle, new CpuRegisters(row.A, row.X, row.Y, row.P), 0, r6, r7);
                    Assert.False(result.UnknownRead);
                    returnPc = (ushort)((ram[0x100 | ((row.S + 1) & 255)] |
                        ram[0x100 | ((row.S + 2) & 255)] << 8) + 1);
                    returnSp = unchecked((byte)(row.S + 2));
                }
                foreach (BusWrite write in row.Writes)
                    if (write.Address < 0x2000) ram[write.Address & 0x7FF] = write.Value;
            }
            if (core is not null) truncated++;
            Assert.True(verified > 0, $"No complete kickoff calls in {path}");
            total += verified;
            output.WriteLine($"{Path.GetFileName(path)} ${entry:X4}: {verified} recorded calls match Core and standalone ROM.");
            reports.Add(new { file = Path.GetFileName(path), entry = $"{entry:X4}", verified, calls });
        }
        output.WriteLine($"Total: {total} verified; {interrupted} interrupted, {truncated} truncated calls excluded.");
        if (Environment.GetEnvironmentVariable("KUNIO_KICKOFF_REPORT") is { Length: > 0 } report)
            File.WriteAllText(report, JsonSerializer.Serialize(new { total, interrupted, truncated, reports,
                limits = "Isolated kickoff/four-pad input routing and AB2A ball request priority. Excludes AB0B weather prefix, pass/shot handlers, ownership transitions and whole match step."
            }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
