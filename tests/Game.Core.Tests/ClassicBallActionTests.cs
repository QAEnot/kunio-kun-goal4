using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicBallActionTests(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData((ushort)0xC2E4)]
    [InlineData((ushort)0x8C47)]
    [InlineData((ushort)0xA00C)]
    [InlineData((ushort)0xAB52)]
    [InlineData((ushort)0xAB0B)]
    public void ActionSetupAndSoundInitializationMatchRom(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        for (int i = 0; i < 12000; i++)
        {
            byte[] ram = new byte[0x800]; random.NextBytes(ram);
            byte x = (byte)(i % 13), a = (byte)(0x20 + i % 3);
            if (i % 3 == 0) ram[0x466] = (byte)(1 | (i & 0x80));
            ram[0x130 + x] = (byte)(i % 4);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            var result = runner.Call(entry, expected, new CpuRegisters(a, x, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            ClassicActionMotionTests.RunCore(entry, actual, x, a, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"ball action setup ${entry:X4}, case {i}");
        }
        output.WriteLine($"${entry:X4}: 12000 complete ROM calls match RAM, sound IDs restricted to 20..22.");
    }
}
