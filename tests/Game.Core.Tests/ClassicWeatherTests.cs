using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Weather: wind/tornado pull (far $15 = 04:B316) against the ROM on generated RAM.</summary>
public class ClassicWeatherTests(ITestOutputHelper output)
{
    private const int Cases = 24000;

    [SkippableFact]
    public void WindMatchesRomInBank04()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xB316);
        int pulled = 0, wind = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            if (i % 4 == 0) ram[0x5FD] = (byte)random.Next(8);
            if (i % 2 == 0)
            {
                ram[0x466] = 0x03;
                for (int x = 0; x < 13; x++)
                {
                    // Objects near the tornado (object 13) so that distances fall below $80.
                    ram[0x327 + x] = ram[0x327 + 13];
                    ram[0x360 + x] = ram[0x360 + 13];
                    if (random.Next(4) == 0) ram[0x314 + x] = ram[0x314 + 13];
                    if (random.Next(4) == 0) ram[0x34D + x] = ram[0x34D + 13];
                }
            }

            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xB316, expected, new CpuRegisters(0, 0, 0), 0, 8, 9);
            Assert.False(result.UnknownRead);
            ClassicWind.Update(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"04:B316 case {i}");
            if ((expected[0x5FF] | expected[0x600] | expected[0x601] | expected[0x602]) != 0) wind++;
            for (int x = 0; x < 13; x++)
                if (expected[0x3F6 + x] != ram[0x3F6 + x] || expected[0x412 + x] != ram[0x412 + x] ||
                    expected[0x3E8 + x] != ram[0x3E8 + x] || expected[0x404 + x] != ram[0x404 + x]) { pulled++; break; }
        }

        output.WriteLine($"04:B316 (far $15): {Cases} ROM calls match; {wind} with non-zero wind, {pulled} with tornado pull on at least one object.");
        Assert.True(wind > Cases / 2);
        Assert.True(pulled > Cases / 10);
    }

    [SkippableFact]
    public void LightningAndTornadoMatchRomInBank01()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xB9C0);
        var outcomes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int rejected = 0;
        byte[] effects = { 0x00, 0x01, 0x03, 0x81, 0x83, 0x02, 0x04, 0x06, 0x80, 0x82, 0x86 };
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            byte effect = effects[i % effects.Length];
            ram[0x466] = effect;
            if (i % 3 != 0) ram[0x13F] = (byte)(i % 6 == 1 ? 0x13 : i % 6 == 2 ? 0xFE : random.Next(0x20));
            if (i % 2 == 0) ram[0x5E4] = (byte)random.Next(8);
            ram[0x5F4] = (byte)random.Next(8);
            ram[0x5AC] = (byte)random.Next(8); ram[0x5AD] = (byte)random.Next(8);
            for (int k = 0; k < 4; k++) ram[0x5AE + k] = (byte)random.Next(0x10);
            if (i % 2 == 0)
            {
                // Tornado near the camera window and inside the field.
                ram[0x327 + 13] = (byte)random.Next(4);
                ram[0xED] = (byte)(ram[0x327 + 13] - random.Next(2));
                ram[0x360 + 13] = (byte)random.Next(2);
                ram[0xEF] = 0;
            }

            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xB9C0, expected, new CpuRegisters(0, 0, 0), 0, 2, 3);
            if (result.UnknownRead)
            {
                Assert.ThrowsAny<Exception>(() => ClassicStorm.Update(actual, prg));
                rejected++;
                continue;
            }

            ClassicStorm.Update(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"01:B9C0 effect ${effect:X2} case {i}");
            for (int a = 0x13D; a <= 0x13F; a++)
                Assert.True(expected[a] == actual[a], $"01:B9C0 case {i}: stack-page byte ${a:X4} ROM={expected[a]:X2} Core={actual[a]:X2}");
            string key = $"effect ${effect:X2} -> ${expected[0x466]:X2}";
            outcomes[key] = outcomes.TryGetValue(key, out int n) ? n + 1 : 1;
        }

        foreach (var (name, n) in outcomes) output.WriteLine($"{name}: {n}");
        output.WriteLine($"01:B9C0 (far $1E): {Cases - rejected} ROM calls match (including $013D..$013F); {rejected} rejected.");
        Assert.True(rejected < Cases / 50, $"{rejected} rejected states.");
        Assert.Contains(outcomes.Keys, k => k == "effect $01 -> $00");
        Assert.Contains(outcomes.Keys, k => k == "effect $03 -> $00");
        Assert.Contains(outcomes.Keys, k => k == "effect $03 -> $03");
    }
}
