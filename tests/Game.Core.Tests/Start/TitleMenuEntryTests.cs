using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.d: title sub-screen A (02:ACBD) through far $18 against the ROM (harness as in
/// <see cref="TitleSetupTests"/>). Inputs: the state the game has there — Core's sub 8 setup and sub 9 frames until
/// the fade is done, then 0..300 Core frames of sub A with random pads without Start/Select (Start leaves the title);
/// the compared frame has random pads, Start included. Every one of those Core frames is the code compared here.
/// In a third of the cases the state $95 (1 or 2), player 0's X, the ball's screen/X and the carry flag $0492 bit 6
/// are randomised to reach the rare branches of AD28/AD3B.
/// </summary>
public class TitleMenuEntryTests(ITestOutputHelper output)
{
    private const int Cases = 2000;
    private static readonly HashSet<ushort> Waits = new() { 0xAE41, 0xD191, 0xD1A2, 0xD068 };

    [SkippableFact]
    public void SubScreenAMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true, NmiAt = Waits, InstructionLimit = 3_000_000 };
        var random = new Random(0xACBD);
        var paths = new SortedSet<string>();
        long nmis = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = Image(random, prg);
            foreach (string p in Paths(ram)) paths.Add(p);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            string context = $"title sub A case {i} ($95={ram[0x95]:X2} $08={ram[0x08]:X2} $0314={ram[0x314]:X2} $0459={ram[0x459]:X2} $0492={ram[0x492]:X2} $0333={ram[0x333]:X2} $0320={ram[0x320]:X2})";
            runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result = runner.Call(0xC344, expected, new CpuRegisters(0x18, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources}");
            nmis += runner.LastNmiCount;
            Step(actual, prg, ram);
            ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount}");
            paths.Add(expected[0x58] == 2 ? "start → menus" : "wait");
        }
        output.WriteLine($"02:ACBD: {Cases} ROM calls match, {nmis} NMIs; paths {string.Join(", ", paths)}.");
        string[] required =
        {
            "state 0", "state 1", "state 2", "1:key", "1:x70", "1:running", "2:edge E0", "2:edge 20", "2:carried",
            "2:ball on screen", "2:ball left", "2:ball right of screen 0", "2:ball left of screen 0", "start → menus", "wait",
        };
        Assert.Empty(required.Except(paths));
    }

    /// <summary>E3.3.e.1.p: sub-screen 7 (after the demo) through far $18. Images: Core's sub 5 setup (AC43 after the
    /// demo: $058B = $40, $9E = RNG &amp; 3) and sub 6 frames until sub 7, then sub-7 frames with neutral pads up to a randomly chosen script
    /// state (or 0..29 frames)
    /// (the scripts play the kick); in a third of the cases a pad byte for the compared frame (Start/Select leave for
    /// the menus). All four scripts and every script state are reached.</summary>
    [SkippableFact]
    public void SubScreen7MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true, NmiAt = Waits, InstructionLimit = 3_000_000 };
        var random = new Random(0xAEF7);
        var paths = new SortedSet<string>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = Image7(random, prg);
            paths.Add($"script {ram[0x9E]} state {ram[0x95]}");
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            string context = $"title sub 7 case {i} ($9E={ram[0x9E]} $95={ram[0x95]} $97={ram[0x97]} $08={ram[0x08]:X2})";
            runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result = runner.Call(0xC344, expected, new CpuRegisters(0x18, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources}");
            Step(actual, prg, ram);
            ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount}");
            if (expected[0x58] == 2) paths.Add("start → menus");
            if (expected[0x59] == 4) paths.Add("timer → demo");
        }
        output.WriteLine($"02:ACBD sub 7: {Cases} ROM calls match; paths {string.Join(", ", paths)}.");
        var required = new List<string> { "start → menus" };
        for (int s = 0; s < 7; s++) { required.Add($"script 0 state {s}"); required.Add($"script 1 state {s}"); }
        for (int s = 0; s < 5; s++) required.Add($"script 2 state {s}");
        for (int s = 0; s < 3; s++) required.Add($"script 3 state {s}");
        Assert.Empty(required.Except(paths));
    }

    /// <summary>Neutral pads from power-on through the first demo, the title's subs 5, 6, 7 (the kick script) and its
    /// timeout into the second demo; every main-loop step compared with the ROM (<see cref="MainLoopOracle"/>).</summary>
    [SkippableFact]
    public void NeutralLoopToTheSecondDemoMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        int demos = 0;
        bool inDemo = false, sub7 = false;
        var r = MainLoopOracle.Run(prg, new Random(0xAEF7), _ => 0, ram =>
        {
            bool demo = ram[0x58] == 0 && ram[0x58B] >= 0x80;
            if (demo && !inDemo) demos++;
            inDemo = demo;
            sub7 |= ram[0x58] == 1 && ram[0x59] == 7;
            return demos == 2;
        }, 8000, "neutral loop");
        output.WriteLine($"neutral loop: {r.Steps} steps, {r.Frames} frames to the second demo; screens {string.Join(" ", r.Screens)}.");
        Assert.Equal(2, demos);
        Assert.True(sub7, "sub-screen 7 not reached");
    }

    [SkippableFact]
    public void UnreachableScriptStatesThrow()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] ram = new byte[0x800];
        ram[0x58] = 1; ram[0x59] = 0x0A; ram[0x95] = 3;
        Assert.Throws<NotSupportedException>(() => ClassicTitleMenuEntry.KickScript(ram, prg));   // 02:AD11 has three entries
        ram[0x59] = 7; ram[0x9E] = 4; ram[0x95] = 0;
        Assert.Throws<NotSupportedException>(() => ClassicTitleMenuEntry.KickScript(ram, prg));   // 02:AEFC has four
        ram[0x9E] = 3; ram[0x95] = 3;
        Assert.Throws<NotSupportedException>(() => ClassicTitleMenuEntry.KickScript(ram, prg));   // 02:AFF9 has three
    }

    private static byte[] Image7(Random random, ClassicPrgRom prg)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        ram[0x58] = 1;
        ram[0x4F] = 0x80;
        ram[0x4C] |= 0x80;
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0x690] = ram[0x691] = ram[0x692] = 0;
        ram[0xF4] = 0;
        ClassicSoundDriver.Request(ram, prg, 0);
        ram[0x59] = 0x05;
        ram[0x08] = 0;
        Step(ram, prg, ram);                                                    // AC43 (sub 5)
        for (int f = 0; f < 200 && ram[0x59] == 0x06; f++) { ram[0x08] = 0; Frame(ram, prg); }
        Assert.Equal(0x07, ram[0x59]);
        // States 4..6 of scripts 0/1 follow the eighth kick ($97 >= 8, AF3C); the demo timer runs out before that in
        // these runs, so in a third of the cases the kick count starts at 6..9 (a perturbation, not a game state).
        if (ram[0x9E] <= 1 && random.Next(3) == 0) ram[0x97] = (byte)random.Next(6, 10);
        int count = ram[0x9E] <= 1 ? 7 : ram[0x9E] == 2 ? 5 : 3;
        int target = random.Next(count);                                        // run to a chosen script state (rare ones need
        int frames = random.Next(4) == 0 ? random.Next(30) : 4000;              // eight kicks first), or a few frames
        for (int f = 0; f < frames && ram[0x59] == 0x07 && !(frames == 4000 && ram[0x95] == target && random.Next(3) == 0); f++)
        {
            byte[] saved = (byte[])ram.Clone();
            ram[0x08] = 0;
            Frame(ram, prg);
            if (ram[0x59] != 0x07) { saved.CopyTo(ram, 0); break; }            // the demo timer ran out
        }
        ram[0x08] = (byte)(random.Next(3) == 0 ? random.Next(256) : 0);
        return ram;
    }

    private static IEnumerable<string> Paths(byte[] ram)
    {
        int state = ram[0x95];
        yield return $"state {state}";
        if (state == 1) yield return (ram[0x08] & 0x30) != 0 || ram[0x08] != 0 ? "1:key" : ram[0x314] >= 0x70 ? "1:x70" : "1:running";
        if (state != 2) yield break;
        if (ram[0x314] >= 0xE0) yield return "2:edge E0";
        else if (ram[0x314] < 0x20) yield return "2:edge 20";
        if ((ram[0x492] & 0x40) != 0) { yield return "2:carried"; yield break; }
        if (ram[0x333] == 0) yield return ram[0x320] >= 0x08 ? "2:ball on screen" : "2:ball left";
        else yield return ram[0x333] >= 0x80 ? "2:ball left of screen 0" : "2:ball right of screen 0";
    }

    private static void Step(byte[] ram, ClassicPrgRom prg, byte[] before)
    {
        ram[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x18 * 2));
        ram[0x4E] = 6;
        using (ClassicNmi.Enter(prg, null, true)) ClassicTitleSetup.Step(ram, prg);
        ram[0x4E] = 6;
        ram[0xF7] = before[0xF7];
    }

    private static byte[] Image(Random random, ClassicPrgRom prg)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        ram[0x58] = 1;
        ram[0x4F] = 0x80;
        ram[0x4C] |= 0x80;
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0x690] = ram[0x691] = ram[0x692] = 0;
        ram[0xF4] = 0;
        ClassicSoundDriver.Request(ram, prg, 0);
        ram[0x59] = 0x08;
        Step(ram, prg, ram);                                                    // AC43
        for (int f = 0; f < 200 && ram[0x59] == 0x09; f++) { ram[0x08] = 0; Frame(ram, prg); }
        Assert.Equal(0x0A, ram[0x59]);
        for (int f = random.Next(0, 301); f > 0; f--)
        {
            ram[0x08] = (byte)(random.Next(3) == 0 ? random.Next(256) & 0xCF : 0);
            Frame(ram, prg);
        }
        ram[0x08] = (byte)(random.Next(5) == 0 ? random.Next(256) : random.Next(3) == 0 ? random.Next(256) & 0xCF : 0);
        if (random.Next(2) == 0) ram[0x300] ^= 0x04;
        if (random.Next(3) == 0)
        {
            // Positions the scripted run reaches only rarely: player 0's X, the ball's screen and X, the carry flag
            // (the comparison with the ROM covers whatever these lead to).
            ram[0x95] = (byte)random.Next(1, 3);
            ram[0x314] = (byte)random.Next(256);
            ram[0x333] = (byte)(random.Next(3) switch { 0 => 0, 1 => 1, _ => 0xFF });
            ram[0x320] = (byte)(random.Next(2) == 0 ? random.Next(0x10) : random.Next(256));
            ram[0x492] = (byte)(ram[0x492] & 0xBF | (random.Next(2) == 0 ? 0x40 : 0));
            if (random.Next(2) == 0) ram[0x08] = 0;
        }
        return ram;
    }

    // One step of the main loop as far as these sub-screens see it: queues flushed and the sprite list reset
    // between steps (07:C28A), the frame counter $0300 advanced (C486).
    private static void Frame(byte[] ram, ClassicPrgRom prg)
    {
        Step(ram, prg, ram);
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0xF4] = 0;
        ram[0x300]++;
    }
}
