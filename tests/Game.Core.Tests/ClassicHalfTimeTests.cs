using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Half-time menu pieces (screen 2, far $12 handler 4) against the ROM on generated RAM.</summary>
public class ClassicHalfTimeTests(ITestOutputHelper output)
{
    private const int Cases = 24000;

    [SkippableFact]
    public void ConditionUpdateMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xBF06);
        int changed = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x530] = (byte)random.Next(3);
            for (int s = 0; s < 12; s += 2) ram[0x532 + s] = (byte)random.Next(random.Next(4) == 0 ? 256 : 12);
            if (random.Next(3) == 0) ram[0x52F] = ram[0x52E];
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xC335, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicHalfTimeCondition.Run(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"07:C335 case {i}");
            for (int x = 0; x < 12; x++) if (expected[0x5D5 + x] != ram[0x5D5 + x]) changed++;
        }
        output.WriteLine($"07:C335 (00:BF06): {Cases} ROM calls match; {changed} player conditions changed.");
        Assert.True(changed > Cases * 6);
    }
}
