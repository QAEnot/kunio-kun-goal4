using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.h: helpers of menu sub-screen 2 against the ROM, each as its own complete call with source bank 05 at
/// $8000 (r6 = 10, r7 = 11). RAM compared except the stack page ($0130..$013C included).
/// </summary>
public class Menu2HelpersTests(ITestOutputHelper output)
{
    private const int Cases = 2000;

    private static ClassicPrgRom Prg() => new(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);

    private SortedSet<string> Compare(string name, ushort entry, Func<Random, byte[]> image, Func<byte[], string> core,
        ushort? stopAt = null, bool ppu = false)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { StopAt = stopAt, Ppu = ppu, NmiAt = ppu ? new HashSet<ushort> { 0xECBF } : null };
        var random = new Random(entry);
        var paths = new SortedSet<string>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = image(random);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            if (ppu) runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(0, 0, 0), 0, 10, 11);
            if (stopAt is not null) Assert.True(runner.LastStopped, $"{name} case {i}: did not reach {stopAt:X4}");
            Assert.False(result.UnknownRead, $"{name} case {i}: unknown read {runner.LastUnknownSources}");
            paths.Add(core(actual));
            ClassicActionMotionTests.AssertRam(expected, actual, $"{name} case {i}");
        }
        output.WriteLine($"05:{entry:X4} {name}: {Cases} ROM calls match; paths {string.Join(", ", paths)}.");
        return paths;
    }

    private static byte[] Random(Random random)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        return ram;
    }

    /// <summary>87DC through 871A's call at 8724, stopped at 8727. $05C9 is 0 or 1 (871A's table 05:872D has two
    /// states).</summary>
    [SkippableFact]
    public void TablesMatchRom()
    {
        var prg = Prg();
        var paths = Compare("87DC", 0x8724, r => { var m = Random(r); m[0x5C9] = (byte)r.Next(2); return m; },
            m => { int s = m[0x5C9]; ClassicMenu2Helpers.Tables(m, prg); return $"state {s}"; }, stopAt: 0x8727);
        Assert.Equal(new[] { "state 0", "state 1" }, paths.ToArray());
    }

    /// <summary>8731 on random RAM with the PPU model (8953 writes $2006/$2007, ECA9 waits for the NMI at ECBF).
    /// Constraints: $58 = 2, $59 = $82 (80DF ran before; 07:EFAD depends on the sub-screen); the sound driver idle (Request 0: the previous screen's sound state is not part of this leaf),
    /// VRAM queues flushed ($0693/$06B6/$06D9 = $FF, the NMI took them before), $053E..$0549 as B913 or the
    /// defaults leave them (2-bit count | 05:B989 code) in about half of the cases, no marks (count 0) in a tenth, random in the rest.</summary>
    [SkippableFact]
    public void SetupMatchesRom()
    {
        var prg = Prg();
        var paths = Compare("8731", 0x8731, r =>
        {
            var m = Random(r);
            ClassicSoundDriver.Request(m, prg, 0);
            m[0x58] = 2; m[0x59] = 0x82;                                        // 871A runs 80DF first ($59 |= $80)
            m[0x693] = m[0x6B6] = m[0x6D9] = 0xFF;
            if (r.Next(10) == 0) for (int x = 0; x < 0x0C; x++) m[0x53E + x] &= 0xFC;
            else if (r.Next(2) == 0)
                for (int x = 0; x < 0x0C; x++)
                {
                    int v = r.Next(4);
                    m[0x53E + x] = (byte)(v | prg.ReadByte(ClassicRomAddress.Source(5, (ushort)(0xB989 + v))));
                }
            return m;
        }, m =>
        {
            int marks = 0;
            for (int x = 0; x < 0x0C; x++) if ((m[0x53E + x] & 3) != 0) marks++;
            using (ClassicNmi.Enter(prg, null, true)) ClassicMenu2Helpers.Setup(m, prg);
            return marks == 0 ? "no marks" : marks == 0x0C ? "all marks" : "some marks";
        }, ppu: true);
        Assert.Equal(new[] { "all marks", "no marks", "some marks" }, paths.ToArray());
    }
}
