using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.j: menu sub-screen 3 (05:8DBC) through far $12 against the ROM. Inputs from power-on: the route of
/// <see cref="MenuScreen2Tests"/> to menu 2, its fade-in, 0..12 random cursor moves and A until a team is taken
/// (BB47 then sets $0529 from the team, B9C4), then 0..1000 Core frames of this screen (in an eighth of the cases on to the frame where the
/// $05D2 count ends) with random pads (Start
/// rarely; a frame that leaves is replaced by an empty one). The compared frame has a random pad, Start included.
/// NMIs at ECBF and D068 only.
/// </summary>
public class MenuScreen3Tests(ITestOutputHelper output)
{
    private const int Cases = 2000;
    private static readonly HashSet<ushort> Waits = new() { 0xECBF, 0xD068 };

    [SkippableFact]
    public void MenuScreen3MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiAt = Waits, InstructionLimit = 3_000_000 };
        var random = new Random(0x8DBC);
        var paths = new SortedSet<string>();
        var regions = new SortedSet<int>();
        long nmis = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[]? ram;
            while ((ram = Image(random, prg, runner)) is null) { }
            regions.Add(ram[0x529]);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            string context = $"menu 3 case {i} ($59={ram[0x59]:X2} $05C9={ram[0x5C9]} $05B2={ram[0x5B2]:X2} $05D2={ram[0x5D2]:X2} $0529={ram[0x529]} $052D={ram[0x52D]:X2} pad={ram[0x08]:X2})";
            runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result;
            try { result = runner.Call(0xC344, expected, new CpuRegisters(0x12, 0, 0), 0, 12, 13); }
            catch (InvalidOperationException e) { throw new InvalidOperationException($"{context}: {e.Message}", e); }
            Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources}");
            nmis += runner.LastNmiCount;
            MenuScreen2Tests.Step(actual, prg, ram);
            ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount}");
            paths.Add(Path(ram, expected));
        }
        output.WriteLine($"05:8DBC: {Cases} ROM calls match, {nmis} NMIs; $0529 values {string.Join(",", regions)}; paths {string.Join(", ", paths)}.");
        string[] required = { "fresh", "0:fading", "0:faded", "1:fade running", "1:start", "1:count", "1:count ends", "1:wait", "1:leave" };
        Assert.Empty(required.Except(paths));
        Assert.True(regions.Count >= 2, "only one $0529 value reached");
    }

    private static string Path(byte[] before, byte[] after)
    {
        if (before[0x59] < 0x80) return "fresh";
        if (before[0x5C9] == 0) return before[0x5B2] >= 0x80 ? "0:faded" : "0:fading";
        if (before[0x5B2] < 0x80) return "1:fade running";
        if ((before[0x5B2] & 0x40) != 0) return "1:leave";
        if ((before[0x08] & 0x10) != 0) return "1:start";
        if ((before[0x300] & 0x0F) == 0) return after[0x5B2] == 0x40 ? "1:count ends" : "1:count";
        return "1:wait";
    }

    private static byte[]? Image(Random random, ClassicPrgRom prg, SubroutineRunner runner)
    {
        byte[]? ram = MenuScreen2Tests.ToMenu2(random, prg, runner);
        if (ram is null) return null;
        for (int f = 0; f < 100 && ram[0x59] != 0x82 || ram[0x5C9] == 0; f++) MenuScreen2Tests.MenuFrame(ram, prg, 0);
        MenuScreen2Tests.MenuFrame(ram, prg, 0);                                // cursor on
        for (int f = random.Next(13); f > 0; f--) MenuScreen2Tests.MenuFrame(ram, prg, (byte)(1 << random.Next(4)));
        for (int tries = 0; tries < 20 && ram[0x59] == 0x82; tries++)
        {
            MenuScreen2Tests.MenuFrame(ram, prg, 0x80);                         // A: take the team (or refused)
            if (ram[0x59] == 0x82) MenuScreen2Tests.MenuFrame(ram, prg, (byte)(1 << random.Next(4)));
        }
        if (ram[0x59] != 3) return null;
        int frames = random.Next(8) == 0 ? 0 : random.Next(3) == 0 ? random.Next(1, 30) : random.Next(1, 1001);
        for (int f = 0; f < frames; f++)
        {
            byte[] saved = (byte[])ram.Clone();
            MenuScreen2Tests.MenuFrame(ram, prg, f > 0 && random.Next(400) == 0 ? (byte)0x10 : (byte)0);
            if (ram[0x59] != 0x83) { saved.CopyTo(ram, 0); break; }            // left for sub 4
        }
        if (random.Next(8) == 0)                                                // up to the frame where the count ends
            for (int f = 0; f < 1200 && ram[0x59] == 0x83 && !(ram[0x5C9] == 1 && ram[0x5D2] == 0 && (ram[0x300] & 0x0F) == 0); f++)
                MenuScreen2Tests.MenuFrame(ram, prg, 0);
        if ((ram[0x59] & 0x7F) != 3) return null;
        ram[0x08] = random.Next(5) == 0 ? (byte)0x10 : MenuScreen2Tests.WalkPad(random);
        return ram;
    }
}
