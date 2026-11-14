using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Screen fade 07:D073/D047/D04F and the next-screen choice 07:C91A against the ROM on generated RAM.</summary>
public class ClassicFadeTests(ITestOutputHelper output)
{
    private const int Cases = 24000;

    [SkippableFact]
    public void FadeMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xD073);
        int finished = 0, rebuilt = 0, rejected = 0, executed = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ushort entry = (i % 8) switch { 0 => 0xD047, 1 => 0xD04F, _ => 0xD073 };
            if (random.Next(4) != 0) ram[0x5B2] &= 0x7F;
            ram[0x5B3] = (byte)random.Next(1, 4);
            ram[0x5B5] = (byte)random.Next(4);
            ram[0x5B6] = (byte)random.Next(6);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            try
            {
                if (entry == 0xD047) ClassicFade.StartOut(actual);
                else if (entry == 0xD04F) ClassicFade.StartIn(actual);
                else ClassicFade.Step(actual, prg);
            }
            catch (NotSupportedException) { rejected++; continue; }
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            ClassicActionMotionTests.AssertRam(expected, actual, $"07:{entry:X4} case {i}");
            executed++;
            if (entry == 0xD073 && ram[0x5B2] < 0x80 && expected[0x5B2] >= 0x80) finished++;
            if (entry == 0xD073 && ram[0x5B2] < 0x80 && ram[0x5B5] == 0) rebuilt++;
        }
        output.WriteLine($"07:D073/D047/D04F: {executed} ROM calls match ({rejected} rejected states); {finished} fades finished, {rebuilt} palette rebuilds.");
        Assert.True(executed > Cases * 3 / 4 && finished > 500 && rebuilt > 1000);
    }

    [SkippableFact]
    public void NextSubScreenMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xC91A);
        byte[] subScreens = { 3, 3, 3, 3, 5, 8, 0x0A, 0x0A, 0x0C, 1, 2 };
        var outcomes = new SortedDictionary<string, int>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x59] = subScreens[i % subScreens.Length];
            if (random.Next(2) == 0) ram[0x559] = 0;
            if (random.Next(2) == 0) ram[0x52F] = ram[0x52E];
            if (random.Next(2) == 0) ram[0x54A] = (byte)random.Next(5);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xC91A, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            ClassicMatchFlow.NextSubScreen(actual);
            ClassicActionMotionTests.AssertRam(expected, actual, $"07:C91A case {i}");
            string key = $"{ram[0x59]:X}->{expected[0x59]:X}" + (expected[0x58] != ram[0x58] ? $"/screen{expected[0x58]}" : "");
            outcomes[key] = outcomes.GetValueOrDefault(key) + 1;
        }
        output.WriteLine($"07:C91A: {Cases} ROM calls match; outcomes {string.Join(" ", outcomes.Select(p => $"{p.Key}x{p.Value}"))}.");
        Assert.True(outcomes.Count >= 10);
    }

    [SkippableFact]
    public void ScoreGapAndFieldMapMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xCA58);
        var codes = new SortedSet<int>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x52E] = (byte)(random.Next(3) << 4 | random.Next(10));
            ram[0x52F] = (byte)(random.Next(3) << 4 | random.Next(10));
            ram[0x5E5] = (byte)random.Next(8);
            ushort entry = i % 2 == 0 ? (ushort)0xCA58 : (ushort)0xE7D9;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            if (entry == 0xCA58) { ClassicMatchFlow.ScoreGap(actual); codes.Add(expected[0x630]); }
            else ClassicMatchFlow.FieldMap(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"07:{entry:X4} case {i}");
        }
        output.WriteLine($"07:CA58/E7D9: {Cases} ROM calls match; $0630 codes {string.Join(" ", codes.Select(c => c.ToString("X2")))}.");
        Assert.Equal(6, codes.Count);
    }
    [SkippableFact]
    public void KickoffSetupMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xC326);
        int series = 0, early = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x5D] = (byte)(1 + random.Next(4));
            ram[0x55B] = (byte)random.Next(4);
            ram[0x52A] = (byte)random.Next(2);
            ram[0x52B] = (byte)random.Next(2);
            for (int p = 0; p < 12; p++) ram[0x532 + p] = (byte)random.Next(6);
            if (random.Next(2) == 0) ram[0x57] |= 0x20;
            if (random.Next(2) == 0) ram[0x5CC] = (byte)random.Next(0x10);
            if (random.Next(3) == 0) ram[0x52F] = ram[0x52E];
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xC326, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            ClassicKickoffSetup.Run(actual, prg);
            if ((ram[0x57] & 0x20) != 0) { series++; if (expected[0x59] == 9) early++; }
            ClassicActionMotionTests.AssertRam(expected, actual, $"07:C326 case {i}");
        }
        output.WriteLine($"07:C326: {Cases} ROM calls match; bit-5 series {series}, early result {early}.");
        Assert.True(series > Cases / 3 && early > 100);
    }
}
