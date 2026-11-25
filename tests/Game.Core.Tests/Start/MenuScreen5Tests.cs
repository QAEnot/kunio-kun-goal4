using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.k: menu sub-screen 5 (05:8ABE) through far $12 against the ROM. Inputs from power-on (Core, ROM-tested
/// screens): title with Start, menu 1 fade-in, the cursor moved down once or twice (entry 1: $57 bit 6, entry 2: bit 5),
/// A, 0..6 moves of the side cursor ($5D), A, 0..4 moves of the low-bit cursor, A (86AA → $58/$59 = 02/05; routes that end elsewhere are drawn again); then
/// 0..80 Core frames of menu 5 with random pads 1 and 2 (the walk stops before a frame that leaves for sub 6).
/// The compared frame has random pads, Start included. NMIs at ECBF and D068 only.
/// </summary>
public class MenuScreen5Tests(ITestOutputHelper output)
{
    private const int Cases = 2000;
    private static readonly HashSet<ushort> Waits = new() { 0xECBF, 0xD068 };

    [SkippableFact]
    public void MenuScreen5MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiAt = Waits, InstructionLimit = 3_000_000 };
        var random = new Random(0x8ABE);
        var paths = new SortedSet<string>();
        long nmis = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[]? ram;
            while ((ram = Image(random, prg)) is null) { }
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            string context = $"menu 5 case {i} ($59={ram[0x59]:X2} $05C9={ram[0x5C9]} $05CA={ram[0x5CA]:X2}/{ram[0x5CB]:X2} $57={ram[0x57]:X2} $5D={ram[0x5D]} pads={ram[0x08]:X2}/{ram[0x09]:X2})";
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
        output.WriteLine($"05:8ABE: {Cases} ROM calls match, {nmis} NMIs; paths {string.Join(", ", paths)}.");
        string[] required =
        {
            "fresh", "fresh $57 bit 6", "fresh $57 bit 5", "0:fading", "0:faded", "1:start", "1:both chosen",
            "1:one pad", "1:A", "1:A again", "1:B", "1:B open", "1:move", "1:move chosen", "1:idle",
        };
        Assert.Empty(required.Except(paths));
    }

    private static IEnumerable<string> Paths(byte[] before, byte[] after)
    {
        if (before[0x59] < 0x80)
        {
            yield return "fresh";
            yield return (before[0x57] & 0x40) != 0 ? "fresh $57 bit 6" : "fresh $57 bit 5";
            yield break;
        }
        if (before[0x5C9] == 0) { yield return before[0x5B2] >= 0x80 ? "0:faded" : "0:fading"; yield break; }
        if ((before[0x57] & 0x20) != 0 && before[0x5D] == 1) yield return "1:one pad";
        if ((before[0x5CA] & before[0x5CB]) >= 0x80) { yield return "1:both chosen"; yield break; }
        for (int y = 0; y < 2; y++)
        {
            int pad = y == 1 && (before[0x57] & 0x20) != 0 && before[0x5D] == 1 ? (before[0x5CA] >= 0x80 ? before[0x08] : 0) : before[0x08 + y];
            int code = StartRoute.Code(before[0x08], pad);
            bool chosen = before[0x5CA + y] >= 0x80;
            switch (code)
            {
                case 1: yield return "1:start"; yield break;
                case 3: yield return chosen ? "1:A again" : "1:A"; break;
                case 4: yield return chosen ? "1:B open" : "1:B"; break;
                case >= 5: yield return chosen ? "1:move chosen" : "1:move"; break;
                default: yield return "1:idle"; break;
            }
        }
    }

    private static byte[]? Image(Random random, ClassicPrgRom prg)
    {
        byte[] ram = StartRoute.ToMenu1(random, prg);
        var pads = new List<byte> { 0 };                                        // cursor on: entry 0
        for (int f = random.Next(1, 3); f > 0; f--) { pads.Add(0x04); pads.Add(0); }   // down
        pads.Add(0x80); pads.Add(0);                                            // A: side
        for (int f = random.Next(7); f > 0; f--) pads.Add((byte)(1 << random.Next(4)));
        pads.Add(0x80); pads.Add(0);                                            // A: low bits
        for (int f = random.Next(5); f > 0; f--) pads.Add((byte)(1 << random.Next(4)));
        pads.Add(0x80);                                                         // A: 86AA
        foreach (byte pad in pads)
        {
            StartRoute.Frame(ram, prg, pad);
            if ((ram[0x59] & 0x7F) != 1) break;
        }
        if (ram[0x59] != 5) return null;                                        // entry 3 / password: other screens
        int frames = random.Next(6) == 0 ? 0 : random.Next(1, 81);
        for (int f = 0; f < frames; f++)
        {
            byte[] saved = (byte[])ram.Clone();
            ram[0x09] = (byte)(StartRoute.WalkPad(random) & 0xCF);
            StartRoute.Frame(ram, prg, f == 0 ? (byte)0 : (byte)(StartRoute.WalkPad(random) & 0xEF));
            if (ram[0x59] != 0x85) { saved.CopyTo(ram, 0); break; }             // both chosen: the next call leaves
        }
        ram[0x08] = random.Next(6) == 0 ? (byte)0x10 : StartRoute.WalkPad(random);
        ram[0x09] = StartRoute.WalkPad(random);
        return ram;
    }
}

/// <summary>Shared route of the start-path tests: Core from power-on through the title and the ported menus.</summary>
internal static class StartRoute
{
    /// <summary>Far $12 as the main loop calls it: the wrapper's effects ($F6, $F7 = $80, $4E), 8055's dispatch
    /// (05:805A), the ported sub-screen.</summary>
    internal static void Step(byte[] ram, ClassicPrgRom prg, byte[] before)
    {
        ram[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x12 * 2));
        ram[0xF7] = 0x80;
        ram[0x4E] = 6;
        using (ClassicNmi.Enter(prg, null, true))
        {
            ClassicHalfTimeMenu.Dispatch(ram, prg, 0x805A, ram[0x59]);
            switch (ram[0x59] & 0x7F)
            {
                case 1: ClassicMenuScreen1.Step(ram, prg); break;
                case 2: ClassicMenuScreen2.Step(ram, prg); break;
                case 3: ClassicMenuScreen3.Step(ram, prg); break;
                case 5: ClassicMenuScreen5.Step(ram, prg); break;
                case 6: ClassicMenuScreen6.Step(ram, prg); break;
                case 0x0E: ClassicMenuScreen0E.Step(ram, prg); break;
                default: throw new NotSupportedException($"sub-screen {ram[0x59]:X2}");
            }
        }
        ram[0x4E] = 6;
        ram[0xF7] = before[0xF7];
    }

    /// <summary>One main-loop frame of a menu: pad 1 = <paramref name="pad"/>, the step, queues flushed, sprite list
    /// reset, $0300 advanced.</summary>
    internal static void Frame(byte[] ram, ClassicPrgRom prg, byte pad)
    {
        ram[0x08] = pad;
        Step(ram, prg, ram);
        EndOfFrame(ram);
    }

    internal static void EndOfFrame(byte[] ram)
    {
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0xF4] = 0;
        ram[0x300]++;
    }

    internal static byte WalkPad(Random random) => MenuScreen2Tests.WalkPad(random);

    /// <summary>817E's code for system byte <paramref name="system"/> ($08) and the pad <paramref name="pad"/>.</summary>
    internal static int Code(int system, int pad) =>
        (system & 0x30) != 0 ? ((system & 0x10) != 0 ? 1 : 2)
        : pad >= 0x80 ? 3 : (pad & 0x40) != 0 ? 4 : (pad & 0x0F) != 0 ? 5 : 0;

    /// <summary>Power-on (random RAM), title with Start, menu 1 until its fade-in is done ($05C9 = 1).</summary>
    internal static byte[] ToMenu1(Random random, ClassicPrgRom prg)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        ClassicPowerOn.Run(ram, prg);
        for (int f = 0; f < 3000 && ram[0x58] == 1; f++)
        {
            ram[0x08] = (byte)((f & 1) != 0 ? 0x10 : 0);
            byte f7 = ram[0xF7];
            ram[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x18 * 2));
            ram[0x4E] = 6;
            using (ClassicNmi.Enter(prg, null, true)) ClassicTitleSetup.Step(ram, prg);
            ram[0x4E] = 6;
            ram[0xF7] = f7;
            EndOfFrame(ram);
        }
        Assert.Equal(2, ram[0x58]);
        Assert.Equal(0, ram[0x59]);
        ram[0x59] = 1;                                                          // 05:8083
        EndOfFrame(ram);
        for (int f = 0; f < 100 && ram[0x5C9] == 0; f++) Frame(ram, prg, 0);
        Assert.Equal(1, ram[0x5C9]);
        return ram;
    }
}
