using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.4: the menu routes of research/mesen/start_scenarios.lua from power-on to the first match step. In the ROM
/// oracle and Core (every step compared, <see cref="MainLoopOracle"/>), and against the private Mesen captures
/// research/traces/start/&lt;scenario&gt;.start.txt (power-on RAM recorded by the capture; skipped when absent).
/// </summary>
public class StartCaptureTests(ITestOutputHelper output)
{
    public static IEnumerable<object[]> Scenarios() => StartRoutes.Load().Keys.Select(k => new object[] { k });

    /// <summary>Each route from random power-on RAM reaches the match in the ROM and in Core, step by step equal.</summary>
    [SkippableTheory]
    [MemberData(nameof(Scenarios))]
    public void RouteMatchesRom(string scenario)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        for (int seed = 0; seed < 3; seed++)
        {
            var route = StartRoutes.For(scenario);
            byte[] power = new byte[0x800];
            new Random(scenario.GetHashCode() ^ seed).NextBytes(power);
            var r = MainLoopOracle.Run(prg, power, (ram, _) => route.Next(ram), ram => ram[0x58] == 0 && ram[0x59] == 0, 6000, $"{scenario} seed {seed}");
            output.WriteLine($"{scenario} seed {seed}: {r.Steps} steps, {r.Frames} frames; route done {route.Done}; screens {string.Join(" ", r.Screens)}; " + Options(r.Ram));
            Assert.True(r.Ram[0x58] == 0 && r.Ram[0x59] == 0, "the match was not reached");
        }
    }

    internal static string CapturePath(string scenario) => Path.Combine(LocalAssets.TracesDirectory, "start", scenario + ".start.txt");

    internal static (CaptureStart Start, byte[] PowerOn, int Steps) LoadCapture(string scenario)
    {
        string path = CapturePath(scenario);
        var start = CaptureStart.Load(path);
        return (start, Convert.FromHexString(start.Extra["poweron_ram"]), int.Parse(start.Extra["steps"]));
    }

    /// <summary>Core alone (<see cref="ClassicHeadlessHost"/>, as a production builder would run) from the capture's
    /// power-on RAM with the scenario's route, to the first match step: same step count as the Mesen capture and the
    /// same RAM outside the NMI domain, except bytes written by the presentation leaves the headless host skips. With
    /// those leaves run by the ROM on Core's RAM (<see cref="MainLoopOracle.OracleHost"/>) the RAM equals the capture.</summary>
    [SkippableTheory]
    [MemberData(nameof(Scenarios))]
    public void NativeRouteMatchesCapture(string scenario)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        Skip.IfNot(File.Exists(CapturePath(scenario)), $"No private capture {CapturePath(scenario)}.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var (start, power, steps) = LoadCapture(scenario);
        byte[] ram = NativeRoute(prg, power, scenario, out int coreSteps);
        // The same route with the presentation leaves run by the ROM on Core's RAM: must equal the capture exactly.
        byte[] full = (byte[])power.Clone();
        ClassicPowerOn.Run(full, prg);
        var route = StartRoutes.For(scenario);
        var host = new MainLoopOracle.OracleHost(0, 0);
        while (!(full[0x58] == 0 && full[0x59] == 0))
        {
            (host.Pad1, host.Pad2) = route.Next(full);
            ClassicMatchStep.Run(full, prg, host);
        }
        var fullDiff = Enumerable.Range(0, 0x800).Where(a => !MainLoopOracle.IsInterruptDomain(a) && full[a] != start.Ram[a]).ToList();
        var diff = Enumerable.Range(0, 0x800).Where(a => !MainLoopOracle.IsInterruptDomain(a) && ram[a] != start.Ram[a]).ToList();
        output.WriteLine($"{scenario}: capture {steps} steps frame {start.Frame}, Core {coreSteps} steps; with ROM presentation {fullDiff.Count} differing bytes; " +
            $"headless {diff.Count}: " + string.Join(" ", diff.Select(a => $"${a:X4}={start.Ram[a]:X2}/{ram[a]:X2}")) +
            $"; presentation leaves ({host.Calls} calls) wrote {host.Written.Count} bytes");
        Assert.Equal(steps, coreSteps);
        Assert.Empty(fullDiff);
        Assert.Empty(diff.Where(a => !host.Written.Contains(a)));
    }

    internal static byte[] NativeRoute(ClassicPrgRom prg, byte[] power, string scenario, out int steps) =>
        NativeRoute(prg, power, scenario, out steps, out _);

    internal static byte[] NativeRoute(ClassicPrgRom prg, byte[] power, string scenario, out int steps, out byte[] lastStep)
    {
        lastStep = Array.Empty<byte>();
        byte[] ram = (byte[])power.Clone();
        ClassicPowerOn.Run(ram, prg);
        var route = StartRoutes.For(scenario);
        var host = new ClassicHeadlessHost();
        steps = 0;
        while (!(ram[0x58] == 0 && ram[0x59] == 0) && steps < 20000)
        {
            (host.Pads[0], host.Pads[1]) = route.Next(ram);
            lastStep = (byte[])ram.Clone();
            ClassicMatchStep.Run(ram, prg, host);
            steps++;
        }
        return ram;
    }

    /// <summary>The ROM oracle (and Core with it, step by step) from the capture's power-on RAM and route, compared with
    /// the Mesen capture: the bytes that differ come from where the NMIs fall (Mesen: real vblank time; oracle: at the
    /// waits).</summary>
    [SkippableTheory]
    [MemberData(nameof(Scenarios))]
    public void OracleRouteMatchesCapture(string scenario)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        Skip.IfNot(File.Exists(CapturePath(scenario)), $"No private capture {CapturePath(scenario)}.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var (start, power, steps) = LoadCapture(scenario);
        var route = StartRoutes.For(scenario);
        var r = MainLoopOracle.Run(prg, power, (ram, _) => route.Next(ram), ram => ram[0x58] == 0 && ram[0x59] == 0, 20000, scenario);
        var diff = Enumerable.Range(0, 0x800).Where(a => !MainLoopOracle.IsInterruptDomain(a) && r.Ram[a] != start.Ram[a]).ToList();
        output.WriteLine($"{scenario}: capture {steps} steps, oracle {r.Steps}; differing non-NMI bytes {diff.Count}: " +
            string.Join(" ", diff.Select(a => $"${a:X4}={start.Ram[a]:X2}/{r.Ram[a]:X2}")));
        Assert.Equal(steps, r.Steps);
        Assert.Empty(diff);
    }

    /// <summary>The card's acceptance (E3.4 → E3.3.f): <see cref="ClassicMatch.NewMatch"/> with the options of each
    /// capture equals the capture outside the NMI domain, except the bytes the presentation leaves wrote along the
    /// route (E3.3.e.2: not read by the match), same RAM as Core's ROM-presentation run otherwise.</summary>
    [SkippableTheory]
    [MemberData(nameof(Scenarios))]
    public void NewMatchMatchesCapturedStarts(string scenario)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        Skip.IfNot(File.Exists(CapturePath(scenario)), $"No private capture {CapturePath(scenario)}.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var (start, power, _) = LoadCapture(scenario);
        var options = OptionsFor(prg, power, start.Ram, scenario == "rain");
        var ram = ClassicMatch.NewMatch(prg, options).Ram.ToArray();
        byte[] full = StartProfileTests.Boundary(prg, power, scenario, null, true, out _);
        byte[] headless = StartProfileTests.Boundary(prg, power, scenario, null, false, out _);
        var presentation = Enumerable.Range(0, 0x800).Where(a => full[a] != headless[a]).ToHashSet();
        var diff = Enumerable.Range(0, 0x800).Where(a => !MainLoopOracle.IsInterruptDomain(a) && !presentation.Contains(a) && ram[a] != start.Ram[a]).ToList();
        output.WriteLine($"{scenario}: options teams {options.Team0}/{options.Team1} mode ${options.Mode:X2} players {options.HumanCount} RNG ${options.Seed:X4}" +
            $"{(options.Environment is null ? "" : " with environment")}; {presentation.Count} presentation bytes excluded; differing {diff.Count}");
        Assert.True(diff.Count == 0, string.Join(" ", diff.Select(a => $"${a:X4}={start.Ram[a]:X2}/{ram[a]:X2}")));
    }

    /// <summary>The options a capture selected, read from its boundary RAM; the RNG state is the one after power-on from
    /// the capture's power-on RAM; the environment (rows of the options menu) only where the route set it.</summary>
    internal static ClassicMatchOptions OptionsFor(ClassicPrgRom prg, byte[] power, byte[] ram, bool environment)
    {
        byte[] boot = (byte[])power.Clone();
        ClassicPowerOn.Run(boot, prg);
        var env = environment
            ? new ClassicMatchEnvironment(ram[0x529] & 3, ram[0x5FB] & 3, ram[0x5FB] & 0xF0, ram[0x494] & 0x0F, ram[0x494] >> 4,
                ram[0x495] & 3, (ram[0x495] >> 2) & 3, (ram[0x495] >> 4) & 3)
            : null;
        return new ClassicMatchOptions(ram[0x52C] & 0x0F, ram[0x52D] & 0x0F, (byte)(ram[0x57] & 0xF7), ram[0x5D],
            (ushort)(boot[0x45] | boot[0x46] << 8), env);
    }

    internal static string Options(byte[] ram) =>
        $"at {ram[0x58]:X2}/{ram[0x59]:X2} state {ram[0x5C9]} cursors {ram[0x5CA]:X2}/{ram[0x5CB]:X2}; teams {ram[0x52C]:X2}/{ram[0x52D]:X2} mode $57={ram[0x57]:X2} humans $5D={ram[0x5D]} $054A={ram[0x54A]:X2} rain/wind $0494={ram[0x494]:X2} $0495={ram[0x495]:X2} ground $05FB={ram[0x5FB]:X2} region $0529={ram[0x529]} RNG {ram[0x45]:X2}{ram[0x46]:X2}";
}
