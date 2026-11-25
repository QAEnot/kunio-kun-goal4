using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.a: 07:FD8F..FE0D and 07:C3D4..C477 against the ROM. The ROM runs with the PPU register model; its NMIs
/// come at the ECA9 wait loop (branch to itself) and at D187's waits D191/D1A2 (<see cref="SubroutineRunner.NmiAt"/>).
/// <para>
/// Entry FDB1 instead of FD8F: the eight vblank waits FDA4..FDAF only read $2002 (no RAM effect, X ends at 0), and the
/// PPU model returns 0 for $2002, so they would never end. The harness enters with S = $01 so its return-address
/// pushes land on $0101/$0100 and S is $FF as after FD9F TXS; both sides start from that image ($0100/$0101 = $FF).
/// P = $24 (I set as after FD8F SEI, D clear, V clear as after BIT $2002 with sprite-0 hit clear).
/// The skipped FD91..FD9D also store the $2000/$2001 shadows: the ROM side gets $4C = $08, $4D = $06 before the call.
/// </para>
/// </summary>
public class PowerOnTests(ITestOutputHelper output)
{
    private const int Cases = 2000;
    private static readonly HashSet<ushort> D187Waits = new() { 0xD191, 0xD1A2 };

    [SkippableFact]
    public void ResetMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = Runner(0xC3D4);
        var random = new Random(0xFD8F);
        var paths = new SortedSet<string>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = PowerOnImage(random, i);
            paths.Add(SeedPath(ram));
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            expected[0x4C] = 0x08; expected[0x4D] = 0x06;                       // FD91..FD9D (skipped by the FDB1 entry)
            SubroutineResult result = runner.Call(0xFDB1, expected, new CpuRegisters(0, 0, 0, 0x24, 0x01), 0, 12, 13);
            Assert.True(runner.LastStopped, $"case {i}: did not reach C3D4");
            Assert.False(result.UnknownRead, $"case {i}: unknown read {runner.LastUnknownSources}");
            Assert.Equal(1, runner.LastNmiCount);
            ClassicPowerOn.Reset(actual, prg);
            AssertAll(expected, actual, $"reset case {i}", 0x800);
        }
        output.WriteLine($"FD8F..FE0D: {Cases} ROM calls match, all 2 KiB including the stack; seed paths {string.Join(", ", paths)}.");
        Assert.Equal(new[] { "power-on byte", "stack residue", "wrap to $0100" }, paths.ToArray());
    }

    [SkippableFact]
    public void RuntimeSetupMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = Runner(0xC478);
        var random = new Random(0xC3D4);
        int nmis = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);                                              // C3D4 is reached only from FE0D; any RAM
            ram[0x100] = ram[0x101] = 0xFF;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xC3D4, expected, new CpuRegisters(0, 0, 0, 0x24, 0x01), 0, 12, 13);
            Assert.True(runner.LastStopped, $"case {i}: did not reach C478");
            Assert.False(result.UnknownRead, $"case {i}: unknown read {runner.LastUnknownSources}");
            nmis += runner.LastNmiCount;
            using (ClassicNmi.Enter(prg, null, true)) ClassicPowerOn.RuntimeSetup(actual, prg);
            AssertAll(expected, actual, $"setup case {i} NMIs={runner.LastNmiCount}", 0x180);
        }
        output.WriteLine($"C3D4..C477: {Cases} ROM calls match (stack residue above $017F not compared), {nmis} NMIs.");
        Assert.Equal(Cases * 3, nmis);                                         // ECA9, D191, D1A2
    }

    [SkippableFact]
    public void PowerOnToMainLoopMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = Runner(0xC478);
        var random = new Random(0x2525);
        var seeds = new HashSet<int>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = PowerOnImage(random, i);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            expected[0x4C] = 0x08; expected[0x4D] = 0x06;                       // FD91..FD9D (skipped by the FDB1 entry)
            SubroutineResult result = runner.Call(0xFDB1, expected, new CpuRegisters(0, 0, 0, 0x24, 0x01), 0, 12, 13);
            Assert.True(runner.LastStopped, $"case {i}: did not reach C478");
            Assert.False(result.UnknownRead, $"case {i}: unknown read {runner.LastUnknownSources}");
            Assert.Equal(4, runner.LastNmiCount);
            using (ClassicNmi.Enter(prg, null, true)) ClassicPowerOn.Run(actual, prg);
            AssertAll(expected, actual, $"power-on case {i}", 0x180);
            seeds.Add(actual[0x45] | actual[0x46] << 8);
        }
        output.WriteLine($"FD8F..C477: {Cases} ROM runs match; {seeds.Count} distinct seeds.");
    }

    // The Mesen AllZeros power-on (E3.3.e) gives the seed $2525: every byte the scan can pick is 0 | $25.
    [SkippableFact]
    public void ZeroPowerOnGivesSeed2525()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] ram = new byte[0x800];
        using (ClassicNmi.Enter(prg, null, true)) ClassicPowerOn.Run(ram, prg);
        Assert.Equal(0x25, ram[0x45]);
        Assert.Equal(0x25, ram[0x46]);
        Assert.Equal(1, ram[0x58]);
        Assert.Equal(0, ram[0x59]);
    }

    private static SubroutineRunner Runner(ushort stop) =>
        new(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true, NmiAt = D187Waits, StopAt = stop, InstructionLimit = 2_000_000 };

    /// <summary>A power-on image: random, or zero with a few random bytes (how real RAM tends to look), and $0102
    /// steered so the seed scan starts in all three regions.</summary>
    private static byte[] PowerOnImage(Random random, int i)
    {
        byte[] ram = new byte[0x800];
        if (i % 3 == 0) random.NextBytes(ram);
        else for (int k = random.Next(0, 40); k > 0; k--) ram[random.Next(0x800)] = (byte)random.Next(256);
        ram[0x102] = (i % 4) switch
        {
            0 => (byte)random.Next(256),
            1 => (byte)random.Next(0xF6, 0x100),                                // starts inside the residue
            2 => 0xFF,                                                          // INY wraps to $0100
            _ => (byte)random.Next(0, 0xF6),
        };
        ram[0x100] = ram[0x101] = 0xFF;                                         // the harness's return address
        return ram;
    }

    /// <summary>Where the first seed byte's scan stops (the residue is $01F7..$01FF after the reset's calls).</summary>
    private static string SeedPath(byte[] image)
    {
        byte[] ram = (byte[])image.Clone();
        for (int a = 0x1F7; a <= 0x1FF; a++) ram[a] = 1;                        // residue bytes are all non-zero
        int y = (image[0x102] + 1) & 0xFF;
        if (y == 0) return "wrap to $0100";
        while (y < 0xFF && ram[0x100 + y] == 0) y++;
        return y >= 0xF7 ? "stack residue" : "power-on byte";
    }

    private static void AssertAll(byte[] expected, byte[] actual, string context, int stackFrom)
    {
        for (int i = 0; i < 0x800; i++)
        {
            if (i >= stackFrom && i < 0x200) continue;
            if (expected[i] != actual[i]) Assert.Fail($"{context}: RAM ${i:X4}, ROM={expected[i]:X2}, Core={actual[i]:X2}");
        }
    }
}
