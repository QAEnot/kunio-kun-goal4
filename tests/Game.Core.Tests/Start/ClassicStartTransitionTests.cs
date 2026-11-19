using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicStartTransitionTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void CompleteConfirmationTransitionMatchesOriginal()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0x929B);
        const int cases = 12000;
        for (int i = 0; i < cases; i++)
        {
            var expected = new byte[0x800];
            random.NextBytes(expected);
            expected[0x57] = (byte)i;
            expected[0x5D] = (byte)(1 + random.Next(4));
            expected[0x559] = 0;
            expected[0x5FB] = (byte)((random.Next(6) << 4) | random.Next(3));
            expected[0x530] = (byte)random.Next(3);
            expected[0x531] = (byte)random.Next(3);
            for (int x = 0; x < 12; x++) expected[0x532 + x] = (byte)(x >> 1);
            var actual = (byte[])expected.Clone();
            var result = runner.Call(0x929B, expected, new CpuRegisters(0, 0, 0), 0, 10, 11);
            Assert.False(result.UnknownRead, $"{i}: {runner.LastUnknownSources}");
            ClassicStartTransition.Run(actual, rom);
            ClassicActionMotionTests.AssertRam(expected, actual, $"929B case {i}");
            Assert.Equal(0, actual[0x58]);
            Assert.Equal(0, actual[0x59]);
        }
        output.WriteLine($"{cases}/{cases} complete calls accepted, zero rejected; all non-stack RAM compared, all mode bytes, first half and 1..4 humans.");
    }
}
