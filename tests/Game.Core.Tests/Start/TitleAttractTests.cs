using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.e: the attract demo. 02:ABFE through far $18 and 07:C4DB as complete ROM calls (2000 each), and the main
/// loop from power-on with neutral pads (title idle → demo match → back to the title) and with Start during the demo,
/// every step compared with the ROM by <see cref="MainLoopOracle"/>.
/// </summary>
public class TitleAttractTests(ITestOutputHelper output)
{
    private const int Cases = 2000;

    /// <summary>ABFE (title sub 4) through far $18. Random RAM; constraints as the title tests: $58 = 1, $4F = $80,
    /// $4C bit 7, queues flushed, sound driver idle.</summary>
    [SkippableFact]
    public void SetupMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, InstructionLimit = 3_000_000 };
        var random = new Random(0xABFE);
        var teams = new SortedSet<int>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x58] = 1; ram[0x59] = 4;
            ram[0x4F] = 0x80; ram[0x4C] |= 0x80;
            ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
            ClassicSoundDriver.Request(ram, prg, 0);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result = runner.Call(0xC344, expected, new CpuRegisters(0x18, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"ABFE case {i}: unknown read {runner.LastUnknownSources}");
            actual[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x18 * 2));
            actual[0x4E] = 6;
            using (ClassicNmi.Enter(prg, null, true)) ClassicTitleSetup.Step(actual, prg);
            actual[0x4E] = 6;
            actual[0xF7] = ram[0xF7];
            ClassicActionMotionTests.AssertRam(expected, actual, $"ABFE case {i}");
            teams.Add(expected[0x52D]);
        }
        output.WriteLine($"02:ABFE: {Cases} ROM calls match; team 1 values {teams.Count}.");
        Assert.Equal(8, teams.Count);                                            // (RNG & $0F) | $81: bit 0 always set
    }

    /// <summary>C4DB as a complete call stopped at its RTS C505 (reached on both paths; the exit pops the return
    /// address first, so the stack page differs and is not compared). Images: the RAM before the demo match's steps of
    /// the neutral power-on run (ROM side of <see cref="MainLoopOracle"/>), with a random pad byte (Start/Select in a
    /// third) and in a third the timer near expiry. NMIs at D068 (the fade-out of the exit).</summary>
    [SkippableFact]
    public void GateMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var snapshots = new List<byte[]>();
        MainLoopOracle.Run(prg, new Random(0xABFE), _ => 0, ram =>
        {
            if (ram[0x58] == 0 && ram[0x58B] >= 0x80 && snapshots.Count < 400) snapshots.Add((byte[])ram.Clone());
            return snapshots.Count >= 400;
        }, 4000, "gate images");
        Assert.True(snapshots.Count >= 100, "too few demo steps");
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiAt = new HashSet<ushort> { 0xD068 }, StopAt = 0xC505, InstructionLimit = 3_000_000 };
        var random = new Random(0xC4DB);
        var paths = new SortedSet<string>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = (byte[])snapshots[random.Next(snapshots.Count)].Clone();
            ram[0x08] = (byte)(random.Next(3) == 0 ? random.Next(256) | (0x10 << random.Next(2)) : random.Next(256) & 0xCF);
            if (random.Next(3) == 0) { ram[0x589] = (byte)random.Next(3); ram[0x58A] = (byte)random.Next(3); }
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result = runner.Call(0xC4DB, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.True(runner.LastStopped, $"C4DB case {i}: did not reach C505");
            Assert.False(result.UnknownRead, $"C4DB case {i}: unknown read {runner.LastUnknownSources}");
            bool left;
            using (ClassicNmi.Enter(prg, null, true)) left = ClassicTitleAttract.Gate(actual, prg);
            for (int a = 0; a < 0x800; a++)
                if (!MainLoopOracle.IsInterruptDomain(a) && actual[a] != expected[a])
                    Assert.Fail($"C4DB case {i}: RAM ${a:X4} ROM={expected[a]:X2} Core={actual[a]:X2}");
            paths.Add(!left ? (ram[0x589] == 1 ? "low ran out" : "count") : (ram[0x08] & 0x30) != 0 ? "start → 8" : "timer → 5");
        }
        output.WriteLine($"07:C4DB: {Cases} ROM calls match (outside the NMI domain); paths {string.Join(", ", paths)}.");
        Assert.Equal(new[] { "count", "low ran out", "start → 8", "timer → 5" }, paths.ToArray());
    }

    /// <summary>Neutral pads from power-on: the title times out into the demo match, which times out back to the title
    /// (sub-screen 5); every step compared with the ROM.</summary>
    [SkippableFact]
    public void NeutralDemoMatchesRom() => Demo(_ => 0, 5, "neutral");

    /// <summary>Start pressed 200 frames into the demo: back to the title's sub-screen 8.</summary>
    [SkippableFact]
    public void StartDuringDemoMatchesRom()
    {
        bool demo = false;
        long start = -1;
        Demo(frame =>
        {
            if (demo && start < 0) start = frame;
            return start >= 0 && frame >= start + 200 && frame < start + 208 ? (byte)0x10 : (byte)0;
        }, 8, "start", ram => demo |= ram[0x58] == 0 && ram[0x58B] >= 0x80);
    }

    private void Demo(Func<long, byte> pad, int exitSub, string name, Action<byte[]>? watch = null)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        bool inDemo = false;
        var r = MainLoopOracle.Run(prg, new Random(0xABFE), pad, ram =>
        {
            watch?.Invoke(ram);
            if (ram[0x58] == 0 && ram[0x58B] >= 0x80) inDemo = true;
            return inDemo && ram[0x58] == 1;
        }, 4000, name);
        output.WriteLine($"{name}: {r.Steps} steps, {r.Frames} frames, {r.PresentationCalls} presentation leaves run by the ROM; end {r.Ram[0x58]:X2}/{r.Ram[0x59]:X2}; screens {string.Join(" ", r.Screens)}.");
        Assert.Equal(1, r.Ram[0x58]);
        Assert.Equal(exitSub, r.Ram[0x59]);
    }
}
