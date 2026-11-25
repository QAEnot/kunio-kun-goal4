using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E4.8: the paused tail of the play step, 07:CB5F (code check, score tiles CB07, blank tiles C654), against the ROM:
/// generated RAM images with the league bit, the code position, pad 1's presses (often the expected one), the
/// <c>$0300</c> parity and the scores varied. Sound $38 at the end of the code goes through 07:C2E4 on both sides.
/// </summary>
public class ClassicPauseTests(ITestOutputHelper output)
{
    private const int Cases = 4000;

    [SkippableFact]
    public void PauseMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        byte[] code = LocalAssets.Rom!.Prg.AsSpan(0x1C000 + 0xCBC7 - 0xC000, 15).ToArray();
        var random = new Random(0xCB5F);
        var outcomes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x6FD] = (byte)random.Next(i % 7 == 0 ? 16 : 15);
            if (i % 7 == 0) ram[0x6FD] = 0x0F;
            if (i % 2 == 0) ram[0x57] |= 0x80;
            int y = ram[0x6FD];
            if (i % 3 != 0 && y < 15) ram[0x08] = code[y];
            else if (i % 5 == 0) ram[0x08] = 0;
            if (i % 4 == 0) ram[0x52E] &= 0x0F;
            if (i % 4 == 1) ram[0x52F] &= 0x0F;
            ram[0x7E5] &= 0x7F;                                                 // sound driver idle flag as in play
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xCB5F, expected, new CpuRegisters(0, 0, 0), 6, 12, 13);
            Assert.False(result.UnknownRead, $"case {i}: unknown read");
            ClassicMatchStep.Pause(actual, prg, new ClassicHeadlessHost());
            ClassicActionMotionTests.AssertRam(expected, actual, $"CB5F case {i}");
            string key = ram[0x57] < 0x80 ? "not league"
                : y == 15 ? "code complete"
                : expected[0x6FD] == 15 ? "code entered (sound $38)"
                : expected[0x6FD] > y ? "code advanced"
                : expected[0x6FD] == 0 && y != 0 ? "code reset" : "code unchanged";
            key += (ram[0x300] & 1) == 0 || (ram[0x57] >= 0x80 && y == 15) ? "" : ", tiles blank";
            outcomes[key] = outcomes.GetValueOrDefault(key) + 1;
        }
        output.WriteLine($"{Cases} ROM calls of 07:CB5F match: " + string.Join("; ", outcomes.Select(kv => $"{kv.Key} {kv.Value}")));
    }

    /// <summary>07:C87B (the kickoff delay of the wait-for-kickoff step) against the ROM.</summary>
    [SkippableFact]
    public void KickoffDelayMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xC87B);
        var outcomes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            if (i % 3 == 0) ram[0x492] &= 0x3F;
            if (i % 4 == 0) ram[0x5E2] = (byte)(0x7C + random.Next(6));
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xC87B, expected, new CpuRegisters(0, 0, 0), 6, 12, 13);
            Assert.False(result.UnknownRead, $"case {i}: unknown read");
            ClassicMatchStep.KickoffDelay(actual);
            ClassicActionMotionTests.AssertRam(expected, actual, $"C87B case {i}");
            string key = (ram[0x5C] & 0x20) == 0 ? "flag clear" : (expected[0x5C] & 0x20) == 0 ? "flag ended" : "counting";
            outcomes[key] = outcomes.GetValueOrDefault(key) + 1;
        }
        output.WriteLine($"{Cases} ROM calls of 07:C87B match: " + string.Join("; ", outcomes.Select(kv => $"{kv.Key} {kv.Value}")));
    }
}
