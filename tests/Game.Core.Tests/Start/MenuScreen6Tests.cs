using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.m: menu sub-screen 6 (05:9357) through far $12 against the ROM. Inputs from power-on (Core): menu 1
/// with 1..4 cursor moves, A, side and low-bit choices (random moves), A; then menu 5 when that is where it led
/// (A on both pads); only routes that reach sub 6 are kept. Then 0..80 Core frames of menu 6 with random pads (Start
/// and the leaving A excluded; the walk stops before a frame that leaves). The compared frame has a random pad,
/// Start included. NMIs at ECBF and D068 only.
/// </summary>
public class MenuScreen6Tests(ITestOutputHelper output)
{
    private const int Cases = 2000;
    private static readonly HashSet<ushort> Waits = new() { 0xECBF, 0xD068 };

    [SkippableFact]
    public void MenuScreen6MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiAt = Waits, InstructionLimit = 3_000_000 };
        var random = new Random(0x9357);
        var paths = new SortedSet<string>();
        long nmis = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[]? ram;
            while ((ram = Image(random, prg)) is null) { }
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            string context = $"menu 6 case {i} ($59={ram[0x59]:X2} $05C9={ram[0x5C9]} $05CA={ram[0x5CA]:X2} $57={ram[0x57]:X2} pad={ram[0x08]:X2})";
            runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result;
            try { result = runner.Call(0xC344, expected, new CpuRegisters(0x12, 0, 0), 0, 12, 13); }
            catch (InvalidOperationException e) { throw new InvalidOperationException($"{context}: {e.Message}", e); }
            Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources}");
            nmis += runner.LastNmiCount;
            StartRoute.Step(actual, prg, ram);
            ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount}");
            foreach (string p in Paths(ram, expected)) paths.Add(p);
        }
        output.WriteLine($"05:9357: {Cases} ROM calls match, {nmis} NMIs; paths {string.Join(", ", paths)}.");
        var required = new List<string> { "fresh", "0:fading", "0:faded", "start → match", "start → menu 3", "A leaves", "A next", "B", "up", "down", "left/right", "idle" };
        for (int s = 2; s <= 9; s++) required.Add($"row {s}");
        Assert.Empty(required.Except(paths));
    }

    private static IEnumerable<string> Paths(byte[] before, byte[] after)
    {
        if (before[0x59] < 0x80) { yield return "fresh"; yield break; }
        int state = before[0x5C9];
        if (state < 2) { yield return before[0x5B2] >= 0x80 ? "0:faded" : "0:fading"; yield break; }
        yield return $"row {state}";
        int pad = before[0x08];
        int code = (pad & 0x30) != 0 ? ((pad & 0x10) != 0 ? 1 : 2)
            : pad >= 0x80 ? 3 : (pad & 0x40) != 0 ? 4 : (pad & 1) != 0 ? 8 : (pad & 2) != 0 ? 7 : (pad & 4) != 0 ? 6 : (pad & 8) != 0 ? 5 : 0;
        if (code == 1 || (code == 3 && (state == 4 || state == 9)))
        {
            yield return code == 1 ? (after[0x58] == 0 ? "start → match" : "start → menu 3") : "A leaves";
            yield break;
        }
        yield return code switch { 3 => "A next", 4 => "B", 5 => "up", 6 => "down", 7 or 8 => "left/right", _ => "idle" };
    }

    private static byte[]? Image(Random random, ClassicPrgRom prg)
    {
        byte[] ram = StartRoute.ToMenu1(random, prg);
        var pads = new List<byte> { 0 };
        for (int f = random.Next(1, 5); f > 0; f--) { pads.Add((byte)(random.Next(2) == 0 ? 0x04 : 0x08)); pads.Add(0); }
        pads.Add(0x80); pads.Add(0);
        for (int f = random.Next(7); f > 0; f--) pads.Add((byte)(1 << random.Next(4)));
        pads.Add(0x80); pads.Add(0);
        for (int f = random.Next(5); f > 0; f--) pads.Add((byte)(1 << random.Next(4)));
        pads.Add(0x80);
        foreach (byte pad in pads)
        {
            StartRoute.Frame(ram, prg, pad);
            if ((ram[0x59] & 0x7F) != 1) break;
        }
        if (ram[0x59] == 5)                                                     // menu 5: both pads A
        {
            for (int f = 0; f < 60 && ram[0x5C9] == 0 || f < 2; f++) { ram[0x09] = 0; StartRoute.Frame(ram, prg, 0); }
            ram[0x09] = 0x80; StartRoute.Frame(ram, prg, 0x80);
            ram[0x09] = 0; StartRoute.Frame(ram, prg, 0);
        }
        if (ram[0x59] != 6) return null;
        int frames = random.Next(6) == 0 ? 0 : random.Next(1, 81);
        for (int f = 0; f < frames; f++)
        {
            byte[] saved = (byte[])ram.Clone();
            byte pad = f == 0 ? (byte)0 : (byte)(StartRoute.WalkPad(random) & 0xEF);
            StartRoute.Frame(ram, prg, pad);
            if (ram[0x59] != 0x86) { saved.CopyTo(ram, 0); break; }
        }
        ram[0x08] = random.Next(6) == 0 ? (byte)0x10 : StartRoute.WalkPad(random);
        return ram;
    }
}
