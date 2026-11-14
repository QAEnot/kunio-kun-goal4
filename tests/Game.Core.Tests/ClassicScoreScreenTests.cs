using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Score screen: pad router far $0F = 04:B8AB and movement handlers far $0E = 02:B08B against the ROM on generated RAM.</summary>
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

    [SkippableFact]
    public void ScoreScreenMotionMatchesRomInBank02()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { InstructionLimit = 20000 };
        var random = new Random(0xB08B);
        var movements = new int[0x0F];
        int rejected = 0, ended = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            int x = i % 2;
            int movement = i % 0x0F;
            ram[0x459 + x] = (byte)(movement | (random.Next(2) << 7));
            ram[0x58] = (byte)(random.Next(3) == 0 ? 3 : 0);
            ram[0x94 + x] = 0; ram[0x87 + x] = (byte)random.Next(4); ram[0x46C + x] = 0;
            ram[0x327 + x] = (byte)random.Next(3); ram[0x360 + x] = 0;
            if (random.Next(2) == 0) { ram[0x399 + x] = 0; ram[0x386 + x] = (byte)random.Next(8); }
            if (random.Next(4) == 0) ram[0x3F6 + x] = ram[0x3E8 + x] = ram[0x412 + x] = ram[0x404 + x] = 0;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            try { ClassicScoreScreenMotion.Run(actual, x, prg); }
            catch (NotSupportedException e) when (e.Message.Contains("stack page")) { rejected++; continue; }
            SubroutineResult result = runner.Call(0xB08B, expected, new CpuRegisters(0, (byte)x, 0), 0, 4, 5);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicActionMotionTests.AssertRam(expected, actual, $"02:B08B movement {movement:X2} case {i}");
            movements[movement]++;
            if ((expected[0x459 + x] & 0x7F) != movement) ended++;
        }
        output.WriteLine($"02:B08B (far $0E): {Cases - rejected} ROM calls match ({rejected} rejected: stack page); {ended} changed the movement.");
        Assert.True(rejected < Cases / 20 && ended > Cases / 20);
    }

    [SkippableFact]
    public void ScoreScreenStepMatchesRomInBank06()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { InstructionLimit = 40000 };
        var random = new Random(0xBE42);
        int rejected = 0, fades = 0, rng = 0;
        var reasons = new SortedDictionary<string, int>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x59] = (byte)(random.Next(2) == 0 ? 5 : 8);
            ram[0xF4] = (byte)random.Next(0x10);
            ram[0x58] = 0;
            for (int x = 0; x < 2; x++)
            {
                ram[0x459 + x] = (byte)(random.Next(0x0F) | (random.Next(2) << 7));
                ram[0x94 + x] = 0; ram[0x87 + x] = (byte)random.Next(4); ram[0x46C + x] = 0;
                ram[0x327 + x] = (byte)random.Next(3); ram[0x360 + x] = 0;
                ram[0x568 + x] = (byte)random.Next(13);
                ram[0x479 + x] |= 0x80;   // no pending action: far $0F chooses one
            }
            if (random.Next(2) == 0) ram[0x300] &= 0xF8;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            try { ClassicScoreScreenMotion.Step(actual, prg); }
            catch (NotSupportedException e) when (e.Message.Contains("stack page") || e.Message.Contains("02:B09D"))
            {
                rejected++;
                string key = e.Message.Length > 40 ? e.Message.Substring(0, 40) : e.Message;
                reasons[key] = reasons.GetValueOrDefault(key) + 1;
                continue;
            }
            SubroutineResult result = runner.Call(0xBE42, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicActionMotionTests.AssertRam(expected, actual, $"06:BE42 case {i}");
            if (ram[0x5B2] >= 0x80 && expected[0x5B2] == 0x40) fades++;
            if (expected[0x45] != ram[0x45] || expected[0x46] != ram[0x46]) rng++;
        }
        output.WriteLine($"06:BE42: {Cases - rejected} ROM calls match ({rejected} rejected: stack page or a movement outside 02:B09D); {fades} started the fade-out, {rng} advanced the RNG.");
        output.WriteLine("Rejected: " + string.Join("; ", reasons.Select(p => $"{p.Key} x{p.Value}")));
        Assert.True(rejected < Cases / 20 && fades > 100 && rng > 100);
    }

    [SkippableFact]
    public void ScoreScreenSetupMatchesRomInBank02()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xB429);
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            if (random.Next(2) == 0) ram[0x52C] &= 0xF0;
            if (random.Next(2) == 0) ram[0x52D] &= 0xF0;
            if (random.Next(3) == 0) ram[0x58] = 3;
            if (random.Next(3) == 0) ram[0x59] = 4;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xB429, expected, new CpuRegisters(0, 0, 0), 0, 4, 5);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicScoreScreenMotion.Prepare(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"02:B429 case {i}");
        }
        output.WriteLine($"02:B429 (far $10): {Cases} ROM calls match.");
    }
}
