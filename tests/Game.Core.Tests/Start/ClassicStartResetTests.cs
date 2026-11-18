using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicStartResetTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void CompleteResetMatchesRomAcrossEveryModeAndBoundedRain()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { InstructionLimit = 2048 };
        var random = new Random(0xBB47);
        const int cases = 24576;
        int regenerated = 0, preserved = 0;
        for (int i = 0; i < cases; i++)
        {
            var expected = new byte[0x800];
            random.NextBytes(expected);
            expected[0x57] = (byte)(i & 255);
            // Pair each mode with rain values 0..4;
            // high wind nibble remains independent of the rain table index.
            expected[0x494] = (byte)((random.Next(4) << 4) | ((i / 256) % 5));
            expected[0x52D] = (byte)random.Next(256);
            if (i < 256) expected[0x45] = expected[0x46] = 0;
            var initial = (byte[])expected.Clone();
            var actual = (byte[])expected.Clone();
            var result = runner.Call(0xBB47, expected, new CpuRegisters(
                (byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256),
                (byte)(random.Next(256) | Cpu6502.FlagI | Cpu6502.FlagU)), 0, 10, 11);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicStartReset.Initialize(actual, rom);
            ClassicActionMotionTests.AssertRam(expected, actual, $"BB47 case {i}");
            foreach (int address in new[] { 0x5F1, 0x52E, 0x52F, 0x559, 0x52A, 0x52B })
                Assert.Equal(0, actual[address]);
            int mode = initial[0x57] & 0xF0;
            if (mode == 0 || mode >= 0x80) regenerated++;
            else
            {
                preserved++;
                foreach (int address in new[] { 0x529, 0x494, 0x495, 0x5FB, 0x1C, 0x1D, 0x2C, 0x2D })
                    Assert.Equal(initial[address], actual[address]);
                Assert.Equal(NesRandom.Advance((ushort)(initial[0x45] | initial[0x46] << 8)),
                    (ushort)(actual[0x45] | actual[0x46] << 8));
            }
            // Exercise the repeated menu reset without reconstructing its schedule.
            if (i < 1280)
            {
                result = runner.Call(0xBB47, expected, new CpuRegisters(0, 0, 0), 0, 10, 11);
                Assert.False(result.UnknownRead);
                ClassicStartReset.Initialize(actual, rom);
                ClassicActionMotionTests.AssertRam(expected, actual, $"BB47 repeated case {i}");
            }
        }
        Assert.Equal(cases * 9 / 16, regenerated);
        Assert.Equal(cases * 7 / 16, preserved);
        output.WriteLine($"{cases + 1280}/{cases + 1280} calls accepted, zero rejected; {regenerated} initial calls regenerate environment, {preserved} preserve it, 1280 repeated calls. All non-stack RAM and scratch match ROM.");
    }
}
