using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Score screen: pad router far $0F = 04:B8AB against the ROM on generated RAM.</summary>
public class ClassicScoreScreenTests(ITestOutputHelper output)
{
    private const int Cases = 24000;

    [SkippableFact]
    public void ScoreScreenInputMatchesRomInBank04()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xB8AB);
        var actions = new SortedDictionary<int, int>();
        int routed = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            int pad = i % 4;
            int obj = random.Next(13);
            ram[0x568 + pad] = (byte)obj;
            if (random.Next(5) != 0) ram[0x650 + obj] &= 0x7F;
            if (random.Next(5) != 0) ram[0x479 + obj] |= 0x80;
            if (random.Next(2) == 0) ram[0x04 + pad] &= 0x0F;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xB8AB, expected, new CpuRegisters(0, (byte)pad, 0), 0, 8, 9);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicScoreScreenInput.Route(actual, pad, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"04:B8AB case {i}");
            Assert.Equal(pad, result.Registers.X);
            if (expected[0x479 + obj] != ram[0x479 + obj]) { routed++; actions[expected[0x479 + obj]] = actions.GetValueOrDefault(expected[0x479 + obj]) + 1; }
        }
        output.WriteLine($"04:B8AB (far $0F): {Cases} ROM calls match; {routed} chose an action: " + string.Join(" ", actions.Select(p => $"{p.Key:X2}x{p.Value}")));
        Assert.True(routed > Cases / 3 && actions.Count >= 6);
    }
}
