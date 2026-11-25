using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.i: menu sub-screen 2 (05:871A) through far $12 (07:C344, A = $12, r6 = 12, r7 = 13) against the ROM.
/// Inputs are states the game reaches, from power-on: random power-on RAM, <see cref="ClassicPowerOn.Run"/>, the
/// title with Start pressed (Core, ROM-tested), menu 1 (Core, E3.3.e.1.g) through its fade, A, A (mode 0 leads to
/// the password state), 0..40 random password edits — in half of the cases the tenth character then chosen so the
/// password is valid (any password can be typed) — and Start; then sub-screen E (05:B2B2, not ported) run by the ROM
/// itself until it switches to sub 2. Images where sub E goes elsewhere are drawn again. Then 0..60 Core frames of this
/// screen with random pads (a frame that takes a team and leaves is replaced by an empty one). The compared frame
/// has a random pad, Start included. NMIs at ECBF and D068 only (see <see cref="MenuScreen1Tests"/>).
/// </summary>
public class MenuScreen2Tests(ITestOutputHelper output)
{
    private const int Cases = 2000;
    private static readonly HashSet<ushort> Waits = new() { 0xECBF, 0xD068 };

    [SkippableFact]
    public void MenuScreen2MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiAt = Waits, InstructionLimit = 3_000_000 };
        var random = new Random(0x871A);
        var paths = new SortedSet<string>();
        long nmis = 0;
        int redrawn = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[]? ram;
            while ((ram = Image(random, prg, runner)) is null) redrawn++;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            string context = $"menu 2 case {i} ($59={ram[0x59]:X2} $05C9={ram[0x5C9]} $05CA={ram[0x5CA]:X2} $052D={ram[0x52D]:X2} pad={ram[0x08]:X2})";
            runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result;
            try { result = runner.Call(0xC344, expected, new CpuRegisters(0x12, 0, 0), 0, 12, 13); }
            catch (InvalidOperationException e) { throw new InvalidOperationException($"{context}: {e.Message}", e); }
            Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources}");
            nmis += runner.LastNmiCount;
            Step(actual, prg, ram);
            ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount}");
            foreach (string p in Paths(ram, expected)) paths.Add(p);
        }
        output.WriteLine($"05:871A: {Cases} ROM calls match, {nmis} NMIs, {redrawn} images drawn again; paths {string.Join(", ", paths)}.");
        string[] required =
        {
            "fresh", "0:fading", "0:faded", "1:enter", "1:enter absent", "1:take", "1:taken team refused", "1:B",
            "1:up/down", "1:left/right", "1:idle", "1:select",
        };
        Assert.Empty(required.Except(paths));
    }

    [SkippableFact]
    public void UnsupportedStateThrows()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] ram = new byte[0x800];
        ram[0x58] = 2; ram[0x59] = 0x82; ram[0x5C9] = 2;                       // past the two-entry table 05:872D
        Assert.Throws<NotSupportedException>(() => ClassicMenuScreen2.Step(ram, prg));
    }

    private static IEnumerable<string> Paths(byte[] before, byte[] after)
    {
        if (before[0x59] < 0x80) { yield return "fresh"; yield break; }
        if (before[0x5C9] == 0) { yield return before[0x5B2] >= 0x80 ? "0:faded" : "0:fading"; yield break; }
        if (before[0x5CA] >= 0x80)
        {
            yield return "1:enter";
            bool found = false;
            for (int y = 0; y < 0x18; y += 2)
                if ((Bank05(0x89F9 + y) & 0x0F) == (before[0x52D] & 0x0F)) found = true;
            if (!found) yield return "1:enter absent";
        }
        int pad = before[0x08];
        int code = (pad & 0x30) != 0 ? ((pad & 0x10) != 0 ? 1 : 2)
            : pad >= 0x80 ? 3 : (pad & 0x40) != 0 ? 4 : (pad & 1) != 0 ? 8 : (pad & 2) != 0 ? 7 : (pad & 4) != 0 ? 6 : (pad & 8) != 0 ? 5 : 0;
        yield return code switch
        {
            1 or 3 => after[0x59] == 3 ? "1:take" : "1:taken team refused",
            2 => "1:select",
            4 => "1:B",
            5 or 6 => "1:up/down",
            7 or 8 => "1:left/right",
            _ => "1:idle",
        };
    }

    private static byte Bank05(int address) =>
        new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr).ReadByte(ClassicRomAddress.Source(5, (ushort)address));

    // Far $12 as the main loop calls it: the wrapper's effects, 8055's dispatch (05:805A), then the sub-screen.
    internal static void Step(byte[] ram, ClassicPrgRom prg, byte[] before)
    {
        ram[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x12 * 2));
        ram[0x4E] = 6;
        using (ClassicNmi.Enter(prg, null, true))
        {
            ClassicHalfTimeMenu.Dispatch(ram, prg, 0x805A, ram[0x59]);
            switch (ram[0x59] & 0x7F)
            {
                case 1: ClassicMenuScreen1.Step(ram, prg); break;
                case 2: ClassicMenuScreen2.Step(ram, prg); break;
                default: ClassicMenuScreen3.Step(ram, prg); break;
            }
        }
        ram[0x4E] = 6;
        ram[0xF7] = before[0xF7];
    }

    private static void TitleStep(byte[] ram, ClassicPrgRom prg)
    {
        byte f7 = ram[0xF7];
        ram[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x18 * 2));
        ram[0x4E] = 6;
        using (ClassicNmi.Enter(prg, null, true)) ClassicTitleSetup.Step(ram, prg);
        ram[0x4E] = 6;
        ram[0xF7] = f7;
    }

    // Between steps of the main loop: queues flushed and the sprite list reset (07:C28A), $0300 advanced (C486).
    internal static void EndOfFrame(byte[] ram)
    {
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0xF4] = 0;
        ram[0x300]++;
    }

    internal static void MenuFrame(byte[] ram, ClassicPrgRom prg, byte pad)
    {
        ram[0x08] = pad;
        Step(ram, prg, ram);
        EndOfFrame(ram);
    }

    internal static byte WalkPad(Random random) => random.Next(16) switch
    {
        < 7 => 0,
        < 9 => 0x80,                                                            // A
        < 10 => 0x40,                                                           // B
        10 => 0x20,                                                             // Select
        11 => 0x01, 12 => 0x02, 13 => 0x04, 14 => 0x08,
        _ => (byte)(random.Next(256) & 0xCF),
    };

    private static byte[]? Image(Random random, ClassicPrgRom prg, SubroutineRunner runner)
    {
        byte[]? ram = Route(random, prg, runner);
        if (ram is null) return null;
        Walk(random, prg, ram);
        ram[0x08] = random.Next(5) == 0 ? (byte)0x10 : WalkPad(random);
        return ram;
    }

    private static byte[]? Route(Random random, ClassicPrgRom prg, SubroutineRunner runner)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        ClassicPowerOn.Run(ram, prg);
        for (int f = 0; f < 3000 && ram[0x58] == 1; f++)
        {
            ram[0x08] = (byte)((f & 1) != 0 ? 0x10 : 0);
            TitleStep(ram, prg);
            EndOfFrame(ram);
        }
        Assert.Equal(2, ram[0x58]);
        Assert.Equal(0, ram[0x59]);
        ram[0x59] = 1;                                                          // 05:8083
        EndOfFrame(ram);
        for (int f = 0; f < 100 && ram[0x5C9] == 0; f++) MenuFrame(ram, prg, 0);
        Assert.Equal(1, ram[0x5C9]);
        MenuFrame(ram, prg, 0);                                                 // cursor on (860C, 8673: mode 0)
        MenuFrame(ram, prg, 0x80);                                              // A: state 2
        MenuFrame(ram, prg, 0);
        MenuFrame(ram, prg, 0x80);                                              // A with $57 bit 7: password
        Assert.Equal(4, ram[0x5C9]);
        for (int f = random.Next(41); f > 0; f--) MenuFrame(ram, prg, (byte)(random.Next(3) == 0 ? 0 : 1 << random.Next(4)));
        if (random.Next(2) == 0)
            for (int c = 0; c < 0x10; c++)
            {
                ram[0x477] = (byte)c;
                if (ClassicMenu1Helpers.DecodePassword((byte[])ram.Clone(), prg)) break;
            }
        MenuFrame(ram, prg, 0x10);                                              // Start: 86AA
        Assert.Equal(0x0E, ram[0x59]);
        for (int f = 0; f < 4 && (ram[0x59] & 0x7F) != 2; f++)                  // sub E by the ROM
        {
            ram[0x08] = 0;
            runner.InitialPpuControl = ram[0x4C];
            runner.Call(0xC344, ram, new CpuRegisters(0x12, 0, 0), 0, 12, 13);
            EndOfFrame(ram);
        }
        if (ram[0x58] != 2 || ram[0x59] != 2) return null;
        return ram;
    }

    /// <summary>The route from power-on to menu 2's first call ($58 = 2, $59 = 2), or null when sub E went elsewhere.</summary>
    internal static byte[]? ToMenu2(Random random, ClassicPrgRom prg, SubroutineRunner runner) => Route(random, prg, runner);

    // 0..60 Core frames of menu 2 with random pads (a frame that takes a team and leaves is replaced by an empty one).
    private static void Walk(Random random, ClassicPrgRom prg, byte[] ram)
    {
        int frames = random.Next(8) == 0 ? 0 : random.Next(1, 61);
        for (int f = 0; f < frames; f++)
        {
            byte[] saved = (byte[])ram.Clone();
            MenuFrame(ram, prg, f == 0 ? (byte)0 : WalkPad(random));
            if (ram[0x59] != 0x82) { saved.CopyTo(ram, 0); MenuFrame(ram, prg, 0); }   // took a team and left
        }
    }
}
