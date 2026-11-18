using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicStartEnvironmentTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void CompleteSelectionMatchesRomIncludingScratchAndRandomDraws()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { InstructionLimit = 2048 };
        var random = new Random(0xB9C4);
        var grounds = new HashSet<int>();
        const int cases = 24000;
        for (int i = 0; i < cases; i++)
        {
            var expected = new byte[0x800];
            random.NextBytes(expected);
            expected[0x52D] = (byte)(i & 255);
            expected[0x54A] = (byte)((i & 256) == 0 ? 0 : 255);
            // Include the absorbing zero RNG seed, as well as random seeds.
            if (i < 512) expected[0x45] = expected[0x46] = 0;
            var actual = (byte[])expected.Clone();
            var result = runner.Call(0xB9C4, expected, new CpuRegisters(
                (byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256),
                (byte)(random.Next(256) | Cpu6502.FlagI | Cpu6502.FlagU)), 0, 10, 11);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicStartEnvironment.Initialize(actual, rom);
            ClassicActionMotionTests.AssertRam(expected, actual, $"B9C4 case {i}");
            int ground = actual[0x5FB] & 3;
            grounds.Add(ground);
            if (ground == 2)
            {
                Assert.Equal(2, actual[0x5FB]);
                Assert.Equal(0, actual[0x494] & 15);
            }
        }
        Assert.Contains(2, grounds);
        Assert.True(grounds.Count > 1);
        output.WriteLine($"{cases}/{cases} complete calls accepted; zero rejected; grounds: {string.Join(",", grounds.Order())}. All non-stack RAM and scratch match ROM.");
    }
}
