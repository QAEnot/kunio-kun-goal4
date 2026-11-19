using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicStartMenuTailTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void CompleteDisplayMatchesOriginalIncludingAnimationScratch()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0x90A9);
        const int cases = 12000;
        for (int i = 0; i < cases; i++)
        {
            var expected = new byte[0x800];
            random.NextBytes(expected);
            expected[0x58] = expected[0x59] = 0;
            expected[0x2C] = 0xEE; expected[0x2D] = 0x90;
            expected[0x5CA] = (byte)random.Next(7);
            expected[0xF4] = (byte)random.Next(16);
            for (int x = 1; x < 4; x += 2)
            {
                expected[0x459 + x] = (byte)(random.Next(10) | (random.Next(2) << 7));
                expected[0x94 + x] = expected[0x46C + x] = 0;
                expected[0x87 + x] = (byte)random.Next(4);
            }
            var actual = (byte[])expected.Clone();
            var result = runner.Call(0x90A9, expected, new CpuRegisters(0, 0, 0), 0, 10, 11);
            Assert.False(result.UnknownRead, $"{i}: {runner.LastUnknownSources}");
            ClassicStartMenuTail.Run(actual, rom);
            ClassicActionMotionTests.AssertRam(expected, actual, $"90A9 case {i}");
        }
        output.WriteLine($"{cases}/{cases} complete calls accepted, zero rejected; cursor, figure animations, sprite order, visibility, far-wrapper and scratch writes compared.");
    }
}
