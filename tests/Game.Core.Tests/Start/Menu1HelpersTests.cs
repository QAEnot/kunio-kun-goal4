using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.f: helpers of menu sub-screen 1 against the ROM, each as its own complete call with source bank 05 at
/// $8000 (r6 = 10, r7 = 11). RAM compared except the stack page ($0130..$013C included).
/// </summary>
public class Menu1HelpersTests(ITestOutputHelper output)
{
    private const int Cases = 2000;

    private static ClassicPrgRom Prg() => new(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);

    /// <summary>Runs <paramref name="cases"/> calls of <paramref name="entry"/> on images from <paramref name="image"/>
    /// and compares with <paramref name="core"/>; returns the path labels.</summary>
    private SortedSet<string> Compare(string name, ushort entry, Func<Random, byte[]> image, Func<byte[], string> core,
        ushort? stopAt = null, int cases = Cases, bool ppu = false)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { StopAt = stopAt, Ppu = ppu, NmiOnWaitLoop = ppu };
        var random = new Random(entry);
        var paths = new SortedSet<string>();
        for (int i = 0; i < cases; i++)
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
        output.WriteLine($"05:{entry:X4} {name}: {cases} ROM calls match; paths {string.Join(", ", paths)}.");
        return paths;
    }

    private static byte[] Random(Random random)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        return ram;
    }

    [SkippableFact]
    public void TablesMatchRom()
    {
        var prg = Prg();
        var paths = Compare("8593", 0x8342, r => { var m = Random(r); m[0x5C9] = (byte)r.Next(5); return m; },
            m => { int s = m[0x5C9]; ClassicMenu1Helpers.Tables(m, prg); return $"state {s}"; }, stopAt: 0x8345);
        Assert.Equal(5, paths.Count);
    }

    [SkippableFact]
    public void CursorFromModeMatchesRom()
    {
        var paths = Compare("860C", 0x860C,
            r => { var m = Random(r); m[0x57] = (byte)(r.Next(5) switch { 0 => r.Next(256), 1 => r.Next(0x10), _ => 1 << r.Next(4, 8) | r.Next(0x10) }); return m; },
            m => { int a = m[0x57]; ClassicMenu1Helpers.CursorFromMode(m); return (a & 0xF0) == 0 ? "none" : $"cursor {m[0x5CA]}"; });
        Assert.Equal(new[] { "cursor 0", "cursor 1", "cursor 2", "cursor 3", "none" }, paths.ToArray());
    }

    [SkippableFact]
    public void CursorFromModeAndSideMatchesRom()
    {
        var prg = Prg();
        var paths = Compare("863A", 0x863A,
            r => { var m = Random(r); m[0x57] = (byte)(1 << r.Next(8) | (r.Next(2) == 0 ? 0 : r.Next(256) >> (8 - r.Next(8)))); if (m[0x57] == 0) m[0x57] = 1; m[0x5D] = (byte)r.Next(0, 5); return m; },
            m => { bool zero = m[0x5D] == 0; ClassicMenu1Helpers.CursorFromModeAndSide(m, prg); return zero ? "$5D = 0" : "$5D set"; });
        Assert.Equal(2, paths.Count);
        byte[] hang = new byte[0x800];
        Assert.Throws<NotSupportedException>(() => ClassicMenu1Helpers.CursorFromModeAndSide(hang, prg));
    }

    [SkippableFact]
    public void ModeFromCursorMatchesRom()
    {
        var prg = Prg();
        var paths = Compare("8673", 0x8673, r => { var m = Random(r); m[0x5CA] = (byte)r.Next(4); return m; },
            m => { int c = m[0x5CA]; ClassicMenu1Helpers.ModeFromCursor(m, prg); return $"cursor {c}"; });
        Assert.Equal(4, paths.Count);
    }

    [SkippableFact]
    public void SideFromCursorMatchesRom()
    {
        var prg = Prg();
        var paths = Compare("868F", 0x868F, r => { var m = Random(r); m[0x5CA] = (byte)r.Next(8); return m; },
            m => { int c = m[0x5CA]; ClassicMenu1Helpers.SideFromCursor(m, prg); return $"cursor {c}"; });
        Assert.Equal(8, paths.Count);
    }

    // Half of the passwords are made valid by choosing the tenth character so that the checksum matches.
    [SkippableFact]
    public void DecodePasswordMatchesRom()
    {
        var prg = Prg();
        var paths = Compare("B913", 0xB913, r =>
        {
            var m = Random(r);
            if (r.Next(2) == 0)
                for (int c = 0; c < 256; c++)
                {
                    m[0x477] = (byte)c;
                    if (ClassicMenu1Helpers.DecodePassword((byte[])m.Clone(), prg)) break;
                }
            return m;
        }, m => ClassicMenu1Helpers.DecodePassword(m, prg) ? "valid" : "invalid");
        Assert.Equal(new[] { "invalid", "valid" }, paths.ToArray());
    }

    /// <summary>05:8355 on the state the title leaves (02:AE49 clear, 02:ADA5 for player 0 and the ball, sound
    /// silenced), with the object step counter $05E2 at 0..5 so that both far $1D paths run.</summary>
    [SkippableFact]
    public void SetupMatchesRom()
    {
        var prg = Prg();
        var paths = Compare("8355", 0x8355, r =>
        {
            var m = Random(r);
            m[0x58] = 2; m[0x59] = 1;
            m[0x4F] = 0x80; m[0x4C] |= 0x80;
            m[0x693] = m[0x6B6] = m[0x6D9] = 0xFF;
            ClassicTitleSetup.ClearMemory(m, prg);
            m[0x59] = 8;
            ClassicTitleExit.PlaceObject(m, prg, 0);
            ClassicTitleExit.PlaceObject(m, prg, 0x0C);
            m[0x59] = 1;
            ClassicSoundDriver.Request(m, prg, 0);
            m[0x5E2] = (byte)r.Next(6);
            m[0xF4] = 0;
            return m;
        }, m =>
        {
            bool step = m[0x5E2] >= 3;
            using (ClassicNmi.Enter(prg, null, true)) ClassicMenu1Helpers.Setup(m, prg);
            return step ? "objects move" : "objects listed";
        }, ppu: true);
        Assert.Equal(new[] { "objects listed", "objects move" }, paths.ToArray());
    }
}
