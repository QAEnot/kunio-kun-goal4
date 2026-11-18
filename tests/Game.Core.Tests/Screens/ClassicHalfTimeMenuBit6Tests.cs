using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicHalfTimeMenuBit6Tests
{
    private readonly ITestOutputHelper output;
    public ClassicHalfTimeMenuBit6Tests(ITestOutputHelper output) => this.output = output;

    /// <summary>
    /// Entry of the half-time menu with $57 bit 6: the original stops at 05:930D waiting for the NMI to
    /// take the $0693 buffer. The ROM runs until that wait; Core runs 80DF and <c>TeamTitle</c> (everything
    /// before the wait) and the two RAM images must match.
    /// </summary>
    [SkippableFact]
    public void TeamTitleMatchesRomUpToTheNmiWait()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true, StopAt = 0x930D };
        var random = new Random(0x92CD);
        int compared = 0;
        for (int i = 0; i < 1000; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x58] = 2; ram[0x59] = 4; ram[0x57] |= 0x40;
            ram[0x5CC] = (byte)random.Next(2);
            ram[0x52C + ram[0x5CC]] = (byte)random.Next(0x10);
            ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
            ram[0x4C] &= 0xFB;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            runner.Call(0xC344, expected, new CpuRegisters(0x12, 0, 0), 0, 12, 13);
            Assert.True(runner.LastStopped, $"case {i}: the ROM did not reach 930D");
            actual[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x12 * 2));
            actual[0x4E] = 6;
            actual[0xF7] = 0x80;                                                // C35D: still inside the far call (restored at C363)
            actual[0x0C] = prg.ReadByte(ClassicRomAddress.Source(5, 0x805A + 8));  // 8055's EC8F dispatch
            actual[0x0D] = prg.ReadByte(ClassicRomAddress.Source(5, 0x805B + 8));
            ClassicHalfTimeMenu.Enter(actual, prg);
            ClassicHalfTimeMenu.TeamTitle(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"bit-6 entry case {i}");
            compared++;
        }
        output.WriteLine($"05:8FF9 with $57 bit 6: {compared} ROM runs up to the 930D NMI wait match.");
    }
}
