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
    [SkippableFact]
    public void SecondHalfSetupMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xBB84);
        var grounds = new SortedSet<int>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x5FB] = (byte)(random.Next(6) << 4 | random.Next(3));
            ram[0x5D] = (byte)(1 + random.Next(4));
            if (random.Next(3) == 0) ram[0x559] = 0;
            if (random.Next(3) == 0) ram[0x57] &= 0x0F;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xBB84, expected, new CpuRegisters(0, 0, 0), 0, 10, 11);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicSecondHalfSetup.Run(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"05:BB84 case {i}");
            grounds.Add(expected[0x5FB]);
        }
        output.WriteLine($"05:BB84: {Cases} ROM calls match; {grounds.Count} field states after the call.");
        Assert.True(grounds.Count >= 10);
    }
    [SkippableFact]
    public void TeamStatsMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xBC12);
        int modified = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            for (int s = 0; s < 12; s++) ram[0x532 + s] = (byte)random.Next(12);
            if (random.Next(2) == 0) ram[0x52C] &= 0xF0;
            if (random.Next(2) == 0) ram[0x530 + random.Next(2)] &= 0x03;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xC344, expected, new CpuRegisters(0x1F, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicTeamStats.Run(actual, prg);
            actual[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x1F * 2));
            actual[0x4E] = 6;
            ClassicActionMotionTests.AssertRam(expected, actual, $"far $1F case {i}");
            if (ram[0x57] >= 0x80 && (ram[0x52C] & 0x0F) == 0) modified++;
        }
        output.WriteLine($"far $1F (01:BC12): {Cases} ROM calls match; {modified} with condition modifiers.");
        Assert.True(modified > Cases / 8);
    }
}
