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
            ram[0x530] = (byte)(random.Next(4) == 0 ? random.Next(256) : random.Next(3));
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
    /// <summary>
    /// far $12 (half-time menu, sub-screen 4/$84) through 07:C344 with the PPU model: entry with
    /// the screen load, fade-in wait, cursor moves, B and Select. A and Start are not pressed:
    /// selecting runs the fade-out to the end (07:D062 waits for NMI frames), which the event
    /// recordings cover instead.
    /// </summary>
    [SkippableFact]
    public void HalfTimeMenuMatchesRomWithoutSelection()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true };
        var random = new Random(0x8FF9);
        int entries = 0, moves = 0, skipped = 0;
        const int cases = 3000;
        for (int i = 0; i < cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            bool entry = random.Next(4) == 0;
            ram[0x59] = entry ? (byte)0x04 : (byte)0x84;
            if (entry) ram[0x57] &= 0xBF;
            ram[0x5C9] = (byte)random.Next(2);
            ram[0x5CC] = (byte)random.Next(2);
            ram[0x5CA] = (byte)(random.Next(5) == 0 ? 0xFF : random.Next(7));
            ram[0xF4] = (byte)random.Next(0x10);
            ram[0x08] &= 0xEF;
            ram[0x08 + ram[0x5CC]] &= 0x7F;
            for (int x = 1; x < 4; x += 2)
            {
                ram[0x459 + x] = (byte)(random.Next(10) | (random.Next(2) << 7));
                ram[0x94 + x] = 0; ram[0x87 + x] = (byte)random.Next(4); ram[0x46C + x] = 0;
            }
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xC344, expected, new CpuRegisters(0x12, 0, 0), 0, 12, 13);
            if (result.UnknownRead)
            {
                // 07:D073 reads the PPU for some random fade states (as in ClassicFadeTests); entry steps must not.
                Assert.True(!entry && ram[0x5C9] == 0, $"case {i}: unknown read {runner.LastUnknownSources}");
                skipped++;
                continue;
            }
            actual[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x12 * 2));
            actual[0x4E] = 6;
            Assert.True(ClassicHalfTimeMenu.Handles(actual));
            ClassicHalfTimeMenu.Step(actual, prg);
            actual[0x4E] = 6;                                                   // wrapper bank restore after the call
            ClassicActionMotionTests.AssertRam(expected, actual, $"far $12 case {i} ($59={ram[0x59]:X2} $05C9={ram[0x5C9]})");
            if (entry) entries++;
            if (expected[0x5CA] != ram[0x5CA]) moves++;
        }
        output.WriteLine($"far $12 (05:8FF9): {cases - skipped} ROM calls match; {entries} entries, {moves} cursor changes, {skipped} skipped (fade reads the PPU).");
        Assert.True(entries > cases / 8 && moves > cases / 20 && skipped < cases / 10);
    }
}
