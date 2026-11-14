using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicCrowdSetupTests(ITestOutputHelper output)
{
    private const int Cases = 1500;

    /// <summary>
    /// far $05 = 01:B8A1 through the far-call wrapper 07:C344, run on the ROM with the PPU
    /// register model (screen streams read back from CHR) and an NMI at the ECA9 wait loop.
    /// Covers the four score-screen backgrounds $10..$13, the $0630 crowd tables, the
    /// $59 = 7 name path and the ground variants.
    /// </summary>
    [SkippableFact]
    public void CrowdSetupMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true };
        var random = new Random(0xB8A1);
        byte[] codes = { 0x00, 0x01, 0x02, 0x80, 0x81, 0x82, 0x83 };
        var screens = new SortedSet<int>();
        int nmis = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x630] = random.Next(4) == 0 ? (byte)random.Next(256) : codes[random.Next(codes.Length)];
            ram[0x5FB] = (byte)(random.Next(6) << 4 | random.Next(3));
            ram[0x52E] = (byte)(random.Next(2) == 0 ? random.Next(10) : random.Next(1, 10) << 4 | random.Next(10));
            ram[0x52F] = (byte)(random.Next(2) == 0 ? random.Next(10) : random.Next(1, 10) << 4 | random.Next(10));
            if (random.Next(4) == 0) ram[0x59] = 7;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xC344, expected, new CpuRegisters(0x05, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"case {i}: unknown read {runner.LastUnknownSources}");
            nmis += runner.LastNmiCount;
            ClassicCrowdSetup.Run(actual, prg);
            actual[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x05 * 2));       // far-call wrapper
            actual[0x4E] = 6;
            screens.Add(0x10 + (ram[0x630] & 3));
            ClassicActionMotionTests.AssertRam(expected, actual, $"far $05 case {i}");
        }
        output.WriteLine($"far $05: {Cases} ROM calls match; screens {string.Join(" ", screens.Select(s => s.ToString("X2")))}, {nmis} NMIs.");
        Assert.Equal(4, screens.Count);
        Assert.Equal(Cases * 2, nmis);
    }
}
