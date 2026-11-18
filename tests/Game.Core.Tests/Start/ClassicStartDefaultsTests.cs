using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicStartDefaultsTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void DefaultsMatchRomUpToMenuSelectionForEveryMode()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { StopAt = 0x86F5, InstructionLimit = 512 };
        var random = new Random(0x86B3);
        for (int mode = 0; mode < 256; mode++)
        {
            byte[] initial = State(random, mode);
            byte[] expected = (byte[])initial.Clone(), actual = (byte[])initial.Clone();
            SubroutineResult result = runner.Call(0x86B3, expected, Registers(random), 0, 10, 11);
            Assert.True(runner.LastStopped, $"mode {mode:X2}: did not reach 05:86F5");
            Assert.False(result.UnknownRead, $"mode {mode:X2}: {runner.LastUnknownSources}");
            ClassicStartDefaults.Initialize(actual);
            EqualRam(expected, actual, $"05:86B3..86F4 mode {mode:X2}");
            Assert.Equal(initial[0x58], actual[0x58]);
            Assert.Equal(initial[0x59], actual[0x59]);
        }
        output.WriteLine("256/256 mode bytes match ROM through 86F4; screen bytes preserved, no rejected cases.");
    }

    [SkippableFact]
    public void MenuSelectionMatchesCompleteRomContinuationForEveryMode()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { InstructionLimit = 512 };
        var random = new Random(0x86F5);
        var selections = new HashSet<(byte Screen, byte SubScreen)>();
        for (int mode = 0; mode < 256; mode++)
        {
            byte[] expected = State(random, mode), actual = (byte[])expected.Clone();
            SubroutineResult result = runner.Call(0x86F5, expected, Registers(random), 0, 10, 11);
            Assert.False(result.UnknownRead, $"mode {mode:X2}: {runner.LastUnknownSources}");
            ClassicStartDefaults.SelectInitialMenu(actual, rom);
            EqualRam(expected, actual, $"05:86F5..8711 mode {mode:X2}");
            selections.Add((actual[0x58], actual[0x59]));
        }
        output.WriteLine($"256/256 mode bytes match the complete menu continuation; {selections.Count} distinct screen/sub-screen pairs, no rejected cases.");
    }

    [SkippableFact]
    public void DefaultsAndMenuSelectionMatchCompleteRomCallsOnRandomRam()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { InstructionLimit = 512 };
        var random = new Random(0x8711);
        const int cases = 24000;
        for (int i = 0; i < cases; i++)
        {
            byte[] expected = State(random, i & 0xFF), actual = (byte[])expected.Clone();
            SubroutineResult result = runner.Call(0x86B3, expected, Registers(random), 0, 10, 11);
            Assert.False(result.UnknownRead, $"case {i}: {runner.LastUnknownSources}");
            ClassicStartDefaults.Initialize(actual);
            ClassicStartDefaults.SelectInitialMenu(actual, rom);
            EqualRam(expected, actual, $"complete 05:86B3 case {i}");
        }
        output.WriteLine($"{cases} complete original 05:86B3 calls match on randomized RAM/registers/flags and all 256 mode values; zero rejected cases.");
    }

    private static byte[] State(Random random, int mode)
    {
        var ram = new byte[ClassicMatch.StateSize];
        random.NextBytes(ram);
        ram[0x57] = (byte)mode;
        return ram;
    }

    private static CpuRegisters Registers(Random random) => new(
        (byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256),
        (byte)(random.Next(256) | Cpu6502.FlagI | Cpu6502.FlagU));

    private static void EqualRam(byte[] expected, byte[] actual, string where)
    {
        // No JSR occurs inside this routine: only the oracle's synthetic caller
        // writes stack bytes $01FC/$01FD (entry S=$FD). Compare every other byte,
        // including scratch, surface data and the rest of the stack page.
        if (expected.AsSpan(0, 0x1FC).SequenceEqual(actual.AsSpan(0, 0x1FC)) &&
            expected.AsSpan(0x1FE).SequenceEqual(actual.AsSpan(0x1FE))) return;
        for (int address = 0; address < ClassicMatch.StateSize; address++)
        {
            if (address is 0x1FC or 0x1FD) continue;
            Assert.True(expected[address] == actual[address],
                $"{where}: RAM ${address:X4}, ROM={expected[address]:X2}, Core={actual[address]:X2}");
        }
    }
}
