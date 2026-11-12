using System.Text.Json;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class MesenActionMotionReferenceTests
{
    private readonly ITestOutputHelper _output;
    public MesenActionMotionReferenceTests(ITestOutputHelper output) => _output = output;
    private sealed record Pending(ushort Entry, ushort ReturnPc, byte ReturnSp, byte X, byte[] Core,
        byte[] Oracle, int Frame, byte BeforeAction, byte BeforeMovement);

    [SkippableFact]
    public void RecordedActionAndPlanarHelpersMatchCoreAndStandaloneRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = LocalAssets.TraceFiles().Where(p => File.Exists(p + ".scenario.txt")).ToArray();
        Skip.If(paths.Length == 0, "No private A5 captures.");
        var entries = ClassicActionMotionTests.Entries().Select(a => (ushort)a[0]).ToHashSet();
        entries.UnionWith(new ushort[] { 0xE6F0, 0xA021, 0xD7F3, 0xCD2F, 0xA5A7, 0x80FA, 0x83F3,
            0x8296, 0x82B0, 0x8C47, 0xA00C, 0xC2E4, 0xAB52, 0xAB0B,
            0x9CC9, 0x9475, 0x949C, 0x9867, 0xA47D, 0xA4D8, 0xF4C1, 0xF5E4,
            0xF691, 0xF67D, 0xF96A, 0x9642, 0x98D3, 0xA2FA, 0x8E8F, 0x977B, 0x97B1, 0x983F,
            0x9856, 0x94D9, 0xB1D3, 0xAD41, 0x8FEE, 0x8FC8, 0x8F7B, 0xB217, 0x9FE0, 0x8D6A, 0x8EE9, 0x96DA, 0xA187 });
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var counts = entries.ToDictionary(a => a, _ => 0);
        var interruptCounts = entries.ToDictionary(a => a, _ => 0);
        var timelines = new List<object>();
        int interrupted = 0, truncated = 0;
        foreach (string path in paths)
        {
            byte[] ram = CaptureStart.Load(CaptureStart.PathFor(path)).Ram;
            var pending = new List<Pending>();
            var timeline = new List<object>();
            foreach (TraceExec row in TraceReader.Read(path))
            {
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    Pending call = pending[i];
                    if (row.Pc != call.ReturnPc || row.S != call.ReturnSp) continue;
                    ClassicActionMotionTests.AssertRam(ram, call.Core, $"{Path.GetFileName(path)} ${call.Entry:X4} return line {row.Line}");
                    ClassicActionMotionTests.AssertRam(ram, call.Oracle, $"recorded/standalone ROM ${call.Entry:X4} return line {row.Line}");
                    counts[call.Entry]++;
                    if (call.Entry == 0xAA19 && call.X == 0)
                        timeline.Add(new { call.Frame, call.BeforeAction, call.BeforeMovement,
                            afterAction = ram[0x479], afterMovement = ram[0x459], afterState = ram[0x486] });
                    pending.RemoveAt(i);
                }
                if (row.Pc is 0xFFF1 or 0xFFF7)
                {
                    interrupted += pending.Count;
                    foreach (Pending call in pending) interruptCounts[call.Entry]++;
                    pending.Clear();
                }
                if (entries.Contains(row.Pc) && row.PrgOffset == 0x10000 + row.Pc && row.X <= 12)
                {
                    if (row.Pc == 0xA5A7 && (ram[0x459 + row.X] & 0x7F) is not (1 or 0x20 or 9 or 0x0A)) continue;
                    if (row.Pc == 0xC2E4 && row.A is 0 or > 0x50) continue;
                    byte[] core = (byte[])ram.Clone(), oracle = (byte[])ram.Clone();
                    ClassicActionMotionTests.RunCore(row.Pc, core, row.X, row.A, prg, row.Y);
                    SubroutineResult result = runner.Call(row.Pc, oracle, new CpuRegisters(row.A, row.X, row.Y, row.P), 0, 12, 13);
                    Assert.False(result.UnknownRead);
                    ushort returnPc = (ushort)((ram[0x100 | ((row.S + 1) & 0xFF)] |
                                                ram[0x100 | ((row.S + 2) & 0xFF)] << 8) + 1);
                    pending.Add(new Pending(row.Pc, returnPc, unchecked((byte)(row.S + 2)), row.X, core,
                        oracle, row.Frame, ram[0x479 + row.X], ram[0x459 + row.X]));
                }
                foreach (BusWrite write in row.Writes)
                    if (write.Address < 0x2000) ram[write.Address & 0x7FF] = write.Value;
            }
            truncated += pending.Count;
            timelines.Add(new { file = Path.GetFileName(path), fieldActionTransitions = timeline });
        }
        Assert.True(counts[0xAA19] > 0 && counts[0x994C] > 0 && counts[0x9A7A] > 0);
        foreach (var count in counts.OrderBy(p => p.Key))
            _output.WriteLine($"${count.Key:X4}: {count.Value} recorded helper calls match Core and standalone ROM");
        _output.WriteLine($"Total: {counts.Values.Sum()} verified; {interrupted} interrupted and {truncated} truncated calls excluded.");
        if (Environment.GetEnvironmentVariable("KUNIO_ACTION_REPORT") is { Length: > 0 } reportPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath))!);
            File.WriteAllText(reportPath, JsonSerializer.Serialize(new
            {
                verified = counts.Values.Sum(), interrupted, truncated,
                callsByEntry = counts.ToDictionary(p => $"{p.Key:X4}", p => p.Value), timelines,
                interruptedByEntry = interruptCounts.ToDictionary(p => $"{p.Key:X4}", p => p.Value),
                limits = "Isolated helpers, complete player 01/20/09/0A and ball-04 handlers, including surface data; sound initialization table IDs 01..50, no APU rendering; ball friction/contact, carried 03, shot 05 and rolling 01/06/07 handlers; interrupted calls excluded. Not an autonomous match step."
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
