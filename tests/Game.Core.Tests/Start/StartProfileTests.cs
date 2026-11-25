using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.2: what the first match step ($58 = 0, $59 = 0 at 07:C478) inherits from power-on and the menus, on the four
/// E3.4 routes, with Core (whose presentation leaves run in the ROM, <see cref="MainLoopOracle.OracleHost"/>; this
/// equals the Mesen captures, see <see cref="StartCaptureTests"/>). Every non-stack byte outside the NMI domain is
/// classified:
/// <list type="bullet">
/// <item>power-on RAM: 35 zero-page bytes no code writes before the match keep their power-on values
/// (<see cref="PowerOnInherited"/>); the match does not read them in 300 steps;</item>
/// <item>RNG: the bytes that change with the RNG state after power-on (07:FE0B; $45/$46 seeded from power-on RAM);</item>
/// <item>presentation: bytes only the presentation leaves write (headless host vs ROM-run leaves); 300 match steps
/// from both boundaries give the same RAM outside the NMI domain and those bytes;</item>
/// <item>ROM-derived: everything else (constant for a route).</item>
/// </list>
/// </summary>
public class StartProfileTests(ITestOutputHelper output)
{
    public static IEnumerable<object[]> Scenarios() => StartRoutes.Load().Keys.Select(k => new object[] { k });

    private static bool Classified(int a) => !MainLoopOracle.IsInterruptDomain(a) && a is not (>= 0x100 and < 0x200);

    /// <summary>Power-on with <paramref name="power"/>, optionally the RNG state replaced right after power-on, then the
    /// route to the first match step.</summary>
    internal static byte[] Boundary(ClassicPrgRom prg, byte[] power, string scenario, ushort? seed, bool presentation, out int steps)
    {
        byte[] ram = (byte[])power.Clone();
        ClassicPowerOn.Run(ram, prg);
        if (seed is ushort s) { ram[0x45] = (byte)s; ram[0x46] = (byte)(s >> 8); }
        var route = StartRoutes.For(scenario);
        var oracle = new MainLoopOracle.OracleHost(0, 0);
        var headless = new ClassicHeadlessHost();
        steps = 0;
        while (!(ram[0x58] == 0 && ram[0x59] == 0))
        {
            (byte p1, byte p2) = route.Next(ram);
            if (presentation) { oracle.Pad1 = p1; oracle.Pad2 = p2; ClassicMatchStep.Run(ram, prg, oracle); }
            else { headless.Pads[0] = p1; headless.Pads[1] = p2; ClassicMatchStep.Run(ram, prg, headless); }
            if (++steps > 20000) throw new InvalidOperationException("route did not reach the match");
        }
        return ram;
    }

    /// <summary>The zero-page bytes no code writes between power-on and the first match step (07:EF0A clears only part
    /// of the zero page): they keep the power-on RAM. Found by this test; listed in NOTES.md.</summary>
    internal static readonly int[] PowerOnInherited =
    {
        0x0F, 0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x23, 0x37, 0x38, 0x39, 0x3C, 0x3D, 0x3E, 0x3F,
        0x40, 0x41, 0x42, 0x49, 0x4A, 0x4B, 0x50, 0x54, 0xF9, 0xFA, 0xFB, 0xFC, 0xFD, 0xFE, 0xFF,
    };

    /// <summary>With the RNG state fixed after power-on, random power-on images change exactly
    /// <see cref="PowerOnInherited"/> at the boundary (each keeps its power-on value), and 300 match steps from those
    /// boundaries agree on every other classified byte.</summary>
    [SkippableTheory]
    [MemberData(nameof(Scenarios))]
    public void PowerOnRamReachesOnlyUntouchedZeroPage(string scenario)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var random = new Random(0xE32);
        byte[] zeros = new byte[0x800];
        byte[] first = Boundary(prg, zeros, scenario, 0x6D25, true, out int firstSteps);
        var inherited = PowerOnInherited.ToHashSet();
        var seen = new SortedSet<int>();
        for (int i = 0; i < 6; i++)
        {
            byte[] power = new byte[0x800];
            random.NextBytes(power);
            byte[] ram = Boundary(prg, power, scenario, 0x6D25, true, out int steps);
            Assert.Equal(firstSteps, steps);
            var diff = Enumerable.Range(0, 0x800).Where(a => Classified(a) && ram[a] != first[a]).ToList();
            seen.UnionWith(diff);
            Assert.True(diff.All(inherited.Contains), $"{scenario}: power-on image {i} changes " + string.Join(" ", diff.Where(a => !inherited.Contains(a)).Select(a => $"${a:X4}")));
            Assert.All(PowerOnInherited, a => Assert.Equal(power[a], ram[a]));
            // the match from both boundaries
            byte[] a0 = (byte[])first.Clone(), a1 = (byte[])ram.Clone();
            var host = new ClassicHeadlessHost();
            for (int step = 0; step < 300; step++)
            {
                ClassicMatchStep.Run(a0, prg, host);
                ClassicMatchStep.Run(a1, prg, host);
                var d = Enumerable.Range(0, 0x800).Where(a => Classified(a) && !inherited.Contains(a) && a0[a] != a1[a]).ToList();
                Assert.True(d.Count == 0, $"{scenario} image {i} match step {step}: " + string.Join(" ", d.Select(a => $"${a:X4}")));
            }
        }
        output.WriteLine($"{scenario}: 6 random power-on images (RNG $6D25 after power-on): boundary differs only in {seen.Count} untouched zero-page bytes, " +
            "which keep their power-on values; 300 match steps agree on every other classified byte.");
    }

    [SkippableTheory]
    [MemberData(nameof(Scenarios))]
    public void RngDependentBytes(string scenario)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var random = new Random(0xE33);
        byte[] power = new byte[0x800];
        random.NextBytes(power);
        byte[] baseline = Boundary(prg, power, scenario, 0x2525, true, out int steps);
        var varying = new SortedSet<int>();
        for (int i = 0; i < 12; i++)
        {
            ushort seed = (ushort)(random.Next(0x10000) | 0x2525);                  // FDFF..FE04: both bytes | $25
            byte[] ram = Boundary(prg, power, scenario, seed, true, out int s);
            Assert.Equal(steps, s);
            foreach (int a in Enumerable.Range(0, 0x800).Where(a => Classified(a) && ram[a] != baseline[a])) varying.Add(a);
        }
        output.WriteLine($"{scenario}: {steps} steps; bytes that follow the RNG state ({varying.Count}): " + string.Join(" ", varying.Select(a => $"${a:X4}")));
        Assert.Contains(0x45, varying);
    }

    [SkippableTheory]
    [MemberData(nameof(Scenarios))]
    public void PresentationBytesDoNotReachTheMatch(string scenario)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] power = new byte[0x800];
        new Random(0xE34).NextBytes(power);
        byte[] full = Boundary(prg, power, scenario, null, true, out _);
        byte[] headless = Boundary(prg, power, scenario, null, false, out _);
        var presentation = Enumerable.Range(0, 0x800).Where(a => Classified(a) && full[a] != headless[a]).ToHashSet();
        // Continue both into the match with the headless host and neutral pads: the gameplay must not see the difference.
        var host = new ClassicHeadlessHost();
        int steps = 0;
        for (; steps < 300; steps++)
        {
            ClassicMatchStep.Run(full, prg, host);
            ClassicMatchStep.Run(headless, prg, host);
            var diff = Enumerable.Range(0, 0x800).Where(a => Classified(a) && !presentation.Contains(a) && full[a] != headless[a]).ToList();
            Assert.True(diff.Count == 0, $"{scenario} match step {steps}: " + string.Join(" ", diff.Select(a => $"${a:X4}")));
        }
        output.WriteLine($"{scenario}: presentation-only boundary bytes ({presentation.Count}): " + string.Join(" ", presentation.OrderBy(a => a).Select(a => $"${a:X4}")) +
            $"; {steps} match steps from both boundaries agree on every other classified byte.");
    }
}
