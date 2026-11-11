using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Nes.Oracle.Tests;

/// <summary>Tests requiring the private local ROM; skipped when it is absent.</summary>
public class RomOracleTests
{
    private readonly ITestOutputHelper _output;

    public RomOracleTests(ITestOutputHelper output) => _output = output;

    private static NesRomImage RequireRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return LocalAssets.Rom!;
    }

    [SkippableFact]
    public void VectorsReachDocumentedHandlersThroughJmpStubs()
    {
        NesRomImage rom = RequireRom();
        var bus = new NesBus(rom);

        ushort Word(ushort a) => (ushort)(bus.Read(a) | (bus.Read((ushort)(a + 1)) << 8));

        // research/notes/BOOT_ANALYSIS.md: vectors point at JMP stubs in the fixed bank.
        Assert.Equal(0xFFF1, Word(0xFFFA));
        Assert.Equal(0xFFF4, Word(0xFFFC));
        Assert.Equal(0xFFF7, Word(0xFFFE));
        Assert.Equal(0x4C, bus.Read(0xFFF1));
        Assert.Equal(0xFBBB, Word(0xFFF2));
        Assert.Equal(0xFD8F, Word(0xFFF5));
        Assert.Equal(0xFCD9, Word(0xFFF8));
        Assert.False(bus.UnknownRead);
    }

    [SkippableFact]
    public void SubroutineRunnerExecutesRngRoutine()
    {
        NesRomImage rom = RequireRom();
        var runner = new SubroutineRunner(rom);
        byte[] ram = new byte[0x800];
        ram[0x45] = 0x25;
        ram[0x46] = 0x25;

        SubroutineResult result = runner.Call(0xEE35, ram, new CpuRegisters(0, 0x11, 0x22), bankSelect: 0, r6: 12, r7: 13);

        Assert.False(result.UnknownRead);
        Assert.Equal(0x11, result.Registers.X); // routine preserves X and Y
        Assert.Equal(0x22, result.Registers.Y);
        Assert.Equal(ram[0x45], result.Registers.A);
        Assert.True(ram[0x45] != 0x25 || ram[0x46] != 0x25);
    }

    public static IEnumerable<object[]> TraceFiles()
    {
        if (!Directory.Exists(LocalAssets.TracesDirectory))
        {
            yield return new object[] { "" };
            yield break;
        }

        bool any = false;
        foreach (string file in Directory.EnumerateFiles(LocalAssets.TracesDirectory, "*.csv").OrderBy(f => f))
        {
            if (Path.GetFileName(file).StartsWith("synthetic", StringComparison.Ordinal)) continue;
            any = true;
            yield return new object[] { Path.GetFileName(file) };
        }

        if (!any) yield return new object[] { "" };
    }

    [SkippableTheory]
    [MemberData(nameof(TraceFiles))]
    public void OracleReproducesMesenTrace(string fileName)
    {
        NesRomImage rom = RequireRom();
        Skip.If(fileName.Length == 0, "No private Mesen traces in research/traces.");

        List<TraceExec> trace = TraceReader.Read(Path.Combine(LocalAssets.TracesDirectory, fileName));
        Skip.If(trace.Count < 2, "Trace has fewer than two exec rows.");

        TraceReplayReport report = new TraceReplay(rom).Run(trace);
        _output.WriteLine($"{fileName}: {trace.Count} exec rows; {report}");
        foreach (string m in report.Mismatches) _output.WriteLine(m);

        Assert.Empty(report.Mismatches);
        Assert.True(report.Verified > 0);
    }
}
