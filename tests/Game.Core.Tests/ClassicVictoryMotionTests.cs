using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>End-of-match scene far $2D = 02:B53D and far $2E = 02:B6CE against the ROM on generated RAM.</summary>
public class ClassicVictoryMotionTests(ITestOutputHelper output)
{
    private const int Cases = 24000;

    [SkippableFact]
    public void VictoryPrepareMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xB53D);
        var teams = new SortedSet<int>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            for (int p = 0; p < 12; p++) ram[0x532 + p] = (byte)random.Next(6);
            if (random.Next(4) == 0) ram[0x52C + random.Next(2)] &= 0xF0;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xB53D, expected, new CpuRegisters(0, 0, 0), 0, 4, 5);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicVictoryMotion.Prepare(actual, prg);
            teams.Add(expected[0x1C]);
            ClassicActionMotionTests.AssertRam(expected, actual, $"02:B53D case {i}");
        }
        output.WriteLine($"02:B53D (far $2D): {Cases} ROM calls match; team types {teams.Count}.");
        Assert.Equal(16, teams.Count);
    }

    [SkippableFact]
    public void VictoryStepMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xB6CE);
        var movements = new int[0x2B];
        int ended = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x58] = (byte)(random.Next(3) == 0 ? 3 : 0);
            ram[0xF4] = (byte)random.Next(0x10);
            int[] chosen = new int[2];
            for (int k = 0; k < 2; k++)
            {
                int x = 1 + 2 * k;
                int movement = k == 0 ? i % 0x2B : random.Next(0x2B);
                chosen[k] = movement;
                ram[0x459 + x] = (byte)(movement | (random.Next(2) << 7));
                ram[0x94 + x] = 0; ram[0x87 + x] = (byte)random.Next(4); ram[0x46C + x] = 0;
                ram[0x327 + x] = (byte)random.Next(3); ram[0x360 + x] = 0;
                if (random.Next(2) == 0) { ram[0x399 + x] = 0; ram[0x386 + x] = (byte)random.Next(8); }
            }
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xB6CE, expected, new CpuRegisters(0, 0, 0), 0, 4, 5);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicVictoryMotion.Step(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"02:B6CE movements {chosen[0]:X2}/{chosen[1]:X2} case {i}");
            movements[chosen[0]]++;
            if ((expected[0x45A] & 0x7F) != chosen[0]) ended++;
        }
        output.WriteLine($"02:B6CE (far $2E): {Cases} ROM calls match; {ended} changed object 1's movement.");
        Assert.True(ended > Cases / 50);
    }
}
