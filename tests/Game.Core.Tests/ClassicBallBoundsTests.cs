using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>06:B8C5 (ball against field edge, goal frame and goal) and 06:BA31 (goal) against the ROM.</summary>
public class ClassicBallBoundsTests(ITestOutputHelper output)
{
    private const int Cases = 24000;

    [SkippableTheory]
    [InlineData((ushort)0xB8C5)]
    [InlineData((ushort)0xBA31)]
    public void MatchesRomOnGeneratedBallStates(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        var outcomes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int rejected = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = BallState(random, i);
            byte x = (byte)(i % 8 == 0 ? random.Next(13) : 12);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(0, x, 0), 0, 12, 13);
            if (result.UnknownRead)
            {
                Assert.Throws<NotSupportedException>(() => ClassicActionMotionTests.RunCore(entry, actual, x, 0, prg));
                rejected++;
                continue;
            }

            try { ClassicActionMotionTests.RunCore(entry, actual, x, 0, prg); }
            catch (NotSupportedException e) when (e.Message.Contains("stack page")) { rejected++; continue; }
            ClassicActionMotionTests.AssertRam(expected, actual, $"${entry:X4} case {i}");
            Count(outcomes, Classify(ram, expected, x));
        }

        foreach (var (name, n) in outcomes) output.WriteLine($"{name}: {n}");
        output.WriteLine($"${entry:X4}: {Cases - rejected} complete ROM calls match; {rejected} generated states rejected.");
        Assert.True(rejected < Cases / 50, $"{rejected} rejected states.");
        Assert.True(outcomes.GetValueOrDefault("goal") > Cases / 100, "Too few goals exercised.");
        if (entry == 0xB8C5)
        {
            Assert.True(outcomes.Keys.Count(k => k.StartsWith("bounce", StringComparison.Ordinal)) > 0, "No bounce exercised.");
            Assert.True(outcomes.GetValueOrDefault("goal flag") > 0, "Goal flag $05F5 never written.");
        }
    }

    [SkippableFact]
    public void WeatherContactMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xB2A4);
        int contacts = 0, rejected = 0, movement = 0, electric = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            byte x = (byte)(i % 20 == 0 ? (i % 40 == 0 ? 16 : 32) : random.Next(13));
            const int weather = 13;
            // Weather object close to X so that hitboxes can overlap.
            foreach (int field in new[] { 0x314, 0x34D, 0x386 })
            {
                int hiField = field + 0x13;
                int v = (ram[field + x] | ram[hiField + x] << 8) + random.Next(-24, 24);
                ram[field + weather] = (byte)v; ram[hiField + weather] = (byte)(v >> 8);
            }
            ram[0x466] = (byte)(random.Next(8) | (random.Next(2) << 7));
            if (i % 3 != 0) { ram[0xD9 + x] |= 1; ram[0xD9 + weather] |= 1; }
            if (i % 2 == 0) ram[0x5C] &= 0xF3;
            ram[0x46C + weather] = (byte)random.Next(4);
            ram[0x94 + weather] = (byte)random.Next(4);
            ram[0x46C + x] = (byte)random.Next(4);
            ram[0x94 + x] = (byte)random.Next(4);
            if (i % 2 == 0) ram[0x459 + x] = (byte)random.Next(0x30);
            if (x == 12 && i % 2 == 0) ram[0x465] = (byte)random.Next(0x16);

            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xB2A4, expected, new CpuRegisters(0, x, 0), 0, 12, 13);
            if (result.UnknownRead)
            {
                Assert.Throws<NotSupportedException>(() => ClassicBallCollision.TouchWeather(actual, x, prg));
                rejected++;
                continue;
            }

            bool touched;
            try { touched = ClassicBallCollision.TouchWeather(actual, x, prg); }
            catch (NotSupportedException e) when (e.Message.Contains("stack page")) { rejected++; continue; }
            ClassicActionMotionTests.AssertRam(expected, actual, $"06:B2A4 X={x} case {i}");
            Assert.Equal(x, result.Registers.X);
            Assert.Equal((result.Registers.P & 1) != 0, touched);
            if (touched) contacts++;
            if (expected[0x459 + x] != ram[0x459 + x]) movement++;
            if (expected[0x525] != ram[0x525]) electric++;
        }

        output.WriteLine($"06:B2A4: {Cases - rejected} complete ROM calls match (carry and X too); {contacts} contacts, {movement} set movement, {electric} started the electric timer; {rejected} rejected.");
        Assert.True(contacts > Cases / 100, $"Only {contacts} contacts.");
        Assert.True(rejected < Cases / 50, $"{rejected} rejected states.");
    }

    private static byte[] BallState(Random random, int i)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        const int x = 12;
        int px = (i % 4) switch
        {
            0 => 0x70 + random.Next(-24, 24),
            1 => 0x390 + random.Next(-24, 24),
            2 => random.Next(0, 0x400),
            _ => random.Next(0x10000),
        };
        int py = (i % 3) switch { 0 => random.Next(0x90, 0x100), 1 => random.Next(0x60, 0x110), _ => random.Next(0x10000) };
        int pz = i % 5 == 0 ? random.Next(0x10000) : random.Next(0, 0x50);
        ram[0x314 + x] = (byte)px; ram[0x327 + x] = (byte)(px >> 8);
        ram[0x34D + x] = (byte)py; ram[0x360 + x] = (byte)(py >> 8);
        ram[0x386 + x] = (byte)pz; ram[0x399 + x] = (byte)(pz >> 8);
        if (i % 10 != 0) ram[0x58] = 0;                      // match screen: B7BA computes bounds
        if (i % 3 != 0) ram[0x5C] &= 0xB3;                  // bit 6 and bits 2/3 clear
        if (i % 4 != 0) ram[0x492] &= 0x3F;
        ram[0x50E] = (byte)((i % 9) switch { 0 => 0, 1 => 0xFF, 2 => 1, 3 => 2, 4 => 4, 5 => 0x84, 6 => 0x80, 7 => 3, _ => random.Next(256) });
        if (i % 2 == 0) ram[0x4C9] = 0;
        if (i % 3 == 0) ram[0x4F0] = 0;
        ram[0x523] = (byte)(i % 4 == 0 ? random.Next(256) : i % 4 == 1 ? 0 : random.Next(3));
        if (i % 2 == 0) ram[0x3AD] = (byte)((ram[0x3AD] & 0xF0) | 0x0C);
        if (i % 3 == 0) ram[0xED] = (byte)(i % 2 == 0 ? 0 : 2);
        if (i % 4 == 0) ram[0x57] &= 0xDF;
        if (i % 5 == 0) ram[0x466] = (byte)(random.Next(2) == 0 ? 0x01 : 0x81);
        if (i % 7 == 0) ram[0x2E + x] = (byte)random.Next(0x13);
        return ram;
    }

    private static string Classify(byte[] before, byte[] after, int x)
    {
        if (after[0x52E] != before[0x52E] || after[0x52F] != before[0x52F]) return "goal";
        if (after[0x5F5] != before[0x5F5]) return "goal flag";
        if (after[0x3F6 + x] != before[0x3F6 + x] || after[0x412 + x] != before[0x412 + x] || after[0x42E + x] != before[0x42E + x])
            return "bounce/deflect";
        if (after[0x50E] != before[0x50E]) return "transparent flag";
        return "other";
    }

    private static void Count(IDictionary<string, int> map, string key) => map[key] = map.TryGetValue(key, out int n) ? n + 1 : 1;
}
