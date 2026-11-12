using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Recorded match RAM transitions, independent of the random-input tests.</summary>
public class MesenPadReferenceTests
{
    private readonly ITestOutputHelper _output;
    public MesenPadReferenceTests(ITestOutputHelper output) => _output = output;

    [SkippableFact]
    public void RecordedPadRouterCallsMatchCoreFromFullRamSnapshots()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = LocalAssets.TraceFiles().Where(p => File.Exists(p + ".scenario.txt")).ToArray();
        Skip.If(paths.Length == 0, "No private A5 recordings.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        int total = 0, interrupted = 0;
        foreach (string path in paths)
        {
            byte[] ram = CaptureStart.Load(CaptureStart.PathFor(path)).Ram;
            byte[]? predicted = null;
            ushort returnPc = 0;
            byte returnSp = 0;
            int calls = 0;
            foreach (TraceExec row in TraceReader.Read(path))
            {
                if (predicted is not null && row.Pc == returnPc && row.S == returnSp)
                {
                    for (int a = 0; a < ram.Length; a++)
                    {
                        if (a >= 0x100 && a < 0x200) continue; // Original JSR/RTS stack is outside the Core contract.
                        Assert.True(ram[a] == predicted[a],
                            $"{Path.GetFileName(path)} line {row.Line}: RAM ${a:X4}: Core {predicted[a]:X2}, Mesen {ram[a]:X2}");
                    }
                    calls++;
                    predicted = null;
                }
                if (predicted is not null && row.Pc is 0xFFF1 or 0xFFF7)
                {
                    interrupted++;
                    predicted = null; // NMI/IRQ writes are not part of this isolated transition.
                }
                if (row.Pc == 0xB4C9 && row.PrgOffset == 0x134C9)
                {
                    Assert.Null(predicted);
                    predicted = (byte[])ram.Clone();
                    returnPc = (ushort)((ram[0x100 | ((row.S + 1) & 0xFF)] |
                                        ram[0x100 | ((row.S + 2) & 0xFF)] << 8) + 1);
                    returnSp = unchecked((byte)(row.S + 2));
                    ClassicPadRouter.Route(predicted, row.X, prg);
                }
                foreach (BusWrite write in row.Writes)
                    if (write.Address < 0x2000) ram[write.Address & 0x7FF] = write.Value;
            }
            _output.WriteLine($"{Path.GetFileName(path)}: {calls} complete recorded pad-router calls match Core");
            total += calls;
        }
        Assert.True(total > 0, "A5 files contain no complete uninterrupted input-router calls.");
        _output.WriteLine($"Total: {total} complete calls, {interrupted} interrupted calls excluded.");
    }
}
